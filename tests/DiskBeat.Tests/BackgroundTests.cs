using DiskBeat.Explorer;
using DiskBeat.Native;
using DiskBeat.Overlay;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

internal static partial class Program
{
    static bool Covers(nint view, nint child, Rectangle rect) => Win.IsWindowVisible(child)
        && Win.GetAncestor(child, 1) == view && Win.Bounds(child) == rect;

    // Move actual HWNDs off-screen, without taking focus. Check coverage before
    // delivering any WinEvent: a timer-based follower cannot pass this test.
    static void OverlayLifecycleTests()
    {
        var shell = new NativeWindow();
        var view = new NativeWindow();
        shell.CreateHandle(new CreateParams
        {
            Caption = "DiskBeat.Tests.View", Style = unchecked((int)0x80000000), ExStyle = 0x08000080
        });
        try
        {
            nint h = shell.Handle;
            Assert(Win.SetWindowPos(h, 1, -24000, -24000, 1100, 450, 0x50), "create off-screen test window");
            view.CreateHandle(new CreateParams
            {
                Parent = h, Style = 0x56000000, X = 108, Y = 63, Width = 900, Height = 300
            });
            nint v = view.Handle;
            Rectangle At(Rectangle r)
            {
                var area = Win.Bounds(v);
                return new(area.X + 10 + r.X, area.Y + 10 + r.Y, r.Width, r.Height);
            }
            Rectangle Hidden() => At(new Rectangle(256, 0, 250, 56));
            Layout ReadLayout()
            {
                var t = TestLayout(1).Tiles[0];
                t = t with { Item = At(t.Item), Bar = At(t.Bar), Text = At(t.Text) };
                return new Layout(h, v, Win.Bounds(h), Win.Bounds(v), Win.Title(h), (int)Win.GetDpiForWindow(h), [t])
                {
                    DeviceMasks = [Hidden()], Occupied = [t.Item, Hidden()]
                };
            }
            var physical = ReadLayout();
            Assert(physical.Valid, "off-screen view has stable geometry");
            var p = new Preferences { VirtualDriveCount = 2, AnimateText = false };
            using var layers = new Layers();
            using var tracker = new Tracker(layers, p);
            tracker.ApplyLayout(physical);
            var layout = tracker.Current!;
            layers.Sync(layout, true);
            var tile = layout.Tiles[0];
            var virtuals = layout.Tiles.Where(t => t.IsVirtual).ToArray();
            Assert(virtuals.Length == 2 && virtuals[0].Item == Hidden(), "masked and unmasked virtual slots");
            foreach (var drive in layout.Tiles)
            {
                layers[drive].Draw(drive, new Visual(drive.Available / 2, 1), p);
                Assert(Covers(v, layers[drive].Handle, drive.Item), $"align {drive.Letter} to the content view");
            }
            layers.ShowStatic(p);
            Assert(!Win.IsWindowVisible(layers[tile].Handle) && virtuals.All(t => Win.IsWindowVisible(layers[t].Handle)),
                "music stop hides only the real-drive strip");

            p.DiskBand = true;
            var idle = new Engine();
            idle.Step(layout, new AudioFrame(), p, 1000, Point.Empty);
            foreach (var drive in layout.Tiles)
            {
                layers[drive].Draw(drive, idle[drive], p, useScreen: false);
                layers[drive].Draw(drive, idle[drive], p, useScreen: false);
                Assert(Covers(v, layers[drive].Handle, drive.Item), "cached resting band covers real, masked and virtual drives");
            }
            p.DiskBand = false;
            layers.ShowStatic(p, useScreen: false);
            Assert(!Win.IsWindowVisible(layers[tile].Handle), "returning to Windows uncovers the original drive");

            nint mask = layers[virtuals[0]].Handle;
            nint unmasked = layers[virtuals[1]].Handle;
            for (int i = 0; i < 64; i++)
            {
                Assert(Win.SetWindowPos(h, 1, 0, 0, 0, 0, 0x13), "lower test view");
                Assert(Win.SetWindowPos(h, 0, 0, 0, 0, 0, 0x13), "raise test view without activation");
                Assert(Covers(v, mask, Hidden()) && Covers(v, unmasked, virtuals[1].Item), "covered before the foreground event");
                tracker.HandleEvent(3, h, 0, 0);
                tracker.HandleEvent(0x800a, h, -4, 0);
                tracker.HandleEvent(0x8006, v, -4, 1);
                tracker.HandleEvent(0x8004, v, -4, 0);
                Assert(tracker.Current == layout && Covers(v, mask, Hidden()) && Win.IsWindowVisible(unmasked),
                    "focus, selection and reorder preserve all masks");
            }
            tracker.HandleEvent(3, 0, 0, 0);
            Assert(tracker.Current == layout && Covers(v, mask, Hidden()), "focus loss keeps the mask");

            void Move(int x, int y)
            {
                Assert(Win.SetWindowPos(h, 0, x, y, 0, 0, 0x15), "move actual test window");
                Assert(Covers(v, mask, Hidden()), "device mask moves with the window BEFORE any event or render tick");
                tracker.HandleEvent(0x800b, h, 0, 0);
                tracker.HandleEvent(0x800b, v, -4, 0);
                tracker.Poll();
                Assert(tracker.Current != null && tracker.Moving && Covers(v, mask, Hidden()),
                    "location events and polling must not hide the device mask");
                var cached = tracker.Current!;
                Assert(!tracker.Blocked && cached.CanRender(out bool aligned) && aligned == (cached.Bounds.Location == new Point(x, y)),
                    "translation keeps animation enabled, but only the original screen position permits sampling");
            }
            void FinishMove()
            {
                tracker.HandleEvent(11, h, 0, 0);
                Assert(tracker.Moving && !tracker.Blocked && tracker.Current!.CanRender(out bool aligned) && !aligned
                    && Covers(v, mask, Hidden()), "animation and masking continue while waiting for the post-move scan");
                tracker.ApplyLayout(ReadLayout());
                layers.Sync(tracker.Current!, true);
                layers.ShowStatic(p);
                Assert(!tracker.Moving && Covers(v, mask, Hidden()), "pure translation reuses the mask even after rescan");
            }
            Move(-23761, -24051); // LOCATIONCHANGE before the move loop starts.
            tracker.HandleEvent(10, h, 0, 0);
            for (int i = 0; i < 64; i++)
            {
                Move(-24000 + i * 7, -24000 - i * 13);
                layers.Sync(layout, true, useScreen: false);
                foreach (var drive in layout.Tiles)
                {
                    layers[drive].Draw(drive, new Visual(drive.Total / 64 * i, 0), p, useScreen: false);
                    var item = layout.InView(drive.Item);
                    item.Offset(Win.Bounds(v).Location);
                    Assert(Covers(v, layers[drive].Handle, item), "live frames stay attached to real and virtual slots during a drag");
                }
            }
            FinishMove();
            Assert(layers[virtuals[1]].Handle == unmasked && Covers(v, unmasked, tracker.Current!.Tiles[2].Item),
                "free virtual slot follows without recreation");
            p.VirtualDriveCount = 0;
            tracker.RefreshVirtualDrives();
            layers.Sync(tracker.Current!, true);
            Assert(Covers(v, mask, Hidden()), "removing a virtual drive keeps its underlying mask");
            tracker.HandleEvent(10, h, 0, 0);
            Move(-24200, -24120);
            FinishMove();
            p.HideOtherDevices = false;
            p.VirtualDriveCount = 1;
            tracker.RefreshVirtualDrives();
            layers.Sync(tracker.Current!, false);
            layers.ShowStatic(p);
            var plain = tracker.Current!.Tiles.Single(t => t.IsVirtual);
            Assert(!Win.IsWindowVisible(mask) && Covers(v, layers[plain].Handle, plain.Item) && plain.Item != Hidden(),
                "silent virtual drive without any device masks");
            tracker.HandleEvent(10, h, 0, 0);
            Assert(Win.SetWindowPos(v, 0, 0, 0, 600, 300, 0x16) && !tracker.Current!.CanRender(out _),
                "a viewport resize cannot reuse the previous grid as a translation");
            tracker.HandleEvent(0x8003, v, 0, 0);
            Assert(tracker.Current == null && !Win.IsWindowVisible(layers[plain].Handle), "view hide overrides move retention");
        }
        finally
        {
            view.DestroyHandle();
            shell.DestroyHandle();
        }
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
        var p = new Preferences { VirtualDriveCount = 2, AnimateText = false };
        var withVirtual = VirtualTiles.Add(layout, p);
        Assert(withVirtual.Tiles.Where(t => t.IsVirtual).All(t => layout.DeviceMasks.Contains(t.Item) ||
            !layout.Occupied.Any(t.Item.IntersectsWith)), "only free slots or fully masked devices");
        using var layers = new Layers();
        layers.Sync(withVirtual, p.HideOtherDevices);
        IEnumerable<nint> VisibleLayers()
        {
            for (nint h = 0; (h = Win.FindWindowEx(layout.View, h, null, "DiskBeat.Overlay")) != 0;)
            {
                if (Win.IsWindowVisible(h))
                {
                    yield return h;
                }
            }
        }
        var maskHandles = VisibleLayers().ToArray();
        Assert(maskHandles.Length == layout.DeviceMasks.Length && layout.DeviceMasks.All(rect =>
            maskHandles.Any(h => Covers(layout.View, h, rect))), "static masks cover exactly the non-disk rectangles even without music");
        var tiles = withVirtual.Tiles.Where(t => t.Located && !t.Selected).ToArray();
        Assert(tiles.Length > 0, "visible drives available");
        foreach (var tile in tiles)
        {
            layers[tile].Draw(tile, new Visual(tile.Available, 0), p);
            Assert(Covers(layout.View, layers[tile].Handle, tile.Item), "background child bounds and parent");
        }
        Assert(Win.GetForegroundWindow() == foreground, "background drawing must not steal focus");
        layers.ShowStatic(p);
        Assert(tiles.All(t => Win.IsWindowVisible(layers[t].Handle) == t.IsVirtual),
            "silence restores native bars and keeps virtual drives visible");
        if (maskHandles.Length > 0)
        {
            Assert(maskHandles.All(Win.IsWindowVisible), "devices stay hidden during silence");
            layers.Sync(VirtualTiles.Add(layout, new Preferences { VirtualDriveCount = 2, HideOtherDevices = false }), false);
            Assert(!maskHandles.Any(Win.IsWindowVisible), "turning off the filter removes the masks");
            layers.Sync(withVirtual, true);
        }
        layers.Hide();
        Assert(!VisibleLayers().Any(), "all layers hidden");
        Console.WriteLine($"PASS: background discovery, child placement, focus and hide; {layout.Tiles.Length} real, " +
            $"{withVirtual.Tiles.Length - layout.Tiles.Length} virtual, {layout.DeviceMasks.Length} masked, " +
            $"{layout.Occupied.Count(layout.DriveArea!.Value.IntersectsWith)} occupied slots.");
        return 0;
    }
}
