using System.Drawing;
namespace DiskBeat.Native;

internal static partial class Win
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct BitmapInfo
    {
        internal int Size, Width, Height;
        internal ushort Planes, BitCount;
        internal int Compression, ImageSize, X, Y, Used, Important;
    }
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    internal struct Blend
    {
        public byte Op, Flags, Alpha, Format;
    }
    [DllImport(Gdi)] internal static extern nint CreateCompatibleDC(nint hdc);
    [DllImport(Gdi)] internal static extern bool DeleteDC(nint hdc);
    [DllImport(Gdi)] internal static extern bool DeleteObject(nint handle);
    [DllImport(Gdi)] internal static extern nint SelectObject(nint dc, nint obj);
    [DllImport(Gdi)] internal static extern nint CreateDIBSection(nint dc, ref BitmapInfo info, int usage, out nint bits, nint section, int offset);
    [DllImport(Gdi)] internal static extern int SetBkMode(nint dc, int mode);
    [DllImport(Gdi)] internal static extern uint SetTextColor(nint dc, uint color);
    [DllImport(Gdi)] internal static extern bool GdiFlush();
    [DllImport(Gdi, CharSet = CharSet.Unicode)] internal static extern bool GetTextExtentPoint32(nint dc, string s, int len, out Size size);
    [DllImport(Gdi, CharSet = CharSet.Unicode)] internal static extern bool TextOut(nint dc, int x, int y, string text, int len);
    [DllImport(User, CharSet = CharSet.Unicode)] internal static extern int DrawText(nint dc, string text, int length, ref Rect rect, uint format);
    [DllImport(User)] internal static extern bool DrawIconEx(nint dc, int x, int y, nint icon, int width, int height, uint step, nint brush, uint flags);
    [DllImport(User, SetLastError = true)] internal static extern bool UpdateLayeredWindow(nint h, nint dst, ref Point pos, ref Size size, nint src, ref Point origin, int key, ref Blend blend, int flags);
}
