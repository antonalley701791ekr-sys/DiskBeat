using System.Drawing;
using DiskBeat.Explorer;
using DiskBeat.Overlay;
using DiskBeat.UI;

internal static partial class Program
{
    static void InstrumentTests()
    {
        foreach (int rate in new[] { 32000, 44100, 48000, 96000, 192000 })
        {
            var analyzer = new Analyzer(rate, 2);
            var samples = new float[analyzer.Frame.Size];
            var reverse = new float[samples.Length];
            long now = 1000;
            InstrumentSignals Read(int hz, bool enabled = true, int gap = 16)
            {
                for (int j = 0; j < samples.Length; j++)
                {
                    samples[j] = (float)(.2 * Math.Sin(Math.Tau * hz * j / rate));
                    reverse[j] = -samples[j];
                }
                analyzer.Analyze(samples, reverse, now += gap, new(-65, 1, enabled));
                return analyzer.Frame.Instruments;
            }
            InstrumentSignals Sustain(int hz)
            {
                for (int i = 0; i < 32; i++) { Read(hz); }
                return Read(hz);
            }
            var attack = Read(70);
            var sustained = Sustain(70);
            Assert(attack.Kick > attack.Bass * 3 && sustained.Bass > .1 && sustained.Kick < .001,
                $"{rate} Hz: kick transient vs sustained bass, including anti-phase stereo");
            for (int j = 0; j < samples.Length; j++)
            {
                samples[j] += (float)(.12 * Math.Sin(Math.Tau * 8500 * j / rate));
                reverse[j] = -samples[j];
            }
            analyzer.Analyze(samples, reverse, now += 16, new(-65, 1, true));
            var mix = analyzer.Frame.Instruments;
            Assert(mix.Cymbal > .08 && mix.Bass > .1 && mix.Kick < .002, "high transient over sustained bass is not a kick");
            var keys = Read(750);
            var voice = Sustain(750);
            Assert(keys.Piano > keys.Vocal && voice.Vocal > 3 * voice.Piano && voice.Vocal > voice.Guitar,
                "tonal attack vs sustained midrange");
            var strings = Read(3100);
            Assert(strings.Guitar > strings.Vocal && strings.Key > keys.Key && strings.Key < 10, "bright attack and piano register");
            Assert(Read(70).Key == strings.Key, "a decaying piano attack ignores quiet low-frequency leakage");
            var high = Read(8500);
            Assert(high.Cymbal > high.Bass && high.Cymbal > high.Vocal && high.Cymbal > .1, "high-frequency onset");
            var copy = new AudioFrame();
            analyzer.Frame.CopyTo(copy);
            Assert(copy.Instruments == high, "instrument snapshot survives capture-to-render copy");
            Assert(Read(0) == default && copy.Instruments == high, "silence clears signals, not prior snapshots");
            Assert(Read(70, false) == default && Read(70, gap: 400).Kick > .1, "optional detector and stream restart");
        }
        FeatureIsolationTests();
        RehearsalTests();
        InstrumentEngineTests();
        InstrumentSourceTests();
        InstrumentScalingTests();
        InstrumentDrawingTests();
        InstrumentTitleTests();
        RestingBandTests();
    }

