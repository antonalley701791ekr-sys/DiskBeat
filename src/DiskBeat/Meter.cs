namespace DiskBeat;
// --measure: bounded CLI smoke test, output redirected by the calling process.
internal sealed class Meter
{
    [DllImport("user32.dll")] static extern int GetGuiResources(nint process, int flag);
    readonly Process process = Process.GetCurrentProcess();
    readonly long start = Environment.TickCount64;
    long previous, frames;
    double cpu;
    public bool Record(long now, bool painted)
    {
        if (painted)
        {
            frames++;
        }

        if (now - previous >= 1000)
        {
            process.Refresh();
            double ms = process.TotalProcessorTime.TotalMilliseconds;
            if (previous != 0)
            {
                Console.WriteLine($"{(now - start) * .001:F1}s  FPS={frames * 1000d / (now - previous):F1}  CPU={100 * (ms - cpu) / (now - previous) / Environment.ProcessorCount:F2}% of {Environment.ProcessorCount} logical CPUs  WS={process.WorkingSet64 / 1048576d:F1}MiB  managed={GC.GetTotalMemory(false) / 1048576d:F1}MiB  GDI={GetGuiResources(process.Handle, 0)}  USER={GetGuiResources(process.Handle, 1)}");
            }

            previous = now;
            cpu = ms;
            frames = 0;
        }
        return now - start >= 12000;
    }
}
