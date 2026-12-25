using System.Drawing;
using System.Globalization;
namespace DiskBeat.Overlay;

internal sealed unsafe partial class Layer
{
    uint background = 0xffffffff, foreground = 0xff6d6d6d, edge = 0xffbcbcbc, slot = 0xffe6e6e6;
    string? source;
    string suffix = "", normal = "";
    bool sampled;
    (string Name, Rectangle Icon, Rectangle Title, Rectangle Bar, Rectangle Text)? virtualChrome;
    int suffixX, textHeight, nativeAnchor, suffixWidth;
    static uint ColorCode(string code, uint fallback) => code.Length == 7 && uint.TryParse(code.AsSpan(1), NumberStyles.HexNumber, null, out uint rgb) ? 0xff000000 | rgb : fallback;
    static uint Blend(uint a, uint b, double f)
    {
        f = Math.Clamp(f, 0, 1);
        uint Channel(int shift) => (uint)Math.Round(((a >> shift) & 255) * (1 - f) + ((b >> shift) & 255) * f) << shift;
        return 0xff000000 | Channel(16) | Channel(8) | Channel(0);
    }
    void SampleVirtual(DriveTile t)
    {
        // An idle tile can first appear in the background. Sample the gutter
        // when Explorer returns to the foreground, never our own cached pixels.
        var sample = new Point(t.Item.Left - 2, t.Item.Top + t.Item.Height / 2);
        if (sampled || explorer != Win.GetForegroundWindow() || Win.GetAncestor(Win.WindowFromPoint(sample), 2) != explorer)
        {
            return;
        }

        try
        {
            using var b = new Bitmap(1, 1);
            using (var g = Graphics.FromImage(b))
            {
                g.CopyFromScreen(sample, Point.Empty, b.Size, CopyPixelOperation.SourceCopy);
            }

            SetVirtualBackground((uint)b.GetPixel(0, 0).ToArgb());
        }
        catch (System.ComponentModel.Win32Exception) { }
        sampled = true;
    }

    void SetVirtualBackground(uint color)
    {
        background = color;
        virtualChrome = null;
        idleTile = null;
        bool dark = (color & 0xff0000) < 0x800000;
        foreground = dark ? 0xffc8c8c8 : 0xff6d6d6d;
        edge = dark ? 0xff8a8a8a : 0xffbcbcbc;
        slot = dark ? 0xff343434 : 0xffe6e6e6;
    }

    void DrawVirtualChrome(DriveTile t)
    {
        var icon = Local(t, t.Icon);
        var title = Local(t, t.Title);
        var chrome = (t.Name, icon, title, Local(t, t.Bar), Local(t, t.Text));
        if (virtualChrome == chrome)
        {
            return;
        }

        // The virtual tile covers either empty space or a masked device.
        // Keep the static pixels in this layer's DIB between animation frames.
        Fill(0, 0, width, height, background);
        int size = Math.Min(icon.Width, icon.Height);
        if (size > 0)
        {
            using var drive = SystemIcons.GetStockIcon(StockIconId.DriveFixed, size) ?? SystemIcons.GetStockIcon(StockIconId.DriveFixed);
            Win.DrawIconEx(dc, icon.X, icon.Y, drive.Handle, size, size, 0, 0, 3); // DI_NORMAL
        }
        // Explorer aligns the name to the top of System.ItemNameDisplay, not to the bar.
        var rect = new Win.Rect { L = title.Left + TextInset, T = title.Top, R = title.Right, B = title.Bottom };
        Win.SetTextColor(dc, (background & 0xff0000) < 0x800000 ? 0xffffffu : 0u);
        const uint singleLine = 0x20, noPrefix = 0x800, endEllipsis = 0x8000;
        Win.DrawText(dc, t.Name, t.Name.Length, ref rect, singleLine | noPrefix | endEllipsis);
        // GDI text clears the alpha channel. UpdateLayeredWindow would drop all those glyphs.
        Opaque(new Rectangle(0, 0, width, height));
        virtualChrome = chrome;
    }

    // Sample just the native strips before the first draw, never a desktop frame.
    void Sample(DriveTile t)
    {
        if (sampled || visible || !t.Located || explorer != Win.GetForegroundWindow())
        {
            return;
        }

        try
        {
            var r = Rectangle.Union(t.Bar, t.Text);
            if (Win.GetAncestor(Win.WindowFromPoint(r.Location), 2) != explorer ||
                Win.GetAncestor(Win.WindowFromPoint(new Point(r.Right - 1, r.Bottom - 1)), 2) != explorer)
            {
                return;
            }

            using var b = new Bitmap(r.Width, r.Height);
            using (var g = Graphics.FromImage(b))
            {
                g.CopyFromScreen(r.Location, Point.Empty, r.Size, CopyPixelOperation.SourceCopy);
            }

            Color bg = b.GetPixel(b.Width - 2, b.Height - 2);
            if (Math.Abs(bg.R - bg.B) > 16)
            {
                return;
            }

            sampled = true;
            background = (uint)bg.ToArgb();
            bool dark = bg.R < 128;
            foreground = dark ? 0xffc8c8c8 : 0xff6d6d6d;
            int contrast = 0;
            for (int x = 2; x < t.Text.Width - 2; x += 2)
            {
                for (int y = t.Text.Top - r.Top; y < r.Height; y += 2)
                {
                    var ink = b.GetPixel(t.Text.Left - r.Left + x, y);
                    int diff = Math.Abs(ink.R - bg.R);
                    if (ink.R == ink.B && ink.R == ink.G && diff > contrast && diff > 40)
                    {
                        foreground = (uint)ink.ToArgb();
                        contrast = diff;
                    }
                }
            }

            Color border = b.GetPixel(t.Bar.Left - r.Left, 0), empty = b.GetPixel(t.Bar.Right - r.Left - 2, t.Bar.Height / 2);
            if (Math.Abs(border.R - border.B) < 8 && border.ToArgb() != bg.ToArgb())
            {
                edge = (uint)border.ToArgb();
            }

            if (Math.Abs(empty.R - empty.B) < 8 && empty.ToArgb() != bg.ToArgb())
            {
                slot = (uint)empty.ToArgb();
            }
        }
        catch (System.ComponentModel.Win32Exception) { }
    }