    static void FeatureIsolationTests()
    {
        foreach (int rate in new[] { 32000, 44100, 48000, 96000, 192000 })
        {
            var analyzer = new Analyzer(rate, 2);
            var samples = new float[analyzer.Frame.Size];
            long now = 1000;
            InstrumentSignals Tone(int frames, params (int Hz, double Level)[] partials)
            {
                for (int n = 0; n < frames; n++)
                {
                    for (int i = 0; i < samples.Length; i++)
                    {
                        double phase = Math.Tau * (i / (double)rate + now / 1000d);
                        double sample = 0;
                        foreach (var (hz, level) in partials) { sample += level * Math.Sin(hz * phase); }
                        samples[i] = (float)sample;
                    }
                    analyzer.Analyze(samples, samples, now += 16, new(-65, 1, true));
                }
                return analyzer.Frame.Instruments;
            }

            Tone(35, (70, .2));
            var slide = Tone(1, (110, .2));
            var accent = Tone(1, (110, .55));
            var whistle = Tone(36, (8500, .2));
            var high = Tone(1, (8500, .2), (6200, .1), (7300, .1), (10700, .1), (12300, .1));
            Tone(36, (1000, .2));
            var mixed = Tone(1, (1000, .2), (330, .08));
            Tone(1);
            var harmonics = Tone(1, (330, .06), (660, .2), (990, .11));
            Tone(1);
            var noise = new Random(42);
            for (int i = 0; i < samples.Length; i++) { samples[i] = (float)(.3 * (noise.NextDouble() - .5)); }
            analyzer.Analyze(samples, samples, now += 16, new(-65, 1, true));
            double noiseKeys = analyzer.Frame.Instruments.Piano / analyzer.Frame.Band(155, 4500);
            Assert(slide.Kick < .01 && slide.Bass > .1 && accent.Kick > .25,
                $"{rate} Hz: reject a constant-level bass pitch change but keep a true low-frequency attack");
            Assert(whistle.Cymbal < .01 && high.Cymbal > .1, "separate a steady whistle from high-frequency bursts");
            Assert(mixed.Key == 2 && mixed.Piano > .05, "a new 330 Hz peak wins over a louder sustained 1000 Hz tone");
            Assert(harmonics.Key == 2 && harmonics.Piano > .1, "330 Hz fundamental under stronger 660 and 990 Hz harmonics");
            Assert(noiseKeys < .15, "a diffuse noise onset is weak evidence for a piano key");

            Tone(1);
            var held = Tone(36, (750, .2));
            var pick = Tone(1, (750, .2), (3100, .13));
            Assert(pick.Guitar > .1 && pick.Vocal > held.Vocal * .9, "bright pick attacks do not interrupt a sustained vocal band");

            Tone(36, (750, .2));
            double maxKeys = 0;
            for (int i = 0; i < 60; i++)
            {
                int vibrato = 750 + (int)Math.Round(13 * Math.Sin(i * .52));
                maxKeys = Math.Max(maxKeys, Tone(1, (vibrato, .2)).Piano);
            }
            Assert(maxKeys < .016 && held.Vocal > .1, $"{rate} Hz: mild vibrato is not a series of piano attacks");
        }
    }

    static void RehearsalTests()
    {
        var signal = new SignalTest();
        var layout = TestLayout(6);
        var p = new Preferences { DiskBand = true };
        var frame = new AudioFrame();
        foreach (int interval in new[] { 16, 33 })
        {
            long start = signal.Start(rehearsal: true);
            var engine = new Engine();
            var seen = new System.Collections.Generic.HashSet<TestStage>();
            var keys = new System.Collections.Generic.HashSet<int>();
            double Energy(Instrument kind) => engine[layout.Tiles[(int)kind - 1]].Music.Energy;
            double cymbal = 0, kick = 0, bass = 1;
            for (int ms = 0; ms < 8000; ms += interval)
            {
                long now = start + ms;
                if (!signal.Read(frame, now)) { throw new Exception("rehearsal stopped early"); }
                engine.Step(layout, frame, p, now, Point.Empty);
                seen.Add(signal.Stage);
                if (ms == 0)
                {
                    Assert(frame.Instruments.Kick > 3 * frame.Instruments.Bass, "rehearsal begins with a fresh attack");
                }
                if (ms is >= 1000 and < 2000)
                {
                    cymbal = Math.Max(cymbal, Energy(Instrument.Cymbal));
                    kick = Math.Max(kick, Energy(Instrument.Kick));
                    bass = Math.Min(bass, Energy(Instrument.Bass));
                }
                if (ms >= 3800 && ms < 3800 + interval)
                {
                    Assert(Energy(Instrument.Vocal) > Energy(Instrument.Piano), "sustained midrange favors vocals");
                }
                if (signal.Stage == TestStage.Keys && Energy(Instrument.Piano) > .5)
                {
                    keys.Add(engine[layout.Tiles[4]].Music.Key);
                }
                if (ms >= 6050 && ms < 6050 + interval)
                {
                    Assert(Energy(Instrument.Guitar) > .5 && frame.Instruments.Guitar > frame.Instruments.Vocal,
                        "bright transient drives the guitar");
                }
            }
            Assert(seen.SetEquals([TestStage.Low, TestStage.Mixed, TestStage.Sustained, TestStage.Keys, TestStage.Bright]),
                "all rehearsal stages reached");
            Assert(cymbal > .5 && bass > .5 && kick < .05,
                $"{interval} ms: high bursts over bass do not strike the kick again ({cymbal:F3}, {bass:F3}, {kick:F3})");
            Assert(keys.Count == 2, "two test frequencies light different registers");
            Assert(!signal.Read(frame, start + 8000) && signal.Stage == TestStage.Off, "eight-second cutoff");
        }
        long restart = signal.Start(rehearsal: true);
        signal.Read(frame, restart);
        signal.Stop();
        Assert(!signal.Read(frame, restart + 16) && !signal.IsRehearsal, "rehearsal can be interrupted");
        restart = signal.Start();
        Assert(signal.Read(frame, restart + 3000) && signal.Stage == TestStage.FourBands && signal.Frequency == 8500,
            "the existing four-band diagnostic remains separate");
    }

