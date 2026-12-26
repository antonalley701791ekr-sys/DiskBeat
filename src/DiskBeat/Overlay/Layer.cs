using System.Drawing;
using System.Windows.Forms;

namespace DiskBeat.Overlay;

// A reusable, physical-pixel DIB per tile. The Windows shell and GDI rasterize
// ClearType in an opaque text strip; the rest of the tile has zero alpha.
internal sealed unsafe partial class Layer : NativeWindow, IDisposable
{
    readonly nint dc, bitmap, bits, font, originalBmp, originalFont, explorer;
    readonly int width, height;
    readonly int dpi;
    readonly bool mask;
    bool visible, blank;
    (DriveTile Tile, Instrument Kind, string? Alias, bool Bar, string? Alert)? idleTile;
    public Layer(Layout layout, Rectangle item, bool mask = false)
    {
        explorer = layout.Window;
        this.mask = mask;
        dpi = layout.Dpi;
        width = item.Width;
        height = item.Height;
        if (width is < 10 or > 4096 || height is < 10 or > 2048)
        {
            throw new ArgumentException("Unexpected tile size");
        }

        // A popup lags behind a drag even at 60 Hz. A child is moved and clipped
        // by Windows in the same operation as the Explorer content view.
        if (layout.View != 0) // Bitmap-only rendering needs no HWND.
        {
            var local = layout.InView(item);
            CreateHandle(new CreateParams
            {
                Caption = "DiskBeat.Overlay",
                Parent = layout.View,
                Style = 0x40000000, // WS_CHILD
                // NOACTIVATE | LAYERED | NOPARENTNOTIFY. Only masks eat clicks.
                ExStyle = 0x08000000 | 0x80000 | 0x04 | (mask ? 0 : 0x20),
                X = local.X,
                Y = local.Y,
                Width = width,
                Height = height
            });
        }
        dc = Win.CreateCompatibleDC(0);
        var info = new Win.BitmapInfo { Size = 40, Width = width, Height = -height, Planes = 1, BitCount = 32 };
        bitmap = Win.CreateDIBSection(dc, ref info, 0, out bits, 0, 0);
        if (dc == 0 || bits == 0)
        {
            Dispose();
            throw new OutOfMemoryException();
        }
        originalBmp = Win.SelectObject(dc, bitmap);
        using var native = SystemFonts.IconTitleFont!;
        using var f = new Font(native.FontFamily, (float)Math.Round(native.SizeInPoints * dpi / 72), FontStyle.Regular, GraphicsUnit.Pixel);
        font = f.ToHfont();
        originalFont = Win.SelectObject(dc, font);
        Win.SetBkMode(dc, 1);
    }
    protected override void WndProc(ref Message msg)
    {
        if (msg.Msg == 0x84 && !mask)
        {
            msg.Result = -1;
            return;
        } // HTTRANSPARENT
        if (msg.Msg == 0x21)
        {
            msg.Result = mask ? 4 : 3;
            return;
        }  // MA_NOACTIVATEANDEAT for masks, MA_NOACTIVATE otherwise
        base.WndProc(ref msg);
    }
    Span<uint> Pixels => new((void*)bits, width * height);
    void Fill(int x, int y, int w, int h, uint argb)
    {
        int left = Math.Max(0, x), right = Math.Min(width, x + w);
        if (right <= left)
        {
            return;
        }

        for (int j = Math.Max(y, 0); j < Math.Min(y + h, height); j++)
        {
            Pixels.Slice(j * width + left, right - left).Fill(argb);
        }
    }

    void Outline(Rectangle r, int n, uint color)
    {
        Fill(r.X, r.Y, r.Width, n, color);
        Fill(r.X, r.Bottom - n, r.Width, n, color);
        Fill(r.X, r.Y, n, r.Height, color);
        Fill(r.Right - n, r.Y, n, r.Height, color);
    }

    Size Measure(string s)
    {
        Win.GetTextExtentPoint32(dc, s, s.Length, out var sz);
        return sz;
    }

    void Write(string s, int x, int y, uint color)
    {
        Win.SetTextColor(dc, ((color & 255) << 16) | (color & 0xff00) | ((color >> 16) & 255));
        Win.TextOut(dc, x, y, s, s.Length);
    }

    void Opaque(Rectangle r)
    {
        Win.GdiFlush();
        var pix = Pixels;
        for (int j = r.Top; j < r.Bottom; j++)
        {
            for (int i = j * width + r.Left; i < j * width + r.Right; i++)
            {
                pix[i] |= 0xff000000;
            }
        }
    }

    public void DebugTile(DriveTile t)
    {
        idleTile = null;
        blank = false;
        virtualChrome = null;
        Pixels.Fill(mask ? background : 0);
        int n = Math.Max(1, (int)Math.Round(dpi / 96.0));
        Outline(new(0, 0, width, height), n, 0xffee48bd);
        if (t.Located)
        {
            Outline(Local(t, t.Bar), n, 0xff00ba56);
            Outline(Local(t, t.Text), n, 0xffffc400);
        }
        string label = $"{t.DisplayLabel} {dpi}dpi {t.Item.X},{t.Item.Y} {width}×{height} {t.MethodLabel} {(t.Located ? "✓" : "?")}";
        var sz = Measure(label);
        var bg = new Rectangle(n, n, Math.Min(width - 2 * n, sz.Width + 6), Math.Min(height - 2 * n, sz.Height));
        Fill(bg.X, bg.Y, bg.Width, bg.Height, 0xff13243a);
        Write(label, n + 2, n, 0xffffffff);
        Opaque(bg);
        Present();
    }

    static Rectangle Local(DriveTile t, Rectangle r)
    {
        r.Offset(-t.Item.X, -t.Item.Y);
        return r;
    }

    public void SyncMask(uint color)
    {
        if (!visible || background != color)
        {
            SetBackground(color);
            blank = false;
            Restore();
        }
    }

    public void Restore()
    {
        idleTile = null;
        if (!mask)
        {
            Hide();
        }
        else if (!visible || !blank)
        {
            virtualChrome = null;
            Pixels.Fill(background);
            blank = true;
            Present();
        }
    }

    void Present()
    {
        var sz = new Size(width, height);
        var origin = new Point();
        Win.Blend blend = new()
        {
            Alpha = 255,
            Format = 1
        };
        // A null destination preserves the child position, including when a
        // drag starts between the layout read and this bitmap update.
        if (Handle == 0 || !Win.UpdateLayeredWindow(Handle, 0, 0, ref sz, dc, ref origin, 0, ref blend, 2))
        {
            Hide();
            return;
        }
        if (!visible)
        {
            const uint showNoActivate = 0x53; // SHOWWINDOW | NOACTIVATE | NOSIZE | NOMOVE
            visible = Win.SetWindowPos(Handle, 0, 0, 0, 0, 0, showNoActivate);
        }
    }

    public void Hide()
    {
        idleTile = null;
        if (visible)
        {
            Win.ShowWindow(Handle, 0);
        }

        visible = false;
    }

    public void Dispose()
    {
        Hide();
        DestroyHandle();
        Win.SelectObject(dc, originalFont);
        Win.SelectObject(dc, originalBmp);
        Win.DeleteObject(font);
        Win.DeleteObject(bitmap);
        Win.DeleteDC(dc);
    }
}
