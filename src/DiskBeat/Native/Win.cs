using System.Drawing;
using System.Text;

namespace DiskBeat.Native;

internal static partial class Win
{
    internal const string User = "user32.dll", Gdi = "gdi32.dll";
    [StructLayout(LayoutKind.Sequential)]
    internal struct Rect
    {
        public int L, T, R, B; public Rectangle Bounds => Rectangle.FromLTRB(L, T, R, B);
    }
    [DllImport(User)] internal static extern nint GetForegroundWindow();
    [DllImport(User)] static extern nint GetWindow(nint h, uint command);
    internal static nint WindowAbove(nint h) => GetWindow(h, 3); // GW_HWNDPREV
    internal static nint Owner(nint h) => GetWindow(h, 4); // GW_OWNER
    [DllImport(User)] internal static extern bool IsIconic(nint h);
    [DllImport(User)] internal static extern bool IsWindow(nint h);
    [DllImport(User)] internal static extern bool IsWindowVisible(nint h);
    [DllImport(User)] internal static extern nint GetAncestor(nint h, int flags);
    [DllImport(User)] internal static extern nint WindowFromPoint(Point p);
    [StructLayout(LayoutKind.Sequential)]
    struct GuiInfo
    {
        internal int Size, Flags; internal nint Active, Focus, Capture, Menu, Move, Caret; internal Rect Area;
    }
    [DllImport(User)] static extern uint GetWindowThreadProcessId(nint h, nint pid);
    [DllImport(User)] static extern bool GetGUIThreadInfo(uint id, ref GuiInfo gui);
    internal static bool InMenu(nint h)
    {
        GuiInfo gui = new()
        {
            Size = Marshal.SizeOf<GuiInfo>()
        };
        return GetGUIThreadInfo(GetWindowThreadProcessId(h, 0), ref gui) && (gui.Flags & 0x1e) != 0;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct ScrollInfo { internal int Size, Mask, Min, Max, Page, Position, Track; }
    [DllImport(User)] static extern bool GetScrollInfo(nint window, int bar, ref ScrollInfo info);
    internal static int ScrollPosition(nint view)
    {
        ScrollInfo info = new() { Size = Marshal.SizeOf<ScrollInfo>(), Mask = 4 }; // SIF_POS
        return GetScrollInfo(view, 1, ref info) ? info.Position : 0;
    }
    [DllImport(User)] internal static extern bool GetCursorPos(out Point p);
    [DllImport(User)] internal static extern uint GetDpiForWindow(nint h);
    [DllImport(User)] internal static extern bool GetWindowRect(nint h, out Rect r);
    [DllImport(User)] internal static extern bool SetWindowPos(nint h, nint after, int x, int y, int cx, int cy, uint flags);
    [DllImport(User)] internal static extern nint BeginDeferWindowPos(int count);
    [DllImport(User)] internal static extern nint DeferWindowPos(nint batch, nint h, nint after, int x, int y, int cx, int cy, uint flags);
    [DllImport(User)] internal static extern bool EndDeferWindowPos(nint batch);
    [DllImport(User)] internal static extern bool ShowWindow(nint h, int cmd);
    [DllImport(User, CharSet = CharSet.Unicode)] static extern int GetClassName(nint h, StringBuilder s, int n);
    [DllImport(User, CharSet = CharSet.Unicode)] static extern int GetWindowText(nint h, StringBuilder s, int n);
    [DllImport(User, CharSet = CharSet.Unicode)] internal static extern nint FindWindowEx(nint h, nint after, string cls, string? title);
    internal delegate bool EnumChildProc(nint h, nint p);
    [DllImport(User)] static extern bool EnumWindows(EnumChildProc callback, nint p);
    [DllImport(User)] static extern bool EnumChildWindows(nint h, EnumChildProc callback, nint p);
    internal delegate void EventProc(nint hook, uint id, nint h, int obj, int child, uint thread, uint time);
    [DllImport(User)] internal static extern nint SetWinEventHook(uint first, uint last, nint dll, EventProc callback, uint process, uint thread, uint flags);
    [DllImport(User)] internal static extern bool UnhookWinEvent(nint hook);
    [DllImport(User)] internal static extern short GetAsyncKeyState(int key);
    internal static Rectangle Bounds(nint hwnd) => GetWindowRect(hwnd, out var r) ? r.Bounds : Rectangle.Empty;
    internal static string Class(nint h)
    {
        var s = new StringBuilder(128);
        GetClassName(h, s, s.Capacity);
        return s.ToString();
    }

    internal static string Title(nint h)
    {
        var s = new StringBuilder(512);
        GetWindowText(h, s, s.Capacity);
        return s.ToString();
    }

    internal static nint View(nint window)
    {
        nint result = 0;
        EnumChildWindows(window, (child, _) =>
        {
            if (!IsWindowVisible(child) || Class(child) != "SHELLDLL_DefView")
            {
                return true;
            }

            result = FindWindowEx(child, 0, "DirectUIHWND", null);
            return result == 0;
        }, 0);
        return result;
    }

    [DllImport("dwmapi.dll")]
    static extern int DwmGetWindowAttribute(nint hwnd, int attribute, out int value, int size);

    // A window on another virtual desktop may still have WS_VISIBLE.
    internal static bool OnDesktop(nint h) => h != 0 && IsWindowVisible(h) && !IsIconic(h)
        && DwmGetWindowAttribute(h, 14, out int cloaked, sizeof(int)) == 0 && cloaked == 0; // DWMWA_CLOAKED

    internal static bool IsExplorer(nint h) => h != 0 && Class(h) is "CabinetWClass" or "ExploreWClass" && OnDesktop(h);

    internal static List<nint> ExplorerWindows()
    {
        List<nint> windows = [];
        EnumWindows((h, _) =>
        {
            if (IsWindowVisible(h) && IsExplorer(h))
            {
                windows.Add(h);
            }
            return true;
        }, 0);
        return windows;
    }
}