    static void InstrumentEngineTests()
    {
        var layout = TestLayout(6);
        var t = layout.Tiles;
        var frame = new AudioFrame
        {
            Rate = 48000, Size = 2048, Rms = .2, Left = 0, Right = .15, Channels = 2,
            Instruments = new(.18, 0, .09, .1, .04, .15, 5)
        };
        var p = new Preferences { DiskBand = true, PeakHold = 0 };
        var engine = new Engine();
        long now = 10000;
        void Play(bool reduced = false)
        {
            for (int i = 0; i < 36; i++)
            {
                frame.LastSound = now += 16;
                engine.Step(layout, frame, p, now, Point.Empty, reduced);
            }
        }
        foreach (var mode in Enum.GetValues<Mode>())
        {
            p.Mode = mode;
            Play();
            Assert(engine.CurrentMode == mode && t.Select(x => engine[x].Music.Kind).SequenceEqual(Enum.GetValues<Instrument>().Skip(1)),
                $"theme is independent of {mode}");
            Assert(engine[t[0]].Music.Energy > .5 && engine[t[1]].Music.Energy == 0 && engine[t[4]].Music.Key == 5,
                "independent response and key selection");
            if (mode == Mode.Conservation)
            {
                Assert(t.Sum(x => (decimal)x.Available) == t.Sum(x => (decimal)engine[x].Free), "themed conservation");
            }
        }
        p.Mode = Mode.Spectrum;
        p.Drive(t[0].Letter).Enabled = false;
        p.Drive(t[2].Letter).Instrument = Instrument.Guitar;
        p.Drive(t[2].Letter).Role = Role.Left;
        p.Drive(t[3].Letter).Role = Role.Voice;
        t[4] = t[4] with { Letter = "V1:", Method = "虚拟" };
        p.Drive("V1:").Instrument = Instrument.Kick;
        Play();
        Assert(engine[t[0]].Presence == 0 && engine[t[1]].Music.Kind == Instrument.Bass, "muting does not shift the lineup");
        Assert(engine[t[2]].Music.Kind == Instrument.Guitar && engine[t[2]].Music.Energy == 0 &&
            engine[t[3]].Music.Kind == Instrument.Vocal, "explicit source priority and automatic skin for a manual role");
        Assert(engine[t[4]].Music.Kind == Instrument.Kick && engine[t[4]].Music.Energy > .5, "virtual slot override");
        Play(true);
        Assert(engine[t[4]].Music == new Performance(Instrument.Kick, 0, 0, 0), "reduced motion freezes decorative movements");
        engine.Step(layout, frame, p, now + 2500, Point.Empty);
        Assert(t.All(x => engine[x].Presence == 0 && engine[x].Free == x.Available), "silence restores actual bytes");
        p.DiskBand = false;
        Play();
        Assert(t.All(x => engine[x].Music == default) && p.Drive("V1:").Instrument == Instrument.Kick,
            "leaving the theme keeps choices without styling native mode");
    }

