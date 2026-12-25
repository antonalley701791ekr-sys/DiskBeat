using System.Drawing;

namespace DiskBeat.Overlay;

internal sealed class Layers : IDisposable
{
    readonly Dictionary<string, Layer> windows = new();
    readonly List<Layer> masks = [];
    uint? maskColor;
    long nextSample;
    Layout? last;
    void EnsureLayers(Layout layout, int count)
    {
        if (ReferenceEquals(layout, last) && count == masks.Count)
        {
            return;
        }

        if (last?.Window != layout.Window || last.View != layout.View || last.Dpi != layout.Dpi ||
            count != masks.Count || (count > 0 && !layout.DeviceMasks.AsSpan().SequenceEqual(last.DeviceMasks)))
        {
            Dispose();
            for (int i = 0; i < count; i++)
            {
                var rect = layout.DeviceMasks[i];
                masks.Add(new(rect.Size, layout.Dpi, layout.Window, rect.Location));
            }
        }
        if (last == null || last.Tiles.Length != layout.Tiles.Length ||
            layout.Tiles.Where((tile, i) => tile.Letter != last.Tiles[i].Letter || tile.Item != last.Tiles[i].Item).Any())
        {
            // A change in virtual count or drive membership must never tear down
            // unchanged device masks, even when a virtual drive vacates its slot.
            foreach (var layer in windows.Values.Except(masks))
            {
                layer.Dispose();
            }
            windows.Clear();
            foreach (var t in layout.Tiles)
            {
                // A virtual disk and the mask below it share one opaque window.
                int slot = t.IsVirtual && count > 0 ? Array.IndexOf(layout.DeviceMasks, t.Item) : -1;
                windows[t.Letter] = slot >= 0 ? masks[slot] : new(t.Item.Size, layout.Dpi, layout.Window);
            }
            if (last != null)
            {
                foreach (var unused in masks.Except(windows.Values))
                {
                    unused.Restore();
                }
            }
        }
        last = layout;
    }

    public void Sync(Layout layout, bool hideOtherDevices = false)
    {
        EnsureLayers(layout, hideOtherDevices ? layout.DeviceMasks.Length : 0);
        if (masks.Count > 0 && maskColor == null && Environment.TickCount64 >= nextSample)
        {
            nextSample = Environment.TickCount64 + 150;
            maskColor = SampleGutter(layout);
        }
        foreach (var mask in masks)
        {
            mask.SyncMask(maskColor ?? (uint)SystemColors.Window.ToArgb());
        }
    }

    // Sample the gap beside an item, not its selection highlight or a foreground app.
    static uint? SampleGutter(Layout layout)
    {
        foreach (var rect in layout.DeviceMasks)
        {
            var sample = new Point(rect.Left - 2, rect.Top + rect.Height / 2);
            if (!layout.Viewport.Contains(sample) || Win.WindowFromPoint(sample) != layout.View)
            {
                continue;
            }
            try
            {
                using var pixel = new Bitmap(1, 1);
                using (var g = Graphics.FromImage(pixel))
                {
                    g.CopyFromScreen(sample, Point.Empty, pixel.Size, CopyPixelOperation.SourceCopy);
                }
                return (uint)pixel.GetPixel(0, 0).ToArgb() | 0xff000000;
            }
            catch (System.ComponentModel.Win32Exception) { }
        }
        return null;
    }

    public Layer this[DriveTile t] => windows[t.Letter];
    // Owned popup windows do not follow an Explorer move automatically. Keep
    // the already-rendered band over the native bars until the new layout is read.
    public void Translate(int dx, int dy)
    {
        if (dx == 0 && dy == 0)
        {
            return;
        }

        const uint moveNoActivate = 0x215; // NOSIZE | NOZORDER | NOACTIVATE | NOOWNERZORDER
        foreach (var layer in windows.Values.Concat(masks).Distinct())
        {
            if (!Win.IsWindowVisible(layer.Handle))
            {
                continue;
            }

            var bounds = Win.Bounds(layer.Handle);
            Win.SetWindowPos(layer.Handle, 0, bounds.X + dx, bounds.Y + dy, 0, 0, moveNoActivate);
        }
    }

    public void Restack()
    {
        if (last == null)
        {
            return;
        }
        // An activated app can be inserted between Explorer and its popups.
        // Lower all affected surfaces together, never one visible tile at a time.
        nint owner = last.Window;
        var pending = masks.Concat(windows.Values).Select(l => l.Handle)
            .Where(h => Win.IsWindowVisible(h) && Win.Owner(h) == owner).ToHashSet();
        nint above = Win.WindowAbove(owner);
        while (pending.Count > 0 && above != 0 && (pending.Remove(above) || !Win.IsWindowVisible(above)))
        {
            above = Win.WindowAbove(above);
        }
        if (pending.Count == 0 || above == 0)
        {
            return;
        }
        const uint orderOnly = 0x213; // NOOWNERZORDER | NOACTIVATE | NOMOVE | NOSIZE
        nint batch = Win.BeginDeferWindowPos(pending.Count);
        foreach (nint handle in pending)
        {
            if (batch == 0)
            {
                return; // The periodic order check will retry without blanking any tile.
            }
            batch = Win.DeferWindowPos(batch, handle, above, 0, 0, 0, 0, orderOnly);
        }
        if (batch != 0)
        {
            Win.EndDeferWindowPos(batch);
        }
    }

    public void HideRealDrives()
    {
        if (last == null)
        {
            return;
        }
        foreach (var t in last.Tiles)
        {
            if (!t.IsVirtual)
            {
                this[t].Hide();
            }
        }
    }

    public void ShowStatic(Preferences preferences)
    {
        if (last == null)
        {
            return;
        }
        foreach (var t in last.Tiles)
        {
            if (t.IsVirtual && last.Viewport.Contains(t.Item))
            {
                this[t].Draw(t, default, preferences, original: true);
            }
            else
            {
                this[t].Restore();
            }
        }
    }

    public void Hide()
    {
        foreach (var layer in windows.Values)
        {
            layer.Hide();
        }
        foreach (var mask in masks)
        {
            mask.Hide();
        }
    }

    public void Dispose()
    {
        foreach (var layer in windows.Values.Union(masks))
        {
            layer.Dispose();
        }

        windows.Clear();
        masks.Clear();
        maskColor = null;
        nextSample = 0;
        last = null;
    }
}
