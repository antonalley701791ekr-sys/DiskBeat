using System.Drawing;

namespace DiskBeat.Explorer;

internal static class VirtualTiles
{
    const int MaxCount = 12;
    const long GiB = 1L << 30;

    public static Layout Add(Layout layout, Preferences p)
    {
        int count = Math.Clamp(p.VirtualDriveCount, 0, MaxCount);
        var area = layout.DriveArea ?? layout.Viewport;
        if (count == 0 || area.IsEmpty)
        {
            return layout;
        }

        var real = layout.Tiles.Where(t => !t.IsVirtual).ToArray();
        var occupied = layout.Occupied.Concat(real.Select(t => t.Item)).Distinct().ToArray();
        var group = real.Where(t => area.Contains(t.Item)).ToArray();
        var reference = group.FirstOrDefault(t => t.Located && t.Method == "UIA") ?? group.FirstOrDefault(t => t.Located);
        var template = reference?.Item ?? group.FirstOrDefault()?.Item ?? new Rectangle(
            layout.Viewport.Left + Scale(14, layout.Dpi),
            layout.Viewport.Top + Scale(14, layout.Dpi),
            Scale(250, layout.Dpi),
            Scale(55, layout.Dpi));
        // Measure the original grid, including the devices that Explorer moved to
        // the end. Only whole, exactly matching masked slots may be reused.
        var grid = occupied.Where(r => area.IntersectsWith(r) && Math.Abs(r.Width - template.Width) <= 1
            && Math.Abs(r.Height - template.Height) <= 1).ToArray();
        int gapX = Gap(grid, true, template.Width, Math.Max(4, Scale(4, layout.Dpi)));
        int gapY = Gap(grid, false, template.Height, Math.Max(4, Scale(4, layout.Dpi)));
        int stepX = template.Width + gapX;
        int stepY = template.Height + gapY;
        int originX = grid.Length == 0 ? template.X : grid.Min(t => t.X);
        int originY = grid.Length == 0 ? template.Y : grid.Min(t => t.Y);
        int columns = Math.Max(1, (area.Right - originX + gapX) / stepX);
        var reusable = p.HideOtherDevices ? layout.DeviceMasks.Where(r => r.Size == template.Size && area.Contains(r)
            && (r.X - originX) % stepX == 0 && (r.Y - originY) % stepY == 0).ToHashSet() : [];
        var blocked = layout.Occupied.Where(r => !reusable.Contains(r)).Concat(real.Select(t => t.Item)).ToArray();
        var added = new List<DriveTile>(count);
        var (icon, title, bar, text) = Parts(template, reference, layout.Dpi);
        decimal freeRatio = (decimal)Math.Clamp(p.VirtualDriveFreePercent, 1, 99) / 100m;
        string label = Strings.VirtualDriveName;
        char next = 'D';

        for (int row = 0; row < 64 && added.Count < count; row++)
        {
            for (int col = 0; col < columns && added.Count < count; col++)
            {
                var item = new Rectangle(originX + col * stepX, originY + row * stepY, template.Width, template.Height);
                if (!area.Contains(item) || blocked.Any(item.IntersectsWith))
                {
                    continue;
                }

                // Display letters are cosmetic. Keep V1:, V2:, ... as stable audio/settings keys.
                while (next <= 'Z' && (layout.AssignedLetters.Contains(next) || real.Any(t => t.Letter[0] == next)))
                {
                    next++;
                }
                string name = next <= 'Z' ? $"{label} ({next++}:)" : $"{label} {added.Count + 1}";
                string key = Preferences.VirtualDriveKey(added.Count);
                long total = p.VirtualSizeGb(key) * GiB;
                long free = (long)decimal.Round(total * freeRatio, 0, MidpointRounding.AwayFromZero);
                string native = Capacity.Space(free, total);
                Rectangle At(Rectangle r) => new(item.X + r.X - template.X, item.Y + r.Y - template.Y, r.Width, r.Height);
                added.Add(new DriveTile(key, name, item, At(bar), At(text), native, false, "虚拟", total, free)
                {
                    Icon = At(icon),
                    Title = At(title)
                });
            }
        }

        return added.Count == 0 ? layout : layout with { Tiles = real.Concat(added).ToArray() };
    }

    // Use the same physical-pixel offsets as Explorer. Only estimate missing UIA properties.
    static (Rectangle Icon, Rectangle Title, Rectangle Bar, Rectangle Text) Parts(Rectangle item, DriveTile? reference, int dpi)
    {
        Rectangle Relative(double x, double y, double w, double h) => new RelativeBox(x, y, w, h).At(item);
        var bar = reference?.Bar ?? Relative(.309, .366, .672, .268);
        var text = reference?.Text ?? Relative(.307, .646, .677, .317);
        var title = reference?.Title ?? default;
        if (title.IsEmpty || !item.Contains(title) || title.Bottom > bar.Top)
        {
            int top = Math.Max(item.Top, bar.Top - 1 - text.Height);
            title = new Rectangle(text.X, top, text.Width, bar.Top - 1 - top);
        }
        var icon = reference?.Icon ?? default;
        if (icon.IsEmpty || !item.Contains(icon) || icon.Right > title.Left)
        {
            int size = Math.Min(Scale(48, dpi), Math.Min(item.Height, title.Left - item.Left));
            int left = Math.Max(item.Left, title.Left - Scale(3, dpi) - size);
            icon = new Rectangle(left, item.Y + (item.Height - size) / 2, size, size);
        }
        return (icon, title, bar, text);
    }

    static int Scale(int value, int dpi) => Math.Max(1, (int)Math.Round(value * dpi / 96d));

    static int Gap(IEnumerable<Rectangle> tiles, bool horizontal, int size, int fallback)
    {
        int[] coordinates = tiles.Select(t => horizontal ? t.X : t.Y).Distinct().OrderBy(x => x).ToArray();
        int gap = coordinates.Zip(coordinates.Skip(1), (a, b) => b - a - size).Where(x => x >= 2).DefaultIfEmpty(fallback).Min();
        return Math.Max(2, gap);
    }
}
