using System.Drawing;
namespace DiskBeat.Visualization;

internal sealed partial class Engine
{
    sealed class Channel
    {
        internal readonly Envelope Energy = new();
        internal bool Red;
        internal double Tint, Reveal, Level, Previous, Impulse;
        internal long NearUntil;
        internal Instrument Instrument;
        internal Role Role;
        internal Visual Visual;
    }
    readonly Channel[] channels = Enumerable.Range(0, 52).Select(_ => new Channel()).ToArray();
    readonly Channel[] active = new Channel[52];
    readonly DriveTile[] tiles = new DriveTile[52];
    readonly DrivePreferences[] prefs = new DrivePreferences[52];
    readonly double[] levels = new double[52];
    readonly Band[] bands = new Band[52];
    readonly long[] simulated = new long[52], totals = new long[52], actual = new long[52];
    long last;
    int count;
    static int ChannelIndex(DriveTile t)
    {
        if (t.Letter.Length == 2 && t.Letter[0] is >= 'A' and <= 'Z')
        {
            return t.Letter[0] - 'A';
        }

        return 26 + int.Parse(t.Letter.AsSpan(1, t.Letter.Length - 2)) - 1;
    }
    public Visual this[DriveTile t] => channels[ChannelIndex(t)].Visual;
    public Mode CurrentMode { get; private set; } = Mode.Spectrum;
    public void Step(Layout layout, AudioFrame f, Preferences p, long now, Point cursor, bool reduced = false,
        bool forceSilent = false)
    {
        double dt = Math.Clamp(now - last, 1, 64);
        bool resumed = now - last > 260;
        last = now;
        count = 0;
        bool near = false, selection = false;
        for (int index = 0; index < layout.Tiles.Length; index++)
        {
            var t = layout.Tiles[index];
            var c = channels[ChannelIndex(t)];
            var d = p.Drive(t.Letter);
            c.Visual = new(t.Available, 0, 0);
            if (!t.Located || !d.Enabled)
            {
                c.Reveal = 0;
                continue;
            }
            if (p.Proximity)
            {
                var r = t.Item;
                int radius = (int)(p.Radius * layout.Dpi / 96);
                r.Inflate(radius, radius);
                if (r.Contains(cursor))
                {
                    c.NearUntil = now + (long)p.LeaveWait;
                    near = true;
                }
            }
            else
            {
                c.NearUntil = 0;
            }
            selection |= t.Selected;
            c.Instrument = !p.DiskBand ? Instrument.Auto : d.Instrument != Instrument.Auto
                ? d.Instrument : Performance.Automatic(index, d.Role);
            active[count] = c;
            tiles[count] = t;
            prefs[count] = d;
            totals[count] = t.Total;
            actual[count] = t.Available;
            count++;
        }
        if (count == 0)
        {
            return;
        }

        double presence = forceSilent ? 0 : f.Presence(now, p.Silence);
        if (presence <= 0 && p.StaticBand)
        {
            // Don't run the mode, volume or beat followers for a still image. In particular,
            // a background preview must not leave its simulated bytes or peak holds behind.
            bool grouped = (p.AutoSwitch ? CurrentMode : p.Mode) == Mode.Conservation && count > 1;
            for (int i = 0; i < count; i++)
            {
                var c = active[i];
                var t = tiles[i];
                if (near && (p.AllNearby || grouped)) { c.NearUntil = now + (long)p.LeaveWait; }
                c.Reveal = c.Previous = c.Impulse = 0;
                c.Level = t.Used;
                c.Energy.Reset();
                c.Red = Capacity.IsRed(t.Total, t.Available, false, p.RedAt, p.BlueAt);
                c.Tint = c.Red ? 1 : 0;
                if (!t.Selected && !(grouped && selection) && (c.NearUntil == 0 || c.NearUntil < now))
                {
                    c.Visual = new(t.Available, c.Tint, 0, new(c.Instrument, 0, 0, 0)) { AtRest = true };
                }
            }
            return;
        }
        UpdateMode(p, f, dt, now);
        bool conserve = CurrentMode == Mode.Conservation && count > 1;
        double sum = 0, commonReveal = 1;
        for (int i = 0; i < count; i++)
        {
            var d = prefs[i];
            var c = active[i];
            // Explicit band, channel and drop assignments take precedence over
            // instrument detection, even when an instrument skin is selected.
            var instrument = d.Role == Role.Auto ? c.Instrument : Instrument.Auto;
            if (c.Role != d.Role)
            {
                c.Role = d.Role;
                c.Energy.Reset();
            }
            var band = bands[i] = d.Role switch
            {
                Role.Auto when instrument != Instrument.Auto => Band.ForInstrument(instrument),
                // A chosen channel should not inherit bass boost or beat flash from its tile index.
                Role.Left or Role.Right when p.DiskBand => Band.Neutral,
                _ => Band.For(i, count, d)
            };
            double raw = d.Role switch
            {
                Role.Auto when instrument != Instrument.Auto => f.Instruments[instrument],
                Role.Left => f.Left,
                Role.Right => f.Right,
                _ => f.Band(band.Low, band.High)
            };
            if (count == 1 && d.Role == Role.Auto && !p.DiskBand)
            {
                raw = .68 * f.Rms + .54 * f.Band(20, 120);
            }

            double gain = band.Gain(p) * d.Gain;
            bool audible = f.Audible(now);
            levels[i] = c.Energy.Follow(audible ? raw : 0, gain, dt, now, p, band, instrument,
                audible ? f.Rms : 0, f.Instruments.Key);
            sum += levels[i];
            if (near && (p.AllNearby || conserve))
            {
                c.NearUntil = now + (long)p.LeaveWait;
            }

            if (resumed)
            {
                c.Reveal = 0;
                c.Level = tiles[i].Used;
                c.Impulse = 0;
            }
            if (tiles[i].Selected || (conserve && selection))
            {
                c.Reveal = 0;
            }
            else
            {
                c.Reveal = Math.Clamp(c.Reveal + (c.NearUntil < now ? dt / 160 : -dt / p.ReturnTime), 0, 1);
            }

            commonReveal = Math.Min(commonReveal, c.Reveal);
        }
        double mean = sum / count;
        for (int i = 0; i < count; i++)
        {
            var c = active[i];
            var t = tiles[i];
            var d = prefs[i];
            double target = ModeValue(i, mean, f, p, now);
            double flash = conserve || reduced ? 0 : Flash(i, f, p, now);
            c.Impulse = c.Impulse * Math.Exp(-dt / 90) + Math.Max(0, target - c.Previous) * p.Elasticity;
            c.Previous = target;
            double intensity = p.Intensity * d.Intensity;
            target = CurrentMode is Mode.Native or Mode.Breathing or Mode.Conservation
                ? t.Used + (target - t.Used) * intensity : target * intensity;
            target = Math.Clamp(target + c.Impulse, 0, 1);
            target = Math.Max(target, flash);
            if (p.Extreme && !conserve && target > .82)
            {
                target = 1 - .18 * Math.Pow((1 - target) / .18, 7);
            }

            target = Math.Clamp(target, p.MinUsed / 100, p.MaxUsed / 100);
            double smooth = now - transition < 240 ? 82 : CurrentMode == Mode.Breathing ? 240 - 190 * levels[i] : 22;
            c.Level += (target - c.Level) * (1 - Math.Exp(-dt / smooth));
            if (flash > .98 && now - transition >= 240)
            {
                c.Level = target;
                if (c.NearUntil == 0 && !t.Selected)
                {
                    c.Reveal = 1;
                }
            }
            double mask = presence * (conserve ? commonReveal : c.Reveal);
            double used = t.Used + (c.Level - t.Used) * mask * (reduced ? .32 : 1);
            simulated[i] = mask <= 0 ? t.Available : Capacity.Free(t.Total, used);
        }
        if (conserve)
        {
            Redistribution.Balance(totals.AsSpan(0, count), actual.AsSpan(0, count), simulated.AsSpan(0, count));
        }

        for (int i = 0; i < count; i++)
        {
            var c = active[i];
            long free = simulated[i];
            c.Red = Capacity.IsRed(totals[i], free, c.Red, p.RedAt, p.BlueAt);
            double color = c.Red ? 1 : 0;
            c.Tint = p.SmoothColor ? c.Tint + (color - c.Tint) * (1 - Math.Exp(-dt / p.ColorTime)) : color;
            double visibility = presence * (conserve ? commonReveal : c.Reveal);
            // Remove the disguise immediately; only the capacity eases back to its real value.
            // Manual sources have no detected register. Drive their keys from that source alone.
            int key = prefs[i].Role == Role.Auto ? c.Energy.PianoKey : Math.Min(9, (int)(levels[i] * 10));
            var music = c.NearUntil >= now || visibility <= 0 ? default :
                Performance.Play(c.Instrument, levels[i] * visibility * p.Intensity * prefs[i].Intensity, key, now, reduced);
            c.Visual = new(free, c.Tint, visibility, music);
        }
    }
}
