using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using DiskBeat;
using DiskBeat.UI;

internal static partial class Program
{
    static void QuickStartTests()
    {
        Assert(DiskBeat.Program.ShouldWelcome([]) && DiskBeat.Program.ShouldWelcome(["--settings"]),
            "new portable and MSI installs have a visible first run");
        foreach (var flag in new[] { "--measure", "--test", "--debug", "--calibrate" })
        {
            Assert(!DiskBeat.Program.ShouldWelcome([flag]) && !DiskBeat.Program.ShouldWelcome([flag, "--settings"]),
                "first run does not hijack " + flag);
        }
        var path = Path.Combine(Path.GetTempPath(), "DiskBeat-welcome-" + Guid.NewGuid() + ".json");
        try
        {
            using (var store = new SettingsStore(path))
            {
                var fresh = store.Load();
                Assert(store.FirstRun && !fresh.AutoTiles && !fresh.HideOtherDevices && !fresh.DiskBand,
                    "first run does not change Explorer's layout, sorting or theme");
                store.Schedule(fresh);
            }
            using var saved = new SettingsStore(path);
            var existing = saved.Load();
            Assert(!saved.FirstRun && !existing.ShowSettings && !existing.AutoTiles && !existing.HideOtherDevices,
                "the next normal launch is tray-only even without a settings change");
            File.WriteAllText(path, "{\"AutoTiles\":true,\"HideOtherDevices\":true,\"DiskBand\":true}");
            existing = saved.Load();
            Assert(!saved.FirstRun && existing.AutoTiles && existing.HideOtherDevices && existing.DiskBand,
                "upgrading keeps existing choices");
            File.WriteAllText(path, "{invalid");
            var invalid = saved.Load();
            Assert(!saved.FirstRun && saved.Error != null && !invalid.AutoTiles && !invalid.HideOtherDevices &&
                File.ReadAllText(path) == "{invalid", "a broken file is not a new profile");
        }
        finally { File.Delete(path); }

        try
        {
            foreach (var language in new[] { UiLanguage.English, UiLanguage.SimplifiedChinese })
            {
                Labels.Apply(language);
                Assert(Labels.Pages.Length == Enum.GetValues<SettingsPage>().Length &&
                    Labels.Pages[(int)SettingsPage.QuickStart] == (language == UiLanguage.English ? "Quick start" : "快速上手"),
                    "localized quick start navigation");
                var p = Preferences.Fresh();
                p.ReducedMotion = language == UiLanguage.English;
                p.Drive("V1:").Instrument = Instrument.Piano;
                var before = JsonSerializer.Serialize(p);
                int changes = 0, scans = 0;
                SettingsPage destination = SettingsPage.QuickStart;
                var page = new QuickStartPage(p, () => changes++, () => scans++, x => destination = x);
                T Find<T>(string name) where T : FrameworkElement => (T)LogicalTreeHelper.FindLogicalNode(page, name);
                void Click(string name) => Find<Control>(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var hint = Find<TextBlock>("RehearsalHint");
                Assert(!page.Update(Environment.TickCount64) && hint.Text == Strings.QuickDemoHint, "the demo is opt-in and idle");
                Click("Rehearse");
                long now = Environment.TickCount64;
                Assert(hint.Text == Strings.BandTestLow && page.Update(now + 2400) && hint.Text == Strings.BandTestSustained,
                    "standalone preview follows the test even without a device or an Explorer window");
                Click("Rehearse");
                Assert(!page.Update(now + 2800) && hint.Text == Strings.QuickDemoHint, "second click restores examples");
                Click("Rehearse");
                Assert(hint.Text == Strings.BandTestLow && !page.Update(Environment.TickCount64 + SignalTest.DurationMs) &&
                    hint.Text == Strings.QuickDemoHint, "preview restarts at the kick and stops automatically");
                Assert(JsonSerializer.Serialize(p) == before && changes == 0 && scans == 0, "preview writes no settings or drive assignments");
                Find<ComboBox>("Theme").SelectedIndex = 1;
                Assert(changes == 1 && scans == 0 && p.DiskBand && !p.AutoTiles && !p.HideOtherDevices, "applying a theme is explicit and independent");
                Find<CheckBox>("AutoTiles").IsChecked = true;
                Click("AutoTiles");
                Assert(changes == 2 && scans == 1 && p.AutoTiles && !p.HideOtherDevices, "view change is opt-in and does not hide devices");
                Click("Diagnostics");
                Assert(destination == SettingsPage.Diagnostics && changes == 2 && scans == 1, "troubleshooting link never changes settings");
                Click("Drives");
                Assert(destination == SettingsPage.Drives, "shortcut to virtual drive settings");
                Click("Appearance");
                Assert(destination == SettingsPage.Appearance && changes == 2, "shortcut to appearance is non-destructive");
            }
        }
        finally { Labels.Apply(UiLanguage.System); }
    }
}
