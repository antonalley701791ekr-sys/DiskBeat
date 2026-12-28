namespace DiskBeat.Audio;

internal enum TestStage { Off, FourBands, Low, Mixed, Sustained, Keys, Bright }

// Explicit, time-limited diagnostics only. These buffers never touch the output endpoint.
internal sealed class SignalTest
{
    public const int DurationMs = 8000;
    const int Rate = 48000;
    static readonly int[] Tones = [65, 260, 1550, 8500];
    readonly float[] samples = new float[Analyzer.WindowSize(Rate)];
    Analyzer? analyzer;
    long start;
    public int Frequency { get; private set; }
    public TestStage Stage { get; private set; }
    public bool IsRehearsal => Stage is not (TestStage.Off or TestStage.FourBands);

    public long Start(bool rehearsal = false)
    {
        // A quick restart must not inherit the previous attack, FFT bins or beat history.
        analyzer = new(Rate, 2);
        Stage = rehearsal ? TestStage.Low : TestStage.FourBands;
        Frequency = rehearsal ? 70 : Tones[0];
        return start = Environment.TickCount64;
    }

    public void Stop()
    {
        Stage = TestStage.Off;
        analyzer = null;
    }

    public bool Read(AudioFrame dest, long now)
    {
        if (analyzer == null) { return false; }
        long elapsed = Math.Max(0, now - start);
        if (elapsed >= DurationMs)
        {
            Stop();
            return false;
        }

        double level, burst = 0;
        if (Stage == TestStage.FourBands)
        {
            Frequency = Tones[elapsed / 1000 % 4];
            level = .065 + .035 * Math.Cos(elapsed * Math.Tau / 450);
        }
        else
        {
            // Keep the 70 Hz component phase-continuous across the two high bursts.
            // Later windows contrast a held midrange with short and bright attacks.
            (Stage, Frequency, level) = elapsed switch
            {
                < 1000 => (TestStage.Low, 70, .12),
                < 2000 => (TestStage.Mixed, 70, .12),
                < 4000 => (TestStage.Sustained, 750, .12),
                < 6000 => (TestStage.Keys, elapsed % 1000 < 500 ? 260 : 1550, .14 * Math.Exp(-(elapsed % 500) / 105d)),
                _ => (TestStage.Bright, 3100, .14 * Math.Exp(-(elapsed % 400) / 85d))
            };
            if (Stage == TestStage.Mixed && elapsed % 500 < 160)
            {
                burst = .10;
            }
        }
        for (int j = 0; j < samples.Length; j++)
        {
            double phase = Math.Tau * (j / (double)Rate + elapsed / 1000d);
            samples[j] = (float)(level * Math.Sin(Frequency * phase) + (burst > 0 ? burst * Math.Sin(8500 * phase) : 0));
        }

        analyzer.Analyze(samples, samples, now, new(-65, 1, DiskBand: true));
        analyzer.Frame.CopyTo(dest);
        return true;
    }
}
