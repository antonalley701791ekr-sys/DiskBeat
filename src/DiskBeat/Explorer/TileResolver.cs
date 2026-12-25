using System.Drawing;
namespace DiskBeat.Explorer;

internal readonly record struct RelativeBox(double X, double Y, double Width, double Height)
{
    public static RelativeBox From(Rectangle item, Rectangle r) => new((double)(r.X - item.X) / item.Width, (double)(r.Y - item.Y) / item.Height, r.Width / (double)item.Width, r.Height / (double)item.Height);
    public Rectangle At(Rectangle item) => new(item.X + (int)Math.Round(X * item.Width), item.Y + (int)Math.Round(Y * item.Height), (int)Math.Round(Width * item.Width), (int)Math.Round(Height * item.Height));
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Valid => X >= .16 && Width > .22 && X + Width <= 1.001 && Y >= .12 && Height >= .045 && Y + Height <= 1.001;
}
internal record Calibration(RelativeBox Bar, RelativeBox Text)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Valid => Bar.Valid && Text.Valid && Bar.Y + Bar.Height <= Text.Y + .001;
    public DriveTile Apply(DriveTile t, string method) => t with { Bar = Bar.At(t.Item), Text = Text.At(t.Item), Method = method };
    public static Calibration From(DriveTile t) => new(RelativeBox.From(t.Item, t.Bar), RelativeBox.From(t.Item, t.Text));
}

internal static class TileResolver
{
    // Caller clears real capacity strips and lets DWM commit before reading a tile.
    [DllImport("dwmapi.dll")] internal static extern int DwmFlush();
    public static Bitmap? Capture(Layout layout, DriveTile t)
    {
        if (layout.Window != Win.GetForegroundWindow() || !layout.Valid || !layout.Viewport.Contains(t.Item))
        {
            return null;
        }

        var r = t.Item;
        if (r.Width is <= 0 or > 4096 || r.Height is <= 0 or > 2048)
        {
            return null;
        }

        foreach (var p in new[] { r.Location, new Point(r.Right - 1, r.Bottom - 1), new Point(r.X + r.Width / 2, r.Y + r.Height / 2) })
        {
            if (Win.GetAncestor(Win.WindowFromPoint(p), 2) != layout.Window)
            {
                return null;
            }
        }

        var b = new Bitmap(r.Width, r.Height);
        try
        {
            using var g = Graphics.FromImage(b);
            g.CopyFromScreen(r.Location, Point.Empty, r.Size);
            if (layout.Window == Win.GetForegroundWindow() && layout.Valid)
            {
                return b;
            }
        }
        catch (System.ComponentModel.Win32Exception) { }
        b.Dispose();
        return null;
    }

    public static Layout Resolve(Layout l, Preferences p, Action hide, Layout? previous)
    {
        bool flushed = false;
        var reference = l.Tiles.FirstOrDefault(t => t.Located);
        for (int i = 0; i < l.Tiles.Length; i++)
        {
            var tile = l.Tiles[i];
            if (p.Calibrations.TryGetValue(tile.Letter, out var manual) && manual.Valid)
            {
                l.Tiles[i] = manual.Apply(tile, "手动");
                continue;
            }
            if (tile.Located)
            {
                continue;
            }
            // The sibling template is used only after checking an actual border.
            if (previous?.View == l.View && previous.Dpi == l.Dpi && previous.Tiles.FirstOrDefault(t => t.Letter == tile.Letter && t.Item == tile.Item && t.Located && t.Method is "像素" or "相对") is { } cached)
            {
                l.Tiles[i] = tile with
                {
                    Bar = cached.Bar,
                    Text = cached.Text,
                    Method = cached.Method
                };
                continue;
            }
            // Never infer a bar from the pixels of an application covering Explorer.
            if (l.Window != Win.GetForegroundWindow())
            {
                continue;
            }
            if (!flushed)
            {
                hide();
                DwmFlush();
                flushed = true;
            }
            using var b = Capture(l, tile);
            if (b == null)
            {
                continue;
            }

            l.Tiles[i] = Find(tile, b, reference);
        }
        return l;
    }

    internal static DriveTile Find(DriveTile tile, Bitmap b, DriveTile? reference = null)
    {
        var item = tile.Item;
        if (reference != null && reference.Item.Size == item.Size)
        {
            var guess = Calibration.From(reference).Apply(tile, "相对");
            var local = guess.Bar;
            local.Offset(-item.X, -item.Y);
            if (HasFrame(b, local))
            {
                return guess;
            }
        }
        // Look for a continuous narrow rectangular frame to the right of the icon.
        for (int y = b.Height / 5; y < b.Height * 2 / 3; y++)
        {
            int mid = b.Width * 2 / 3;
            var color = b.GetPixel(mid, y);
            if (color.ToArgb() == b.GetPixel(mid, y - 1).ToArgb())
            {
                continue;
            }

            int left = mid, right = mid;
            while (left > 0 && b.GetPixel(left - 1, y) == color)
            {
                left--;
            }

            while (right < b.Width - 1 && b.GetPixel(right + 1, y) == color)
            {
                right++;
            }

            if (left < b.Width / 5 || right - left < b.Width * .38)
            {
                continue;
            }

            for (int height = Math.Max(5, b.Height / 9); height <= b.Height * 2 / 5; height++)
            {
                var r = new Rectangle(left, y, right - left + 1, height);
                if (!HasFrame(b, r))
                {
                    continue;
                }

                int end = b.Height - Math.Max(1, b.Height / 28);
                var t = Rectangle.FromLTRB(Math.Max(0, left - 1), r.Bottom + 1, Math.Min(b.Width, right + 2), end);
                if (t.Height < b.Height / 6)
                {
                    continue;
                }

                int ink = 0;
                var bg = b.GetPixel(t.Right - 1, t.Bottom - 1);
                for (int x = t.X; x < t.Right; x += 2)
                {
                    for (int j = t.Y; j < t.Bottom; j += 2)
                    {
                        if (Math.Abs(b.GetPixel(x, j).GetBrightness() - bg.GetBrightness()) > .12)
                        {
                            ink++;
                        }
                    }
                }

                if (ink < 10)
                {
                    continue;
                }

                r.Offset(item.Location);
                t.Offset(item.Location);
                return tile with
                {
                    Bar = r,
                    Text = t,
                    Method = "像素"
                };
            }
        }
        return tile with
        {
            Method = "待校准"
        };
    }

    static bool HasFrame(Bitmap b, Rectangle r)
    {
        if (r.Left < 0 || r.Top < 0 || r.Bottom > b.Height || r.Right > b.Width || r.Height < 4 || r.Width < 8)
        {
            return false;
        }

        var border = b.GetPixel(r.Left, r.Top);
        if (b.GetPixel(r.Left + 2, r.Top + 2) == border)
        {
            return false;
        }

        for (int x = r.Left; x < r.Right; x += 3)
        {
            if (b.GetPixel(x, r.Top) != border || b.GetPixel(x, r.Bottom - 1) != border)
            {
                return false;
            }
        }

        for (int y = r.Top; y < r.Bottom; y++)
        {
            if (b.GetPixel(r.Left, y) != border || b.GetPixel(r.Right - 1, y) != border)
            {
                return false;
            }
        }

        return true;
    }
}
