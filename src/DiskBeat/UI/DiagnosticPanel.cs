using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace DiskBeat.UI;

internal sealed class DiagnosticPanel : StackPanel
{
    readonly TextBlock audio, view, overlay;
    DiagnosticSnapshot? live;

    public DiagnosticPanel(Action openAudio, Action recheck, Action<string> copy)
    {
        TextBlock Row(string name, string caption)
        {
            var row = new DockPanel { MinHeight = 38, Margin = new Thickness(0, 0, 0, 4) };
            row.Children.Add(new TextBlock { Text = caption, FontWeight = FontWeights.SemiBold, Width = 82 });
            var detail = new TextBlock { Name = name, TextWrapping = TextWrapping.Wrap };
            row.Children.Add(detail);
            Children.Add(row);
            return detail;
        }

        audio = Row("Playback", Strings.PageAudio);
        view = Row("ThisPC", Strings.CheckComputer);
        overlay = Row("Overlay", Strings.CheckOverlay);
        var actions = new WrapPanel();
        var audioButton = new Button { Name = "AudioSettings", Content = Strings.CheckAudio };
        audioButton.Click += (_, _) => openAudio();
        var detect = new Button { Name = "Rescan", Content = Strings.DetectAgain };
        detect.Click += (_, _) => recheck();
        var preview = new Button { Name = "Preview", Content = Strings.PreviewReport };
        actions.Children.Add(audioButton);
        actions.Children.Add(detect);
        actions.Children.Add(preview);
        Children.Add(actions);

        var report = new StackPanel { Name = "Report", Visibility = Visibility.Collapsed, Margin = new Thickness(0, 6, 0, 0) };
        var text = new TextBox
        {
            Name = "Summary", IsReadOnly = true, TextWrapping = TextWrapping.Wrap, Padding = new Thickness(7),
            FontSize = 12, Background = new SolidColorBrush(Color.FromRgb(244, 247, 251)), BorderThickness = new Thickness(0)
        };
        AutomationProperties.SetName(text, Strings.PreviewReport);
        var hint = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12, Margin = new Thickness(0, 6, 0, 6) };
        var buttons = new WrapPanel();
        var copyButton = new Button { Name = "Copy", Content = Strings.CopyReport };
        var refresh = new Button { Name = "Refresh", Content = Strings.RefreshReport };
        buttons.Children.Add(copyButton);
        buttons.Children.Add(refresh);
        report.Children.Add(text);
        report.Children.Add(hint);
        report.Children.Add(buttons);
        Children.Add(report);

        // Freeze the exact text until the user explicitly requests another snapshot.
        void Refresh()
        {
            text.Text = live?.Summary() ?? "";
            hint.Text = Strings.ReportPrivacy;
            copyButton.Content = Strings.CopyReport;
        }
        preview.Click += (_, _) =>
        {
            bool show = report.Visibility != Visibility.Visible;
            if (show) { Refresh(); }
            report.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            preview.Content = show ? Strings.HideReport : Strings.PreviewReport;
        };
        refresh.Click += (_, _) => Refresh();
        copyButton.Click += (_, _) =>
        {
            try
            {
                copy(text.Text);
                copyButton.Content = Strings.ReportCopied;
                hint.Text = Strings.ReportPrivacy;
            }
            catch (ExternalException)
            {
                copyButton.Content = Strings.CopyReport;
                hint.Text = Strings.ReportCopyFailed;
                text.Focus();
                text.SelectAll();
            }
        };
    }

    public void Update(DiagnosticSnapshot snapshot)
    {
        if (snapshot == live) { return; }
        live = snapshot;
        audio.Text = snapshot.Playback switch
        {
            PlaybackCheck.Test => Strings.CheckTest,
            PlaybackCheck.Unavailable => Strings.CheckUnavailable,
            PlaybackCheck.Quiet => Strings.CheckQuiet,
            PlaybackCheck.BelowGate => Strings.CheckGate,
            PlaybackCheck.Detected => Strings.CheckDetected,
            PlaybackCheck.Connecting => Strings.Connecting,
            _ => Strings.AudioIdle
        };
        view.Text = snapshot.View.State switch
        {
            ViewState.Suspended => Strings.CheckSuspended,
            ViewState.NeedsTiles => Strings.ChooseTiles,
            ViewState.NoDrives => Strings.CheckNoDrives,
            ViewState.OutOfView => Strings.CheckScroll,
            ViewState.Unlocated => Strings.CheckLocate,
            ViewState.Disabled => Strings.CheckDisabled,
            ViewState.Partial => Strings.CheckPartial,
            ViewState.Ready => string.Format(Strings.CheckReady, snapshot.View.Usable, snapshot.View.Visible),
            _ => Strings.CheckOpen
        };
        overlay.Text = snapshot.Overlay switch
        {
            OverlayState.Calibrating => Strings.CheckCalibrating,
            OverlayState.Paused => Strings.CheckPaused,
            OverlayState.Outlines => Strings.CheckOutlines,
            OverlayState.VisualsOff => Strings.CheckVisuals,
            OverlayState.ForegroundOnly => Strings.CheckForeground,
            _ => Strings.CheckActive
        };
    }
}