    public void Draw(DriveTile t, Visual state, Preferences p, bool original = false)
    {
        bool idle = state.Presence <= 0 || (!p.AnimateBar && !p.AnimateText);
        if (!t.Located || t.Selected || (idle && !t.IsVirtual))
        {
            Restore();
            return;
        }
        // Explorer has no native pixels to restore for a virtual drive. Keep its
        // configured capacity visible without re-rasterizing every idle tick.
        bool showStatic = t.IsVirtual && (idle || original);
        if (t.IsVirtual && !maskPosition.HasValue)
        {
            SampleVirtual(t);
        }
        else if (!t.IsVirtual)
        {
            Sample(t);
        }
        if (showStatic && visible && idleTile == t)
        {
            CheckOrder();
            return;
        }
        blank = false;
        idleTile = showStatic ? t : null;
        if (Compose(t, state, p, original).IsEmpty)
        {
            Restore();
            return;
        }
        Present(t.Item.Location);
    }

    int TextInset => (int)Math.Round(2 * dpi / 96d);

    // Rasterize into the layer's reusable DIB, independent of screen sampling and presentation.
    internal ReadOnlySpan<uint> Compose(DriveTile t, Visual state, Preferences p, bool original = false)
    {
        if (t.IsVirtual)
        {
            original |= state.Presence <= 0 || (!p.AnimateBar && !p.AnimateText);
            DrawVirtualChrome(t);
        }
        else
        {
            virtualChrome = null;
            Pixels.Clear();
        }
        if (source != t.NativeText)
        {
            source = t.NativeText;
            (normal, suffix) = Capacity.Parts(t);
            textHeight = Measure("Aa").Height;
            suffixWidth = Measure(suffix).Width;
            nativeAnchor = Measure(normal).Width + Measure(" ").Width;
            int room = t.Text.Width - suffixWidth - 4;
            suffixX = Math.Min(room, new[] { "000 GB", "00.0 GB", "0.00 MB", "000 KB", Capacity.Format(999, nativeUnits: !t.IsVirtual) }.Max(s => Measure(s).Width) + Measure(" ").Width);
        }
        var blue = ColorCode(p.Blue, 0xff26a0da);
        var red = ColorCode(p.Red, 0xffda2626);
        var tint = Blend(blue, red, p.ColorChange ? state.Red : 0);
        if (state.Presence < 1)
        {
            tint = Blend(t.Used >= .90 ? 0xffda2626 : 0xff26a0da, tint, state.Presence);
        }

        if (p.AnimateBar || t.IsVirtual)
        {
            var r = Local(t, t.Bar);
            bool animate = p.AnimateBar && !original;
            double used = animate ? state.Used(t.Total) : t.Used;
            uint fill = animate ? tint : t.Used >= .90 ? 0xffda2626 : 0xff26a0da;
            Fill(r.X, r.Y, r.Width, r.Height, edge);
            Fill(r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2, slot);
            Fill(r.X + 1, r.Y + 1, (int)Math.Round((r.Width - 2) * used), r.Height - 2, fill);
        }
        if (p.AnimateText || t.IsVirtual)
        {
            original |= !p.AnimateText;
            var r = Local(t, t.Text);
            string value = original ? normal : Capacity.Format(state.Free, p.AutoUnits, nativeUnits: !t.IsVirtual);
            int x = r.X + TextInset, y = r.Y + (r.Height - textHeight) / 2;
            int numberWidth = Measure(value).Width;
            int anchor = original ? nativeAnchor : Math.Max((int)Math.Round(nativeAnchor + (suffixX - nativeAnchor) * state.Presence), numberWidth + 1);
            if (x + anchor + suffixWidth > r.Right || textHeight > r.Height + 2)
            {
                if (!t.IsVirtual)
                {
                    return [];
                }
                // Even a narrow tile must not disappear when a value gets wider.
                Fill(r.X, r.Y, r.Width, r.Height, background);
                var bounds = new Win.Rect { L = x, T = r.Top, R = r.Right, B = r.Bottom };
                string text = value + " " + suffix;
                Win.SetTextColor(dc, foreground & 0xffffff);
                Win.DrawText(dc, text, text.Length, ref bounds, 0x8824); // single line, centered vertically, end ellipsis
                Opaque(r);
                return Pixels;
            }
            Fill(r.X, r.Y, r.Width, r.Height, background);
            Write(value, x, y, p.ColorNumbers && !original ? Blend(foreground, tint, state.Presence) : foreground);
            Write(suffix, x + anchor, y, foreground);
            Opaque(r);
        }
        return Pixels;
    }
}
