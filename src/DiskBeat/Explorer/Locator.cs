using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Automation;
using UIA = System.Windows.Automation.AutomationElement;

namespace DiskBeat.Explorer;

internal sealed class Locator
{
    const string Computer = "::{20D04FE0-3AEA-1069-A2D8-08002B30309D}";
    readonly DriveCache drives = new(includeLabels: true);
    public bool NeedsTiles { get; private set; }
    readonly Dictionary<nint, ComputerView> views = [];
    static readonly Regex LetterPattern = new(@"\(([a-zA-Z]:)\)", RegexOptions.CultureInvariant);
    static readonly Condition ItemsAndHeaders = new OrCondition(
        new PropertyCondition(UIA.ControlTypeProperty, ControlType.ListItem),
        new PropertyCondition(UIA.AutomationIdProperty, "UIGroupHeader"));
    static void Release(object? o)
    {
        if (o != null && Marshal.IsComObject(o))
        {
            Marshal.ReleaseComObject(o);
        }
    }

    // Do not identify This PC by a translated caption or by disk-like folder names.
    Layout? FindComputer(List<nint> candidates, Action<string>? log, bool autoTiles = false, bool disksFirst = false)
    {
        foreach (var h in views.Keys.Where(h => !Win.IsWindow(h)).ToArray())
        {
            views.Remove(h);
        }
        if (candidates.Count == 0)
        {
            return null;
        }

        // Shell.Windows is not ordered by visibility. Keep the highest matching window
        // in Z order without re-enumerating the shell for every background folder.
        int best = candidates.Count;
        dynamic? shell = null, windows = null, bestDocument = null;
        try
        {
            shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application", true)!);
            windows = shell!.Windows();
            int count = windows.Count;
            for (int i = 0; i < count; i++)
            {
                dynamic? win = null, doc = null, folder = null, self = null;
                try
                {
                    win = windows.Item(i);
                    if (win == null)
                    {
                        continue;
                    }

                    nint target = (int)win!.HWND;
                    int index = candidates.IndexOf(target);
                    if (index < 0 || (index >= best && !autoTiles))
                    {
                        continue;
                    }

                    doc = win!.Document;
                    folder = doc!.Folder;
                    self = folder!.Self;
                    string path = self!.Path;
                    if (!string.Equals(path, Computer, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    int mode = (int)doc.CurrentViewMode;
                    log?.Invoke($"Shell: This PC, FVM={mode}, HWND={target}");
                    if (Win.InMenuOrMove(target))
                    {
                        continue;
                    }
                    if (!views.TryGetValue(target, out var state))
                    {
                        views[target] = state = new();
                    }
                    if (state.Enter(mode, autoTiles))
                    {
                        doc.CurrentViewMode = (uint)ComputerView.Tiles;
                        // The old DirectUI rectangles can survive until the next Shell message.
                        continue;
                    }
                    if (mode != ComputerView.Tiles) { NeedsTiles = true; }
                    if (mode == ComputerView.Tiles && index < best)
                    {
                        best = index;
                        Release(bestDocument);
                        bestDocument = doc;
                        doc = null;
                    }
                }
                catch (COMException) { }
                finally { Release(self); Release(folder); Release(doc); Release(win); }
            }
            if (best == candidates.Count)
            {
                return null;
            }

            NeedsTiles = false;
            var window = candidates[best];
            var layout = ReadView(window, log);
            var active = views[window];
            if (layout != null && active.NeedsSort(layout, disksFirst) && layout.Valid && !Win.InMenuOrMove(window))
            {
                try
                {
                    string current = bestDocument!.SortColumns;
                    if (StillComputer((object)bestDocument) && active.NextSort(current, disksFirst) is string sort)
                    {
                        bestDocument.SortColumns = sort;
                        return null; // Wait for a fresh UIA scan after native reflow.
                    }
                }
                catch (COMException) { } // Unsupported sort: retain the original hit targets and masks.
            }
            return layout;
        }
        finally { Release(bestDocument); Release(windows); Release(shell); }
    }

    static bool StillComputer(dynamic doc)
    {
        dynamic? folder = null, self = null;
        try
        {
            folder = doc.Folder;
            self = folder.Self;
            return string.Equals((string)self.Path, Computer, StringComparison.OrdinalIgnoreCase)
                && (int)doc.CurrentViewMode == ComputerView.Tiles;
        }
        finally { Release(self); Release(folder); }
    }

    static Rectangle Box(UIA a)
    {
        var r = a.Current.BoundingRectangle;
        return r.IsEmpty ? Rectangle.Empty : new((int)r.X, (int)r.Y, (int)r.Width, (int)r.Height);
    }

    static void Dump(UIA a, Action<string> log)
    {
        var c = a.Current;
        string patterns = string.Join(",", a.GetSupportedPatterns().Select(p => p.ProgrammaticName.Split("PatternIdentifiers")[0]));
        log($" {c.ControlType.ProgrammaticName} | {c.ClassName} | id={c.AutomationId} | {c.Name} | {c.BoundingRectangle} | offscreen={c.IsOffscreen} | {patterns}");
    }

    public Layout? ReadCurrent(bool background, bool autoTiles = false, bool disksFirst = false)
    {
        NeedsTiles = false;
        nint foreground = Win.GetForegroundWindow();
        if (!background)
        {
            return Win.IsExplorer(foreground) ? FindComputer([foreground], null, autoTiles, disksFirst) : null;
        }

        var candidates = Win.ExplorerWindows();
        if (candidates.Remove(foreground))
        {
            candidates.Insert(0, foreground);
        }
        return FindComputer(candidates, null, autoTiles, disksFirst);
    }

    public Layout? Read(nint window, Action<string>? log = null) =>
        Win.IsExplorer(window) ? FindComputer([window], log) : null;

    Layout? ReadView(nint window, Action<string>? log)
    {
        if (!Win.IsExplorer(window) || Win.InMenuOrMove(window))
        {
            return null;
        }

        var view = Win.View(window);
        if (view == 0)
        {
            return null;
        }

        var root = UIA.FromHandle(view);
        int dpi = (int)Win.GetDpiForWindow(window);
        var bounds = Win.Bounds(window);
        var viewport = Win.Bounds(view);
        int scroll = Win.ScrollPosition(view);
        log?.Invoke($"{Win.Class(window)} > SHELLDLL_DefView > {Win.Class(view)}; DPI {dpi}");
        if (log != null)
        {
            Dump(root, log);
        }

        List<DriveTile> tiles = [];
        List<Rectangle> occupied = [], headers = [], otherItems = [];
        // Offscreen drives and network mappings also reserve their display letters.
        var assigned = Environment.GetLogicalDrives().Select(path => path[0]).ToHashSet();
        foreach (UIA item in root.FindAll(TreeScope.Descendants, ItemsAndHeaders))
        {
            var rect = Box(item);
            if (item.Current.AutomationId == "UIGroupHeader")
            {
                if (rect.IntersectsWith(viewport))
                {
                    headers.Add(rect);
                }
                continue;
            }

            // Reserve every shell item before testing for drive eligibility, including
            // shortcuts, empty card readers, optical drives and partially clipped rows.
            var name = item.Current.Name;
            var match = LetterPattern.Matches(name);
            string letter = match.Count == 0 ? "" : match[^1].Groups[1].Value.ToUpperInvariant();
            if (letter.Length != 0)
            {
                assigned.Add(letter[0]);
            }
            if (rect.Width <= 0 || rect.Height <= 0 || !viewport.IntersectsWith(rect))
            {
                continue;
            }
            occupied.Add(rect);
            if (item.Current.IsOffscreen)
            {
                continue;
            }

            var (total, free, label) = letter.Length == 0 ? default : drives.Read(letter);
            if (total <= 0)
            {
                otherItems.Add(rect);
                continue;
            }
            if (!viewport.Contains(rect) || tiles.Any(t => t.Letter == letter))
            {
                continue;
            }

            bool selected = item.GetCurrentPropertyValue(SelectionItemPattern.IsSelectedProperty) is true;
            if (log != null)
            {
                Dump(item, log);
            }

            Rectangle icon = default, title = default, bar = default, text = default;
            string native = "";
            foreach (UIA el in item.FindAll(TreeScope.Children, Condition.TrueCondition))
            {
                if (log != null)
                {
                    Dump(el, log);
                }

                if (el.Current.IsOffscreen)
                {
                    continue;
                }

                switch (el.Current.AutomationId)
                {
                    case "System.ItemNameDisplay":
                        title = Box(el);
                        break;
                    case "System.PercentFull":
                        bar = Box(el);
                        // The UIProperty contains a 1 px outer gutter, not part of the painted track.
                        if (bar.Width > 4 && bar.Height > 4)
                        {
                            bar.Inflate(-1, -1);
                        }

                        break;
                    case "System.Computer.DecoratedFreeSpace":
                        text = Box(el);
                        native = (el.GetCurrentPropertyValue(ValuePattern.ValueProperty) as string ?? "").Trim('\u200e', '\u200f', ' ');
                        break;
                    case var _ when el.Current.ControlType == ControlType.Image:
                        icon = Box(el);
                        break;
                }
            }
            var tile = new DriveTile(letter, name, rect, bar, text, native, selected, "UIA", total, free)
            {
                Icon = icon,
                Title = title,
                VolumeLabel = label
            };
            tiles.Add(tile);
            log?.Invoke($" {letter} {tile.Method} located={tile.Located}, bar={bar}, text={text}, selected={selected}, '{native}'");
        }
        var real = tiles.OrderBy(x => x.Letter).ToArray();
        var area = DriveSection(viewport, headers, real);
        var masked = DeviceMasks(area, otherItems);
        log?.Invoke($"Drive area: {area}; headers={headers.Count}, occupied={occupied.Count(area.IntersectsWith)}, local={real.Length}, hidden={masked.Length}");
        return new(window, view, bounds, viewport, Win.Title(window), dpi, real)
        {
            ScrollPosition = scroll,
            AssignedLetters = assigned,
            DriveArea = area,
            DeviceMasks = masked,
            Occupied = occupied.ToArray()
        };
    }

    // Clip scrolled rows to the visible part of the drive group. Never cover another group.
    internal static Rectangle[] DeviceMasks(Rectangle area, IEnumerable<Rectangle> otherItems) =>
        area.IsEmpty ? [] : otherItems.Select(r => Rectangle.Intersect(area, r))
            .Where(r => r.Width is >= 10 and <= 4096 && r.Height is >= 10 and <= 2048)
            .Distinct().ToArray();

    // Anchor on a real drive, not on the caption or the first item in the group.
    internal static Rectangle DriveSection(Rectangle viewport, List<Rectangle> headers, DriveTile[] drives)
    {
        if (drives.Length == 0)
        {
            // Never invent a drive section over a collapsed group or an unrelated folder.
            return Rectangle.Empty;
        }
        int y = drives.Min(t => t.Item.Top);
        int top = headers.Where(r => r.Bottom <= y).Select(r => r.Bottom).DefaultIfEmpty(viewport.Top).Max();
        int bottom = headers.Where(r => r.Top > y).Select(r => r.Top).DefaultIfEmpty(viewport.Bottom).Min();
        return Rectangle.FromLTRB(viewport.Left, top, viewport.Right, bottom);
    }
}