    static void InstrumentSourceTests()
    {
        var layout = TestLayout(2);
        var tile = layout.Tiles[0];
        var p = new Preferences { DiskBand = true, Proximity = true, Agc = false, BeatFlash = false };
        var d = p.Drive(tile.Letter);
        d.Instrument = Instrument.Piano;
        d.Role = Role.Left;
        var engine = new Engine();
        var f = new AudioFrame { Channels = 2, Rms = .1, Left = .025, Right = .12 };
        long now = 2000;
        Visual Play(int beats, Point cursor)
        {
            for (int i = 0; i < beats; i++)
            {
                f.LastSound = now += 16;
                engine.Step(layout, f, p, now, cursor);
            }
            return engine[tile];
        }
        var away = new Point(-500, -500);
        var left = Play(40, away);
        f.Instruments = new(0, 0, 0, 0, .15, 0, 9);
        f.Right = .25;
        var same = Play(10, away);
        Assert(left.Music.Energy > .1 && left.Music.Key == same.Music.Key && Math.Abs(left.Music.Energy - same.Music.Energy) < .001,
            "a left-channel piano cannot follow the mix register or the right channel");
        f.Left = .10;
        Assert(Play(10, away).Music.Key > left.Music.Key, "manual piano responds to the assigned source");
        p.BeatFlash = true;
        f.Strong = now + 16;
        f.Right = 0;
        d.Role = Role.Right;
        var silent = Play(1, away);
        Assert(silent.Music.Energy == 0 && silent.Free > tile.Total / 10,
            "switching channels clears the old peak and does not flash on a beat from the other channel");
        d.Role = Role.Auto;
        Play(12, away);
        f.Instruments = default;
        var release = Play(6, away);
        Assert(release.Music.Key == 9 && release.Music.Energy > .1, "a gated frame cannot move the releasing piano to key zero");
        now += 500;
        Assert(Play(1, away).Music.Energy == 0, "a stale envelope cannot play a new note after a gap");
        Play(12, away);
        var near = Play(1, new(60, 25));
        Assert(near.Music == default && near.Presence is > 0 and < 1 && engine[layout.Tiles[1]].Music.Kind == Instrument.Bass,
            "remove the nearby disguise before the capacity finishes returning");
        Assert(Play(10, away).Music == default && Play(20, away).Music.Kind == Instrument.Piano,
            "return from proximity honors the leave delay");
        layout.Tiles[0] = tile with { Selected = true };
        Assert(Play(1, away).Music == default && engine[tile].Free == tile.Available, "selection exposes real tile immediately");
    }

