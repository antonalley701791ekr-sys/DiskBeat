using System.Drawing;

namespace DiskBeat.Explorer;

// Per Explorer window, owned by Locator's single scan worker. Never reposition a
// bitmap in place of a real drive: the Shell must move its hit target as well.
internal sealed class ComputerView
{
    internal const int Tiles = 6; // FVM_TILE
    internal const string DrivesFirst = "prop:-System.Volume.IsRoot;System.Volume.IsMappedDrive;System.ItemNameDisplay;";
    // An empty optical drive can itself be a volume root, but has no capacity.
    internal const string CapacityFirst = "prop:-System.Volume.IsRoot;System.Volume.IsMappedDrive;-System.Capacity;System.ItemNameDisplay;";
    bool initialized;
    string? original, applied;

    internal bool Enter(int mode, bool autoTiles)
    {
        bool first = !initialized;
        initialized = autoTiles;
        return first && autoTiles && mode != Tiles;
    }

    internal static bool HasGap(Layout layout)
    {
        if (layout.DriveArea is not { IsEmpty: false } area || layout.DeviceMasks.Length == 0)
        {
            return false;
        }

        static bool Before(Rectangle a, Rectangle b) => a.Top < b.Top || (a.Top == b.Top && a.Left < b.Left);
        return layout.DeviceMasks.Any(m => area.Contains(m) && layout.Occupied.Contains(m) &&
            layout.Tiles.Any(t => !t.IsVirtual && area.Contains(t.Item) && Before(m, t.Item)));
    }

    internal bool NeedsSort(Layout layout, bool enabled) => enabled ? applied != CapacityFirst && HasGap(layout) : applied != null;

    internal string? NextSort(string current, bool enabled)
    {
        // Do not fight a manual sort, or restore over someone else's change.
        if (!enabled)
        {
            string? restore = current == applied ? original : null;
            original = applied = null;
            return restore;
        }
        if (string.IsNullOrEmpty(current) || (applied != null && current != applied) || current == CapacityFirst)
        {
            return null;
        }
        original ??= current;
        applied = current == DrivesFirst ? CapacityFirst : DrivesFirst;
        return applied;
    }
}
