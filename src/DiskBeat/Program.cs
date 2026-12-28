using DiskBeat.Overlay;
using DiskBeat.UI;
using System.Windows;

namespace DiskBeat;

internal sealed class Program : IDisposable
{
    readonly Application app = new() { ShutdownMode = ShutdownMode.OnExplicitShutdown };
    readonly Layers layers = new();
    readonly SettingsStore store = new();
    readonly Tracker tracker;
    readonly Loopback audio = new();
    readonly AudioFrame frame = new();
    readonly Engine engine = new();
    Engine? testEngine;
    readonly FrameClock clock;
    readonly Commands commands;
    readonly Tray tray;
    readonly SignalTest signal = new();
    readonly Meter? meter;
    SettingsWindow? settings;
    CalibrationWindow? calibration;
    string? calibrateDrive;
    int rendered, configuredKey;
    bool disposed, tipShown;
    long lastStats = Environment.TickCount64, clearAt, armedUntil, nextUi, failedUntil, lastTitle;
    public bool Debug { get; private set; }
    public bool Paused { get; private set; }
    public Preferences Prefs { get; private set; }
    public Mode Mode => Prefs.AutoSwitch ? (testEngine ?? engine).CurrentMode : Prefs.Mode;
    public Layout? LastLayout { get; private set; }
    public TestStage Rehearsal => signal.IsRehearsal ? signal.Stage : TestStage.Off;
    public string Device => signal.Stage == TestStage.Off ? audio.Status :
        string.Format(Strings.MemoryTest, signal.Stage == TestStage.Mixed ? "70 + 8500" : signal.Frequency);
    public string Status => store.Error ?? (Paused ? Strings.PausedStatus : tracker.NeedsTiles ? Strings.ChooseTiles :
        tracker.Current != null ? tracker.Status :
        LastLayout != null ? string.Format(Strings.LastLayout, LastLayout.Dpi, LastLayout.Tiles.Length) : Strings.WaitingForTiles);
    public Layout? DetectedLayout => Paused ? null : tracker.Current;
    public DiagnosticSnapshot Check(long now) => new(
        signal.Stage == TestStage.Off ? audio.Playback(frame, now, Prefs.Silence) : PlaybackCheck.Test,
        Paused ? new(ViewState.Suspended) : ViewCheck.Inspect(DetectedLayout, tracker.NeedsTiles, Prefs),
        DiagnosticSnapshot.OverlayFor(Prefs, Paused, Debug, Calibrating),
        Mode, Prefs.DiskBand, Prefs.EndpointId.Length == 0, commands.HasConflicts, store.Error != null);

    public bool SettingsReadOnly => store.IsReadOnly;
    public string KeyStatus => commands.Status;
    public double Fps { get; private set; }
    public double LastActiveFps { get; private set; }
    public AudioFrame Frame => frame;
    public bool Calibrating => armedUntil > 0 || calibration != null;
    Program(string[] args)
    {
        Prefs = store.Load();
        Labels.Apply(Prefs.Language);
        tracker = new(layers, Prefs);
        commands = new(Command);
        tray = new(this);
        Debug = args.Contains("--debug");
        if (args.Contains("--measure"))
        {
            meter = new();
        }

        if (args.Contains("--test"))
        {
            StartTest();
        }

        Apply();
        app.DispatcherUnhandledException += (_, e) =>
        {
            layers.Hide();
            Paused = true;
            Debug = false;
            e.Handled = true;
            tray.Notify(string.Format(Strings.AppError, e.Exception.GetType().Name));
        };
        app.SessionEnding += (_, _) => layers.Hide();
        clock = new(app.Dispatcher, Tick);
        audio.Onset = clock.Wake;
        if (args.Contains("--calibrate"))
        {
            app.Startup += (_, _) => ArmCalibration(null);
        }
        else if (store.FirstRun && ShouldWelcome(args))
        {
            app.Startup += (_, _) =>
            {
                ShowSettings(SettingsPage.QuickStart);
                // Remember the first visit without forcing the settings window on every launch.
                store.Schedule(Prefs);
            };
        }
        else if (Prefs.ShowSettings || args.Contains("--settings"))
        {
            app.Startup += (_, _) => ShowSettings();
        }

        if (store.Error != null)
        {
            tray.Notify(store.Error);
        }
        else if (commands.HasConflicts)
        {
            tray.Notify(commands.Status);
        }
    }

