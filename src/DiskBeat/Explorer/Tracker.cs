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
    bool scanning, disposed, background;
    enum MovePhase { None, Dragging, Settling }
    MovePhase move;
    long moveAt;
    Point lastOrigin;
    bool AllowBackground => Preferences.AnimateInBackground || Preferences.StaticBand ||
        Preferences.HideOtherDevices || Preferences.VirtualDriveCount > 0;
    public bool Moving => move != MovePhase.None;
    public bool Blocked => Win.InMenu(target);
    nint target;
    Layout? physical;
    public Layout? Current { get; private set; }
    public bool NeedsTiles { get; private set; }
    public string Status { get; private set; } = Strings.WaitingForTiles;
    public Tracker(Layers layers, Preferences preferences)
    {
        Preferences = preferences;
        this.layers = layers;
        background = AllowBackground;
        onEvent = (_, id, h, obj, child, _, _) => HandleEvent(id, h, obj, child);
        hooks = [Hook(3, 3), Hook(4, 7), Hook(10, 11), Hook(0x8001, 0x8004), Hook(0x8006, 0x800c), Hook(0x8015, 0x8015)];
    }
    // Settings can also be the new foreground window. Skip our own object
    // notifications, but not our own foreground changes.
    nint Hook(uint a, uint b) => Win.SetWinEventHook(a, b, 0, onEvent, 0, 0, a == 3 ? 0u : 2u);
    bool SameView => Current != null && Current.Valid && Win.Title(target) == Current.Title;

    void SetMove(MovePhase phase, Point origin)
    {
        // A UIA scan that started before the move may complete with stale or
        // mixed screen coordinates. Do not let it replace the live children.
        generation++;
        move = phase;
        lastOrigin = origin;
        moveAt = Environment.TickCount64;
        nextScan = moveAt + 90;
    }

    bool SameContent => Current is { } layout && layout.Attached && Win.Title(target) == layout.Title
        && Win.ScrollPosition(layout.View) == layout.ScrollPosition;

    bool RetainMovedView()
    {
        if (Current is not { } layout || !SameContent)
        {
            return false;
        }
        if (move != MovePhase.Dragging)
        {
            // Some moves deliver only LOCATIONCHANGE. Debounce from the last
            // position, not the first, so a long sequence cannot time out or
            // accept a screen-coordinate scan taken halfway through a move.
            var bounds = Win.Bounds(target);
            if (!Moving && (bounds.Location == layout.Bounds.Location || bounds.Size != layout.Bounds.Size))
            {
                return false;
            }
            if (!Moving || bounds.Location != lastOrigin)
            {
                SetMove(MovePhase.Settling, bounds.Location);
            }
        }
        return true;
    }

    internal void HandleEvent(uint id, nint h, int obj, int child)
    {
        if (disposed)
        {
            return;
        }

        if (id == 3)
        {
            if (SameView)
            {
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

        if (id is 10 or 11 && Current != null)
        {
            SetMove(id == 10 ? MovePhase.Dragging : MovePhase.Settling, Win.Bounds(target).Location);
            return;
        }
        // Selection, state, child and Z-order notifications also fire on focus
        // changes. Re-read them in place; only discard truly unsafe geometry.
        bool windowGone = (id is 0x8001 or 0x8003) && obj == 0 && child == 0;
        if (id >= 0x8001 && !windowGone && ((!Moving && SameView) || RetainMovedView()))
        {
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
        NeedsTiles = false;
        focusGraceUntil = 0;
        move = MovePhase.None;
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
        NeedsTiles = false;
        lastRead = Environment.TickCount64;
        if (target != layout.Window || Current?.View != layout.View)
        {
            layers.Hide();
            target = layout.Window;
            focusGraceUntil = 0;
        }
        move = MovePhase.None;
        physical = TileResolver.Resolve(layout, Preferences, layers.HideRealDrives, physical);
        RefreshVirtualDrives();
        nextScan = lastRead + 900;
    }

    // A short handoff window lets the compositor and audio capture settle
    // without blanking a valid overlay band on the first frame back.
    internal bool FocusChanging => Environment.TickCount64 < focusGraceUntil && SameView;
    bool DuringFocusChange => FocusChanging
        && (background || Win.GetForegroundWindow() == target);

    bool DuringMoveHandoff => move == MovePhase.Settling && Environment.TickCount64 - moveAt < 750 && SameContent;

    public async void Poll(bool foregroundOnly = false)
    {
        long now = Environment.TickCount64;
        bool allowBackground = !foregroundOnly && AllowBackground;
        if (background != allowBackground)
        {
            background = allowBackground;
            Invalidate();
        }
        nint foreground = Win.GetForegroundWindow();
        if (Current != null && (Moving || !Current.Valid) && !RetainMovedView())
        {
            Invalidate(65);
        }
        else if (Current != null && !background && target != foreground && Win.IsExplorer(foreground))
        {
            // A different Explorer window is now active. Let the in-flight
            // layout discovery swap owners; do not blank the old band first.
            nextScan = Math.Min(nextScan, now);
        }
        if (Current != null && Win.InMenuOrMove(target))
        {
            return;
        }
        if (!Moving && Current != null && now - lastRead > 2600 && scanning)
        {
            Invalidate(65);
        }

        // We only reach this point outside the native move/size loop. Recover
        // if Explorer never sent MOVESIZEEND (including keyboard moves).
        if (move == MovePhase.Dragging && now - moveAt > 250 && Win.GetAsyncKeyState(1) >= 0)
        {
            SetMove(MovePhase.Settling, Win.Bounds(target).Location);
        }
        if (move == MovePhase.Settling && now - moveAt > 2500)
        {
            Invalidate(65);
            return;
        }

        if (disposed || scanning || move == MovePhase.Dragging || now < nextScan)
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
            if (stamp != generation || disposed || (Current != null && Win.InMenuOrMove(target)))
            {
                return;
            }

            // A move may have started while UIA was reading the view, before
            // the first WinEvent was dispatched. Reject that scan as well.
            if (Current != null && !Current.Valid && RetainMovedView() && stamp != generation)
            {
                return;
            }

            // UIA can briefly omit devices during activation or on mouse-up.
            // Only bridge the handoff while the original view is still attached.
            if ((DuringFocusChange || DuringMoveHandoff) &&
                (layout == null || !layout.Valid || (layout.View == Current!.View &&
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
                NeedsTiles = locator.NeedsTiles;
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
        catch (Exception) when (disposed || stamp != generation) { }
        catch (Exception) when (DuringFocusChange || DuringMoveHandoff) { nextScan = Environment.TickCount64 + 80; }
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