    static void InstrumentTitleTests()
    {
        Labels.Apply(UiLanguage.SimplifiedChinese);
        var p = new Preferences { DiskBand = true, AnimateBar = false, AnimateText = false, VirtualDriveCount = 1 };
        Assert(p.ShowInstrumentNames && p.HasPlaybackVisuals, "playback names default on independently of capacity settings");
        var layout = TestLayout(1);
        var t = layout.Tiles[0] with
        {
            Letter = "C:", Name = "本地磁盘 (C:)", VolumeLabel = "",
            Icon = new(5, 4, 48, 48), Title = new(77, 0, 169, 20)
        };
        layout = layout with { Tiles = [t], Viewport = new(0, 0, 520, 56), AssignedLetters = ['C', 'D'] };
        using var layer = new Layer(layout, t.Item);
        var playing = new Visual(t.Available, 0, 1, new(Instrument.Kick, .72, 0, 0));
        uint[] Title(DriveTile tile, Visual state, bool original = false)
        {
            var pixels = layer.Compose(tile, state, p, original).ToArray();
            return Enumerable.Range(0, t.Title.Height)
                .SelectMany(y => pixels.AsSpan(y * t.Item.Width + t.Title.Left, t.Title.Width).ToArray()).ToArray();
        }

        Assert(layer.InstrumentTitle(t, Instrument.Kick) == "底鼓 (C:)", "default shell name replaced with localized instrument");
        var real = Title(t, playing);
        Assert(real.All(x => (x >> 24) == 255) && real.Distinct().Count() > 2, "real title is legible, not a transparent GDI cutout");
        Assert(Title(t, playing, true).All(x => x == 0) && Title(t, playing with { Presence = 0 }).All(x => x == 0) &&
            Title(t with { Selected = true }, playing).All(x => x == 0), "explicit restore, zero reveal and selection uncover the shell name");
        var custom = t with { Name = "工作资料 (C:)", VolumeLabel = "工作资料" };
        Assert(layer.InstrumentTitle(custom, Instrument.Bass) == "贝斯 · 工作资料 (C:)" &&
            !Title(custom, playing).SequenceEqual(real) && custom.Name == "工作资料 (C:)", "custom volume label preserved in overlay only");
        var longName = layer.InstrumentTitle(custom with { VolumeLabel = new string('宽', 32) }, Instrument.Bass);
        Assert(longName != null && longName.StartsWith("贝斯 · ") && longName.EndsWith("… (C:)"), "truncate only the label, never the letter");
        foreach (var invalid in new[] { default(Rectangle), new(77, 0, 6, 20), new(77, 0, 169, 25), new(77, -1, 169, 20), t.Icon })
        {
            Assert(Title(t with { Title = invalid }, playing).All(x => x == 0), "uncertain title geometry leaves Explorer alone");
        }
        Assert(Title(t with { VolumeLabel = null }, playing).All(x => x == 0), "unknown volume label preserves shell title");
        var v = VirtualTiles.Add(layout, p).Tiles[1];
        Assert(v.Letter == "V1:" && layer.InstrumentTitle(v, Instrument.Piano) == "钢琴 (E:)", "use virtual display letter, not its slot key");
        var numbered = VirtualTiles.Add(layout with { AssignedLetters = [.. "ABCDEFGHIJKLMNOPQRSTUVWXYZ"] }, p).Tiles[1];
        Assert(layer.InstrumentTitle(numbered, Instrument.Piano) == "钢琴 1", "no fabricated drive letter when all are taken");
        var stock = Title(v, default);
        var alias = Title(v, playing);
        Assert(!alias.SequenceEqual(stock) && !alias.SequenceEqual(Title(v, playing with { Music = new(Instrument.Guitar, .7, 0, 0) })),
            "virtual chrome refreshes on instrument change");
        Labels.Apply(UiLanguage.English);
        Assert(layer.InstrumentTitle(v, Instrument.Kick) == "Kick (E:)" && !Title(v, playing).SequenceEqual(alias), "language change refreshes alias");
        Assert(Title(v, playing, true).SequenceEqual(stock) && Title(v, default).SequenceEqual(stock), "restore virtual display name on pause or disabled overlay");
        p.ShowInstrumentNames = false;
        var iconOnly = layer.Compose(t, playing, p).ToArray();
        Assert(p.HasPlaybackVisuals && iconOnly.Length == t.Item.Width * t.Item.Height &&
            !iconOnly.Where((pixel, i) => (pixel != 0) != t.Icon.Contains(i % t.Item.Width, i / t.Item.Width)).Any(),
            "turning off names, bar and text still leaves just the instrument icon");
        Assert(layer.Compose(t with { Selected = true }, playing, p).ToArray().All(x => x == 0), "selected tile never has an overlay icon");
        p.AnimateBar = true;
        Assert(Title(t, playing).All(x => x == 0) && Title(v, playing).SequenceEqual(stock), "switch off names without losing instrument styling");
        p.ShowInstrumentNames = true;
        p.DiskBand = false;
        Assert(Title(t, playing).All(x => x == 0) && Title(v, playing).SequenceEqual(stock), "native theme never shows instrument names");
        Labels.Apply(UiLanguage.System);
    }

