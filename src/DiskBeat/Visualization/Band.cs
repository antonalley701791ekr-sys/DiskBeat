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

    // Broadband inputs are measured directly, so only the neutral gain and timing apply.
    public static Band Neutral => new(120, 16000);

    public static Band ForInstrument(Instrument instrument) => instrument switch
    {
        Instrument.Kick => new(20, 155),
        Instrument.Bass => new(20, 450),
        Instrument.Cymbal => new(4500, 16000),
        _ => new(155, 4500)
    };

    public double Gain(Preferences p) => p.Sensitivity * (Low < 120 ? p.BassBoost : Low >= 4000 ? 1.24 : 1);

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
    long holdUntil, last;
    Instrument source;
    public int PianoKey { get; private set; }

    public void Reset()
    {
        reference = .006;
        value = held = 0;
        holdUntil = 0;
        PianoKey = 0;
    }

    public double Follow(double raw, double gain, double dt, long now, Preferences p, Band band,
        Instrument instrument = Instrument.Auto, double rms = 0, int key = 0)
    {
        if (source != instrument || now - last > 260)
        {
            source = instrument;
            Reset();
        }
        last = now;
        // A slowly falling per-band reference keeps quiet material dynamic without
        // amplifying numerical FFT leakage in empty bands.
        double floor = .12 * Math.Pow(10, p.GateDb / 20);
        raw = Math.Max(0, raw - floor);
        // A gated frame has no register. Keep the last audible key through its release.
        if (instrument == Instrument.Piano && raw > 0)
        {
            PianoKey = key;
        }
        // Normalizing every feature independently would make weak bleed as loud
        // as the lead instrument. Compare those six signals with the same mix.
        double input = instrument == Instrument.Auto ? raw : rms;
        reference += (input - reference) * (1 - Math.Exp(-dt / (input > reference ? 230 : 1600)));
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
        // The attack/release sliders still scale each instrument's articulation.
        var (attack, release) = instrument switch
        {
            Instrument.Kick => (10d, 130d),
            Instrument.Bass => (35d, 300d),
            Instrument.Vocal => (45d, 220d),
            Instrument.Cymbal => (5d, 180d),
            Instrument.Piano => (10d, 450d),
            Instrument.Guitar => (15d, 250d),
            _ => (19 * Math.Min(1, speed), 165 * speed)
        };
        double tau = target > value ? p.Attack * (attack / 19) : p.Release * (release / 165);
        value += (target - value) * (1 - Math.Exp(-dt / tau));
        return value;
    }
}
