namespace DiskBeat.Visualization;

internal sealed partial class Engine
{
    readonly record struct Wave(long Start, double Step, bool Reverse, double Impact);
    readonly Wave[] waves = new Wave[24];
    readonly Envelope volume = new();
    Mode? configured;
    long transition, beat, lastStrong, drop;
    int waveIndex, snake = -1;
    double rotateTime, master, breath;
    bool rotating;
    public void Select(Mode mode)
    {
        configured = CurrentMode = mode;
        transition = Environment.TickCount64;
        rotateTime = 0;
    }

    void UpdateMode(Preferences p, AudioFrame f, double dt, long now)
    {
        if (configured != p.Mode || rotating != p.AutoSwitch)
        {
            if (configured != null)
            {
                transition = now;
            }

            configured = CurrentMode = p.Mode;
            rotateTime = 0;
            rotating = p.AutoSwitch;
        }
        if (p.AutoSwitch && f.Audible(now) && (rotateTime += dt) >= p.SwitchSeconds * 1000)
        {
            var choices = p.Rotation.Where(m => m != CurrentMode).ToArray();
            if (choices.Length > 0)
            {
                CurrentMode = choices[Random.Shared.Next(choices.Length)];
                transition = now;
            }
            rotateTime = 0;
        }
        master = volume.Follow(f.Audible(now) ? f.Rms : 0, p.Sensitivity, dt, now, p, Band.Neutral);
        breath += (master - breath) * (1 - Math.Exp(-dt / 480));
        if (f.Beat != 0 && beat != f.Beat && now - f.Beat < 240)
        {
            beat = f.Beat;
            snake = (snake + 1) % count;
            bool reverse = p.WaveDirection == Direction.Reverse || (p.WaveDirection == Direction.Bounce && waveIndex % 2 == 1);
            double delay = p.SyncWave ? Math.Clamp(f.Tempo / (count + 1), 24, 210) : p.WaveDelay;
            waves[waveIndex++ % waves.Length] = new(beat, delay, reverse, f.Impact);
        }
        if (f.Strong > 0 && f.Strong != lastStrong && now - f.Strong < 220)
        {
            lastStrong = f.Strong;
            if (f.Impact * p.DropSensitivity >= .78 && (drop == 0 || now - drop >= p.Cooldown))
            {
                drop = f.Strong;
            }
        }
    }
    double ModeValue(int i, double mean, AudioFrame f, Preferences p, long now)
    {
        double v = levels[i], real = tiles[i].Used;
        if (prefs[i].Role == Role.Drop && CurrentMode != Mode.Conservation)
        {
            return .16 + .36 * master;
        }

        if (count == 1 && CurrentMode is Mode.Conservation or Mode.Battle or Mode.Stereo or Mode.Snake)
        {
            return v;
        }

        switch (CurrentMode)
        {
            case Mode.Native:
                return real + (.18 * v + .06 * master - .135);
            case Mode.Spectrum:
                return v * (bands[i].Low >= 4000 ? .93 : 1);
            case Mode.Panic:
                return .15 + .48 * v + .14 * master;
            case Mode.Wave:
                double pulse = 0;
                foreach (var wave in waves)
                {
                    if (wave.Start == 0)
                    {
                        continue;
                    }

                    double age = now - wave.Start - wave.Step * (wave.Reverse ? count - i - 1 : i);
                    if (age >= 0)
                    {
                        pulse = Math.Max(pulse, (.5 + .5 * wave.Impact) * Math.Exp(-age / Math.Max(100, wave.Step * 1.35)));
                    }
                }
                return v * .32 + pulse;
            case Mode.Stereo:
                if (f.Channels < 2)
                {
                    return v;
                }

                double channel = i % 2 == 0 ? f.Left : f.Right;
                double pan = channel / Math.Max(.000001, Math.Max(f.Left, f.Right));
                return pan * (count > 2 ? .62 * master + .38 * v : master);
            case Mode.Conservation:
                return real + (v - mean) * 1.4;
            case Mode.Battle:
                double rival = (mean * count - v) / (count - 1);
                return .5 + .49 * Math.Tanh((v - rival) * 3.8);
            case Mode.Snake:
                if (snake < 0)
                {
                    return .45 * v;
                }

                int trail = (snake - i + count) % count;
                return .24 * v + (.25 + .75 * master) * Math.Exp(-1.07 * trail) * Math.Exp(-(now - beat) / (f.Tempo * 2.2));
            case Mode.Breathing:
                return real + (.15 + .55 * breath) * (v - .48) + .4 * (master - breath);
            case Mode.AllRed:
                return v * .74 + .10 * master;
            default:
                return v;
        }
    }
    double Flash(int i, AudioFrame f, Preferences p, long now)
    {
        bool all = CurrentMode == Mode.AllRed || prefs[i].Role == Role.Drop || p.GlobalFlash;
        bool panic = CurrentMode == Mode.Panic;
        if (!all && !panic && (!p.BeatFlash || CurrentMode != Mode.Spectrum || bands[i].Low >= 120))
        {
            return 0;
        }

        if (!all && !panic && p.DiskBand && prefs[i].Role == Role.Auto &&
            (active[i].Instrument != Instrument.Kick || levels[i] < .1))
        {
            return 0;
        }

        long start = all ? drop : f.Strong;
        if (start == 0)
        {
            return 0;
        }

        double age = Math.Max(0, now - start - (all ? p.DropHold : panic ? 95 : 62));
        // Values remain in the same byte domain as the bar. Extreme mode can
        // subsequently compress the last few megabytes to a handful of bytes.
        double peak = all ? .99999994 : panic ? .999994 : .985;
        return peak * Math.Exp(-age / (panic || all ? 240 : 125));
    }
}