    static void RestingBandTests()
    {
        var p = new Preferences { DiskBand = true, VirtualDriveCount = 1, Silence = 500 };
        var layout = TestLayout(1) with { Viewport = new(0, 0, 520, 56) };
        var real = layout.Tiles[0] = layout.Tiles[0] with
        {
            Icon = new(5, 4, 48, 48), Title = new(77, 0, 169, 20), VolumeLabel = ""
        };
        layout = VirtualTiles.Add(layout, p);
        var virtualDrive = layout.Tiles[1];
        var engine = new Engine();
        var f = new AudioFrame();
        var away = new Point(-500, -500);
        engine.Step(layout, f, p, 1000, away);
        Assert(p.StaticBand && engine[real].AtRest && engine[virtualDrive].AtRest, "theme is visible before the first sound");
        f.Rms = .15;
        f.Instruments = new(.2, .2, 0, 0, 0, 0, 0);
        for (long now = 1100; now <= 1500; now += 20)
        {
            f.LastSound = now;
            engine.Step(layout, f, p, now, away);
        }
        var active = engine[real];
        Assert(!active.AtRest && active.Music.Energy > .5 && active.Free != real.Available, "idle band resumes on playback");
        engine.Step(layout, f, p, 1750, away);
        Assert(!engine[real].AtRest && engine[real].Presence is > 0 and < 1, "capacity still eases back during silence");
        engine.Step(layout, f, p, 2000, away);
        foreach (var tile in layout.Tiles)
        {
            var still = engine[tile];
            Assert(still.AtRest && still.Presence == 0 && still.Free == tile.Available && still.Music.Energy == 0 &&
                still.Music.Kind == (tile.IsVirtual ? Instrument.Bass : Instrument.Kick), "only the styling survives silence");
            using var layer = new Layer(layout, tile.Item);
            uint[] Region(uint[] pixels, Rectangle r) => Enumerable.Range(r.Top - tile.Item.Top, r.Height)
                .SelectMany(y => pixels.AsSpan(y * tile.Item.Width + r.Left - tile.Item.Left, r.Width).ToArray()).ToArray();
            var stock = layer.Compose(tile, default, p, original: true).ToArray();
            var pixels = layer.Compose(tile, still, p).ToArray();
            Assert(!Region(pixels, tile.Icon).SequenceEqual(Region(stock, tile.Icon)) &&
                !Region(pixels, tile.Title).SequenceEqual(Region(stock, tile.Title)) &&
                !Region(pixels, tile.Bar).SequenceEqual(Region(stock, tile.Bar)), "idle icon, alias and bar remain themed");
            Assert(Region(pixels, tile.Text).SequenceEqual(Region(stock, tile.Text)), "idle text is native or configured, never simulated");
            var bar = Region(pixels, tile.Bar);
            int width = tile.Bar.Width;
            int filled = (int)Math.Round((width - 2) * tile.Used);
            Assert(bar[width + filled] != bar[width + filled + 1] && bar[width + filled + 1] == bar[width * 2 - 2],
                "resting texture ends at the real byte boundary");
            p.ShowInstrumentNames = false;
            Assert(Region(layer.Compose(tile, still, p).ToArray(), tile.Title).SequenceEqual(Region(stock, tile.Title)),
                "name opt-out applies without resuming playback");
            p.ShowInstrumentNames = true;
            Assert(layer.Compose(tile, still, p, original: true).SequenceEqual(stock), "pause still overrides the persistent theme");
            p.KeepBandWhenSilent = false;
            Assert(layer.Compose(tile, still, p).SequenceEqual(stock), "opt-out discards even a cached resting state");
            p.KeepBandWhenSilent = true;
        }
        p.Proximity = true;
        engine.Step(layout, f, p, 2200, new(10, 10));
        Assert(!engine[real].Visible(p) && engine[virtualDrive].AtRest, "proximity also reveals a resting drive");
        engine.Step(layout, f, p, 2300, away);
        Assert(!engine[real].Visible(p), "idle reveal delay is respected");
        p.Drive(real.Letter).Instrument = Instrument.Piano;
        p.Drive(virtualDrive.Letter).Enabled = false;
        engine.Step(layout, f, p, 2700, away);
        Assert(engine[real].Music.Kind == Instrument.Piano && !engine[virtualDrive].Visible(p), "apply assignment and mute while idle");
        layout.Tiles[0] = real with { Selected = true };
        engine.Step(layout, f, p, 2800, away);
        Assert(!engine[real].Visible(p), "selection reveals a resting drive");
        layout.Tiles[0] = real;
        f.LastSound = 2900;
        engine.Step(layout, f, p, 2900, away, forceSilent: true);
        Assert(engine[real].AtRest && engine[real].Free == real.Available, "background preview cannot animate a foreground-only drive");
        p.KeepBandWhenSilent = false;
        engine.Step(layout, f, p, 4000, away);
        Assert(!engine[real].Visible(p), "optional original silence behavior");
        p.KeepBandWhenSilent = true;
        p.DiskBand = false;
        engine.Step(layout, f, p, 4200, away);
        Assert(!p.StaticBand && !engine[real].Visible(p), "Windows theme remains unaffected");
    }