    internal static bool ShouldWelcome(string[] args) => args.Length == 0 || args is ["--settings"];

    public void Command(int id)
    {
        if (disposed)
        {
            return;
        }

        if (id is 1 or 2 or 3 && signal.IsRehearsal)
        {
            signal.Stop();
        }
        switch (id)
        {
            case 1:
                Paused = !Paused;
                Debug = false;
                armedUntil = 0;
                layers.Hide();
                break;
            case 2:
                Debug = !Debug;
                if (Debug)
                {
                    Paused = false;
                }

                layers.Hide();
                tracker.Invalidate();
                break;
            case 3:
                Paused = true;
                Debug = false;
                armedUntil = 0;
                layers.Hide();
                break;
            case 4:
                layers.Hide();
                app.Dispatcher.InvokeAsync(app.Shutdown);
                return;
            case 5:
                tracker.Invalidate(180);
                layers.Dispose();
                return;
            case 6:
                tracker.Invalidate(300);
                audio.Restart();
                return;
            case 7:
                ShowSettings();
                return;
        }
        settings?.RefreshState();
        clock.Wake();
    }

    public void StartTest()
    {
        Paused = false;
        Debug = false;
        testEngine = null;
        signal.Start();
        settings?.RefreshState();
    }

    public void ToggleRehearsal()
    {
        if (signal.IsRehearsal)
        {
            signal.Stop();
        }
        else if (Prefs.DiskBand)
        {
            // Unlike the diagnostics page, previewing must not unpause Explorer.
            testEngine = null;
            signal.Start(rehearsal: true);
        }
        clock.Wake();
    }

    public void Recheck()
    {
        tracker.Invalidate();
        LastLayout = null;
        tipShown = false;
    }

    public void RefreshVirtualDrives()
    {
        tracker.RefreshVirtualDrives();
        LastLayout = tracker.Current;
        clock.Wake();
    }

    public void SelectMode(Mode mode)
    {
        Prefs.Mode = mode;
        engine.Select(mode);
        Changed(true);
    }

    void Apply()
    {
        var p = Prefs;
        p.Validate();
        if (!p.DiskBand && audio.Options.Detection.DiskBand)
        {
            if (signal.IsRehearsal) { signal.Stop(); }
            layers.HideRealDrives();
        }
        var updated = new CaptureOptions(p.EndpointId, new(p.GateDb, p.BeatSensitivity, p.DiskBand));
        bool restart = updated.Endpoint != audio.Options.Endpoint;
        audio.Options = updated;
        if (restart)
        {
            audio.Restart();
        }

        int hotkey = p.Shortcuts ? p.PauseKey : -1;
        if (hotkey != configuredKey)
        {
            commands.Configure(p);
            configuredKey = hotkey;
        }
    }

    public void Changed(bool refresh = false)
    {
        Apply();
        store.Schedule(Prefs);
        if (Labels.Apply(Prefs.Language))
        {
            Recheck();
            tray.RefreshLanguage();
            settings?.RefreshLanguage();
            calibration?.RefreshLanguage();
        }
        else if (refresh)
        {
            settings?.Reload();
        }
    }

    public void Defaults()
    {
        Prefs = Preferences.Fresh();
        tracker.Preferences = Prefs;
        engine.Select(Prefs.Mode);
        Debug = false;
        Paused = false;
        Recheck();
        Changed(true);
    }

    public void ShowSettings() => ShowSettings(SettingsPage.General);

    void ShowSettings(SettingsPage initialPage)
    {
        if (settings == null)
        {
            settings = new SettingsWindow(this, initialPage);
            settings.Closed += (_, _) =>
            {
                settings = null;
                if (signal.IsRehearsal) { signal.Stop(); }
            };
        }
        settings.Show();
        if (settings.WindowState == WindowState.Minimized)
        {
            settings.WindowState = WindowState.Normal;
        }

        settings.Activate();
    }

