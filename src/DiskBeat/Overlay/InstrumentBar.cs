using static DiskBeat.Overlay.Layer;

namespace DiskBeat.Overlay;

internal static class InstrumentBar
{
    public static uint Accent(Instrument kind) => kind switch
    {
        Instrument.Kick => 0xffee6318,
        Instrument.Bass => 0xff863bce,
        Instrument.Vocal => 0xff008aa8,
        Instrument.Cymbal => 0xffd99109,
        Instrument.Piano => 0xff306ed4,
        Instrument.Guitar => 0xffdc3048,
        _ => 0xff26a0da
    };

    // Only touch the occupied interval: every pattern has exactly the same
    // right edge as the free-byte value, even in conservation and wave modes.
    public static void Paint(Span<uint> pixels, int stride, int filled, int h, uint ink, Performance music)
    {
        if (h < 1 || filled < 1)
        {
            return;
        }
        const uint white = 0xffffffff, navy = 0xff14213d;
        var peak = Blend(ink, white, .91);
        var light = Blend(ink, white, .52);
        var shade = Blend(ink, navy, .42);
        var dark = Blend(ink, navy, .86);
        for (int y = 0; y < h; y++)
        {
            double row = (double)y / h;
            var color = row < .5 ? Blend(light, ink, .42 + row) : Blend(ink, shade, row - .5);
            pixels.Slice(y * stride, filled).Fill(color);
        }
        int mid = h / 2, unit = Math.Max(1, h / 10);
        double level = music.Energy, phase = music.Phase;
        switch (music.Kind)
        {
            case Instrument.Kick:
                // An impact near the leading edge followed by a damped tail.
                int center = filled - 1 - (int)((1 - level) * h * 2);
                for (int x = 0; x < filled; x++)
                {
                    double dx = (center - x) / (double)h;
                    double pulse = Math.Exp(-Math.Abs(dx) * 1.6) * Math.Cos(9 * dx);
                    int r = (int)(Math.Abs(pulse) * (.28 + .72 * level) * mid);
                    for (int y = mid - r; y <= Math.Min(mid + r, h - 1); y++)
                    {
                        pixels[y * stride + x] = r > 0 ? peak : light;
                    }
                }
                break;
            case Instrument.Bass:
                for (int x = 0; x < filled; x++)
                {
                    double wave = Math.Sin(x * 2.4 / h + 4 * phase) * level;
                    for (int i = 0; i < 4; i++)
                    {
                        int y = (int)(h * (.14 + i * .24 + .11 * wave));
                        pixels[y * stride + x] = i % 2 == 0 ? peak : light;
                    }
                }
                break;
            case Instrument.Vocal:
                int step = Math.Max(3, h / 3);
                for (int x = 0; x < filled; x += step)
                {
                    double a = Math.Sin(x * .52 / step + 2 * phase) * Math.Cos(x * 1.15 / step - phase);
                    int r = (int)(mid * (.12 + (.34 + .54 * level) * Math.Abs(a)));
                    for (int y = mid - r; y <= Math.Min(mid + r, h - 1); y++)
                    {
                        pixels.Slice(y * stride + x, Math.Min(step - unit, filled - x)).Fill(peak);
                    }
                }
                break;
            case Instrument.Cymbal:
                int gap = Math.Max(4, h / 2);
                for (int i = 0; i * gap < filled; i++)
                {
                    int length = (int)(h * (.24 + .34 * (1 + Math.Sin(i * 2.4 + phase * 5))));
                    for (int y = 0; y < length; y++)
                    {
                        int x = i * gap + (h - y) / 4;
                        if (x < filled)
                        {
                            pixels.Slice(y * stride + x, Math.Min(unit * 2, filled - x)).Fill(i % 3 == 0 ? peak : light);
                        }
                    }
                }
                break;
            case Instrument.Piano:
                int keyWidth = Math.Max(4, (int)(h * .75));
                for (int x = 0; x < filled; x++)
                {
                    int key = x / keyWidth, offset = x % keyWidth;
                    bool black = (key % 7 is not (0 or 3) && offset < keyWidth / 4) ||
                        (key % 7 is not (2 or 6) && offset >= keyWidth * 3 / 4);
                    bool down = level > .1 && key % 10 == music.Key;
                    for (int y = 0; y < h; y++)
                    {
                        pixels[y * stride + x] = black && y < h * 3 / 5 ? dark : offset == 0 ? shade :
                            down || y >= h - 2 * unit ? ink : light;
                    }
                }
                break;
            case Instrument.Guitar:
                int previous = mid;
                for (int x = 0; x < filled; x++)
                {
                    double t = x * 4.3 / h;
                    double wave = Math.Sin(t + 5 * phase) * .66 + Math.Sin(t * 3 - 7 * phase) * .34;
                    int end = Math.Clamp(mid + (int)(wave * (.24 + .76 * level) * mid), 0, h - 1);
                    for (int y = Math.Min(previous, end); y <= Math.Max(previous, end); y++)
                    {
                        pixels[y * stride + x] = peak;
                    }
                    previous = end;
                }
                break;
        }
    }
}
