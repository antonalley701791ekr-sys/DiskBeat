using NAudio.Dsp;
namespace DiskBeat.Audio;

internal sealed class AudioFrame
{
    public int Rate, Size, Channels;
    public long Stamp, LastSound, Beat, Strong;
    public double Left, Right, Rms, Tempo = 500, Flux, Impact;
    public InstrumentSignals Instruments;
    public readonly double[] Power = new double[4097];
    public double Band(double low, double high)
    {
        if (Rate == 0 || low >= Rate / 2d || high <= low)
        {
            return 0;
        }

        int first = Math.Clamp((int)Math.Ceiling(low * Size / Rate), 1, Size / 2);
        int last = Math.Clamp((int)Math.Ceiling(high * Size / Rate) - 1, first, Size / 2);
        return Math.Sqrt(Math.Max(0, Power[last] - Power[first - 1]));
    }

    public bool Audible(long now) => LastSound != 0 && now - LastSound < 105;
    public PlaybackCheck CheckSignal(long now, double silence)
    {
        if (Presence(now, silence) > 0) { return PlaybackCheck.Detected; }
        // Analyze stamps every buffer but advances LastSound only above the gate.
        // A device that has stopped delivering buffers must not look like quiet music.
        return Rms > 0 && Stamp != LastSound && now - Stamp <= 115 ? PlaybackCheck.BelowGate : PlaybackCheck.Quiet;
    }

    public double Presence(long now, double timeout)
    {
        if (LastSound == 0)
        {
            return 0;
        }

        double x = Math.Clamp((now - LastSound - 105) / (timeout - 105), 0, 1);
        return 1 - x * x * (3 - 2 * x);
    }

    public void CopyTo(AudioFrame b)
    {
        b.Rate = Rate;
        b.Size = Size;
        b.Channels = Channels;
        b.Stamp = Stamp;
        b.LastSound = LastSound;
        b.Beat = Beat;
        b.Strong = Strong;
        b.Left = Left;
        b.Right = Right;
        b.Rms = Rms;
        b.Tempo = Tempo;
        b.Flux = Flux;
        b.Impact = Impact;
        b.Instruments = Instruments;
        Array.Copy(Power, b.Power, Size / 2 + 1);
    }
}

internal readonly record struct Detection(double GateDb, double BeatSensitivity, bool DiskBand = false)
{
    public double Gate => Math.Pow(10, GateDb / 20);
}

internal sealed class Analyzer
{
    readonly Complex[] spectrum;
    readonly float[] window;
    readonly double[] previous;
    double[]? attackBins;
    readonly int exponent;
    double bassMean, levelMean, fluxMean, previousBass;
    public AudioFrame Frame { get; } = new();
    public static int WindowSize(int rate) => rate <= 48000 ? 2048 : rate <= 96000 ? 4096 : 8192;
    public Analyzer(int rate, int channels)
    {
        int n = WindowSize(rate);
        Frame.Rate = rate;
        Frame.Size = n;
        Frame.Channels = channels;
        exponent = (int)Math.Log2(n);
        spectrum = new Complex[n];
        window = new float[n];
        previous = new double[n / 2 + 1];
        for (int i = 0; i < n; i++)
        {
            window[i] = (float)(.5 - .5 * Math.Cos(Math.Tau * i / n));
        }
    }

    public void Analyze(ReadOnlySpan<float> left, ReadOnlySpan<float> right, long now, Detection d)
    {
        var f = Frame;
        int n = f.Size;
        double dt = Math.Clamp(now - f.Stamp, 1, 100);
        bool reset = now - f.Stamp > 250;
        if (reset)
        {
            bassMean = levelMean = fluxMean = previousBass = 0;
            Array.Clear(previous);
        }
        var last = reset ? default : f.Instruments;
        f.Stamp = now;
        f.Instruments = default;
        double l = 0, r = 0;
        for (int i = 0; i < n; i++)
        {
            l += left[i] * left[i];
            r += right[i] * right[i];
            spectrum[i].X = left[i] * window[i];
            spectrum[i].Y = right[i] * window[i];
        }
        f.Left = Math.Sqrt(l / n);
        f.Right = Math.Sqrt(r / n);
        f.Rms = Math.Sqrt((l + r) / (2 * n));
        double gate = d.Gate;
        if (f.Rms < gate)
        {
            Array.Clear(f.Power, 0, n / 2 + 1);
            Array.Clear(previous);
            f.Flux = 0;
            previousBass = 0;
            bassMean *= Math.Exp(-dt / 320);
            levelMean *= Math.Exp(-dt / 320);
            return;
        }
        f.LastSound = now;
        // Pack L + iR into one FFT. Folding +/- k cancels the cross term, so
        // even anti-phase stereo has the correct nonzero spectral energy.
        FastFourierTransform.FFT(true, exponent, spectrum);
        double sum = 0, flux = 0, oldLeft = 0;
        // Only Disk Band needs a scratch spectrum for the midrange attack. Reuse it across frames.
        var instruments = d.DiskBand ? new InstrumentDetector(f.Rate, n,
            attackBins ??= new double[previous.Length]) : default;
        for (int k = 1; k <= n / 2; k++)
        {
            var a = spectrum[k];
            var b = spectrum[n - k];
            double power = (a.X * a.X + a.Y * a.Y + b.X * b.X + b.Y * b.Y) * (4d / 3);
            if (k == n / 2)
            {
                power *= .5;
            }

            sum += power;
            f.Power[k] = sum;
            double amplitude = Math.Sqrt(power);
            double rise = Math.Max(0, amplitude - previous[k]);
            flux += rise;
            if (d.DiskBand)
            {
                // The left neighbor has already been overwritten. Save it as we go so the
                // detector can compare all three bins without copying the previous FFT.
                instruments.Add(k, amplitude, oldLeft, previous[k], k < n / 2 ? previous[k + 1] : 0);
                oldLeft = previous[k];
            }
            previous[k] = amplitude;
        }
        if (d.DiskBand)
        {
            f.Instruments = instruments.Measure(f, dt, d.BeatSensitivity, last, previousBass);
        }
        double bass = f.Band(20, 155), threshold = Math.Max(.0007, gate * 2);
        f.Flux = flux;
        double onset = bass / Math.Max(threshold, bassMean), burst = flux / Math.Max(threshold * 2, fluxMean);
        bool kick = bass > threshold && onset * d.BeatSensitivity > 1.53 && bass > previousBass * 1.09;
        bool transient = burst * d.BeatSensitivity > 3.4 && f.Rms > Math.Max(threshold, levelMean * 1.27);
        if ((kick || transient) && (f.Beat == 0 || now - f.Beat >= 170))
        {
            long gap = now - f.Beat;
            if (gap is >= 260 and <= 1150)
            {
                f.Tempo += .3 * (gap - f.Tempo);
            }

            f.Beat = now;
            f.Impact = Math.Clamp(Math.Max(kick ? onset / 3 : 0, transient ? burst / 10 : 0) * d.BeatSensitivity, 0, 1);
            if (f.Impact >= .78 && f.Rms > Math.Max(.003, gate * 4) && (kick || f.Rms > levelMean * 1.7))
            {
                f.Strong = now;
            }
        }
        double follow = 1 - Math.Exp(-dt / 360);
        bassMean += (bass - bassMean) * follow;
        levelMean += (f.Rms - levelMean) * follow;
        fluxMean += (flux - fluxMean) * (1 - Math.Exp(-dt / 500));
        previousBass = bass;
    }
}
