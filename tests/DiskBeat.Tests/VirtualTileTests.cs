using System.Drawing;
using DiskBeat.Explorer;
using DiskBeat.Overlay;

internal static partial class Program
{
    static void MixedDeviceTests(DriveTile disk)
    {
        Assert(!DriveCache.Supports(System.IO.DriveType.Network) && !DriveCache.Supports(System.IO.DriveType.CDRom)
            && !DriveCache.Supports(System.IO.DriveType.Unknown) && DriveCache.Supports(System.IO.DriveType.Removable)
            && DriveCache.Supports(System.IO.DriveType.Fixed), "only local storage is eligible for animation");
        var viewport = new Rectangle(0, -250, 756, 700);
        // Two cloud shortcuts in front of an optical drive and a real disk.
        Rectangle[] occupied = [new(0, -230, 375, 82), new(0, -88, 375, 82), new(381, -88, 375, 82),
            new(0, 0, 375, 82), disk.Item, new(0, 88, 150, 50), new(0, 210, 375, 82)];
        var area = Locator.DriveSection(viewport, [new(0, -125, 756, 36), new(0, 178, 756, 30)], [disk]);
        Assert(area.Top == -89 && area.Bottom == 178, "grid stops at the next shell group");
        var otherItems = occupied.Where(r => r != disk.Item).ToArray();
        var masks = Locator.DeviceMasks(area, otherItems);
        Assert(masks.SequenceEqual([occupied[1], occupied[2], occupied[3], occupied[5]]),
            "mask both cloud shortcuts, optical drive and irregular device, but neither adjacent group");
        Assert(Locator.DeviceMasks(Rectangle.Empty, otherItems).Length == 0, "collapsed group never masks folders");
        Assert(Locator.DeviceMasks(new(0, -40, 756, 200), [occupied[1]]).Single() == new Rectangle(0, -40, 375, 34),
            "clip a partly scrolled device to the viewport");
        var layout = new Layout(0, 0, default, viewport, "test", 144, [disk])
        {
            Occupied = occupied, AssignedLetters = ['C', 'D', 'E'], DriveArea = area, DeviceMasks = masks
        };
        var view = new ComputerView();
        Assert(view.Enter(4, true) && !view.Enter(4, true), "switch to Tiles only once; respect subsequent changes");
        Assert(!view.Enter(4, false) && !view.Enter(6, true) && !view.Enter(4, true), "opt out and already tiled windows");
        Assert(ComputerView.HasGap(layout) && !ComputerView.HasGap(layout with { DeviceMasks = [occupied[5]] }),
            "reflow only when a hidden device precedes a physical drive");
        Assert(!ComputerView.HasGap(layout with { DeviceMasks = [new(0, -50, 375, 44)] }), "ignore clipped masks");
        const string original = "prop:System.ItemNameDisplay;";
        Assert(!view.NeedsSort(layout, false) && view.NeedsSort(layout, true)
            && view.NextSort(original, true) == ComputerView.DrivesFirst, "native sort when hiding devices");
        Assert(view.NextSort(ComputerView.DrivesFirst, true) == ComputerView.CapacityFirst
            && !view.NeedsSort(layout, true), "optical fallback stops after one attempt");
        Assert(view.NextSort(ComputerView.CapacityFirst, false) == original, "restore previous sort when filter disabled");
        view.NextSort(original, true);
        Assert(view.NextSort("prop:System.Size;", true) == null && view.NextSort("prop:System.Size;", false) == null,
            "respect user's changed sort");
        var p = new Preferences { VirtualDriveCount = 12, HideOtherDevices = false };
        var resolved = TileResolver.Resolve(layout, p, () => throw new Exception("unexpected calibration"), null);
        var mixed = VirtualTiles.Add(resolved, p);
        var tiles = mixed.Tiles;
        Assert(mixed.DeviceMasks.SequenceEqual(masks) && tiles.Length == 2 && tiles[0] == disk,
            "device masks survive virtual placement without becoming disks");
        new Engine().Step(mixed, new AudioFrame { Rate = 48000, Size = 2048 }, p, 10000, Point.Empty);
        Assert(p.Drives.Keys.ToHashSet().SetEquals([disk.Letter, "V1:"]), "only disks receive audio channels and settings");
        Assert(tiles.Count(t => t.IsVirtual) == 1 && tiles.Single(t => t.IsVirtual).Item == new Rectangle(381, 88, 375, 82)
            && tiles.Single(t => t.IsVirtual).Name.EndsWith("(F:)"), "reserve optical letter, cloud tiles and irregular devices");
        Assert(!occupied.Any(tiles.Single(t => t.IsVirtual).Item.IntersectsWith), "never overlap an existing shell tile");
        p.HideOtherDevices = true;
        var compact = VirtualTiles.Add(layout, p);
        Assert(compact.Tiles.Skip(1).Select(t => t.Item).SequenceEqual([occupied[1], occupied[2], occupied[3], new(381, 88, 375, 82)]),
            "fill complete masked slots first; leave folders, partial devices and real drives intact");
        Assert(compact.Tiles[1].Name.EndsWith("(F:)") && compact.Tiles[1].Located, "reused slots still reserve assigned letters");
        var collapsed = layout with { Tiles = [], DeviceMasks = [], DriveArea = Locator.DriveSection(viewport, [], []) };
        Assert(VirtualTiles.Add(collapsed, p).Tiles.Length == 0, "no drive group means no guessed slots");
    }

