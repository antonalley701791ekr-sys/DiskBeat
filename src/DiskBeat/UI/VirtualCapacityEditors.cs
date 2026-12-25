using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DiskBeat.UI;

internal sealed class VirtualCapacityEditors : StackPanel
{
    readonly Preferences preferences;
    readonly Func<Layout?> layout;
    readonly Action changed;
    Action? refresh;

    public VirtualCapacityEditors(Preferences preferences, Func<Layout?> layout, Action changed)
    {
        this.preferences = preferences;
        this.layout = layout;
        this.changed = changed;
        Rebuild();
    }

    public void Rebuild()
    {
        refresh = null;
        Children.Clear();
        AddEditor(Strings.DriveSize, null);
        var tiles = layout()?.Tiles;
        for (int i = 0; i < preferences.VirtualDriveCount; i++)
        {
            string key = Preferences.VirtualDriveKey(i);
            string? name = tiles?.FirstOrDefault(t => t.Letter == key)?.Name;
            AddEditor($"{i + 1} · {name ?? Strings.VirtualDriveName}", key);
        }
    }

    void AddEditor(string label, string? key)
    {
        long Size() => key == null ? preferences.VirtualDriveSizeGb : preferences.VirtualSizeGb(key);
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        var box = new TextBox
        {
            Text = Size().ToString(), Width = 88, Padding = new Thickness(6, 4, 6, 4),
            HorizontalContentAlignment = HorizontalAlignment.Right, ToolTip = Strings.SizeHint
        };
        System.Windows.Automation.AutomationProperties.SetName(box, label + " (GB)");
        row.Children.Add(box);
        row.Children.Add(new TextBlock { Text = "GB", Margin = new Thickness(8, 0, 18, 0), VerticalAlignment = VerticalAlignment.Center });
        if (key != null)
        {
            var reset = new Button { Content = Strings.UseDefault, Margin = new Thickness(0) };
            void Refresh()
            {
                reset.IsEnabled = preferences.Drives.GetValueOrDefault(key)?.VirtualSizeGb != null;
                box.Text = Size().ToString();
            }
            Refresh();
            refresh += Refresh;
            reset.Click += (_, _) =>
            {
                preferences.Drive(key).VirtualSizeGb = null;
                Refresh();
                changed();
            };
            row.Children.Add(reset);
        }

        // Commit a complete number, never intermediate digits or an invalid paste.
        bool Valid(out long gb) => long.TryParse(box.Text, out gb) && gb is >= 1 and <= Preferences.MaxVirtualSizeGb;
        void Commit()
        {
            if (Valid(out long gb) && gb != Size())
            {
                if (key == null)
                {
                    preferences.VirtualDriveSizeGb = gb;
                }
                else
                {
                    preferences.Drive(key).VirtualSizeGb = gb;
                }
                refresh?.Invoke();
                changed();
            }
            box.Text = Size().ToString();
        }
        box.GotKeyboardFocus += (_, _) => box.SelectAll();
        box.TextChanged += (_, _) => box.Foreground = Valid(out _) ? SystemColors.WindowTextBrush : Brushes.Firebrick;
        box.LostKeyboardFocus += (_, _) => Commit();
        box.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                Commit();
                box.SelectAll();
                e.Handled = true;
            }
        };
        Children.Add(SettingsWindow.PairRow(label, row, 265));
    }
}
