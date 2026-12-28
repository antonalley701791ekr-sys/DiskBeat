using System.Drawing;
using System.IO;
using System.Threading;
using DiskBeat;
using DiskBeat.Explorer;
using NAudio.Wave;
internal static partial class Program
{
    static partial void MoreTests()
    {
        PreferenceTests();
        LockedSettingsTests();
        DiagnosticTests();
        InstrumentTests();
        CaptureLifecycleTests();
        VirtualTileTests();
        OverlayLifecycleTests();
        var layout = TestLayout(1);
        var tile = layout.Tiles[0];
        var c = Calibration.From(tile);
        Assert(c.Valid && c.Apply(tile, "manual").Bar == tile.Bar, "relative calibration");
        foreach (int dpi in new[] { 96, 120, 144, 168, 192, 240 })
        {
            var scaled = tile with
            {
                Item = new Rectangle(-1920, -900, 250 * dpi / 96, 56 * dpi / 96)
            };
            var actual = c.Apply(scaled, "manual");
            Assert(actual.Located && Math.Abs(actual.Bar.Width - 169 * dpi / 96d) < 2, "negative screen and dpi");
        }
        using (var bmp = new Bitmap(tile.Item.Width, tile.Item.Height))
        {
            var unknown = tile with
            {
                Bar = default,
                Text = default
            };
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.White);
                Assert(!TileResolver.Find(unknown, bmp).Located, "blank not a drive bar");
                g.FillRectangle(Brushes.Silver, tile.Bar);
                g.FillRectangle(Brushes.SkyBlue, 78, 22, 167, 12);
                g.DrawString("123 GB free of 555 GB", SystemFonts.DefaultFont, Brushes.Gray, 78, 36);
            }
            Assert(TileResolver.Find(unknown, bmp).Bar == tile.Bar, "rectangular edge fallback");
            Assert(TileResolver.Find(unknown, bmp, tile).Method == "相对", "sibling fallback");
        }
        string path = Path.Combine(Path.GetTempPath(), "DiskBeat-tests-" + Guid.NewGuid() + ".json");
        using (var store = new SettingsStore(path))
        {
            try
            {
                File.WriteAllText(path, """{"Mode":"Stereo","VirtualDriveSizeGb":1355,"Drives":{"V1:":{"Gain":2}}}""");
                var legacy = store.Load();
                Assert(legacy.VirtualSizeGb("V1:") == 1355 && legacy.VirtualSizeGb("V2:") == 1355 && legacy.Drive("V1:").Gain == 2,
                    "old global capacity applies to existing and new virtual drives");
                Assert(legacy.ShowInstrumentNames && legacy.KeepBandWhenSilent, "missing band settings default on without changing themes");
                Assert(!legacy.DiskBand && legacy.Drive("V1:").Instrument == Instrument.Auto, "legacy theme is unchanged");
                Assert(legacy.Mode == Mode.Stereo && !legacy.Proximity && legacy.AnimateInBackground && legacy.HideOtherDevices && legacy.AutoTiles
                    && legacy.Language == UiLanguage.System, "missing keys get new defaults without losing other settings");
                File.WriteAllText(path, "{invalid");
                Assert(store.Load().Mode == Mode.Spectrum && store.Error != null, "corrupt config");
                var pref = new Preferences { Mode = Mode.Conservation, RedAt = 80, BlueAt = 10, Blue = "bad", Silence = -7 };
                pref.DiskBand = true;
                pref.ShowInstrumentNames = false;
                pref.KeepBandWhenSilent = false;
                pref.Drive("A:").Instrument = Instrument.Guitar;
                pref.Drive("V1:").Instrument = Instrument.Vocal;
                pref.Drive("V2:").Instrument = (Instrument)99;
                pref.Proximity = true;
                pref.Language = UiLanguage.English;
                pref.AnimateInBackground = false;
                pref.HideOtherDevices = false;
                pref.AutoTiles = false;
                pref.Calibrations["A:"] = c;
                pref.Drive("A:").Role = Role.Drop;
                pref.Drive("A:").VirtualSizeGb = 133;
                pref.Drive("V1:").VirtualSizeGb = 128;
                pref.Drive("V2:").VirtualSizeGb = 987654;
                pref.Drive("V3:").VirtualSizeGb = -7;
                pref.Validate();
                store.Schedule(pref);
                store.Flush();
                var backupPath = Directory.GetFiles(Path.GetDirectoryName(path)!, Path.GetFileName(path) + ".invalid-*").Single();
                Assert(File.ReadAllText(backupPath) == "{invalid" && !store.IsReadOnly && store.Error == null,
                    "malformed JSON is still backed up before replacement");
                var read = store.Load();
                Assert(read.Drive("A:").VirtualSizeGb == null && read.VirtualSizeGb("V1:") == 128 && read.VirtualSizeGb("V2:") == 65536
                    && read.VirtualSizeGb("V3:") == 1 && read.VirtualSizeGb("V4:") == 500, "persist bounded per-virtual-drive capacities only");
                Assert(!read.ShowInstrumentNames && !read.KeepBandWhenSilent, "explicit band opt-outs survive restart");
                Assert(read.DiskBand && read.Drive("A:").Instrument == Instrument.Guitar &&
                    read.Drive("V1:").Instrument == Instrument.Vocal && read.Drive("V2:").Instrument == Instrument.Auto,
                    "persist theme and per-drive choices, validate unknown instruments");
                Assert(read.Mode == Mode.Conservation && read.Calibrations["A:"] == c && read.Drive("A:").Role == Role.Drop, "roundtrip");
                Assert(read.Proximity && read.Language == UiLanguage.English && !read.AnimateInBackground && !read.HideOtherDevices && !read.AutoTiles,
                    "explicit choices survive restart");
                Assert(read.RedAt < read.BlueAt && read.Silence >= 250 && read.Blue == "#26A0DA", "safety bounds");
            }
            finally
            {
                File.Delete(path);
                foreach (var backup in Directory.GetFiles(Path.GetDirectoryName(path)!, Path.GetFileName(path) + ".invalid-*"))
                {
                    File.Delete(backup);
                }
            }
        }
        var ring = new SampleRing(WaveFormat.CreateIeeeFloatWaveFormat(48000, 2));
        var left = new float[ring.Size];
        var right = new float[ring.Size];
        ring.Push([.. BitConverter.GetBytes(.25f), .. BitConverter.GetBytes(-.5f)], 250);
        ring.Take(left, right);
        Assert(left[^1] == .25 && right[^1] == -.5, "float stereo");
        ring.Push([.. BitConverter.GetBytes(float.NaN), .. BitConverter.GetBytes(float.PositiveInfinity)], 640);
        ring.Take(left, right);
        Assert(left.All(v => v == 0) && right.All(v => v == 0), "reset after no callbacks and reject NaN");
        var signal = new SignalTest();
        signal.Start();
        var frame = new AudioFrame();
        signal.Read(frame, Environment.TickCount64);
        Assert(frame.Band(20, 120) > frame.Band(120, 500), "built-in diagnostic");
        foreach (int n in new[] { 1, 2, 3, 4, 5, 9, 26 })
        {
            double prev = 20;
            for (int i = 0; i < n; i++)
            {
                var b = Band.Auto(i, n);
                Assert(Math.Abs(b.Low - prev) < .01 && b.High > b.Low, "contiguous");
                prev = b.High;
            }
            Assert(Math.Abs(prev - 16000) < .01, "full spectrum");
        }
    }
    static void LockedSettingsTests()
    {
        string path = Path.Combine(Path.GetTempPath(), $"DiskBeat-busy-{Guid.NewGuid()}.json");
        const string original = """{"Mode":"Stereo","DiskBand":true,"VirtualDriveCount":3}""";
        try
        {
            File.WriteAllText(path, original);
            using (var store = new SettingsStore(path))
            {
                Preferences temporary;
                using (File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    temporary = store.Load();
                    Assert(store.IsReadOnly && store.Error == Strings.SettingsReadOnly && !store.FirstRun && !temporary.DiskBand, "a locked profile is not a first launch");
                }
                // The original is writable again by the time the first edit is saved.
                temporary.Mode = Mode.Battle;
                store.Schedule(temporary);
                store.Flush();
                Assert(File.ReadAllText(path) == original && store.Error != null, "never overwrite an unread profile after the lock clears");
                store.Schedule(Preferences.Fresh());
            }
            Assert(File.ReadAllText(path) == original && !File.Exists(path + ".tmp"), "reset and quit also preserve an unread profile");
            using (var next = new SettingsStore(path))
            {
                var saved = next.Load();
                Assert(saved.Mode == Mode.Stereo && saved.DiskBand && saved.VirtualDriveCount == 3 && next.Error == null,
                    "restart recovers the original profile");
                saved.VirtualDriveCount = 4;
                next.Schedule(saved);
            }
            using var check = new SettingsStore(path);
            Assert(check.Load().VirtualDriveCount == 4, "a successful read re-enables normal saving");
        }
        finally { File.Delete(path); }
    }

    static void CaptureLifecycleTests()
    {
        // Stand in for a blocking WASAPI session. No audio endpoint is needed on CI.
        using var opened = new AutoResetEvent(false);
        using var release = new AutoResetEvent(false);
        using var returned = new AutoResetEvent(false);
        int sessions = 0;
        var previous = new AudioFrame { LastSound = 1000 };
        using var loop = new Loopback(() =>
        {
            Interlocked.Increment(ref sessions);
            opened.Set();
            release.WaitOne(4000);
            returned.Set();
        });
        try
        {
            loop.Restart();
            Assert(loop.Status == Strings.AudioIdle && !opened.WaitOne(100), "no endpoint opened at startup or on an idle device change");
            Assert(loop.Playback(previous, 1000, 500) == PlaybackCheck.Idle, "an idle session ignores old sound");
            loop.Active = true;
            Assert(opened.WaitOne(3000) && sessions == 1, "audio demand wakes the idle worker");
            Assert(loop.Playback(previous, 1000, 500) == PlaybackCheck.Connecting, "opening an endpoint is not a confirmed signal");
            loop.Active = false;
            release.Set();
            Assert(returned.WaitOne(3000), "first capture session ended");
            loop.Restart();
            Assert(!opened.WaitOne(100) && loop.Status == Strings.AudioIdle, "no retries or reopen while inactive");
            loop.Active = true;
            Assert(opened.WaitOne(3000) && sessions == 2, "new demand starts a fresh audio session");
        }
        finally
        {
            loop.Active = false;
            release.Set();
        }
    }

    static int Reconnect()
    {
        var outputs = Loopback.Outputs();
        Console.WriteLine($"Detected {outputs.Count - 1} render endpoint(s)");
        using var loop = new Loopback { Active = true };
        bool Ready() => loop.Status.Contains(" Hz");
        bool Wait(Func<bool> condition) => SpinWait.SpinUntil(condition, 5500);
        Assert(Wait(Ready), "default endpoint");
        var initial = loop.Status;
        var frame = new AudioFrame { LastSound = 1000 };
        loop.Options = new("nonexistent-DiskBeat-test", new(-65, 1));
        loop.Restart();
        Assert(Wait(() => loop.Status.StartsWith(Strings.WaitingForOutput)), "missing endpoint");
        Assert(Wait(() => loop.Playback(frame, 1000, 500) == PlaybackCheck.Unavailable), "an output failure overrides stale frames");
        Console.WriteLine("Unavailable device handled");
        loop.Options = new("", new(-65, 1));
        loop.Restart();
        Assert(Wait(Ready), "default recovery");
        Assert(loop.Playback(frame, 2000, 500) == PlaybackCheck.Quiet && loop.Playback(frame, 1000, 500) == PlaybackCheck.Detected,
            "the reconnected endpoint distinguishes silence and recent playback");
        Console.WriteLine("Default output recovered");
        foreach (var device in outputs.Skip(1).Where(x => !initial.Contains(x.Name)).Take(1))
        {
            loop.Options = new(device.Id, new(-65, 1));
            loop.Restart();
            Assert(Wait(() => Ready() && loop.Status.Contains(device.Name)), "second endpoint");
            Console.WriteLine("Second output connected");
            loop.Options = new("", new(-65, 1));
            loop.Restart();
            Assert(Wait(() => loop.Status == initial), "return to default");
        }
        return 0;
    }
}
