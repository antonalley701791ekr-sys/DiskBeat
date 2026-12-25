namespace DiskBeat.Visualization;

internal readonly record struct Band(double Low, double High)
{
    public static Band Auto(int i, int n)
    {
        if (n == 1)
        {
            return new(20, 16000);
        }

        if (n == 2)
        {
            return i == 0 ? new(20, 250) : new(250, 16000);
        }

        if (n == 3)
        {
            return i switch
            {
                0 => new(20, 250),
                1 => new(250, 4000),
                _ => new(4000, 16000)
            };
        }

        if (n == 4)
        {
            return i switch
            {
                0 => new(20, 120),
                1 => new(120, 500),
                2 => new(500, 4000),
                _ => new(4000, 16000)
            };
        }

        return new(20 * Math.Pow(800, i / (double)n), 20 * Math.Pow(800, (i + 1d) / n));
    }

    public static Band For(int i, int n, DrivePreferences d) => d.Role switch
    {
        Role.Kick => Auto(0, 4),
        Role.Bass => Auto(1, 4),
        Role.Voice => Auto(2, 4),
        Role.Treble => Auto(3, 4),
        Role.Custom => new(d.Low, d.High),
        _ => Auto(i, n)
    };
}

internal sealed class Envelope
{
    double reference = .006, value, held;
    long holdUntil;
    public double Follow(double raw, double gain, double dt, long now, Preferences p, Band band)
    {
        // A slowly falling per-band reference keeps quiet material dynamic without
        // amplifying numerical FFT leakage in empty bands.
        double floor = .12 * Math.Pow(10, p.GateDb / 20);
        raw = Math.Max(0, raw - floor);
        reference += (raw - reference) * (1 - Math.Exp(-dt / (raw > reference ? 230 : 1600)));
        double ratio = raw * gain / Math.Max(p.Agc ? Math.Max(.0015, reference) : .075, .00001);
        double target = Math.Clamp(Math.Log(1 + ratio * 2.6) / Math.Log(6.2), 0, 1);
        if (target >= held)
        {
            held = target;
            holdUntil = now + (long)p.PeakHold;
        }
        if (now < holdUntil)
        {
            target = held;
        }
        else
        {
            held = target;
        }

        double speed = band.Low >= 4000 ? .58 : band.Low < 120 ? 1.14 : 1;
        double tau = target > value ? p.Attack * Math.Min(1, speed) : p.Release * speed;
        value += (target - value) * (1 - Math.Exp(-dt / tau));
        return value;
    }
}