    static void InstrumentScalingTests()
    {
        Labels.Apply(UiLanguage.English);
        var p = new Preferences { DiskBand = true };
        var playing = new Visual(40L << 30, 0, 1, new(Instrument.Guitar, .7, 0, .5));
        foreach (int dpi in new[] { 96, 120, 144, 192, 240 })
        {
            var layout = TestLayout(1) with { Dpi = dpi };
            int Scale(int n) => (int)Math.Round(n * dpi / 96d);
            Rectangle Box(int x, int y, int w, int h) => new(Scale(x), Scale(y), Scale(w), Scale(h));
            var tile = layout.Tiles[0] with
            {
                Item = Box(0, 0, 250, 56), Icon = Box(5, 4, 48, 48), Title = Box(77, 0, 169, 20),
                Bar = Box(77, 21, 169, 14), Text = Box(77, 36, 169, 18), VolumeLabel = "Projects"
            };
            using var layer = new Layer(layout, tile.Item);
            foreach (uint background in new[] { 0xffffffffu, 0xff202020u })
            {
                layer.SyncMask(background);
                var pixels = layer.Compose(tile, playing, p).ToArray();
                uint At(Rectangle r) => pixels[r.Top * tile.Item.Width + r.Left];
                Assert(layer.InstrumentTitle(tile, Instrument.Guitar)?.EndsWith("(A:)") == true &&
                    At(tile.Title) == background && At(tile.Icon) == background && pixels[0] == 0,
                    $"{dpi} dpi: light/dark icon and alias have safe bounds and preserve the letter");
                var narrow = tile with { Text = Box(77, 36, 20, 18) };
                pixels = layer.Compose(narrow, playing, p).ToArray();
                Assert(At(tile.Title) == background && At(tile.Icon) == background && At(tile.Bar) == 0 && At(tile.Text) == 0,
                    "insufficient text room leaves both native capacity strips and keeps the artwork");
            }
        }
        Labels.Apply(UiLanguage.System);
    }

