using System.Drawing;

namespace DiskBeat.Explorer;

internal record DriveTile(string Letter, string Name, Rectangle Item, Rectangle Bar, Rectangle Text,
    string NativeText, bool Selected, string Method, long Total, long Available)
{
    internal Rectangle Icon { get; init; }
    internal Rectangle Title { get; init; }
    internal string? VolumeLabel { get; init; }
    internal bool IsVirtual => Method == "虚拟";
    internal string MethodLabel => Method switch
    {
        "虚拟" => Strings.MethodVirtual,
        "手动" => Strings.MethodManual,
        "像素" => Strings.MethodPixels,
        "相对" => Strings.MethodRelative,
        "待校准" => Strings.MethodPending,
        _ => Method
    };
    internal string DisplayLabel => IsVirtual ? Name : Letter;
    internal bool Located => Bar.Width >= 8 && Bar.Height >= 4 && Text.Width >= 8 && Text.Height >= 5 && Item.Contains(Bar) && Item.Contains(Text) && Bar.Bottom <= Text.Top;
    internal double Used => 1 - Available / (double)Total;
}

internal record Layout(nint Window, nint View, Rectangle Bounds, Rectangle Viewport, string Title, int Dpi, DriveTile[] Tiles)
{
    internal int ScrollPosition { get; init; }
    internal Rectangle[] Occupied { get; init; } = [];
    // Non-disk shell items have geometry, but never drive keys, capacity or audio channels.
    internal Rectangle[] DeviceMasks { get; init; } = [];
    internal Rectangle? DriveArea { get; init; }
    internal HashSet<char> AssignedLetters { get; init; } = [];
    internal Rectangle InView(Rectangle rect)
    {
        rect.Offset(-Viewport.X, -Viewport.Y);
        return rect;
    }

    internal bool Attached => Win.OnDesktop(Window) && Win.IsWindowVisible(View) && Win.GetAncestor(View, 2) == Window;
    // Translation invalidates screen coordinates, not the pixels drawn in each
    // child. A resize, scroll or DPI change still needs fresh tile geometry.
    internal bool CanRender(out bool screenAligned)
    {
        screenAligned = false;
        if (!Attached || Win.GetDpiForWindow(Window) != Dpi || Win.ScrollPosition(View) != ScrollPosition)
        {
            return false;
        }
        var viewport = Win.Bounds(View);
        screenAligned = viewport == Viewport && Win.Bounds(Window) == Bounds;
        return viewport.Size == Viewport.Size;
    }

    internal bool Valid => CanRender(out bool screenAligned) && screenAligned;
}

internal sealed class DriveCache(bool includeLabels = false)
{
    readonly Dictionary<string, (long Stamp, long Total, long Available, string? Label)> cache = new();
    internal static bool Supports(DriveType type) => type is DriveType.Fixed or DriveType.Removable or DriveType.Ram;
    public (long Total, long Available, string? Label) Read(string letter)
    {
        long now = Environment.TickCount64;
        if (!cache.TryGetValue(letter, out var d) || now - d.Stamp > 5000)
        {
            try
            {
                var drive = new DriveInfo(letter + "\\");
                if (!Supports(drive.DriveType) || !drive.IsReady)
                {
                    return default;
                }

                long total = drive.TotalSize;
                // Read the real volume label on the discovery worker, not in the paint loop.
                // An empty label means a localized shell default; null means unavailable.
                string? label = null;
                if (includeLabels)
                {
                    try { label = drive.VolumeLabel; }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
                }
                d = (now, total, Math.Clamp(drive.AvailableFreeSpace, 0, total), label);
                cache[letter] = d;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { return default; }
        }
        return (d.Total, d.Available, d.Label);
    }
}
