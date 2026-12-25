using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Box = System.Drawing.Rectangle;
using Shape = System.Windows.Shapes.Rectangle;
namespace DiskBeat.UI;

internal sealed record CalibrationImage(DriveTile Tile, BitmapSource Image)
{
    public static BitmapSource Freeze(System.Drawing.Bitmap bitmap)
    {
        using var stream = new MemoryStream();
        bitmap.Save(stream, System.Drawing.Imaging.ImageFormat.Png);
        stream.Position = 0;
        var frame = BitmapFrame.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        frame.Freeze();
        return frame;
    }
}
internal sealed class CalibrationWindow : Window
{
    readonly ComboBox drives = new() { MinWidth = 152 };
    readonly TextBlock heading = new() { FontSize = 21, FontWeight = FontWeights.SemiBold };
    readonly TextBlock hint = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 18) };
    readonly RadioButton bar = new() { IsChecked = true };
    readonly RadioButton text = new();
    readonly Canvas canvas = new() { Background = Brushes.White, ClipToBounds = true, Cursor = System.Windows.Input.Cursors.Cross };
    readonly TextBlock info = new() { Foreground = Brushes.SlateGray, TextWrapping = TextWrapping.Wrap };
    readonly Button reset = new();
    readonly Button cancel = new() { IsCancel = true };
    readonly Button apply = new() { IsDefault = true };
    readonly IReadOnlyList<CalibrationImage> choices;
    Point? origin;
    DriveTile Tile => choices[drives.SelectedIndex].Tile;
    Box a, b;
    double scale;
    public CalibrationWindow(IReadOnlyList<CalibrationImage> images, Action<string, Calibration?> save)
    {
        choices = images;
        SizeToContent = SizeToContent.WidthAndHeight;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = new FontFamily("Microsoft YaHei UI");
        FontSize = 13;
        Background = Brushes.White;
        var root = new StackPanel { Margin = new Thickness(24), Width = Math.Min(740, SystemParameters.WorkArea.Width - 100) };
        Content = root;
        root.Children.Add(heading);
        root.Children.Add(hint);
        var header = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
        root.Children.Add(header);
        foreach (var item in images)
        {
            drives.Items.Add(item.Tile.Name);
        }

        header.Children.Add(drives);
        foreach (var r in new[] { bar, text })
        {
            r.Margin = new Thickness(18, 4, 0, 0);
            header.Children.Add(r);
        }
        root.Children.Add(new Border { BorderThickness = new Thickness(1), BorderBrush = Brushes.LightGray, Child = canvas });
        info.Margin = new Thickness(0, 14, 0, 18);
        root.Children.Add(info);
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        root.Children.Add(row);
        foreach (var btn in new[] { reset, cancel, apply })
        {
            btn.Margin = new Thickness(8, 0, 0, 0);
            btn.Padding = new Thickness(14, 5, 14, 5);
            row.Children.Add(btn);
        }
        cancel.Click += (_, _) => Close();
        reset.Click += (_, _) => { save(Tile.Letter, null); Close(); };
        apply.Click += (_, _) => { save(Tile.Letter, Selection()); Close(); };
        drives.SelectionChanged += (_, _) => LoadImage();
        canvas.MouseLeftButtonDown += (_, e) => { origin = e.GetPosition(canvas); canvas.CaptureMouse(); };
        canvas.MouseMove += (_, e) => { if (origin.HasValue) { Drag(e.GetPosition(canvas)); } };
        canvas.MouseLeftButtonUp += (_, e) =>
        {
            if (!origin.HasValue)
            {
                return;
            }

            Drag(e.GetPosition(canvas));
            canvas.ReleaseMouseCapture();
            origin = null;
            if (bar.IsChecked == true)
            {
                text.IsChecked = true;
            }
        };
        canvas.LostMouseCapture += (_, _) => origin = null;
        RefreshLanguage();
        drives.SelectedIndex = 0;
    }

    public void RefreshLanguage()
    {
        Title = "DiskBeat · " + Strings.ManualCalibration;
        heading.Text = Strings.CalibrationHeading;
        hint.Text = Strings.CalibrationHint;
        bar.Content = Strings.BarBox;
        text.Content = Strings.TextBox;
        reset.Content = Strings.AutoPosition;
        cancel.Content = Strings.Cancel;
        apply.Content = Strings.SaveCalibration;
        if (drives.SelectedIndex >= 0)
        {
            Refresh();
        }
    }

    void LoadImage()
    {
        scale = (((StackPanel)Content).Width - 2) / Tile.Item.Width;
        canvas.Width = Tile.Item.Width * scale;
        canvas.Height = Tile.Item.Height * scale;
        canvas.Children.Clear();
        var image = new Image { Source = choices[drives.SelectedIndex].Image, Width = canvas.Width, Height = canvas.Height, Stretch = Stretch.Fill, IsHitTestVisible = false };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.NearestNeighbor);
        canvas.Children.Add(image);
        a = Tile.Bar;
        b = Tile.Text;
        bar.IsChecked = true;
        Refresh();
    }

    void Drag(Point point)
    {
        if (origin is not { } o)
        {
            return;
        }

        int X(double x) => Tile.Item.Left + Math.Clamp((int)Math.Round(x / scale), 0, Tile.Item.Width);
        int Y(double y) => Tile.Item.Top + Math.Clamp((int)Math.Round(y / scale), 0, Tile.Item.Height);
        var rect = Box.FromLTRB(X(Math.Min(o.X, point.X)), Y(Math.Min(o.Y, point.Y)), X(Math.Max(o.X, point.X)), Y(Math.Max(o.Y, point.Y)));
        if (bar.IsChecked == true)
        {
            a = rect;
        }
        else
        {
            b = rect;
        }

        Refresh();
    }

    Calibration Selection() => new(RelativeBox.From(Tile.Item, a), RelativeBox.From(Tile.Item, b));
    void Refresh()
    {
        while (canvas.Children.Count > 1)
        {
            canvas.Children.RemoveAt(1);
        }

        Mark(a, Brushes.MediumSeaGreen);
        Mark(b, Brushes.Gold);
        apply.IsEnabled = Selection().Valid && a.Bottom <= b.Top;
        info.Text = apply.IsEnabled
            ? string.Format(Strings.SelectedBounds, a.Width, a.Height, b.Width, b.Height, Tile.Letter)
            : Strings.InvalidBounds;
    }

    void Mark(Box r, Brush brush)
    {
        if (r.Width < 1 || r.Height < 1)
        {
            return;
        }

        var mark = new Shape { Stroke = brush, StrokeThickness = 2, Width = r.Width * scale, Height = r.Height * scale, IsHitTestVisible = false };
        Canvas.SetLeft(mark, (r.X - Tile.Item.X) * scale);
        Canvas.SetTop(mark, (r.Y - Tile.Item.Y) * scale);
        canvas.Children.Add(mark);
    }
}