    static void VirtualTileTests()
    {
        // Two columns at 150% scaling. A cloud shortcut occupies the first slot.
        var disk = new DriveTile("D:", "D:", new(381, 0, 375, 82), new(497, 30, 252, 22),
            new(496, 53, 254, 26), "", false, "UIA", 600L << 30, 200L << 30)
        {
            Icon = new(419, 5, 77, 72),
            Title = new(496, 3, 254, 26)
        };
        var layout = new Layout(0, 0, default, new(0, 0, 756, 170), "test", 144, [disk])
        {
            Occupied = [new(0, 0, 375, 82), disk.Item],
            AssignedLetters = ['C', 'E', 'F', 'H']
        };
        MixedDeviceTests(disk);
        var p = new Preferences();
        Assert(ReferenceEquals(layout, VirtualTiles.Add(layout, p)), "virtual disks opt in");
        p.VirtualDriveCount = 3;
        var tiles = VirtualTiles.Add(layout, p).Tiles;
        Assert(tiles.Length == 3 && tiles[0] == disk, "only fill free visible slots");
        var first = tiles[1];
        string label = DiskBeat.Strings.VirtualDriveName;
        Assert(first.DisplayLabel == $"{label} (G:)" && tiles[2].DisplayLabel == $"{label} (I:)", "skip local and mapped letters");
        Assert(first.Letter == "V1:" && tiles[2].Letter == "V2:", "stable virtual channel keys");
        var custom = new Preferences { VirtualDriveCount = 2, VirtualDriveSizeGb = 1355, VirtualDriveFreePercent = 25 };
        custom.Drive("V1:").VirtualSizeGb = 128;
        var sized = VirtualTiles.Add(layout, custom).Tiles;
        Assert(sized[1].Total == 128L << 30 && sized[1].Available == 32L << 30 && sized[2].Total == 1355L << 30
            && sized[2].Available == sized[2].Total / 4 && sized[1].NativeText == Capacity.Space(32L << 30, 128L << 30),
            "independent capacities feed both the bar and native text");
        custom.VirtualDriveSizeGb = 1024;
        var moved = VirtualTiles.Add(layout with { AssignedLetters = ['D'] }, custom).Tiles;
        Assert(moved[1].Name != first.Name && moved[1].Total == sized[1].Total && moved[2].Total == 1L << 40,
            "an override follows the stable slot, not the display letter or shared default");
        custom.Drive("V1:").VirtualSizeGb = null;
        Assert(VirtualTiles.Add(layout, custom).Tiles[1].Total == 1L << 40, "reset one drive to the current default");
        Assert(first.Icon == new Rectangle(38, 93, 77, 72) && first.Title == new Rectangle(115, 91, 254, 26)
            && first.Bar == new Rectangle(116, 118, 252, 22) && first.Text == new Rectangle(115, 141, 254, 26), "copy Explorer geometry");

        // Exercise the actual 32-bit layered-window bitmap without showing it or sampling the desktop.
        using var layer = new Layer(first.Item.Size, layout.Dpi, 0);
        uint[] Region(uint[] frame, Rectangle r) => Enumerable.Range(r.Top - first.Item.Top, r.Height)
            .SelectMany(y => frame.AsSpan(y * first.Item.Width + r.Left - first.Item.Left, r.Width).ToArray()).ToArray();
        var a = layer.Compose(first, new(100L << 30, 0), p).ToArray();
        Assert(a.Length == first.Item.Width * first.Item.Height, "virtual disk rendered");
        var title = Region(a, first.Title);
        var icon = Region(a, first.Icon);
        Assert(title.All(px => (px >> 24) == 255) && title.Count(px => px != 0xffffffff) > 30, "visible title after GDI text");
        Assert(icon.Where(px => (px >> 24) == 255).Distinct().Count() > 8, "stock drive icon instead of gray box");
        var b = layer.Compose(first, new(400L << 30, 0), p).ToArray();
        Assert(title.SequenceEqual(Region(b, first.Title)) && icon.SequenceEqual(Region(b, first.Icon))
            && !Region(a, first.Bar).SequenceEqual(Region(b, first.Bar)), "animate capacity without changing name or icon");
        var idle = layer.Compose(first, default, p).ToArray();
        Assert(idle.Length == a.Length && !idle.SequenceEqual(b) && idle.SequenceEqual(layer.Compose(first, new(1, 1), p, original: true).ToArray())
            && idle.SequenceEqual(layer.Compose(first, new(0, 1), new Preferences { AnimateBar = false, AnimateText = false }).ToArray()),
            "silence and disabled animations show the configured static virtual disk, not the last frame");
        var narrow = first with { Text = new Rectangle(first.Text.Location, new Size(50, first.Text.Height)) };
        Assert(layer.Compose(narrow, default, p).Length == a.Length, "narrow labels cannot erase a whole virtual disk");
        var renamed = layer.Compose(first with { Name = tiles[2].Name }, new(400L << 30, 0), p).ToArray();
        Assert(!title.SequenceEqual(Region(renamed, first.Title)), "refresh cached title on letter change");
        foreach (bool animateBar in new[] { true, false })
        {
            var one = new Preferences { AnimateBar = animateBar, AnimateText = !animateBar };
            var before = layer.Compose(first, new(100L << 30, 0), one).ToArray();
            var after = layer.Compose(first, new(400L << 30, 0), one).ToArray();
            var fixedPart = animateBar ? first.Text : first.Bar;
            Assert(Region(before, fixedPart).Any(px => px != 0xffffffff)
                && Region(before, fixedPart).SequenceEqual(Region(after, fixedPart))
                && !before.SequenceEqual(after), "keep the non-animated part of a virtual tile visible");
        }

        var full = layout with { AssignedLetters = Enumerable.Range('D', 23).Select(i => (char)i).ToHashSet() };
        Assert(VirtualTiles.Add(full, p).Tiles[1].Name == $"{label} 1", "numbered label when all letters are in use");
        foreach (int dpi in new[] { 96, 120, 144, 168, 192, 240 })
        {
            var blank = TestLayout(0) with { Viewport = new(-1920, -900, 1500, 800), Dpi = dpi };
            var t = VirtualTiles.Add(blank, p).Tiles[0];
            Assert(t.Located && t.Item.Contains(t.Title) && t.Item.Contains(t.Icon) && t.Icon.Height == dpi / 2
                && t.Icon.Right <= t.Title.Left && t.Title.Bottom < t.Bar.Top, "safe fallback geometry at " + dpi + " dpi");
        }
    }
}
