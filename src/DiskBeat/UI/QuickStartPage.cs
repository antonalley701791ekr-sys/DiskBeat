using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DiskBeat.UI;

// This demo has its own analyzer and frame. It must never replace the audio sent
// to Explorer, enable a theme, unpause the overlay, or require an audio endpoint.
internal sealed class QuickStartPage : StackPanel
{
    readonly Preferences preferences;
    readonly SignalTest demo = new();
    readonly AudioFrame frame = new();
    readonly BandPreview preview = new();
    readonly Button play = new()
    {
        Name = "Rehearse", Content = Strings.BandTestStart, Margin = new Thickness(6, 0, 0, 0),
        Background = new SolidColorBrush(Color.FromRgb(215, 235, 252)),
        Foreground = new SolidColorBrush(Color.FromRgb(7, 76, 130)), FontWeight = FontWeights.SemiBold
    };
    readonly TextBlock hint = Note(Strings.QuickDemoHint);
    readonly ScaleTransform progress = new(0, 1);
    long start;

    public QuickStartPage(Preferences preferences, Action changed, Action recheck, Action<SettingsPage> navigate)
    {
        this.preferences = preferences;
        var header = new DockPanel();
        DockPanel.SetDock(play, Dock.Right);
        play.Click += (_, _) =>
        {
            if (demo.IsRehearsal) { Stop(); }
            else
            {
                start = demo.Start(rehearsal: true);
                play.Content = Strings.BandTestStop;
                Update(start);
            }
        };
        header.Children.Add(play);
        header.Children.Add(new TextBlock
        {
            Text = Strings.QuickPreview, FontSize = 16, FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap
        });
        Children.Add(header);
        Children.Add(preview);
        hint.Name = "RehearsalHint";
        Children.Add(hint);
        Children.Add(new Border
        {
            Margin = new Thickness(0, 10, 0, 8), Height = 2, Background = new SolidColorBrush(Color.FromRgb(225, 233, 241)),
            Child = new Border { Background = Brushes.SteelBlue, RenderTransform = progress }
        });

        var theme = new ComboBox
        {
            Name = "Theme", ItemsSource = new[] { Strings.WindowsTheme, Strings.DiskBand },
            SelectedIndex = preferences.DiskBand ? 1 : 0
        };
        theme.SelectionChanged += (_, _) =>
        {
            if (theme.SelectedIndex < 0) { return; }
            preferences.DiskBand = theme.SelectedIndex == 1;
            changed();
        };
        Children.Add(SettingsWindow.PairRow(Strings.DriveTheme, theme, 190));
        Children.Add(Note(Strings.QuickListen));
        var tiles = new CheckBox
        {
            Name = "AutoTiles", IsChecked = preferences.AutoTiles, Margin = new Thickness(0, 8, 0, 0),
            VerticalContentAlignment = VerticalAlignment.Center, Content = Strings.AutoTiles
        };
        tiles.Click += (_, _) =>
        {
            preferences.AutoTiles = tiles.IsChecked == true;
            recheck();
            changed();
        };
        Children.Add(tiles);
        var links = new WrapPanel { Margin = new Thickness(0, 10, 0, 1) };
        foreach (var (text, page) in new[] { (Strings.QuickCustomize, SettingsPage.Appearance),
            (Strings.QuickVirtual, SettingsPage.Drives), (Strings.QuickCheck, SettingsPage.Diagnostics) })
        {
            var button = new Button { Name = page.ToString(), Content = text };
            button.Click += (_, _) => navigate(page);
            links.Children.Add(button);
        }
        Children.Add(links);
        Children.Add(Note(Strings.QuickTray));
        preview.Update(frame, preferences, Environment.TickCount64);
    }

    static TextBlock Note(string text) => new()
    {
        Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 12,
        Foreground = new SolidColorBrush(Color.FromRgb(82, 104, 131))
    };

    public void Stop()
    {
        demo.Stop();
        frame.LastSound = 0;
        play.Content = Strings.BandTestStart;
        hint.Text = Strings.QuickDemoHint;
        progress.ScaleX = 0;
        preview.Update(frame, preferences, Environment.TickCount64);
    }

    // Use the existing composition clock only while the test is running. There is
    // no timer or event subscription keeping a closed page or a hidden demo alive.
    public bool Update(long now)
    {
        if (!demo.IsRehearsal) { return false; }
        if (!demo.Read(frame, now))
        {
            Stop();
            return false;
        }
        hint.Text = Labels.RehearsalHint(demo.Stage);
        progress.ScaleX = Math.Clamp((now - start) / (double)SignalTest.DurationMs, 0, 1);
        preview.Update(frame, preferences, now, rehearsal: true);
        return true;
    }
}