    public static void OpenComputer() => Process.Start(new ProcessStartInfo("explorer.exe", "shell:MyComputerFolder") { UseShellExecute = true });
    public void ArmCalibration(string? letter)
    {
        if (calibration != null)
        {
            calibration.Activate();
            return;
        }
        calibrateDrive = letter;
        armedUntil = Environment.TickCount64 + 30000;
        layers.Hide();
        settings?.Close();
        tracker.Invalidate(230);
        tray.Notify(Strings.CalibrationNotice);
        if (!Win.IsExplorer(Win.GetForegroundWindow()))
        {
            OpenComputer();
        }
    }

    void Calibrate(Layout layout)
    {
        layers.Hide();
        TileResolver.DwmFlush();
        var choices = new List<CalibrationImage>();
        foreach (var t in layout.Tiles)
        {
            if (t.IsVirtual || (calibrateDrive != null && t.Letter != calibrateDrive))
            {
                continue;
            }

            using var bmp = TileResolver.Capture(layout, t);
            if (bmp != null)
            {
                choices.Add(new(t, CalibrationImage.Freeze(bmp)));
            }
        }
        if (choices.Count == 0)
        {
            return;
        }

        armedUntil = 0;
        calibration = new(choices, (letter, c) =>
        {
            if (c != null)
            {
                Prefs.Calibrations[letter] = c;
            }
            else
            {
                Prefs.Calibrations.Remove(letter);
            }

            Changed();
            Recheck();
        });
        calibration.Closed += (_, _) => calibration = null;
        calibration.Show();
        calibration.Activate();
    }

    void Tick()
    {
        if (disposed)
        {
            return;
        }

        long now = Environment.TickCount64;
        if (now < failedUntil)
        {
            return;
        }

        try
        {
            if (armedUntil > 0 && now >= armedUntil)
            {
                armedUntil = 0;
                tray.Notify(Strings.CalibrationTimeout);
            }
            if (!Paused || armedUntil > 0)
            {
                tracker.Poll(foregroundOnly: armedUntil > 0);
            }

            Layout? l = tracker.Current;
            if (l != null && now - lastTitle > 90)
            {
                lastTitle = now;
                if (Win.Title(l.Window) != l.Title)
                {
                    tracker.Invalidate(120);
                    l = null;
                }
            }
            bool aligned = false;
            bool ready = l is { Tiles.Length: > 0 } && l.CanRender(out aligned);
            // Keep audio and child-local rendering live during a drag. Wait for
            // the post-move scan before sampling the screen or hit-testing.
            bool useScreen = aligned && !tracker.Moving;
            if (useScreen && l != null)
            {
                LastLayout = l;
                if (armedUntil > 0 && l.Window == Win.GetForegroundWindow())
                {
                    Calibrate(l);
                    return;
                }
                if (!tipShown && l.Tiles.Any(t => !t.Located))
                {
                    tipShown = true;
                    tray.Notify(Strings.MissingBars);
                }
            }
            bool showTiles = ready && !Paused && !Calibrating;
            bool foregroundView = ready && l != null && l.Window == Win.GetForegroundWindow();
            bool canDraw = showTiles && !tracker.Blocked;
            bool canAnimate = canDraw && (Prefs.AnimateInBackground || foregroundView);
            // The native theme can retain its last frame through a focus handoff, but
            // never leave a playback alias behind after foreground-only capture stops.
            bool retainForFocus = ready && !Prefs.DiskBand && !Prefs.AnimateInBackground && (!foregroundView || tracker.FocusChanging);
            // Preserve the last frame only if the local geometry itself changed.
            bool retainForReflow = !ready && l is { Tiles.Length: > 0 } && !Paused && !Calibrating;
            bool testing = signal.Read(frame, now);
            audio.Active = (canAnimate || settings?.NeedsAudio == true) && !testing;
            if (audio.Active)
            {
                audio.Read(frame);
            }
            // Test beats, held peaks and auto-rotation never carry over into live playback.
            testEngine = testing ? testEngine ?? new Engine() : null;
            bool previewing = settings?.UpdateBandPreview(now) == true;
            bool paint = canAnimate && (Debug || (frame.Presence(now, Prefs.Silence) > 0 && Prefs.HasPlaybackVisuals));
            // A resting band follows shell events on the idle clock, not the 30/60 Hz animation loop.
            bool resting = canDraw && !paint && !Debug && Prefs.StaticBand;
            bool mask = showTiles && Prefs.HideOtherDevices && l!.DeviceMasks.Length > 0;
            bool showVirtual = showTiles && !paint && Array.Exists(l!.Tiles, t => t.IsVirtual);
            clock.Rate = paint ? (Debug || Prefs.LowPower ? 30 : 60) : (testing || previewing ? 30 : 0);
            if (paint || resting || mask || showVirtual)
            {
                layers.Sync(l!, mask, useScreen);
                if (paint || resting)
                {
                    Render(l!, now, useScreen, resting);
                    if (paint) { rendered++; }
                }
                else
                {
                    layers.ShowStatic(Prefs, useScreen);
                }
                clearAt = now + 5000;
            }
            else if (!retainForFocus && !retainForReflow)
            {
                layers.Hide();
                if (clearAt > 0 && now > clearAt)
                {
                    layers.Dispose();
                    clearAt = 0;
                }
            }
            if (now - lastStats >= 1000)
            {
                Fps = rendered * 1000d / (now - lastStats);
                if (paint && Fps > 0)
                {
                    LastActiveFps = Fps;
                }

                rendered = 0;
                lastStats = now;
                tray.Status(Paused ? Strings.Paused : Debug ? Strings.Debugging :
                    Labels.Modes[(int)Mode] + " · " + (paint ? $"{Fps:F0} FPS" : Strings.Waiting));
            }
            if (settings != null && now >= nextUi)
            {
                settings.UpdateMeters(now);
                nextUi = now + 75;
            }
            if (meter?.Record(now, paint) == true)
            {
                Command(4);
            }
        }
        catch (Exception e)
        {
            layers.Hide();
            tracker.Invalidate(550);
            clock.Rate = 0;
            failedUntil = now + 850;
            if (!tipShown)
            {
                tipShown = true;
                tray.Notify(string.Format(Strings.OverlayError, e.GetType().Name));
            }
        }
    }

