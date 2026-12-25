global using System;
global using System.Linq;
global using DiskBeat.Audio;
global using DiskBeat.Configuration;
global using DiskBeat.Visualization;
using System.Threading;
using NAudio.Wave;

internal static partial class Program
{
    static int checks;
    static void Assert(bool pass, string what)
    {
        if (!pass)
        {
            throw new Exception(what);
        }

        checks++;
    }
    [STAThread]
    static int Main(string[] args)
    {
        if (args.Contains("--arrange"))
        {
            return CheckArrangement();
        }
        if (args.Contains("--background"))
        {
            return CheckBackground();
        }

        if (args.Contains("--reconnect"))
        {
            return Reconnect();
        }

        if (args.Contains("--loopback"))
        {
            return MonitorOutput();
        }

        AudioTests();
        CapacityTests();
        ExtraTests();
        Console.WriteLine($"PASS: {checks} checks. Process: {IntPtr.Size * 8}-bit.");
        return 0;
    }
    static partial void ExtraTests();
    static void CapacityTests()
    {
        foreach (long total in new long[] { 1, 1000, 97123451, 500L << 30, 32L << 40, long.MaxValue })
        {
            Assert(Capacity.Free(total, 0) == total && Capacity.Free(total, 1) == 0, "limits");
            Assert(Capacity.Free(total, .5) == total / 2, "half");
            Assert(Capacity.IsRed(total, Capacity.Free(total, .9), false), "threshold");
        }
        Assert(Capacity.IsRed(100, 11, true) && !Capacity.IsRed(100, 11, false) && !Capacity.IsRed(100, 12, true), "hysteresis");
        foreach (var (bytes, unit) in new[] { (0L, "0"), (1L << 10, "KB"), (512L << 20, "MB"), (4L << 30, "GB"), (2L << 40, "TB") })
        {
            Assert(Capacity.Format(bytes).Contains(unit), unit);
        }

        Assert(Capacity.Format(1024 * 1024 - 1) == "1023 KB", "unit boundary");
    }
    static void AudioTests()
    {
        var d = new Detection(-75, 1);
        foreach (int rate in new[] { 32000, 44100, 48000, 96000, 192000 })
        {
            foreach (double gain in new[] { .002, .8 })
            {
                foreach (int hz in new[] { 65, 260, 1550, 8500 })
                {
                    var a = new Analyzer(rate, 2);
                    int n = a.Frame.Size;
                    var l = new float[n];
                    var r = new float[n];
                    a.Analyze(l, r, 1000, d);
                    Assert(a.Frame.LastSound == 0, "zero gate");
                    for (int i = 0; i < n; i++)
                    {
                        l[i] = (float)(gain * Math.Sin(i * Math.Tau * hz / rate));
                        r[i] = -l[i];
                    }
                    a.Analyze(l, r, 1300, d);
                    var f = a.Frame;
                    double[] bands = [f.Band(20, 120), f.Band(120, 500), f.Band(500, 4000), f.Band(4000, 16000)];
                    Assert(Array.IndexOf(bands, bands.Max()) == (hz switch
                    {
                        65 => 0,
                        260 => 1,
                        1550 => 2,
                        _ => 3
                    }), $"band {hz} {rate}");
                    Assert(Math.Abs(bands.Max() / gain - .707) < .09, "Hann power");
                    Assert(f.Presence(1350, 1000) == 1 && f.Presence(2400, 1000) == 0, "no callbacks");
                    if (gain > .1)
                    {
                        Assert(f.Strong == 1300, "transient");
                    }

                    if (rate == 48000 && gain > .1)
                    {
                        Console.WriteLine($"{hz} Hz | " + string.Join("  ", bands.Select(v => v.ToString("F4"))));
                    }
                }
            }
        }

        foreach (int bits in new[] { 8, 16, 24, 32 })
        {
            var ring = new SampleRing(new WaveFormat(48000, bits, 1));
            byte[] bytes = new byte[bits / 8];
            bytes[^1] = (byte)(bits == 8 ? 192 : 64);
            var l = new float[ring.Size];
            var r = new float[ring.Size];
            ring.Push(bytes, 700);
            Assert(ring.Take(l, r) == 700 && l[^1] == .5 && l[^1] == r[^1] && ring.Take(l, r) == 0, "PCM mono " + bits);
        }
    }
    static int MonitorOutput()
    {
        using var loop = new Loopback { Active = true };
        var f = new AudioFrame();
        long last = 0;
        for (int i = 0; i < 44; i++)
        {
            Thread.Sleep(140);
            loop.Read(f);
            if (i is 4 or 23)
            {
                Console.WriteLine(loop.Status);
            }

            if (last == f.Stamp)
            {
                continue;
            }

            last = f.Stamp;
            Console.WriteLine($"rms={f.Rms:F5}  20-120={f.Band(20, 120):F5}  120-500={f.Band(120, 500):F5}  500-4k={f.Band(500, 4000):F5}  4-16k={f.Band(4000, 16000):F5}");
        }
        Console.WriteLine($"last data: {last != 0}; now visible: {f.Presence(Environment.TickCount64, 1000):F2}");
        return last > 0 ? 0 : 1;
    }
}

