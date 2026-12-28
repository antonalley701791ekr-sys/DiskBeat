using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using DiskBeat;
using DiskBeat.UI;

internal static partial class Program
{
    static void DiagnosticTests()
    {
        var analyzer = new Analyzer(48000, 2);
        var frame = analyzer.Frame;
        var samples = Enumerable.Repeat(.001f, frame.Size).ToArray();
        analyzer.Analyze(samples, samples, 1000, new Detection(-50, 1));
        Assert(frame.CheckSignal(1010, 500) == PlaybackCheck.BelowGate, "quiet playback below the gate has a specific fix");
        Assert(frame.CheckSignal(1200, 500) == PlaybackCheck.Quiet, "an old buffer cannot trigger the noise gate hint");
        analyzer.Analyze(samples, samples, 1250, new Detection(-75, 1));
        Assert(frame.CheckSignal(1300, 500) == PlaybackCheck.Detected, "lowering the gate lets the same signal through");
        Array.Clear(samples);
        analyzer.Analyze(samples, samples, 1800, new Detection(-75, 1));
        Assert(frame.CheckSignal(1810, 500) == PlaybackCheck.Quiet, "true silence is not a gate warning");
        var p = Preferences.Fresh();
        p.EndpointId = "PRIVATE-headphones";
        var layout = TestLayout(2) with { Viewport = new(-10, -10, 600, 120), Dpi = 144, Title = "PRIVATE-window" };
        var drive = layout.Tiles[0] with { Letter = "Z:", VolumeLabel = "PRIVATE-label", Name = "PRIVATE-name",
            NativeText = "PRIVATE-capacity", Method = "PRIVATE-method", Available = 87654321 };
        var virtualDrive = layout.Tiles[1] with { Method = "虚拟", Letter = "V1:" };
        layout = layout with { Tiles = [drive, virtualDrive] };
        var view = ViewCheck.Inspect(layout, false, p);
        Assert(view == new ViewCheck(ViewState.Ready, 144, 1, 1, 2, 2) && p.Drives.Count == 0,
            "checks count real and virtual drives without mutating settings");
        Assert(ViewCheck.Inspect(null, true, p).State == ViewState.NeedsTiles &&
            ViewCheck.Inspect(null, false, p) == new ViewCheck(ViewState.Waiting), "missing and non-Tiles windows are different");
        Assert(ViewCheck.Inspect(layout with { Tiles = [] }, false, p).State == ViewState.NoDrives, "no drives in this view");
        Assert(ViewCheck.Inspect(layout with { Viewport = new(0, 0, 190, 45) }, false, p).State == ViewState.OutOfView,
            "a clipped drive is not counted as usable");
        var missing = drive with { Bar = default };
        Assert(ViewCheck.Inspect(layout with { Tiles = [missing] }, false, p).State == ViewState.Unlocated,
            "missing capacity bars suggest calibration");
        Assert(ViewCheck.Inspect(layout with { Tiles = [missing, virtualDrive] }, false, p).State == ViewState.Partial,
            "partial location is not a total failure");
        p.Drive(drive.Letter).Enabled = false;
        Assert(ViewCheck.Inspect(layout with { Tiles = [drive] }, false, p).State == ViewState.Disabled,
            "a disabled drive does not need calibration");
        Assert(ViewCheck.Inspect(layout, false, p).Usable == 1, "disabled drive not counted");
        Assert(DiagnosticSnapshot.OverlayFor(p, false, false, false) == OverlayState.Active, "background animation on");
        p.AnimateInBackground = false;
        Assert(DiagnosticSnapshot.OverlayFor(p, false, false, false) == OverlayState.ForegroundOnly, "explain foreground-only mode");
        p.AnimateBar = p.AnimateText = false;
        Assert(DiagnosticSnapshot.OverlayFor(p, false, false, false) == OverlayState.VisualsOff, "disabled native animations");
        p.DiskBand = true;
        Assert(DiagnosticSnapshot.OverlayFor(p, false, false, false) == OverlayState.ForegroundOnly, "icon-only band can animate");
        Assert(DiagnosticSnapshot.OverlayFor(p, false, true, false) == OverlayState.Outlines &&
            DiagnosticSnapshot.OverlayFor(p, true, false, false) == OverlayState.Paused &&
            DiagnosticSnapshot.OverlayFor(p, true, false, true) == OverlayState.Calibrating, "explicit overlay states take priority");

        try
        {
            foreach (var language in new[] { UiLanguage.SimplifiedChinese, UiLanguage.English })
            {
                Labels.Apply(language);
                var live = new DiagnosticSnapshot(PlaybackCheck.Detected, view, OverlayState.Active,
                    p.Mode, p.DiskBand, p.EndpointId.Length == 0, false, false);
                string? copied = null;
                int scans = 0, opens = 0;
                bool busy = false;
                var panel = new DiagnosticPanel(() => opens++, () => scans++, text =>
                {
                    if (busy) { throw new COMException("PRIVATE-clipboard"); }
                    copied = text;
                });
                T Find<T>(string name) where T : FrameworkElement => (T)LogicalTreeHelper.FindLogicalNode(panel, name);
                void Click(string name) => Find<Button>(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var summary = Find<TextBox>("Summary");
                var report = Find<StackPanel>("Report");
                panel.Update(live);
                Assert(report.Visibility == Visibility.Collapsed && summary.Text == "" && copied == null,
                    "a live check does not generate or copy a report");
                Click("Preview");
                string frozen = summary.Text;
                Assert(report.Visibility == Visibility.Visible && summary.IsReadOnly && frozen == live.Summary() && copied == null,
                    "report is previewed before any clipboard access");
                Assert(frozen.Contains("144 DPI (150%)") && frozen.Contains("Detected (selected)") && frozen.Contains("Disk Band") &&
                    frozen.Contains("1 physical, 1 virtual") && frozen.Contains(language == UiLanguage.English ? "UI: en" : "UI: zh-Hans") &&
                    !frozen.Contains("PRIVATE") && !frozen.Contains("87654321") && !frozen.Contains("Z:") && !frozen.Contains("V1:"),
                    "only approved technical fields enter the support summary");
                panel.Update(live with { Playback = PlaybackCheck.Test, View = new(ViewState.NeedsTiles), Overlay = OverlayState.Paused });
                Assert(Find<TextBlock>("Playback").Text == Strings.CheckTest && Find<TextBlock>("ThisPC").Text == Strings.ChooseTiles &&
                    Find<TextBlock>("Overlay").Text == Strings.CheckPaused, "a silent test never claims real audio was detected");
                Click("Copy");
                Assert(copied == frozen && summary.Text == frozen, "copy exactly the reviewed snapshot as live state changes");
                Click("Refresh");
                Assert(summary.Text.Contains("Audio: Test") && summary.Text.Contains("Explorer scale: unknown") && copied == frozen,
                    "explicit refresh drops old layout information without copying");
                busy = true;
                Click("Copy");
                Assert(summary.SelectedText == summary.Text && copied == frozen, "busy clipboard keeps the report available for manual copying");
                busy = false;
                Click("Copy");
                Assert(copied == summary.Text && Find<Button>("Copy").Content.Equals(Strings.ReportCopied), "copy can be retried");
                Click("Preview");
                Click("AudioSettings");
                Click("Rescan");
                Assert(report.Visibility == Visibility.Collapsed && opens == 1 && scans == 1, "actions are explicit and independent");
            }
        }
        finally { Labels.Apply(UiLanguage.System); }
    }
}
