using NAudio.CoreAudioApi;
using NAudio.Wave;
namespace DiskBeat.Audio;

internal enum PlaybackCheck { Idle, Connecting, Unavailable, Quiet, BelowGate, Detected, Test }
internal sealed record Endpoint(string Id, string Name);
internal sealed record CaptureOptions(string Endpoint, Detection Detection);
internal sealed class Loopback : IDisposable
{
    // Same stream flag as WasapiLoopbackCapture, with a shorter shared buffer.
    sealed class RenderCapture(MMDevice render) : WasapiCapture(render, false, 32)
    {
        protected override AudioClientStreamFlags GetAudioClientStreamFlags() => base.GetAudioClientStreamFlags() | AudioClientStreamFlags.Loopback;
    }
    static readonly AudioFrame Silence = new();
    readonly AudioFrame latest = new();
    readonly AutoResetEvent wake = new(false);
    readonly Thread worker;
    volatile bool stopping, reset;
    public volatile CaptureOptions Options = new("", new(-65, 1));
    volatile string? output, outputError;
    public string Status => !Active ? Strings.AudioIdle : reset ? Strings.Connecting : outputError is { } error
        ? $"{Strings.WaitingForOutput} · {error}" : output ?? Strings.Connecting;
    // Keep localized device names and exception text out of the shareable check.
    public PlaybackCheck Playback(AudioFrame frame, long now, double silence)
    {
        if (!active) { return PlaybackCheck.Idle; }
        if (reset) { return PlaybackCheck.Connecting; }
        if (outputError != null) { return PlaybackCheck.Unavailable; }
        if (output == null) { return PlaybackCheck.Connecting; }
        return frame.CheckSignal(now, silence);
    }

    volatile bool active;
    public bool Active
    {
        get => active;
        set
        {
            if (active == value)
            {
                return;
            }

            active = value;
            if (!value)
            {
                // A fast off/on transition still needs a fresh sample ring and analyzer.
                reset = true;
                lock (latest) { Silence.CopyTo(latest); }
            }
            wake.Set();
        }
    }
    public volatile Action? Onset;
    public Loopback(Action? listen = null)
    {
        worker = new Thread(() => Run(listen ?? Listen)) { IsBackground = true, Name = "DiskBeat · WASAPI & FFT" };
        worker.Start();
    }

    public static List<Endpoint> Outputs()
    {
        List<Endpoint> items = [new("", Strings.DefaultOutput)];
        try
        {
            using var devices = new MMDeviceEnumerator();
            foreach (var device in devices.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
            {
                using (device)
                {
                    items.Add(new(device.ID, device.FriendlyName));
                }
            }
        }
        catch (COMException) { }
        return items;
    }

    public void Restart()
    {
        reset = true;
        wake.Set();
    }

    public void Read(AudioFrame f)
    {
        lock (latest)
        {
            latest.CopyTo(f);
        }
    }

    void Run(Action listen)
    {
        while (!stopping)
        {
            // No overlay or live meter: do not open an endpoint or poll for one.
            if (!active)
            {
                wake.WaitOne();
                continue;
            }
            reset = false;
            try
            {
                if (active && !stopping) { listen(); }
            }
            catch (Exception ex) { outputError = ex.GetType().Name; }
            output = null;
            lock (latest) { Silence.CopyTo(latest); }

            if (!stopping && !reset && active)
            {
                wake.WaitOne(1600);
            }
        }
    }

    static MMDevice Open(MMDeviceEnumerator devices, string id)
    {
        var d = string.IsNullOrEmpty(id) ? devices.GetDefaultAudioEndpoint(DataFlow.Render, NAudio.CoreAudioApi.Role.Multimedia) : devices.GetDevice(id);
        if (d.DataFlow == DataFlow.Render && d.State == DeviceState.Active)
        {
            return d;
        }

        d.Dispose();
        throw new InvalidOperationException("Not an active render device");
    }

    void Listen()
    {
        string requested = Options.Endpoint;
        using var devices = new MMDeviceEnumerator();
        using var device = Open(devices, requested);
        string id = device.ID;
        using var capture = new RenderCapture(device);
        var fmt = capture.WaveFormat;
        var samples = new SampleRing(fmt);
        var analyzer = new Analyzer(fmt.SampleRate, fmt.Channels);
        var l = new float[samples.Size];
        var r = new float[samples.Size];
        int failed = 0;
        capture.DataAvailable += (_, e) =>
        {
            if (e.BytesRecorded == 0 || stopping || !Active)
            {
                return;
            }

            samples.Push(e.Buffer.AsSpan(0, e.BytesRecorded), Environment.TickCount64);
            wake.Set();
        };
        capture.RecordingStopped += (_, _) => { Interlocked.Exchange(ref failed, 1); };
        capture.StartRecording();
        output = $"{device.FriendlyName} · {fmt.SampleRate} Hz · {fmt.Channels} ch";
        outputError = null;
        long check = Environment.TickCount64 + 1600;
        while (!stopping && !reset && active && Volatile.Read(ref failed) == 0)
        {
            wake.WaitOne(300);
            if (!active || reset || stopping) { break; }
            if (Options.Endpoint != requested)
            {
                reset = true;
                break;
            }
            if (Environment.TickCount64 >= check)
            {
                using var current = Open(devices, requested);
                if (current.ID != id)
                {
                    reset = true;
                    break;
                }
                check = Environment.TickCount64 + 1600;
            }
            long timestamp = samples.Take(l, r);
            if (timestamp == 0 || !Active)
            {
                continue;
            }

            bool silent = !analyzer.Frame.Audible(timestamp);
            analyzer.Analyze(l, r, timestamp, Options.Detection);
            lock (latest)
            {
                if (active && !reset)
                {
                    analyzer.Frame.CopyTo(latest);
                }
            }
            if (silent && analyzer.Frame.Audible(timestamp))
            {
                Onset?.Invoke();
            }
        }
        capture.StopRecording();
    }

    public void Dispose()
    {
        stopping = true;
        wake.Set();
        if (worker.Join(2200))
        {
            wake.Dispose();
        }
    }
}
