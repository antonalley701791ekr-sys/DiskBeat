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
    bool scanning, disposed, moving, movePending, background;
    long moveAt;
    Rectangle moveBounds;
    public bool Moving => moving || movePending;
    public bool Blocked => Moving || Win.InMenu(target);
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
    // Settings can also be the new foreground window. Skip our own object
    // notifications, but not our own foreground changes.
    nint Hook(uint a, uint b) => Win.SetWinEventHook(a, b, 0, onEvent, 0, 0, a == 3 ? 0u : 2u);
    bool SameView => Current != null && Current.Valid && Win.Title(target) == Current.Title;

    internal void HandleEvent(uint id, nint h, int obj, int child)
    {
        if (disposed)
        {
            return;
        }

        if (id == 3)
        {
            if (h != target && Win.IsExplorer(h))
            {
                // Keep the previous, already validated layout visible while a
                // different Explorer window is being discovered. ApplyLayout
                // will atomically replace it once the new view is ready.
                nextScan = 0;
            }
            else if (SameView)
            {
                // Losing focus is not a layout change. The owned surfaces stay
                // in the Explorer band and the foreground app covers them;
                // hiding them here causes a visible blank gap on the way back.
                // Only repair the band order, never tear down a good layout.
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
            long now = Environment.TickCount64;
            if (id == 10)
            {
                moving = true;
                movePending = true;
                moveAt = now;
                moveBounds = Win.Bounds(target);
                if (moveBounds.IsEmpty && Current != null)
                {
                    moveBounds = Current.Bounds;
                }
            }
            else
            {
                moving = false;
                movePending = true;
                moveAt = now;
                nextScan = now + 90;
            }
            // Owned popups do not move with their owner. Poll translates the
            // already-rendered band while the shell is being dragged, then the
            // next valid layout replaces it after the move ends.
            return;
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
        moving = movePending = false;
        moveBounds = Rectangle.Empty;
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
        moving = movePending = false;
        moveBounds = layout.Bounds;
        physical = TileResolver.Resolve(layout, Preferences, layers.HideRealDrives, physical);
        RefreshVirtualDrives();
        nextScan = lastRead + 900;
    }

    // A short handoff window lets the compositor and audio capture settle
    // without blanking a valid overlay band on the first frame back.
    internal bool FocusChanging => Environment.TickCount64 < focusGraceUntil && SameView;
    bool DuringFocusChange => FocusChanging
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
        nint foreground = Win.GetForegroundWindow();
        if (Current != null && !Current.Valid && !movePending)
        {
            Invalidate(65);
        }
        else if (Current != null && !background && target != foreground && Win.IsExplorer(foreground))
        {
            // A different Explorer window is now active. Let the in-flight
            // layout discovery swap owners; do not blank the old band first.
            nextScan = Math.Min(nextScan, now);
        }
        if (Current != null && Win.InMenu(target))
        {
            return;
        }
        if (Current != null && now - lastRead > 2600 && scanning)
        {
            Invalidate(65);
        }

        if (moving || movePending)
        {
            var bounds = Win.Bounds(target);
            if (!bounds.IsEmpty && !moveBounds.IsEmpty && bounds != moveBounds)
            {
                layers.Translate(bounds.X - moveBounds.X, bounds.Y - moveBounds.Y);
                moveBounds = bounds;
            }
        }
        if (moving && now - moveAt > 2500 && Win.GetAsyncKeyState(1) >= 0)
        {
            moving = false;
            movePending = true;
            moveAt = now;
            nextScan = now + 90;
        }
        if (!moving && movePending && now - moveAt > 2500)
        {
            movePending = false;
            Invalidate(65);
            return;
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
            foreground = Win.GetForegroundWindow();
            if (layout == null || !layout.Valid)
            {
                target = 0;
                Invalidate(500);
                Status = Strings.WaitingForTiles;
                return;
            }
            if (!background && Win.IsExplorer(foreground) && layout.Window != foreground)
            {
                // The read raced another Explorer activation. Keep the old
                // band intact and retry against the current foreground window;
                // invalidating here recreates the same focus-switch flicker.
                nextScan = Environment.TickCount64 + 80;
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
