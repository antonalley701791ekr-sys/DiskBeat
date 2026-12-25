namespace DiskBeat.Audio;

// Explicit, time-limited diagnostic only. These buffers never touch the output endpoint.
internal sealed class SignalTest
{
    readonly Analyzer analyzer = new(48000, 2);
    readonly float[] samples = new float[2048];
    static readonly int[] Tones = [65, 260, 1550, 8500];
    long start;
    public int Frequency { get; private set; }
    public bool Running => start > 0 && Environment.TickCount64 - start < 8000;
    public void Start() => start = Environment.TickCount64;
    public void Read(AudioFrame dest, long now)
    {
        long elapsed = Math.Max(0, now - start);
        Frequency = Tones[elapsed / 1000 % 4];
        double level = .065 + .035 * Math.Cos(elapsed * Math.Tau / 450);
        for (int j = 0; j < samples.Length; j++)
        {
            samples[j] = (float)(level * Math.Sin(Math.Tau * Frequency * (j / 48000d + elapsed / 1000d)));
        }

        analyzer.Analyze(samples, samples, now, new(-65, 1));
        analyzer.Frame.CopyTo(dest);
    }
}
