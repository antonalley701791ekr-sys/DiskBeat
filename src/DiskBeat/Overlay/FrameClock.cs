using System.Windows.Threading;
namespace DiskBeat.Overlay;

// One DWM-synchronised clock, at most one posted render. If DWM is unavailable
// or not blocking (e.g. remote session), bound the rate with a timed wait.
internal sealed class FrameClock : IDisposable
{
    [DllImport("dwmapi.dll")] static extern int DwmFlush();
    readonly AutoResetEvent changed = new(false);
    readonly Thread thread;
    volatile bool stop;
    volatile int rate;
    int pending;
    public void Wake()
    {
        lock (changed)
        {
            if (!stop)
            {
                changed.Set();
            }
        }
    }
    public int Rate
    {
        set
        {
            if (rate == value)
            {
                return;
            }

            rate = value;
            changed.Set();
        }
    }

    public FrameClock(Dispatcher dispatcher, Action tick)
    {
        void Dispatch()
        {
            Interlocked.Exchange(ref pending, 0);
            if (!stop)
            {
                tick();
            }
        }
        Action render = Dispatch;
        thread = new Thread(() =>
        {
            var watch = Stopwatch.StartNew();
            double last = -1;
            while (!stop)
            {
                int fps = rate;
                if (fps <= 0)
                {
                    changed.WaitOne(140);
                }
                else
                {
                    double begin = watch.Elapsed.TotalMilliseconds;
                    int hr = DwmFlush();
                    double elapsed = watch.Elapsed.TotalMilliseconds - begin;
                    if (hr != 0 || elapsed < 2)
                    {
                        changed.WaitOne(Math.Max(2, 1000 / fps - 1));
                    }

                    if (watch.Elapsed.TotalMilliseconds - last < .88 * 1000 / fps)
                    {
                        continue;
                    }
                }
                if (stop || Interlocked.Exchange(ref pending, 1) != 0)
                {
                    continue;
                }

                last = watch.Elapsed.TotalMilliseconds;
                dispatcher.BeginInvoke(DispatcherPriority.Render, render);
            }
        })
        {
            IsBackground = true,
            Name = "DiskBeat · composition"
        };
        thread.Start();
    }

    public void Dispose()
    {
        lock (changed)
        {
            stop = true;
            changed.Set();
        }
        if (thread.Join(600))
        {
            changed.Dispose();
        }
    }
}