    static void InstrumentDrawingTests()
    {
        var layout = TestLayout(1);
        var t = layout.Tiles[0] with { Icon = new(5, 4, 48, 48), Title = new(77, 0, 169, 20) };
        var p = new Preferences { DiskBand = true, ShowInstrumentNames = false, AnimateText = false };
        using var layer = new Layer(layout, t.Item);
        uint[] Region(uint[] pixels, Rectangle r) => Enumerable.Range(r.Top, r.Height)
            .SelectMany(y => pixels.AsSpan(y * t.Item.Width + r.Left, r.Width).ToArray()).ToArray();
        var original = layer.Compose(t, new(t.Available, 0), p).ToArray();
        var virtualTile = t with { Method = "虚拟" };
        var stock = layer.Compose(virtualTile, default, p).ToArray();
        var icons = new System.Collections.Generic.List<uint[]>();
        var bars = new System.Collections.Generic.List<uint[]>();
        foreach (Instrument kind in Enum.GetValues<Instrument>().Skip(1))
        {
            var playing = new Visual(t.Available, 0, 1, new(kind, .9, 3, .45));
            var pixels = layer.Compose(t, playing, p).ToArray();
            var icon = Region(pixels, t.Icon);
            var bar = Region(pixels, t.Bar);
            Assert(icon.Distinct().Count() > 80 && icon.All(x => (x >> 24) == 255) && !icons.Any(a => a.SequenceEqual(icon)),
                $"{kind} distinct opaque artwork");
            Assert(bar.Distinct().Count() > 4 && !bars.Any(b => b.SequenceEqual(bar)), $"{kind} distinct capacity pattern");
            icons.Add(icon);
            bars.Add(bar);
            Assert(Region(pixels, t.Title).All(x => x == 0) && Region(pixels, t.Text).All(x => x == 0),
                "native label and disabled text remain transparent");
            var still = layer.Compose(t, playing with { Music = new(kind, 0, 0, 0) }, p).ToArray();
            Assert(!icon.SequenceEqual(Region(still, t.Icon)), "instrument responds without changing capacity");
            if (kind is Instrument.Bass or Instrument.Guitar)
            {
                var next = playing with { Music = playing.Music with { Phase = -.45 } };
                Assert(!icon.SequenceEqual(Region(layer.Compose(t, next, p).ToArray(), t.Icon)),
                    "sustained strings move even when the envelope has settled");
            }
            Assert(layer.Compose(t, playing, new Preferences { AnimateText = false }).SequenceEqual(original), "no stale real icon");
            var animated = layer.Compose(virtualTile, playing, p).ToArray();
            Assert(Region(animated, t.Icon).SequenceEqual(icon) && Region(animated, t.Title).SequenceEqual(Region(stock, t.Title)),
                "virtual tiles share art and preserve the name");
            Assert(layer.Compose(virtualTile, default, p).SequenceEqual(stock), "virtual stock icon restored from animation");
            foreach (int h in new[] { 2, 3, 6, 12, 19, 36 })
            {
                const int stride = 183;
                var strip = new uint[stride * h];
                foreach (int fill in new[] { 0, 1, 2, 63, 171, stride })
                {
                    Array.Clear(strip);
                    InstrumentBar.Paint(strip, stride, fill, h, InstrumentBar.Accent(kind), playing.Music);
                    Assert(strip.Select((v, i) => (v != 0) == (i % stride < fill)).All(b => b), "pattern cannot exceed its byte boundary");
                }
            }
        }
        var state = new Visual(t.Available, 0, 1, new(Instrument.Bass, .72, 1, 0));
        Assert(Region(layer.Compose(t with { Icon = t.Title }, state, p).ToArray(), t.Title).All(x => x == 0), "reject overlapping icon bounds");
        Assert(Region(layer.Compose(t with { Icon = default }, state, p).ToArray(), new(26, 4, 48, 48)).Distinct().Count() > 80,
            "missing image child uses safe tile gutter");
        foreach (var language in new[] { UiLanguage.English, UiLanguage.SimplifiedChinese })
        {
            Labels.Apply(language);
            var preview = new BandPreview();
            Assert(!preview.Update(new(), p, 1000), "silent examples do not need a running composition clock");
            var live = new AudioFrame { LastSound = 1100, Rms = .1, Instruments = new(.1, .08, .09, 0, .02, .07, 2) };
            Assert(preview.Update(live, p, 1100, rehearsal: true) && !preview.Update(new(), p, 1150),
                "rehearsal starts the preview clock and stopping returns to examples");
            Assert(preview.Children.Count == 6 && Labels.Instruments.Length == 7 && Labels.Instruments.All(s => s.Length > 0),
                "localized silent and live previews without Explorer");
        }
        Labels.Apply(UiLanguage.System);
    }
}
