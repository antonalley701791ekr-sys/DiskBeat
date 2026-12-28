using System.Globalization;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DiskBeat;
using DiskBeat.UI;

internal static partial class Program
{
    static void CapacityEditorTests()
    {
        var p = new Preferences { VirtualDriveCount = 2, VirtualDriveSizeGb = 1355 };
        int changes = 0;
        var editors = new VirtualCapacityEditors(p, () => null, () => changes++);
        StackPanel Controls(int i) => (StackPanel)((Grid)editors.Children[i]).Children[1];
        TextBox Box(int i) => (TextBox)Controls(i).Children[0];
        Button Reset(int i) => (Button)Controls(i).Children[2];
        void Edit(int i, string value)
        {
            var box = Box(i);
            box.Text = value;
            box.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, 0, box, null)
            {
                RoutedEvent = Keyboard.LostKeyboardFocusEvent
            });
        }
        Assert(editors.Children.Count == 3 && Box(1).Text == "1355" && !Reset(1).IsEnabled, "capacity fields present on first opening");
        Edit(1, "256");
        Edit(0, "2048");
        Assert(Box(1).Text == "256" && Reset(1).IsEnabled && Box(2).Text == "2048" && !Reset(2).IsEnabled,
            "only inherited fields follow a default change");
        Edit(1, "65537");
        Edit(1, "");
        Assert(changes == 2 && Box(1).Text == "256", "invalid input cannot overwrite capacity");
        p.VirtualDriveCount = 12;
        editors.Rebuild();
        Assert(editors.Children.Count == 13 && Box(1).Text == "256" && Box(12).Text == "2048", "count updates keep independent fields");
        Reset(1).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert(changes == 3 && Box(1).Text == "2048" && !Reset(1).IsEnabled && p.Drive("V1:").VirtualSizeGb == null,
            "reset button restores inheritance");
    }

    static void PreferenceTests()
    {
        CapacityEditorTests();
        QuickStartTests();
        StartupTests();
        var defaults = new Preferences();
        Assert(defaults.AnimateInBackground && !defaults.Proximity && defaults.Language == UiLanguage.System, "new settings defaults");
        defaults.Language = (UiLanguage)99;
        defaults.Validate();
        Assert(defaults.Language == UiLanguage.System, "invalid language falls back to system");
        Assert(typeof(Preferences).Assembly.GetCustomAttribute<AssemblyProductAttribute>()?.Product == "DiskBeat", "product name");

        var system = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("zh-CN");
            Labels.Apply(UiLanguage.System);
            Assert(Labels.Pages[(int)SettingsPage.General] == "常规" && Strings.LanguageLabel == "界面语言", "Chinese system UI");
            var mode = Labels.Modes[(int)Mode.Spectrum];
            Assert(Labels.Apply(UiLanguage.English) && Labels.Pages[(int)SettingsPage.General] == "General" && mode != Labels.Modes[(int)Mode.Spectrum]
                && Strings.Settings == "Settings…" && Strings.ManualCalibration == "Manual calibration", "switch UI and tray in place");
            Assert(Capacity.Space(1, 2) == "1 byte free of 2 bytes" && Capacity.Chinese,
                "English app and native Explorer language are independent");
            Assert(!Labels.Apply(UiLanguage.English), "unchanged language needs no UI rebuild");
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
            Labels.Apply(UiLanguage.SimplifiedChinese);
            Assert(Labels.Pages[(int)SettingsPage.General] == "常规" && Strings.VirtualDriveName == "虚拟磁盘" && !Capacity.Chinese, "Chinese override");
            Labels.Apply(UiLanguage.System);
            Assert(Strings.LanguageLabel == "Interface language" && Labels.Roles.Length == Enum.GetValues<Role>().Length
                && Labels.Modes.Length == Enum.GetValues<Mode>().Length && Labels.Modes.Length == Labels.Descriptions.Length,
                "return to system after override");
        }
        finally
        {
            CultureInfo.CurrentUICulture = system;
            Labels.Apply(UiLanguage.System);
        }

        var layout = TestLayout(1);
        var engine = new Engine();
        var frame = new AudioFrame { Rms = .25, Rate = 48000, Size = 2048 };
        long now = 10000;
        void Hover()
        {
            for (int i = 0; i < 12; i++)
            {
                now += 16;
                frame.LastSound = now;
                engine.Step(layout, frame, defaults, now, new(100, 23));
            }
        }
        Hover();
        Assert(engine[layout.Tiles[0]].Presence == 1, "pointer over the bar does not reveal capacity by default");
        defaults.Proximity = true;
        defaults.LeaveWait = 1500;
        Hover();
        Assert(engine[layout.Tiles[0]].Presence == 0, "proximity opt-in");
        defaults.Proximity = false;
        Hover();
        Assert(engine[layout.Tiles[0]].Presence == 1, "turning off proximity cancels pending delay");
    }
}
