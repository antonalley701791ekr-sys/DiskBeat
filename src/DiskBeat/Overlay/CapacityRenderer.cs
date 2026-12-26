using System.Drawing;
using System.Globalization;
namespace DiskBeat.Overlay;

internal sealed unsafe partial class Layer
{
    uint background = 0xffffffff, foreground = 0xff6d6d6d, edge = 0xffbcbcbc, slot = 0xffe6e6e6;
    string? source;
    string suffix = "", normal = "";
    bool sampled;
    (string Name, Rectangle Icon, Rectangle Title, Rectangle Bar, Rectangle Text, bool Themed)? virtualChrome;
    InstrumentIcon? instrumentIcon;
    int suffixX, textHeight, nativeAnchor, suffixWidth;
    static uint ColorCode(string code, uint fallback) => code.Length == 7 && uint.TryParse(code.AsSpan(1), NumberStyles.HexNumber, null, out uint rgb) ? 0xff000000 | rgb : fallback;
    internal static uint Blend(uint a, uint b, double f)
    {
        f = Math.Clamp(f, 0, 1);
        uint Channel(int shift) => (uint)Math.Round(((a >> shift) & 255) * (1 - f) + ((b >> shift) & 255) * f) << shift;
        return 0xff000000 | Channel(16) | Channel(8) | Channel(0);
    }
    void SampleGutter(DriveTile t)
    {
        // Tiles may first appear behind Settings. When Explorer comes forward,
        // sample outside the tile rather than reading back our own icon or label.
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

            SetBackground((uint)b.GetPixel(0, 0).ToArgb());
        }
        catch (System.ComponentModel.Win32Exception) { }
        sampled = true;
    }

    void SetBackground(uint color)
    {
        background = color;
        virtualChrome = null;
        idleTile = null;
        bool dark = (color & 0xff0000) < 0x800000;
        foreground = dark ? 0xffc8c8c8 : 0xff6d6d6d;
        edge = dark ? 0xff8a8a8a : 0xffbcbcbc;
        slot = dark ? 0xff343434 : 0xffe6e6e6;
    }

    void DrawVirtualChrome(DriveTile t, bool themed, string displayName)
    {
        var icon = Local(t, t.Icon);
        var title = Local(t, t.Title);
        var chrome = (displayName, icon, title, Local(t, t.Bar), Local(t, t.Text), themed);
        if (virtualChrome == chrome)
        {
            return;
        }

        // The virtual tile covers either empty space or a masked device.
        // Keep the static pixels in this layer's DIB between animation frames.
        Fill(0, 0, width, height, background);
        int size = Math.Min(icon.Width, icon.Height);
        if (!themed && size > 0)
        {
            using var drive = SystemIcons.GetStockIcon(StockIconId.DriveFixed, size) ?? SystemIcons.GetStockIcon(StockIconId.DriveFixed);
            Win.DrawIconEx(dc, icon.X, icon.Y, drive.Handle, size, size, 0, 0, 3); // DI_NORMAL
        }
        DrawTitle(title, displayName);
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
            SetBackground((uint)bg.ToArgb());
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

    public void Draw(DriveTile t, Visual state, Preferences p, bool original = false, bool useScreen = true)
    {
        original |= !state.Visible(p);
        if (!t.Located || t.Selected || (original && !t.IsVirtual))
        {
            Restore();
            return;
        }
        // Reuse the resting pixels until capacity, geometry, language or styling changes.
        bool resting = state.AtRest && !original;
        bool showStatic = resting || original;
        var kind = resting ? state.Music.Kind : Instrument.Auto;
        var key = (t, kind, resting && p.ShowInstrumentNames ? InstrumentTitle(t, kind) : null,
            resting && p.AnimateBar, resting && p.ColorChange && state.Red > 0 ? p.Red : null);
        if (useScreen && !mask && (t.IsVirtual || visible))
        {
            SampleGutter(t);
        }
        else if (useScreen && !t.IsVirtual)
        {
            Sample(t);
        }
        if (showStatic && visible && idleTile == key)
        {
            return;
        }
        blank = false;
        idleTile = showStatic ? key : null;
        if (Compose(t, state, p, original).IsEmpty)
        {
            Restore();
            return;
        }
        Present();
    }

    int TextInset => (int)Math.Round(2 * dpi / 96d);

    // Do not guess over a name, calibrated strip or another shell item. Some
    // versions of Explorer expose the text columns but no separate Image child.
    Rectangle IconBox(DriveTile t)
    {
        var r = t.Icon;
        int left = Math.Min(t.Bar.Left, t.Text.Left);
        if (!t.Title.IsEmpty)
        {
            left = Math.Min(left, t.Title.Left);
        }
        if (r.IsEmpty)
        {
            int side = Math.Min(dpi / 2, Math.Min(height, left - t.Item.Left));
            if (side < dpi / 3 || left - t.Item.Left > dpi)
            {
                return default;
            }
            int x = Math.Max(t.Item.Left, left - dpi / 32 - side);
            r = new(x, t.Item.Top + (height - side) / 2, side, side);
        }
        return t.Item.Contains(r) && r.Right <= left && Math.Min(r.Width, r.Height) >= 12 &&
            Math.Max(r.Width, r.Height) <= 192 ? Local(t, r) : default;
    }

    void PaintInstrument(Rectangle r, Performance music)
    {
        int size = Math.Min(r.Width, r.Height);
        var icon = (instrumentIcon ??= new()).Frame(music, size, background);
        Fill(r.X, r.Y, r.Width, r.Height, background);
        int start = (r.Y + (r.Height - size) / 2) * width + r.X + (r.Width - size) / 2;
        for (int y = 0; y < size; y++)
        {
            icon.Slice(y * size, size).CopyTo(Pixels.Slice(start + y * width, size));
        }
    }

    // Rasterize into the layer's reusable DIB, independent of screen sampling and presentation.
    internal ReadOnlySpan<uint> Compose(DriveTile t, Visual state, Preferences p, bool original = false)
    {
        original |= t.Selected || !state.Visible(p);
        if (original && !t.IsVirtual)
        {
            Pixels.Clear();
            return Pixels;
        }
        bool themed = p.DiskBand && !original && state.Music.Kind != Instrument.Auto;
        var icon = themed ? IconBox(t) : default;
        string? alias = themed && p.ShowInstrumentNames ? InstrumentTitle(t, state.Music.Kind) : null;
        if (t.IsVirtual)
        {
            DrawVirtualChrome(t, !icon.IsEmpty, alias ?? t.Name);
        }
        else
        {
            virtualChrome = null;
            Pixels.Clear();
            if (alias != null)
            {
                var title = Local(t, t.Title);
                Fill(title.X, title.Y, title.Width, title.Height, background);
                DrawTitle(title, alias);
                Opaque(title);
            }
        }
        if (!icon.IsEmpty)
        {
            PaintInstrument(icon, state.Music);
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
        var blue = themed ? InstrumentBar.Accent(state.Music.Kind) : ColorCode(p.Blue, 0xff26a0da);
        var red = ColorCode(p.Red, 0xffda2626);
        var tint = Blend(blue, red, p.ColorChange ? state.Red : 0);
        if (state.Presence < 1 && !(themed && p.StaticBand))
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
            int filled = (int)Math.Round((r.Width - 2) * used);
            if (animate && themed)
            {
                InstrumentBar.Paint(Pixels[((r.Y + 1) * width + r.X + 1)..], width, filled, r.Height - 2, fill, state.Music);
            }
            else
            {
                Fill(r.X + 1, r.Y + 1, filled, r.Height - 2, fill);
            }
        }
        // At rest uncover Explorer's own capacity string. Virtual tiles have no native
        // text underneath, so redraw their configured value rather than the last frame.
        if (t.IsVirtual || (p.AnimateText && !state.AtRest))
        {
            original |= !p.AnimateText || state.AtRest;
            var r = Local(t, t.Text);
            string value = original ? normal : Capacity.Format(state.Free, p.AutoUnits, nativeUnits: !t.IsVirtual);
            int x = r.X + TextInset, y = r.Y + (r.Height - textHeight) / 2;
            int numberWidth = Measure(value).Width;
            int anchor = original ? nativeAnchor : Math.Max((int)Math.Round(nativeAnchor + (suffixX - nativeAnchor) * state.Presence), numberWidth + 1);
            if (x + anchor + suffixWidth > r.Right || textHeight > r.Height + 2)
            {
                if (!t.IsVirtual)
                {
                    if (icon.IsEmpty && alias == null)
                    {
                        return [];
                    }
                    // Keep the native bar and number together without losing safe artwork.
                    var bar = Local(t, t.Bar);
                    Fill(bar.X, bar.Y, bar.Width, bar.Height, 0);
                    return Pixels;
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
