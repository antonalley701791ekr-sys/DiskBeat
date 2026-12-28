using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using DiskBeat.Configuration;
using DiskBeat.Explorer;
using DiskBeat.Native;
using DiskBeat.Overlay;
using DiskBeat.Visualization;

internal static class Inspector
{
    [STAThread]
    static int Main(string[] args)
    {
        if (args is ["--web-sprites", var output])
        {
            WebSprites.Export(output);
            return 0;
        }

        if (args.Contains("--static"))
        {
            return StaticCheck();
        }

        var locator = new Locator();
        int count = 0;
        for (nint hwnd = 0; (hwnd = Win.FindWindowEx(0, hwnd, "CabinetWClass", null)) != 0;)
        {
            var layout = locator.Read(hwnd, Console.WriteLine);
            if (layout != null)
            {
                count += layout.Tiles.Count(t => t.Located);
            }
        }
        Console.WriteLine($"Located local drive tiles: {count}");
        return count > 0 ? 0 : 1;
    }

    static int StaticCheck()
    {
        using var gate = new Mutex(true, @"Local\DiskBeat.Visual.1", out bool first);
        if (!first)
        { Console.WriteLine("请先退出托盘中的 DiskBeat。"); return 2; }
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var prefs = new Preferences();
        using var layers = new Layers();
        using var tracker = new Tracker(layers, prefs);
        long start = Environment.TickCount64, seen = 0;
        double[] levels = [-1, .10, .50, .90, .95, .999];
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
        int prior = -1;
        Console.WriteLine("静态诊断：请在 20 秒内切到「此电脑」平铺视图。每档 2 秒，失去焦点或超时自动结束。");
        timer.Tick += (_, _) =>
        {
            long now = Environment.TickCount64;
            tracker.Poll(foregroundOnly: true);
            if (now - start > 33000 || (seen == 0 && now - start >= 20000) || (seen > 0 && now - seen >= 12000))
            { app.Shutdown(); return; }
            if (tracker.Current is not { Tiles.Length: > 0 } layout || !layout.Valid || tracker.Blocked)
            {
                layers.Hide();
                if (seen != 0)
                {
                    app.Shutdown();
                }

                return;
            }
            if (seen == 0)
            {
                seen = now;
            }

            int index = (int)((now - seen) / 2000);
            if (index == prior)
            {
                return;
            }

            prior = index;
            layers.Sync(layout);
            double level = levels[index];
            foreach (var tile in layout.Tiles.Where(t => t.Located && !t.Selected))
            {
                long bytes = level < 0 ? tile.Available : Capacity.Free(tile.Total, level);
                bool red = Capacity.IsRed(tile.Total, bytes, false);
                Console.WriteLine($"{tile.Letter} {(level < 0 ? "原值" : level.ToString("P1"))}  {Capacity.Format(bytes)}  {(red ? "红" : "蓝")}");
                layers[tile].Draw(tile, new Visual(bytes, red ? 1 : 0), prefs, level < 0);
            }
        };
        timer.Start();
        app.Run();
        return prior == levels.Length - 1 ? 0 : 1;
    }
}
