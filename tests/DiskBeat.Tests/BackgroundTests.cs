using DiskBeat.Explorer;
using DiskBeat.Native;
using DiskBeat.Overlay;

internal static partial class Program
{
    // Windows can insert invisible IME windows between two visible layers.
    static nint VisibleAbove(nint h)
    {
        do { h = Win.WindowAbove(h); } while (h != 0 && !Win.IsWindowVisible(h));
        return h;
    }

    // Opt-in desktop smoke test. Open This PC in Tiles view, then focus another app.
    static int CheckBackground()
    {
        var foreground = Win.GetForegroundWindow();
        var locator = new Locator();
        var layout = locator.ReadCurrent(true);
        if (layout == null || layout.Window == foreground || !layout.Valid || layout.Tiles.Length == 0)
        {
            Console.WriteLine("Keep This PC in Tiles view behind another application and retry.");
            return 2;
        }
        Assert(locator.ReadCurrent(false) == null, "foreground-only mode excludes background Explorer");
        var p = new Preferences { VirtualDriveCount = 2 };
        var withVirtual = VirtualTiles.Add(layout, p);
        Assert(withVirtual.Tiles.Where(t => t.IsVirtual).All(t => layout.DeviceMasks.Contains(t.Item) ||
            !layout.Occupied.Any(t.Item.IntersectsWith)), "only free slots or fully masked devices");
        using var layers = new Layers();
        layers.Sync(withVirtual, p.HideOtherDevices);
        var masks = layout.DeviceMasks.ToHashSet();
        var maskHandles = new System.Collections.Generic.List<nint>();
        nint h = layout.Window;
        while (masks.Count > 0)
        {
            h = VisibleAbove(h);
            Assert(Win.Title(h) == "DiskBeat.Overlay" && Win.IsWindowVisible(h) && masks.Remove(Win.Bounds(h)),
                "static masks cover exactly the non-disk rectangles even without music");
            maskHandles.Add(h);
        }
        var tiles = withVirtual.Tiles.Where(t => t.Located && !t.Selected).ToArray();
        Assert(tiles.Length > 0, "visible drives available");
        foreach (var tile in tiles)
        {
            layers[tile].Draw(tile, new Visual(tile.Available, 0), p);
        }
        var remaining = tiles.Select(t => layers[t].Handle).Concat(maskHandles).ToHashSet();
        h = layout.Window;
        while (remaining.Count > 0)
        {
            h = VisibleAbove(h);
            Assert(remaining.Remove(h) && Win.IsWindowVisible(h), "only our layers directly above Explorer");
        }
        Assert(Win.GetForegroundWindow() == foreground, "background drawing must not steal focus");
        layers.HideDrives();
        Assert(tiles.All(t => Win.IsWindowVisible(layers[t].Handle) == layout.DeviceMasks.Contains(t.Item)),
            "silence restores native bars and leaves only device masks visible");
        if (maskHandles.Count > 0)
        {
            Assert(maskHandles.All(Win.IsWindowVisible), "devices stay hidden during silence");
            layers.Sync(VirtualTiles.Add(layout, new Preferences { VirtualDriveCount = 2, HideOtherDevices = false }), false);
            Assert(!maskHandles.Any(Win.IsWindowVisible), "turning off the filter removes the masks");
            layers.Sync(withVirtual, true);
        }
        h = VisibleAbove(layout.Window);
        layers.Hide();
        Assert(tiles.All(t => !Win.IsWindowVisible(layers[t].Handle)) && (maskHandles.Count == 0 || !Win.IsWindowVisible(h)),
            "all layers hidden");
        Console.WriteLine($"PASS: background discovery, Z order, focus and hide; {layout.Tiles.Length} real, " +
            $"{withVirtual.Tiles.Length - layout.Tiles.Length} virtual, {layout.DeviceMasks.Length} masked, " +
            $"{layout.Occupied.Count(layout.DriveArea!.Value.IntersectsWith)} occupied slots.");
        return 0;
    }
}