    void Render(Layout layout, long now, bool useScreen, bool resting)
    {
        bool pressed = useScreen && Win.GetAsyncKeyState(1) < 0;
        var cursor = new System.Drawing.Point(int.MinValue, int.MinValue);
        if (useScreen && (Prefs.Proximity || pressed) && Win.GetCursorPos(out var point)
            && Win.GetAncestor(Win.WindowFromPoint(point), 2) == layout.Window)
        {
            cursor = point;
        }
        var renderer = testEngine ?? engine;
        if (!Debug)
        {
            renderer.Step(layout, frame, Prefs, now, cursor, Prefs.ReducedMotion || !SystemParameters.ClientAreaAnimation,
                forceSilent: resting);
        }

        foreach (var t in layout.Tiles)
        {
            if (!layout.Viewport.Contains(t.Item) || (!t.IsVirtual && pressed && t.Item.Contains(cursor)))
            {
                layers[t].Restore();
                continue;
            }
            if (Debug)
            {
                layers[t].DebugTile(t);
            }
            else
            {
                layers[t].Draw(t, renderer[t], Prefs, useScreen: useScreen);
            }
        }
    }

    public void Dispose()
    {
        disposed = true;
        audio.Onset = null;
        layers.Hide();
        tracker.Dispose();
        layers.Dispose();
        commands.Dispose();
        tray.Dispose();
        clock.Dispose();
        audio.Dispose();
        store.Dispose();
    }
    [STAThread]
    static void Main(string[] args)
    {
        using var gate = new Mutex(true, @"Local\DiskBeat.Visual.1", out bool first);
        if (!first)
        {
            Commands.ActivateExisting();
            return;
        }
        using var program = new Program(args);
        program.app.Run();
    }
}
