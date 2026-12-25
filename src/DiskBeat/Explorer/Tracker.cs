namespace DiskBeat.Explorer;

// All shell COM and UIA calls stay off the dispatcher, at most one scan in flight.
internal sealed class Tracker : IDisposable
{
    readonly Locator locator = new();
    readonly Win.EventProc onEvent;
    readonly nint[] hooks;
    readonly Action hide;
    public Preferences Preferences { get; set; }
    long nextScan, lastRead;
    int generation;
    bool scanning, disposed, moving, background;
    long moveAt;
    public bool Blocked => moving || Win.InMenu(target);
    nint target;
    public Layout? Current { get; private set; }
    public string Status { get; private set; } = Strings.WaitingForTiles;
    public Tracker(Action hide, Preferences preferences)
    {
        Preferences = preferences;
        this.hide = hide;
        onEvent = OnEvent;
        hooks = [Hook(3, 3), Hook(4, 7), Hook(10, 11), Hook(0x8001, 0x8004), Hook(0x8006, 0x800c), Hook(0x8015, 0x8015)];
    }
    nint Hook(uint a, uint b) => Win.SetWinEventHook(a, b, 0, onEvent, 0, 0, 2);
    void OnEvent(nint hook, uint id, nint h, int obj, int child, uint thread, uint time)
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
            else if (h != target && Win.IsExplorer(h))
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
            Invalidate(180);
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
        if (id == 0x800b && h == target && Current?.Bounds == Win.Bounds(h))
        {
            return;
        }

        Invalidate(90);
    }

    public void Invalidate(int wait = 0)
    {
        generation++;
        Current = null;
        hide();
        nextScan = Environment.TickCount64 + wait;
    }

    public async void Poll(bool foregroundOnly = false)
    {
        long now = Environment.TickCount64;
        bool allowBackground = Preferences.AnimateInBackground && !foregroundOnly;
        if (background != allowBackground)
        {
            background = allowBackground;
            Invalidate();
        }
        if (Current != null && (!Current.Valid || (!background && target != Win.GetForegroundWindow()) || now - lastRead > 2600))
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
            if (stamp != generation || disposed)
            {
                return;
            }

            lastRead = Environment.TickCount64;
            if (layout == null || !layout.Valid || (!background && layout.Window != Win.GetForegroundWindow()))
            {
                target = 0;
                Invalidate(500);
                Status = Strings.WaitingForTiles;
                return;
            }
            if (target != layout.Window)
            {
                hide();
                target = layout.Window;
            }
            Current = VirtualTiles.Add(TileResolver.Resolve(layout, Preferences, hide, Current), Preferences);
            int real = layout.Tiles.Length;
            int virtualCount = Current.Tiles.Length - real;
            Status = string.Format(Strings.DriveCount, layout.Dpi, real)
                + (virtualCount > 0 ? string.Format(Strings.VirtualCountStatus, virtualCount) : "");
            nextScan = lastRead + 900;
        }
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
