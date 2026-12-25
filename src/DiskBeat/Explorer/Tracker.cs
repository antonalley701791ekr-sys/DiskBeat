using DiskBeat.Overlay;
using System.Drawing;

namespace DiskBeat.Explorer;

// All shell COM and UIA calls stay off the dispatcher, at most one scan in flight.
internal sealed class Tracker : IDisposable
{
    readonly Locator locator = new();
    readonly Win.EventProc onEvent;
    readonly nint[] hooks;
    readonly Layers layers;
    public Preferences Preferences { get; set; }
    long nextScan, lastRead, focusGraceUntil;
    int generation;
    bool scanning, disposed, moving, background;
    long moveAt;
    public bool Blocked => moving || Win.InMenu(target);
    nint target;
    Layout? physical;
    public Layout? Current { get; private set; }
    public string Status { get; private set; } = Strings.WaitingForTiles;
    public Tracker(Layers layers, Preferences preferences)
    {
        Preferences = preferences;
        this.layers = layers;
        onEvent = (_, id, h, obj, child, _, _) => HandleEvent(id, h, obj, child);
        hooks = [Hook(3, 3), Hook(4, 7), Hook(10, 11), Hook(0x8001, 0x8004), Hook(0x8006, 0x800c), Hook(0x8015, 0x8015)];
    }
    nint Hook(uint a, uint b) => Win.SetWinEventHook(a, b, 0, onEvent, 0, 0, 2u);
    bool SameView => Current != null && Current.Valid && Win.Title(target) == Current.Title;

    internal void HandleEvent(uint id, nint h, int obj, int child)
    {
        if (disposed)
        {
            return;
        }

        if (id == 3)
        {
            if (!background && h != target)
            {
                Invalidate();
            }
            else if (SameView)
            {
                layers.Restack();
                focusGraceUntil = Environment.TickCount64 + 350;
            }
            if (Win.IsExplorer(h))
            {
                nextScan = 0;
            }
            return;
        }
        if (target == 0)
        {
            return;
        }
        if (id is >= 4 and <= 7 && Win.GetForegroundWindow() == target)
        {
            nextScan = Environment.TickCount64 + 90;
            return;
        }
        if (h != target && h != Current?.View)
        {
            return;
        }

        if (id is 10 or 11)
        {
            moving = id == 10;
            moveAt = Environment.TickCount64;
        }
        // Selection, state, child and Z-order notifications also fire on focus
        // changes. Re-read them in place; only discard truly unsafe geometry.
        bool windowGone = (id is 0x8001 or 0x8003) && obj == 0 && child == 0;
        if (id >= 0x8001 && !windowGone && SameView)
        {
            if (id == 0x8004)
            {
                layers.Restack();
            }
            if (id != 0x800b || h != target)
            {
                nextScan = Math.Min(nextScan, Environment.TickCount64 + 75);
            }
            return;
        }

        Invalidate(90);
    }

    public void Invalidate(int wait = 0)
    {
        generation++;
        physical = Current = null;
        focusGraceUntil = 0;
        layers.Hide();
        nextScan = Environment.TickCount64 + wait;
    }

    public void RefreshVirtualDrives()
    {
        if (physical == null)
        {
            return;
        }

        Current = VirtualTiles.Add(physical, Preferences);
        int real = physical.Tiles.Length;
        int virtualCount = Current.Tiles.Length - real;
        Status = string.Format(Strings.DriveCount, physical.Dpi, real)
            + (virtualCount > 0 ? string.Format(Strings.VirtualCountStatus, virtualCount) : "");
    }

    internal void ApplyLayout(Layout layout)
    {
        lastRead = Environment.TickCount64;
        if (target != layout.Window || Current?.View != layout.View)
        {
            layers.Hide();
            target = layout.Window;
            focusGraceUntil = 0;
        }
        physical = TileResolver.Resolve(layout, Preferences, layers.HideRealDrives, physical);
        RefreshVirtualDrives();
        nextScan = lastRead + 900;
    }

    bool DuringFocusChange => Environment.TickCount64 < focusGraceUntil && SameView
        && (background || Win.GetForegroundWindow() == target);

    public async void Poll(bool foregroundOnly = false)
    {
        long now = Environment.TickCount64;
        bool allowBackground = !foregroundOnly && (Preferences.AnimateInBackground || Preferences.HideOtherDevices || Preferences.VirtualDriveCount > 0);
        if (background != allowBackground)
        {
            background = allowBackground;
            Invalidate();
        }
        if (Current != null && (!Current.Valid || (!background && target != Win.GetForegroundWindow())))
        {
            Invalidate(65);
        }
        if (Current != null && Win.InMenu(target))
        {
            return;
        }
        if (Current != null && now - lastRead > 2600 && scanning)
        {
            Invalidate(65);
        }

        if (moving && now - moveAt > 2500 && Win.GetAsyncKeyState(1) >= 0)
        {
            moving = false;
        }

        if (disposed || scanning || moving || now < nextScan)
        {
            return;
        }

        if (!background && !Win.IsExplorer(Win.GetForegroundWindow()))
        {
            nextScan = now + 360;
            return;
        }
        int stamp = generation;
        scanning = true;
        try
        {
            bool autoTiles = Preferences.AutoTiles, disksFirst = Preferences.HideOtherDevices;
            var layout = await Task.Run(() => locator.ReadCurrent(allowBackground, autoTiles, disksFirst));
            if (stamp != generation || disposed || (Current != null && Win.InMenu(target)))
            {
                return;
            }

            // UIA may transiently report no items or omit off-screen devices
            // during activation. Retry only while the same view is still valid.
            if (DuringFocusChange && (layout == null || (layout.View == Current!.View &&
                (layout.Tiles.Length == 0 || layout.DeviceMasks.Length < Current.DeviceMasks.Length))))
            {
                nextScan = Environment.TickCount64 + 80;
                return;
            }
            if (layout == null || !layout.Valid || (!background && layout.Window != Win.GetForegroundWindow()))
            {
                target = 0;
                Invalidate(500);
                Status = Strings.WaitingForTiles;
                return;
            }
            ApplyLayout(layout);
        }
        catch (Exception) when (!disposed && DuringFocusChange) { nextScan = Environment.TickCount64 + 80; }
        catch (Exception e) { if (!disposed) { Invalidate(750); Status = e.GetType().Name; } }
        finally { scanning = false; }
    }

    public void Dispose()
    {
        disposed = true;
        foreach (var h in hooks)
        {
            if (h != 0)
            {
                Win.UnhookWinEvent(h);
            }
        }
        Invalidate();
    }
}
