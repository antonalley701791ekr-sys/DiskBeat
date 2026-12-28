using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using DiskBeat;
using DiskBeat.Native;
using DiskBeat.UI;
using Microsoft.Win32;

internal static partial class Program
{
    // Use synthetic values and WPF controls, never the user's Run key.
    static void StartupTests()
    {
        var own = "\"" + Environment.ProcessPath + "\"";
        Assert(StartupOption.Identify(RegistryValueKind.String, own) == StartupState.On,
            "only the literal quoted command for this copy belongs to it");
        (RegistryValueKind Kind, object? Data)[] occupied =
        [
            (RegistryValueKind.String, "\"D:\\旧版 ZIP\\DiskBeat.exe\""),
            (RegistryValueKind.String, own + " --settings"),
            (RegistryValueKind.String, Environment.ProcessPath),
            (RegistryValueKind.String, ""),
            (RegistryValueKind.String, null),
            (RegistryValueKind.ExpandString, own),
            (RegistryValueKind.MultiString, new[] { own }),
            (RegistryValueKind.DWord, 1),
            (RegistryValueKind.Binary, new byte[] { 7 }),
            (RegistryValueKind.Unknown, null)
        ];
        int writes = 0;
        foreach (var (kind, data) in occupied)
        {
            var state = StartupOption.Identify(kind, data);
            Assert(state == StartupState.Conflict, "reserved startup name is not a free slot: " + kind);
            foreach (var enable in new[] { true, false })
            {
                Assert(StartupOption.Apply(state, enable, _ => writes++) == state && writes == 0,
                    "never replace or remove another startup value: " + kind);
            }
        }

        Assert(StartupOption.Apply(StartupState.On, true, _ => writes++) == StartupState.On &&
            StartupOption.Apply(StartupState.Off, false, _ => writes++) == StartupState.Off && writes == 0,
            "an already satisfied request never rewrites or removes an entry");

        try
        {
            foreach (var language in new[] { UiLanguage.English, UiLanguage.SimplifiedChinese })
            {
                Labels.Apply(language);
                StartupRowTests(language);
            }
        }
        finally { Labels.Apply(UiLanguage.System); }
    }

    static void StartupRowTests(UiLanguage language)
    {
        var state = StartupState.Off;
        var writes = new List<bool>();
        StartupState Change(bool enabled) => state = StartupOption.Apply(state, enabled, writes.Add);
        static (CheckBox, TextBlock) Controls(StackPanel row) => ((CheckBox)row.Children[0], (TextBlock)row.Children[1]);
        static void Click(CheckBox box)
        {
            box.IsChecked = !box.IsChecked;
            box.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
        }

        var (box, hint) = Controls(SettingsWindow.StartupRow(() => state, Change));
        Assert(box.IsEnabled && box.IsChecked == false && hint.Visibility == Visibility.Collapsed && writes.Count == 0,
            "opening General with no entry is read-only");
        Click(box);
        Assert(box.IsChecked == true && writes.SequenceEqual([true]) && hint.Text == Strings.StartupBeforeMove &&
            hint.Visibility == Visibility.Visible, "opting in explains how to move without leaving a stale entry");
        (box, hint) = Controls(SettingsWindow.StartupRow(() => state, Change));
        Assert(box.IsChecked == true && writes.Count == 1, "reopening General does not rewrite the entry");
        Click(box);
        Assert(box.IsChecked == false && hint.Visibility == Visibility.Collapsed && writes.SequenceEqual([true, false]),
            "the original copy can explicitly release its startup entry");

        state = StartupState.Conflict;
        Click(box);
        Assert(!box.IsEnabled && box.IsChecked == null && hint.Text == Strings.StartupConflict && writes.Count == 2,
            "a conflict appearing after the page opened blocks a stale click");
        var row = SettingsWindow.StartupRow(() => state, Change);
        (box, hint) = Controls(row);
        row.Measure(new Size(380, double.PositiveInfinity));
        row.Arrange(new Rect(0, 0, 380, row.DesiredSize.Height));
        Assert(!box.IsEnabled && box.IsChecked == null && hint.Visibility == Visibility.Visible &&
            hint.Text.Contains(language == UiLanguage.English ? "original copy" : "原目录") &&
            AutomationProperties.GetHelpText(box) == hint.Text && hint.ActualWidth <= 380 && hint.ActualHeight > 24,
            "a conflicting entry gets visible, wrapped migration help before the first click");
        state = StartupState.Off;
        Click(box);
        Assert(writes.Count == 2, "a disabled control cannot change an entry even if the conflict clears");

        static StartupState Fail() => throw new UnauthorizedAccessException("PRIVATE-path");
        (box, hint) = Controls(SettingsWindow.StartupRow(Fail, Change));
        Assert(!box.IsEnabled && box.IsChecked == null && hint.Text == Strings.StartupUnavailable && writes.Count == 2,
            "a read failure is not displayed as off and does not expose the exception");
        (box, hint) = Controls(SettingsWindow.StartupRow(() => StartupState.On, _ => Fail()));
        Click(box);
        Assert(!box.IsEnabled && box.IsChecked == null && hint.Text == Strings.StartupFailed,
            "a failed write does not claim success or expose the exception");
    }
}
