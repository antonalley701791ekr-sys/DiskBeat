using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Shapes;
namespace DiskBeat.UI;

internal partial class SettingsWindow : Window
{
    static readonly Brush Muted = new SolidColorBrush(Color.FromRgb(82, 104, 131));
    readonly Program host;
    readonly List<(ProgressBar Bar, TextBlock Number)> meters = [];
    readonly Engine preview = new();
    Preferences P => host.Prefs;
    TextBlock? modeInfo, debugDetails, previewText;
    ProgressBar? previewBar;
    QuickStartPage? quickStart;
    DiagnosticPanel? checks;
    BandPreview? bandPreview;
    Button? rehearse;
    TextBlock? rehearsalStep;
    CheckBox? debugToggle;
    int currentDrive;
    public bool NeedsAudio => WindowState != WindowState.Minimized &&
        (bandPreview != null || previewBar != null || meters.Count != 0);
    public SettingsWindow(Program app, SettingsPage initialPage)
    {
        host = app;
        InitializeComponent();
        Height = Math.Min(Height, SystemParameters.WorkArea.Height - 20);
        Width = Math.Min(Width, SystemParameters.WorkArea.Width - 20);
        Sections.SelectionChanged += (_, _) => { Scroll.ScrollToTop(); Reload(); };
        PauseButton.Click += (_, _) => host.Command(1);
        Open.Click += (_, _) => Program.OpenComputer();
        Closing += (_, _) => { if (IsKeyboardFocusWithin) { Keyboard.ClearFocus(); } };
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { Close(); } };
        StateChanged += (_, _) =>
        {
            if (WindowState == WindowState.Minimized) { quickStart?.Stop(); }
        };
        RefreshLanguage(initialPage);
    }

    public void RefreshLanguage() => RefreshLanguage((SettingsPage)Sections.SelectedIndex);

    void RefreshLanguage(SettingsPage page)
    {
        Open.Content = Strings.OpenComputer;
        Sections.ItemsSource = Labels.Pages;
        Sections.SelectedIndex = (int)page;
    }

    public void RefreshState()
    {
        State.Text = host.Paused ? Strings.Paused : host.Debug ? Strings.Debugging : Strings.Active;
        State.Foreground = host.Paused ? Muted : Brushes.SeaGreen;
        PauseButton.Content = host.Paused ? Strings.Resume : Strings.PauseAndRestore;
        if (debugToggle != null)
        {
            debugToggle.IsChecked = host.Debug;
        }
    }

    public void Reload()
    {
        if (Sections.SelectedIndex < 0)
        {
            return;
        }

        var page = (SettingsPage)Sections.SelectedIndex;
        if (page != SettingsPage.Appearance && host.Rehearsal != TestStage.Off)
        {
            host.ToggleRehearsal();
        }
        quickStart = null;
        checks = null;
        Heading.Text = (string)Sections.SelectedItem;
        Body.Children.Clear();
        meters.Clear();
        modeInfo = debugDetails = previewText = null;
        previewBar = null;
        bandPreview = null;
        rehearse = null;
        rehearsalStep = null;
        debugToggle = null;
        switch (page)
        {
            case SettingsPage.QuickStart:
                quickStart = new QuickStartPage(P, () => host.Changed(), host.Recheck,
                    target => Sections.SelectedIndex = (int)target);
                Body.Children.Add(quickStart);
                break;
            case SettingsPage.General:
                General();
                break;
            case SettingsPage.Audio:
                Audio();
                break;
            case SettingsPage.Motion:
                Motion();
                break;
            case SettingsPage.Appearance:
                Appearance();
                break;
            case SettingsPage.Drives:
                Drives();
                break;
            case SettingsPage.Effects:
                Effects();
                break;
            case SettingsPage.Diagnostics:
                Diagnostics();
                break;
        }
        RefreshState();
        UpdateBandPreview(Environment.TickCount64);
        UpdateMeters(Environment.TickCount64);
    }

    static TextBlock Label(string text) => new() { Text = text, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    static TextBlock Hint(string text)
    {
        var t = Label(text);
        t.Foreground = Muted;
        t.FontSize = 12;
        t.Margin = new Thickness(0, 2, 0, 9);
        return t;
    }

    TextBlock Note(string label)
    {
        var t = Hint(label);
        Body.Children.Add(t);
        return t;
    }

    void TitleRow(string label)
    {
        var t = Label(label);
        t.Margin = new Thickness(0, 12, 0, 6);
        t.FontSize = 15;
        t.FontWeight = FontWeights.SemiBold;
        Body.Children.Add(t);
    }

    void Pair(string label, FrameworkElement value, double width = 220) => Body.Children.Add(PairRow(label, value, width));

    internal static Grid PairRow(string label, FrameworkElement value, double width)
    {
        var row = new Grid { Margin = new Thickness(0, 5, 0, 5), MinHeight = 26 };
        row.ColumnDefinitions.Add(new()
        {
            Width = new GridLength(1, GridUnitType.Star)
        });
        row.ColumnDefinitions.Add(new()
        {
            Width = new GridLength(width),
            MaxWidth = width
        });
        var caption = Label(label);
        caption.Margin = new Thickness(0, 0, 8, 0);
        row.Children.Add(caption);
        System.Windows.Automation.AutomationProperties.SetLabeledBy(value, caption);
        Grid.SetColumn(value, 1);
        row.Children.Add(value);
        return row;
    }

    void Buttons(params (string Text, Action Click)[] entries)
    {
        var wrap = new WrapPanel { Margin = new Thickness(0, 8, 0, 3) };
        foreach (var entry in entries)
        {
            var button = new Button { Content = entry.Text };
            button.Click += (_, _) => entry.Click();
            wrap.Children.Add(button);
        }
        Body.Children.Add(wrap);
    }

    static CheckBox CreateCheckBox(string text, bool? value) => new()
    {
        Content = Label(text), IsChecked = value, Margin = new Thickness(0, 6, 0, 6),
        VerticalContentAlignment = VerticalAlignment.Center
    };

    CheckBox Toggle(string text, bool value, Action<bool> set, bool persist = true)
    {
        var c = CreateCheckBox(text, value);
        c.Click += (_, _) => { set(c.IsChecked == true); if (persist) { host.Changed(); } };
        Body.Children.Add(c);
        return c;
    }

    void Choose(string text, string[] options, int index, Action<int> set, double width = 220)
    {
        var c = new ComboBox { ItemsSource = options, SelectedIndex = index, MaxDropDownHeight = 320 };
        c.SelectionChanged += (_, _) => { if (c.SelectedIndex >= 0) { set(c.SelectedIndex); host.Changed(); } };
        Pair(text, c, width);
    }

    void Range(string name, double min, double max, double step, double value, Action<double> set, string unit = "")
    {
        var row = new DockPanel();
        var t = Label("");
        t.Width = 72;
        t.TextAlignment = TextAlignment.Right;
        t.Foreground = Muted;
        DockPanel.SetDock(t, Dock.Right);
        row.Children.Add(t);
        var s = new Slider { Minimum = min, Maximum = max, TickFrequency = step, IsSnapToTickEnabled = true, Value = value, VerticalAlignment = VerticalAlignment.Center, SmallChange = step, LargeChange = step * 5 };
        void Print() => t.Text = s.Value.ToString(step >= 1 ? "0" : "0.##") + unit;
        Print();
        s.ValueChanged += (_, _) => { Print(); set(Math.Round(s.Value, 3)); host.Changed(); };
        row.Children.Add(s);
        Pair(name, row, 265);
    }

    internal static StackPanel StartupRow(Func<StartupState> read, Func<bool, StartupState> change)
    {
        var box = CreateCheckBox(Strings.RunAtLogin, null);
        var hint = Hint("");
        AutomationProperties.SetName(box, Strings.RunAtLogin);
        void Refresh(bool? request = null)
        {
            StartupState? state;
            try { state = request is bool enabled ? change(enabled) : read(); }
            catch (Exception) { state = null; }

            box.IsEnabled = state is StartupState.On or StartupState.Off;
            box.IsChecked = box.IsEnabled ? state == StartupState.On : null;
            hint.Text = state switch
            {
                StartupState.Off => "",
                StartupState.On => Strings.StartupBeforeMove,
                StartupState.Conflict => Strings.StartupConflict,
                _ => request.HasValue ? Strings.StartupFailed : Strings.StartupUnavailable
            };
            hint.Visibility = hint.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            AutomationProperties.SetHelpText(box, hint.Text);
        }

        Refresh();
        box.Click += (_, _) => { if (box.IsEnabled) { Refresh(box.IsChecked == true); } };
        return new StackPanel { Children = { box, hint } };
    }

    void General()
    {
        Choose(Strings.LanguageLabel, [Strings.SystemLanguage, "简体中文", "English"], (int)P.Language, i => P.Language = (UiLanguage)i);
        Choose(Strings.DefaultMode, Labels.Modes, (int)P.Mode, i => { P.Mode = (Mode)i; if (modeInfo != null) { modeInfo.Text = Labels.Descriptions[i]; } });
        modeInfo = Note(Labels.Descriptions[(int)P.Mode]);
        Toggle(Strings.AnimateInBackground, P.AnimateInBackground, x => { P.AnimateInBackground = x; host.Recheck(); });
        Toggle(Strings.AutoTiles, P.AutoTiles, x => { P.AutoTiles = x; host.Recheck(); });
        Toggle(Strings.HideOtherDevices, P.HideOtherDevices, x => { P.HideOtherDevices = x; host.Recheck(); });
        Note(Strings.ReservedDevices);
        TitleRow(Strings.StartupAndTray);
        Toggle(Strings.ShowSettings, P.ShowSettings, x => P.ShowSettings = x);
        Body.Children.Add(StartupRow(StartupOption.Read, StartupOption.Change));
        Toggle(Strings.EnableShortcuts, P.Shortcuts, x => { P.Shortcuts = x; Dispatcher.InvokeAsync(Reload); });
        Choose(Strings.PauseShortcut, Enumerable.Range(1, 7).Select(i => "F" + i).ToArray(), P.PauseKey - 1, i => { P.PauseKey = i + 1; Dispatcher.InvokeAsync(Reload); }, 100);
        Note(host.KeyStatus + "\n" + Strings.ShortcutHelp);
        TitleRow(Strings.LocalSettings);
        Note(host.SettingsReadOnly ? Strings.SettingsReadOnly : Strings.SaveHint);
        Buttons((Strings.Reset, () =>
        {
            if (MessageBox.Show(this, Strings.ResetPrompt, Strings.Reset, MessageBoxButton.OKCancel) == MessageBoxResult.OK)
            {
                host.Defaults();
            }
        }
        ), (Strings.Exit, () => host.Command(4)));
    }

    void Audio()
    {
        var devices = Loopback.Outputs();
        int index = devices.FindIndex(x => x.Id == P.EndpointId);
        if (index < 0)
        {
            devices.Add(new(P.EndpointId, Strings.DeviceUnavailable));
            index = devices.Count - 1;
        }
        Choose(Strings.OutputDevice, devices.Select(x => x.Name).ToArray(), index, i => P.EndpointId = devices[i].Id, 300);
        Note(Strings.AudioHint);
        MeterRows();
        Toggle(Strings.AutoGain, P.Agc, x => P.Agc = x);
        Range(Strings.Sensitivity, .1, 4, .05, P.Sensitivity, x => P.Sensitivity = x, "×");
        Range(Strings.BassBoost, .25, 3, .05, P.BassBoost, x => P.BassBoost = x, "×");
        Range(Strings.NoiseGate, -90, -20, 1, P.GateDb, x => P.GateDb = x, " dB");
        Range(Strings.BeatSensitivity, .25, 3, .05, P.BeatSensitivity, x => P.BeatSensitivity = x, "×");
        Buttons((Strings.RefreshDevices, Reload), (Strings.Reconnect, () => host.Command(6)));
    }

    void Motion()
    {
        LivePreview();
        Toggle(Strings.LowPower, P.LowPower, x => P.LowPower = x);
        Toggle(Strings.ReducedMotion, P.ReducedMotion, x => P.ReducedMotion = x);
        Range(Strings.Intensity, .1, 2, .05, P.Intensity, x => P.Intensity = x, "×");
        Range(Strings.MinUsed, 0, 49, 1, P.MinUsed, x => P.MinUsed = x, "%");
        Range(Strings.MaxUsed, 50, 100, 1, P.MaxUsed, x => P.MaxUsed = x, "%");
        Range(Strings.Attack, 5, 120, 1, P.Attack, x => P.Attack = x, " ms");
        Range(Strings.Release, 40, 800, 5, P.Release, x => P.Release = x, " ms");
        Range(Strings.PeakHold, 0, 240, 1, P.PeakHold, x => P.PeakHold = x, " ms");
        Range(Strings.Elasticity, 0, .3, .01, P.Elasticity, x => P.Elasticity = x);
        Range(Strings.Silence, 250, 4000, 50, P.Silence, x => P.Silence = x, " ms");
    }

    void Appearance()
    {
        Choose(Strings.DriveTheme, [Strings.WindowsTheme, Strings.DiskBand], P.DiskBand ? 1 : 0, i =>
        {
            P.DiskBand = i == 1;
            Dispatcher.InvokeAsync(Reload);
        });
        if (P.DiskBand)
        {
            Toggle(Strings.ShowInstrumentNames, P.ShowInstrumentNames, x => P.ShowInstrumentNames = x)
                .ToolTip = Strings.InstrumentNamesHint;
            Toggle(Strings.KeepBandWhenSilent, P.KeepBandWhenSilent, x => P.KeepBandWhenSilent = x)
                .ToolTip = Strings.KeepBandHint;
            bandPreview = new BandPreview();
            Body.Children.Add(bandPreview);
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            rehearse = new Button();
            rehearse.Click += (_, _) =>
            {
                host.ToggleRehearsal();
                UpdateRehearsal();
            };
            rehearsalStep = Label("");
            rehearsalStep.Foreground = Muted;
            row.Children.Add(rehearse);
            row.Children.Add(rehearsalStep);
            Body.Children.Add(row);
            Note(Strings.BandPreviewHint);
            TitleRow(Strings.InstrumentAssignment);
            Note(Strings.InstrumentHint);
            InstrumentAssignments();
            Buttons((Strings.ManageDrives, () => Sections.SelectedIndex = (int)SettingsPage.Drives));
            TitleRow(Strings.BarAndText);
        }
        else
        {
            LivePreview();
        }
        Toggle(Strings.AnimateBar, P.AnimateBar, x => P.AnimateBar = x);
        Toggle(Strings.AnimateText, P.AnimateText, x => P.AnimateText = x);
        Toggle(Strings.AutoUnits, P.AutoUnits, x => P.AutoUnits = x);
        Toggle(Strings.ColorChange, P.ColorChange, x => P.ColorChange = x);
        Toggle(Strings.ColorNumbers, P.ColorNumbers, x => P.ColorNumbers = x);
        Toggle(Strings.SmoothColor, P.SmoothColor, x => P.SmoothColor = x);
        Range(Strings.ColorTime, 5, 300, 5, P.ColorTime, x => P.ColorTime = x, " ms");
        Range(Strings.RedAt, 1, 49, 1, P.RedAt, x => { P.RedAt = x; if (x >= P.BlueAt) { Dispatcher.InvokeAsync(Reload); } }, "%");
        Range(Strings.BlueAt, 2, 60, 1, P.BlueAt, x => { P.BlueAt = x; if (x <= P.RedAt) { Dispatcher.InvokeAsync(Reload); } }, "%");
        if (!P.DiskBand)
        {
            ColorField(Strings.NormalColor, P.Blue, x => P.Blue = x);
        }
        ColorField(Strings.AlertColor, P.Red, x => P.Red = x);
    }

    void InstrumentAssignments()
    {
        var tiles = host.LastLayout?.Tiles ?? [];
        var cache = new DriveCache();
        var keys = DriveInfo.GetDrives().Select(d => d.Name[..2]).Where(k => cache.Read(k).Total > 0)
            .Concat(Enumerable.Range(0, P.VirtualDriveCount).Select(Preferences.VirtualDriveKey));
        int index = 0;
        foreach (string key in keys)
        {
            int visible = Array.FindIndex(tiles, t => t.Letter == key);
            bool virtualDrive = Preferences.IsVirtualDrive(key);
            string caption = !virtualDrive ? key : $"{key}  {(visible < 0 ? Strings.VirtualDriveName : tiles[visible].Name)}";
            var drive = P.Drives.GetValueOrDefault(key);
            var automatic = Performance.Automatic(visible < 0 ? index : visible, drive?.Role ?? Role.Auto);
            string[] options = [.. Labels.Instruments];
            options[0] += " · " + options[(int)automatic];
            Choose(caption, options, (int)(drive?.Instrument ?? Instrument.Auto), i => P.Drive(key).Instrument = (Instrument)i);
            index++;
        }
    }

    void ColorField(string name, string value, Action<string> set)
    {
        var box = new TextBox { Text = value, MaxLength = 7, Padding = new Thickness(5, 3, 5, 3) };
        var chip = new Rectangle { Width = 40, Margin = new Thickness(8, 0, 0, 0), Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString(value)) };
        var row = new DockPanel();
        DockPanel.SetDock(chip, Dock.Right);
        row.Children.Add(chip);
        row.Children.Add(box);
        box.TextChanged += (_, _) =>
        {
            if (!Preferences.ValidHex(box.Text))
            {
                chip.Fill = Brushes.Transparent;
                return;
            }
            chip.Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString(box.Text));
            set(box.Text);
            host.Changed();
        };
        Pair(name + " · #RRGGBB", row, 150);
    }

    void Drives()
    {
        TitleRow(Strings.VirtualDrives);
        Note(Strings.VirtualHint);
        var capacities = new VirtualCapacityEditors(P, () => host.LastLayout, () =>
        {
            host.RefreshVirtualDrives();
            host.Changed();
        });
        Range(Strings.VirtualCount, 0, 12, 1, P.VirtualDriveCount, x =>
        {
            P.VirtualDriveCount = (int)x;
            host.RefreshVirtualDrives();
            capacities.Rebuild();
        }, Strings.DriveUnit);
        Range(Strings.InitialFree, 1, 99, 1, P.VirtualDriveFreePercent, x => { P.VirtualDriveFreePercent = x; host.RefreshVirtualDrives(); }, "%");
        Buttons((Strings.AddDrive, () =>
        {
            P.VirtualDriveCount = Math.Min(12, P.VirtualDriveCount + 1);
            host.RefreshVirtualDrives();
            host.Changed(true);
        }), (Strings.RemoveDrive, () =>
        {
            P.VirtualDriveCount = Math.Max(0, P.VirtualDriveCount - 1);
            host.RefreshVirtualDrives();
            host.Changed(true);
        }));
        Body.Children.Add(capacities);

        TitleRow(Strings.PhysicalDrives);
        var cache = new DriveCache();
        var items = DriveInfo.GetDrives().Select(d => d.Name[..2]).Select(k => (Letter: k, Info: cache.Read(k))).Where(d => d.Info.Total > 0).ToArray();
        if (items.Length == 0)
        {
            Note(Strings.NoDrives);
            return;
        }
        currentDrive = Math.Clamp(currentDrive, 0, items.Length - 1);
        Choose(Strings.Drive, items.Select(i => i.Letter + "    " + Capacity.Format(i.Info.Total)).ToArray(), currentDrive, i => { currentDrive = i; Dispatcher.InvokeAsync(Reload); });
        var item = items[currentDrive];
        string key = item.Letter;
        var d = P.Drive(key);
        Note(string.Format(Strings.RealCapacity, Capacity.Space(item.Info.Available, item.Info.Total)));
        Toggle(Strings.EnableDrive, d.Enabled, x => d.Enabled = x);
        Choose(Strings.Role, Labels.Roles, (int)d.Role, i => { d.Role = (Role)i; Dispatcher.InvokeAsync(Reload); });
        if (d.Role == Role.Custom)
        {
            Range(Strings.LowerLimit, 10, 19980, 10, d.Low, x => d.Low = x, " Hz");
            Range(Strings.UpperLimit, 30, 20000, 10, d.High, x => d.High = x, " Hz");
            Note(Strings.BandHint);
        }
        Range(Strings.DriveGain, .1, 4, .05, d.Gain, x => d.Gain = x, "×");
        Range(Strings.DriveIntensity, .1, 2, .05, d.Intensity, x => d.Intensity = x, "×");
        TitleRow(Strings.Positioning);
        Note(P.Calibrations.ContainsKey(key) ? Strings.UsingCalibration : Strings.UsingSystemBounds);
        Buttons((string.Format(Strings.Calibrate, key), () => host.ArmCalibration(key)), (Strings.AutoPosition, () => { P.Calibrations.Remove(key); host.Recheck(); host.Changed(true); }
        ));
    }

    void Effects()
    {
        TitleRow(Strings.Disguise);
        Toggle(Strings.Proximity, P.Proximity, x => P.Proximity = x);
        Toggle(Strings.AllNearby, P.AllNearby, x => P.AllNearby = x);
        Range(Strings.Radius, 0, 150, 1, P.Radius, x => P.Radius = x, " DIP");
        Range(Strings.ReturnTime, 20, 500, 10, P.ReturnTime, x => P.ReturnTime = x, " ms");
        Range(Strings.LeaveWait, 0, 1500, 10, P.LeaveWait, x => P.LeaveWait = x, " ms");
        TitleRow(Strings.Peaks);
        Toggle(Strings.BeatFlash, P.BeatFlash, x => P.BeatFlash = x);
        Toggle(Strings.Extreme, P.Extreme, x => P.Extreme = x);
        Toggle(Strings.GlobalFlash, P.GlobalFlash, x => P.GlobalFlash = x);
        Range(Strings.DropSensitivity, .5, 2, .05, P.DropSensitivity, x => P.DropSensitivity = x, "×");
        Range(Strings.DropHold, 30, 600, 5, P.DropHold, x => P.DropHold = x, " ms");
        Range(Strings.Cooldown, 200, 8000, 50, P.Cooldown, x => P.Cooldown = x, " ms");
        TitleRow(Strings.ModeWave);
        Choose(Strings.Direction, [Strings.Forward, Strings.Reverse, Strings.Bounce], (int)P.WaveDirection, i => P.WaveDirection = (Direction)i);
        Toggle(Strings.SyncWave, P.SyncWave, x => P.SyncWave = x);
        Range(Strings.WaveDelay, 20, 400, 5, P.WaveDelay, x => P.WaveDelay = x, " ms");
        TitleRow(Strings.Rotation);
        Toggle(Strings.AutoSwitch, P.AutoSwitch, x => P.AutoSwitch = x);
        Range(Strings.SwitchInterval, 5, 600, 5, P.SwitchSeconds, x => P.SwitchSeconds = x, Strings.Seconds);
        foreach (Mode mode in Enum.GetValues<Mode>())
        {
            Toggle(Labels.Modes[(int)mode], P.Rotation.Contains(mode), on => { if (on) { P.Rotation.Add(mode); } else { P.Rotation.Remove(mode); } });
        }
    }

    void Diagnostics()
    {
        checks = new DiagnosticPanel(() => Sections.SelectedIndex = (int)SettingsPage.Audio, host.Recheck, Clipboard.SetText);
        Body.Children.Add(checks);
        TitleRow(Strings.CheckPosition);
        debugToggle = Toggle(Strings.DebugBounds, host.Debug, _ => host.Command(2), false);
        Note(Strings.DebugHint);
        Buttons((Strings.ManualCalibration, () => host.ArmCalibration(null)), (Strings.ClearCalibrations, () =>
        {
            if (MessageBox.Show(this, Strings.ClearPrompt, Strings.AutoPosition, MessageBoxButton.OKCancel) == MessageBoxResult.OK)
            {
                P.Calibrations.Clear();
                host.Changed();
                host.Recheck();
            }
        }
        ));
        debugDetails = Note("");
        MeterRows();
        Buttons((Strings.TestBands, host.StartTest));
        Note(Strings.TestHint);
    }

    void MeterRows()
    {
        foreach (string label in new[] { Strings.Overall, Strings.Kick, Strings.Bass, Strings.Mids, Strings.Treble })
        {
            var row = new DockPanel();
            var num = Label("—");
            num.Width = 68;
            num.TextAlignment = TextAlignment.Right;
            num.FontSize = 11;
            DockPanel.SetDock(num, Dock.Right);
            row.Children.Add(num);
            var meter = new ProgressBar { Height = 8, Minimum = 0, Maximum = 1, Foreground = Brushes.DodgerBlue, VerticalAlignment = VerticalAlignment.Center, BorderThickness = new Thickness(0) };
            row.Children.Add(meter);
            meters.Add((meter, num));
            Pair(label, row, 260);
        }
    }

    void LivePreview()
    {
        previewBar = new ProgressBar { Height = 14, Maximum = 1, Foreground = Brushes.DodgerBlue };
        Body.Children.Add(previewBar);
        previewText = Note(Strings.LiveHint);
    }

    void UpdateRehearsal()
    {
        if (rehearse == null || rehearsalStep == null) { return; }
        var stage = host.Rehearsal;
        rehearse.Content = stage == TestStage.Off ? Strings.BandTestStart : Strings.BandTestStop;
        rehearsalStep.Text = Labels.RehearsalHint(stage);
    }

    // The 75 ms status refresh can miss a short attack. Paint the six samples on
    // the composition clock, even when no Explorer window is open.
    public bool UpdateBandPreview(long now)
    {
        if (WindowState == WindowState.Minimized) { return false; }
        if (quickStart != null) { return quickStart.Update(now); }
        if (bandPreview == null) { return false; }
        return bandPreview.Update(host.Frame, P, now, host.Rehearsal != TestStage.Off);
    }

    public void UpdateMeters(long now)
    {
        string fps = host.LastActiveFps > 0 ? "    ·    " + string.Format(Strings.LastFps, host.LastActiveFps) : "";
        Footer.Text = $"{host.Status}    ·    {Labels.Modes[(int)host.Mode]}{fps}";
        Output.Text = host.Device;
        var f = host.Frame;
        UpdateRehearsal();
        checks?.Update(host.Check(now));
        for (int i = 0; i < meters.Count; i++)
        {
            var band = Band.Auto(Math.Max(0, i - 1), 4);
            double raw = now - f.Stamp > 115 ? 0 : i == 0 ? f.Rms : f.Band(band.Low, band.High);
            double db = Math.Clamp(20 * Math.Log10(Math.Max(.00001, raw)), -90, 0);
            meters[i].Bar.Value = Math.Clamp((db + 75) / 75, 0, 1);
            meters[i].Number.Text = db <= -90 ? "—" : $"{db:F1} dB";
        }
        if (debugDetails != null)
        {
            debugDetails.Text = host.DetectedLayout is { } l
                ? string.Join("\n", l.Tiles.Select(t => string.Format(Strings.TileDetails, t.DisplayLabel, t.MethodLabel,
                    l.Dpi, t.Bar.Width, t.Bar.Height, t.Text.Width, t.Text.Height)))
                : Strings.NoVisibleDrives;
        }

        if (previewBar != null && previewText != null && host.LastLayout is { Tiles.Length: > 0 } layout)
        {
            preview.Step(layout, f, P, now, new System.Drawing.Point(int.MinValue, int.MinValue), P.ReducedMotion);
            var t = layout.Tiles[0];
            var v = preview[t];
            previewBar.Value = P.AnimateBar ? v.Used(t.Total) : t.Used;
            string tint = P.ColorChange && v.Red > .5 ? P.Red : P.Blue;
            previewBar.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(tint));
            string space = Capacity.Space(P.AnimateText ? v.Free : t.Available, t.Total, P.AutoUnits);
            previewText.Text = $"{t.DisplayLabel}   {space}   ·   {Strings.Preview}";
        }
    }
}
