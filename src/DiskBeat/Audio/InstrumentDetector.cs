namespace DiskBeat.Audio;

// Overlapping feature responses, not separated tracks. Values are amplitudes,
// so all six can use the same gate, sensitivity and RMS reference.
internal readonly record struct InstrumentSignals(double Kick, double Bass, double Vocal, double Cymbal,
    double Piano, double Guitar, int Key)
{
    public double this[Instrument instrument] => instrument switch
    {
        Instrument.Kick => Kick,
        Instrument.Bass => Bass,
        Instrument.Vocal => Vocal,
        Instrument.Cymbal => Cymbal,
        Instrument.Piano => Piano,
        Instrument.Guitar => Guitar,
        _ => 0
    };
}

// Reuse the stereo FFT. Only the 155–4500 Hz bins are read from attacks; each is
// overwritten every frame. No extra FFT, look-ahead, allocations or mono downmix.
internal struct InstrumentDetector(int rate, int size, double[] attacks)
{
    double lowRise, midRise, voiceRise, biteRise, highRise, peak, highPeak;
    int attackBin;

    // Vibrato moves a peak across bins. Compare with the previous local maximum,
    // not just the previous sample at this bin. A Hann tone at a bin center has
    // power ratios 1/4 : 1 : 1/4, so 2/3 of their sum estimates its peak power
    // even when the previous pitch lay between bins.
    static double Onset(double amplitude, double left, double center, double right)
    {
        double prior = Math.Max(center, Math.Max(left, right));
        if (amplitude <= prior) { return 0; }
        double power3 = left * left + center * center + right * right;
        prior = Math.Max(prior, Math.Sqrt(power3 * (2d / 3)));
        return Math.Max(0, amplitude - prior);
    }

    public void Add(int bin, double amplitude, double oldLeft, double oldCenter, double oldRight)
    {
        int position = bin * rate;
        if (position < 20 * size || position >= 16000 * size) { return; }
        double rise = Onset(amplitude, oldLeft, oldCenter, oldRight);
        double change = rise * rise;
        if (position < 155 * size)
        {
            lowRise += change;
        }
        else if (position < 4500 * size)
        {
            midRise += change;
            if (position < 2400 * size) { voiceRise += change; }
            if (position >= 1800 * size) { biteRise += change; }
            peak = Math.Max(peak, amplitude);
            attacks[bin] = rise;
            if (rise > attacks[attackBin]) { attackBin = bin; }
        }
        else
        {
            highRise += change;
            highPeak = Math.Max(highPeak, amplitude);
        }
    }

    // A loud harmonic need not be the fundamental. Consider subharmonics of the
    // strongest *new* peak only if both the root and another overtone rose with it.
    // This avoids assigning the key of a louder but already sustained voice.
    readonly int Register()
    {
        double center = attackBin;
        if (attackBin > 0 && attackBin + 1 < attacks.Length)
        {
            // Three-bin interpolation for the Hann window.
            double left = attacks[attackBin - 1], right = attacks[attackBin + 1];
            center += 2 * (right - left) / (left + 2 * attacks[attackBin] + right);
        }
        double root = center, best = 0;
        for (int harmonic = 2; harmonic <= 4; harmonic++)
        {
            double candidate = center / harmonic;
            if (candidate * rate < 155 * size) { break; }
            double strength = NearbyPeak(candidate);
            if (strength < .2 * attacks[attackBin]) { continue; }
            double support = 0;
            for (int multiple = 2; multiple <= 4; multiple++)
            {
                if (multiple != harmonic) { support = Math.Max(support, NearbyPeak(candidate * multiple)); }
            }
            if (support >= .16 * attacks[attackBin] && strength + support > best)
            {
                best = strength + support;
                root = candidate;
            }
        }
        return Math.Clamp((int)(Math.Log2(root * rate / size / 155) * 2), 0, 9);
    }

    readonly double NearbyPeak(double bin)
    {
        int i = (int)Math.Round(bin);
        return i < 1 || i + 1 >= attacks.Length ? 0 : Math.Max(attacks[i], Math.Max(attacks[i - 1], attacks[i + 1]));
    }

    public readonly InstrumentSignals Measure(AudioFrame f, double dt, double sensitivity, InstrumentSignals last, double previousLow)
    {
        double low = f.Band(20, 155), body = f.Band(155, 450), mid = f.Band(155, 4500);
        double presence = f.Band(450, 2400), bite = f.Band(1800, 4500), air = f.Band(4500, 16000);
        double Rise(double delta, double energy) => Math.Min(1, Math.Sqrt(delta) * sensitivity / Math.Max(.00001, energy));
        static double Concentration(double maximum, double energy) =>
            Math.Clamp((maximum / Math.Max(.00001, energy) - .15) / .42, 0, 1);

        // Sliding or changing a bass note moves energy to other bins without making
        // the whole low band louder. A kick needs both positive flux and real growth.
        double growth = Math.Max(0, low - previousLow) / Math.Max(.00001, low);
        double thump = Math.Min(Rise(lowRise, low), 1.6 * sensitivity * growth);
        double kick = low * Math.Max(0, thump - .08) * 1.6;
        double bass = (low + .65 * body) * (1 - .85 * thump);

        // A sustained narrow whistle has neither an onset nor broadband shimmer.
        double spread = 1 - Math.Min(1, 1.5 * highPeak / Math.Max(.00001, air));
        double cymbal = air * (.025 + spread + 1.15 * Rise(highRise, air));

        // Keep vocal and pick attacks local: an upper-mid transient should not
        // suppress a held lower voice. Broadband noise is weak evidence for keys.
        double tonal = Concentration(peak, mid);
        double voice = Rise(voiceRise, f.Band(155, 2400));
        double vocal = (.4 * body + 1.25 * presence) * (1 - .8 * voice) * (.18 + .82 * tonal);
        double guitar = (bite * (.4 + 1.35 * Rise(biteRise, bite)) + .12 * presence) * (.23 + .77 * tonal);
        double pitched = Concentration(attacks[attackBin], Math.Sqrt(midRise));
        double bright = biteRise / Math.Max(1e-10, midRise);
        double strike = Rise(midRise, mid) * pitched * (1.3 - .85 * bright);
        double piano = mid * (.065 * tonal + strike);

        // Hold brief attacks across paint intervals, without moving a decaying
        // key to the register of an unrelated sustained tone or faint leakage.
        double tail = Math.Exp(-dt / 48);
        int key = strike > .035 && piano >= last.Piano * tail ? Register() : last.Key;
        return new(Math.Max(kick, last.Kick * tail), bass, vocal, Math.Max(cymbal, last.Cymbal * tail),
            Math.Max(piano, last.Piano * tail), Math.Max(guitar, last.Guitar * tail), key);
    }
}
