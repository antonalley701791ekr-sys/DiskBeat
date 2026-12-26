using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DiskBeat.Overlay;

namespace DiskBeat.UI;

// Reuse the overlay artwork without a shell window, screen capture or audio
// playback. The silent examples make all six designs discoverable on one drive.
internal sealed class BandPreview : UniformGrid
{
    readonly List<Sample> samples = [];
    long last;
    bool showingExamples, rehearsing;

    public BandPreview()
    {
        Columns = 2;
        Margin = new Thickness(0, 4, 0, 6);
        foreach (var kind in Enum.GetValues<Instrument>())
        {
            if (kind == Instrument.Auto) { continue; }
            var sample = new Sample(kind);
            samples.Add(sample);
            Children.Add(sample);
        }
    }

    public bool Update(AudioFrame f, Preferences p, long now, bool rehearsal = false)
    {
        bool examples = f.Presence(now, p.Silence) <= 0;
        double dt = Math.Clamp(now - last, 1, 150);
        last = now;
        if (examples && showingExamples) { return false; }
        bool reset = showingExamples || rehearsal != rehearsing;
        showingExamples = examples;
        rehearsing = rehearsal;
        bool reduced = p.ReducedMotion || !SystemParameters.ClientAreaAnimation;
        foreach (var sample in samples)
        {
            if (reset) { sample.Reset(); }
            sample.Update(f, p, now, dt, examples, reduced);
        }
        return !examples;
    }

    sealed class Sample : DockPanel
    {
        const int Size = 104, BarWidth = 320, BarHeight = 22;
        readonly Instrument kind;
        readonly InstrumentIcon icon = new();
        readonly Envelope envelope = new();
        readonly uint[] strip = new uint[BarWidth * BarHeight];
        readonly uint[] image = new uint[Size * Size];
        readonly WriteableBitmap art = new(Size, Size, 192, 192, PixelFormats.Bgra32, null);
        readonly WriteableBitmap bar = new(BarWidth, BarHeight, 192, 192, PixelFormats.Bgra32, null);

        public Sample(Instrument kind)
        {
            this.kind = kind;
            Margin = new Thickness(0, 3, 18, 3);
            Children.Add(new Image { Source = art, Width = 52, Height = 52, Margin = new Thickness(0, 0, 10, 0) });
            var detail = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            detail.Children.Add(new TextBlock { Text = Labels.Instruments[(int)kind], FontWeight = FontWeights.SemiBold });
            detail.Children.Add(new Image { Source = bar, Stretch = Stretch.Fill, Height = 11, Margin = new Thickness(0, 5, 0, 0) });
            Children.Add(detail);
        }

        public void Reset() => envelope.Reset();

        public void Update(AudioFrame f, Preferences p, long now, double dt, bool examples, bool reduced)
        {
            var band = Band.ForInstrument(kind);
            bool audible = f.Audible(now);
            double value = examples ? .74 : envelope.Follow(audible ? f.Instruments[kind] : 0, band.Gain(p),
                dt, now, p, band, kind, audible ? f.Rms : 0, f.Instruments.Key);
            var music = Performance.Play(kind, value, examples ? 4 : envelope.PianoKey, examples ? 0 : now, !examples && reduced);
            icon.Frame(music, Size, 0xffffffff).CopyTo(image);
            art.WritePixels(new(0, 0, Size, Size), image, Size * 4, 0);
            Array.Fill(strip, 0xffe6ebf1);
            InstrumentBar.Paint(strip, BarWidth, (int)(value * BarWidth), BarHeight, InstrumentBar.Accent(kind), music);
            bar.WritePixels(new(0, 0, BarWidth, BarHeight), strip, BarWidth * 4, 0);
        }
    }
}
