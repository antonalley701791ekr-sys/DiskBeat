using DiskBeat.Explorer;
using System.Threading;

internal static partial class Program
{
    // Opt-in integration check. Use a single This PC window with visible disks.
    static int CheckArrangement()
    {
        const string computer = "::{20D04FE0-3AEA-1069-A2D8-08002B30309D}";
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application", true)!)!;
        dynamic windows = shell.Windows();
        dynamic? doc = null;
        for (int i = 0; i < windows.Count; i++)
        {
            dynamic candidate = windows.Item(i).Document;
            if (string.Equals((string)candidate.Folder.Self.Path, computer, StringComparison.OrdinalIgnoreCase))
            {
                Assert(doc == null, "use only one This PC window for the arrangement smoke test");
                doc = candidate;
            }
        }
        if (doc == null)
        {
            Console.WriteLine("Open This PC and retry.");
            return 2;
        }
        uint mode = doc.CurrentViewMode;
        string sort = doc.SortColumns;
        var locator = new Locator();
        try
        {
            doc.CurrentViewMode = 4u;
            doc.SortColumns = "prop:System.ItemNameDisplay;";
            Thread.Sleep(350);
            Assert((int)doc.CurrentViewMode == 4 && locator.ReadCurrent(true) == null, "read-only discovery preserves Details");
            Layout? layout = null;
            for (int i = 0; i < 12; i++)
            {
                layout = locator.ReadCurrent(true, autoTiles: true, disksFirst: true);
                if (layout is { Tiles.Length: > 0 } && layout.Valid)
                {
                    break;
                }
                Thread.Sleep(350);
            }
            Assert((int)doc.CurrentViewMode == ComputerView.Tiles, "Details switched to Tiles");
            if (layout == null || !layout.Valid || layout.Tiles.Length == 0 || ComputerView.HasGap(layout))
            {
                throw new Exception("native disks not compacted");
            }
            using var settings = new SettingsStore();
            var grid = VirtualTiles.Add(layout, settings.Load());
            var ordered = grid.Tiles.OrderBy(t => t.Item.Y).ThenBy(t => t.Item.X).ToArray();
            Assert(ordered.Take(layout.Tiles.Length).All(t => !t.IsVirtual), "native disks precede virtual tiles");
            Assert(ordered.Select(t => t.Item).Distinct().Count() == ordered.Length, "each disk has its own slot");
            var positions = ordered.Select(t => $"{t.Letter}({t.Item.X},{t.Item.Y})");
            Console.WriteLine($"Tiles, {doc.SortColumns}, {layout.DeviceMasks.Length} masked: {string.Join(" ", positions)}");
            locator.ReadCurrent(true, autoTiles: true, disksFirst: false);
            Assert((string)doc.SortColumns == "prop:System.ItemNameDisplay;", "restore initial sort on opt-out");
            doc.CurrentViewMode = 4u;
            Thread.Sleep(300);
            locator.ReadCurrent(true, autoTiles: true, disksFirst: true);
            Assert((int)doc.CurrentViewMode == 4, "manual view change remains in effect");
            Console.WriteLine("PASS: auto tiles, native disk compaction, sort restore and manual override.");
            return 0;
        }
        finally
        {
            if (string.Equals((string)doc.Folder.Self.Path, computer, StringComparison.OrdinalIgnoreCase))
            {
                doc.SortColumns = sort;
                doc.CurrentViewMode = mode;
            }
        }
    }
}
