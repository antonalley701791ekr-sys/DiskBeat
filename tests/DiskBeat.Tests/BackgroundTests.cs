using DiskBeat.Explorer;
using DiskBeat.Native;
using DiskBeat.Overlay;
using System.Drawing;
using System.Windows.Forms;

internal static partial class Program
{
    // Windows can insert invisible IME windows between two visible layers.
    static nint VisibleAbove(nint h)
    {
        do { h = Win.WindowAbove(h); } while (h != 0 && !Win.IsWindowVisible(h));
        return h;
    }

    // Real HWNDs, but off screen and non-activating. Exercise the same WinEvent
    // handler without changing the user's Explorer layout or taking focus.
    static void OverlayLifecycleTests()
    {
        var shell = new NativeWindow();
        shell.CreateHandle(new CreateParams
        {
            Caption = "DiskBeat.Tests.View", Style = unchecked((int)0x80000000), ExStyle = 0x08000080
        });
        try
        {
            nint h = shell.Handle;
            Assert(Win.SetWindowPos(h, 1, -24000, -24000, 900, 300, 0x50), "create off-screen test view");
            var area = Win.Bounds(h);
            int dpi = (int)Win.GetDpiForWindow(h);
            Rectangle At(Rectangle r) => new(area.X + 10 + r.X, area.Y + 10 + r.Y, r.Width, r.Height);
            var tile = TestLayout(1).Tiles[0];
            tile = tile with { Item = At(tile.Item), Bar = At(tile.Bar), Text = At(tile.Text) };
            var hidden = At(new Rectangle(256, 0, 250, 56));
            var physical = new Layout(h, h, area, area, Win.Title(h), dpi, [tile])
            {
                DeviceMasks = [hidden], Occupied = [tile.Item, hidden]
            };
            Assert(physical.Valid, "off-screen view has stable geometry");
            var p = new Preferences { VirtualDriveCount = 2 };
            using var layers = new Layers();
            using var tracker = new Tracker(layers, p);
            tracker.ApplyLayout(physical);
            var layout = tracker.Current!;
            layers.Sync(layout, true);
            var virtuals = layout.Tiles.Where(t => t.IsVirtual).ToArray();
            Assert(virtuals.Length == 2 && virtuals[0].Item == hidden, "masked and unmasked virtual slots");
            foreach (var drive in layout.Tiles)
            {
                layers[drive].Draw(drive, new Visual(drive.Available / 2, 1), p);
                Assert(Win.Owner(layers[drive].Handle) == h, "all capacity strips and virtual drives belong to the view window");
            }
            layers.ShowStatic(p);
            Assert(!Win.IsWindowVisible(layers[tile].Handle) && virtuals.All(t => Win.IsWindowVisible(layers[t].Handle)),
                "music stop hides only the real-drive strip");

            nint mask = layers[virtuals[0]].Handle;
            nint unmasked = layers[virtuals[1]].Handle;
            bool IntactBeforeEvent()
            {
                nint a = VisibleAbove(h), b = VisibleAbove(a);
                return (a == mask && b == unmasked) || (a == unmasked && b == mask);
            }
            for (int i = 0; i < 64; i++)
            {
                // Raise the window itself. The compositor can see the new order
                // before an out-of-context WinEvent callback gets any CPU time.
                Assert(Win.SetWindowPos(h, 1, 0, 0, 0, 0, 0x13), "lower test view");
                Assert(Win.SetWindowPos(h, 0, 0, 0, 0, 0, 0x13), "raise test view without activation");
                Assert(IntactBeforeEvent(), "exposed native device BEFORE the foreground event");
                tracker.HandleEvent(3, h, 0, 0);
                tracker.HandleEvent(0x800a, h, -4, 0);
                tracker.HandleEvent(0x8006, h, -4, 1);
                tracker.HandleEvent(0x8004, h, -4, 0);
                Assert(tracker.Current == layout && IntactBeforeEvent(),
                    "focus, selection and reorder keep the mask above the view immediately");
            }
            var other = new NativeWindow();
            other.CreateHandle(new CreateParams { Style = unchecked((int)0x80000000), ExStyle = 0x08000080 });
            try
            {
                Assert(Win.SetWindowPos(other.Handle, VisibleAbove(h), -23000, -24000, 50, 50, 0x50), "interleave another app");
                layers.Restack();
                Assert(IntactBeforeEvent() && VisibleAbove(VisibleAbove(VisibleAbove(h))) == other.Handle,
                    "group both overlays below the new foreground app without hiding them");
                tracker.HandleEvent(3, other.Handle, 0, 0);
                Assert(tracker.Current == layout && Win.IsWindowVisible(mask) && Win.IsWindowVisible(unmasked),
                    "focus loss keeps the validated overlay band alive");
            }
            finally { other.DestroyHandle(); }
            p.VirtualDriveCount = 0;
            tracker.RefreshVirtualDrives();
            layers.Sync(tracker.Current!, true);
            Assert(Win.IsWindowVisible(mask) && VisibleAbove(h) == mask, "removing a virtual drive keeps its underlying mask in place");
            p.HideOtherDevices = false;
            p.VirtualDriveCount = 1;
            tracker.RefreshVirtualDrives();
            layers.Sync(tracker.Current!, false);
            layers.ShowStatic(p);
            var plain = tracker.Current!.Tiles.Single(t => t.IsVirtual);
            Assert(Win.IsWindowVisible(layers[plain].Handle) && plain.Item != hidden, "silent virtual drive without any device masks");
            var beforeMove = Win.Bounds(layers[plain].Handle);
            tracker.HandleEvent(10, h, 0, 0);
            Assert(tracker.Current != null && tracker.Moving && Win.IsWindowVisible(layers[plain].Handle),
                "moving the view keeps the overlay over native bars");
            layers.Translate(9, 13);
            var afterTranslate = Win.Bounds(layers[plain].Handle);
            Assert(afterTranslate.X - beforeMove.X == 9 && afterTranslate.Y - beforeMove.Y == 13,
                "moving translates the entire overlay band");
            tracker.HandleEvent(11, h, 0, 0);
            Assert(tracker.Current != null && tracker.Moving && Win.IsWindowVisible(layers[plain].Handle),
                "move end keeps the band until the new layout is ready");
        }
        finally { shell.DestroyHandle(); }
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
        layers.Restack();
        h = layout.Window;
        while (remaining.Count > 0)
        {
            h = VisibleAbove(h);
            bool ours = remaining.Remove(h);
            Assert(ours && Win.IsWindowVisible(h) && Win.Owner(h) == layout.Window,
                $"expected owned layer above Explorer: ours={ours}, overlay={Win.Title(h) == "DiskBeat.Overlay"}, owner={Win.Owner(h)}, window={layout.Window}");
        }
        Assert(Win.GetForegroundWindow() == foreground, "background drawing must not steal focus");
        layers.ShowStatic(p);
        Assert(tiles.All(t => Win.IsWindowVisible(layers[t].Handle) == t.IsVirtual),
            "silence restores native bars and keeps virtual drives visible");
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
