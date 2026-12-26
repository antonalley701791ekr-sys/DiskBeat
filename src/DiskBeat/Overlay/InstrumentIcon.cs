using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace DiskBeat.Overlay;

// One small, bounded sprite strip per tile. GDI+ is only involved on a cache
// miss. Once warm the animation is just a row copy into the existing DIB.
internal sealed class InstrumentIcon
{
    readonly uint[]?[] frames = new uint[11][];
    (Instrument Kind, int Size, uint Background) style;

    public ReadOnlySpan<uint> Frame(Performance music, int size, uint background)
    {
        if (size is < 1 or > 192 || music.Kind == Instrument.Auto)
        {
            return [];
        }
        var next = (music.Kind, size, background);
        if (style != next)
        {
            style = next;
            Array.Clear(frames);
        }
        // Reuse the same ten active frames for both directions of the swing.
        // Sustained strings still move at constant energy; frame zero is at rest.
        int Swing(int cycles) => music.Energy < .05 ? 0 :
            1 + (int)Math.Round(4.5 * (1 + music.Energy * Math.Sin(music.Phase * cycles)));
        int index = music.Kind switch
        {
            Instrument.Piano => music.Energy < .1 ? 0 : Math.Clamp(music.Key, 0, 9) + 1,
            Instrument.Bass => Swing(2),
            Instrument.Guitar => Swing(4),
            _ => (int)Math.Round(music.Energy * 10)
        };
        return frames[index] ??= Rasterize(music.Kind, index, size, background);
    }

    static unsafe uint[] Rasterize(Instrument kind, int index, int size, uint background)
    {
        int side = size * 3;
        using var art = new Bitmap(side, side);
        using (var g = Graphics.FromImage(art))
        {
            g.Clear(Color.FromArgb((int)background));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.ScaleTransform(side / 128f, side / 128f);
            var painter = new Painter(g);
            painter.Drive(kind, index);
        }
        var pixels = new uint[size * size];
        fixed (uint* address = pixels)
        {
            using var icon = new Bitmap(size, size, size * 4, PixelFormat.Format32bppPArgb, (nint)address);
            using var g = Graphics.FromImage(icon);
            g.Clear(Color.FromArgb((int)background));
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(art, new Rectangle(0, 0, size, size));
        }
        return pixels;
    }

    // All instruments share the same 128-unit perspective, chamfered metal
    // enclosure, recessed front slot and status light. No shell icons are changed.
    sealed class Painter(Graphics g)
    {
        static Color Ink(int rgb) => Color.FromArgb(rgb | unchecked((int)0xff000000));
        static LinearGradientBrush Ramp(float y, float height, int top, int bottom) =>
            new(new PointF(0, y - 1), new PointF(0, y + height + 1), Ink(top), Ink(bottom));

        void Line(int rgb, float width, float x, float y, float x2, float y2)
        {
            using var pen = new Pen(Ink(rgb), width) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(pen, x, y, x2, y2);
        }

        void Oval(float x, float y, float w, float h, int top, int bottom)
        {
            using var b = Ramp(y, h, top, bottom);
            g.FillEllipse(b, x, y, w, h);
        }

        void Box(float x, float y, float w, float h, float radius, int top, int bottom)
        {
            using var b = Ramp(y, h, top, bottom);
            g.FillRoundedRectangle(b, new RectangleF(x, y, w, h), new SizeF(radius, radius));
        }

        void Shape(int top, int bottom, params PointF[] points)
        {
            float y = points.Min(pt => pt.Y);
            using var b = Ramp(y, points.Max(pt => pt.Y) - y, top, bottom);
            g.FillPolygon(b, points);
        }

        public void Drive(Instrument kind, int index)
        {
            float energy = index * .1f;
            float swing = index == 0 ? 0 : (index - 5.5f) / 4.5f;
            using var shadow = new SolidBrush(Color.FromArgb(35, 20, 29, 47));
            g.FillEllipse(shadow, 6, 105, 116, 17);
            Box(4, 87, 120, 30, 8, 0x8297b2, 0x364155);
            Box(5, 88, 118, 26, 7, 0xf9fbff, 0x91a3bc);
            Shape(0x56677d, 0x879ab3, new(4, 94), new(21, 57), new(107, 57), new(124, 94));
            Shape(0xb4c4d8, 0xf6f9ff, new(6, 92), new(22, 58), new(106, 58), new(122, 92));
            Line(0xffffff, 2, 8, 93, 120, 93);
            Box(9, 97, 110, 14, 4, 0x243044, 0x47556c);
            Line(0x172237, 4, 17, 104, 65, 104);
            Line(0x6a7890, 1, 17, 107, 65, 107);
            for (int i = 0; i < 3; i++)
            {
                Line(0x101e32, 2, 80 + i * 5, 102, 80 + i * 5, 106);
            }
            Box(100, 101, 13, 6, 3, 0x101f32, 0x5c6e85);
            Box(101, 102, 11, 4, 2, index > 0 ? 0xc2fff5 : 0x8ba4aa, index > 0 ? 0x0af5a1 : 0x407767);
            g.FillEllipse(shadow, 15, 76, 98, 16);
            switch (kind)
            {
                case Instrument.Kick: Drum(energy); break;
                case Instrument.Bass: Strings(true, swing); break;
                case Instrument.Vocal: Microphone(energy); break;
                case Instrument.Cymbal: Hats(energy); break;
                case Instrument.Piano: Keys(index - 1); break;
                case Instrument.Guitar: Strings(false, swing); break;
            }
        }

        void Drum(float energy)
        {
            g.TranslateTransform(64, 49);
            g.ScaleTransform(1 + .075f * energy, 1 + .075f * energy);
            g.TranslateTransform(-64, -49);
            Oval(37, 8, 73, 77, 0x654031, 0x612810);
            Box(48, 9, 29, 75, 4, 0xffbb58, 0x9a310f);
            Oval(39, 10, 69, 73, 0xffcf7f, 0xd14a10);
            for (int i = 0; i < 3; i++)
            {
                int x = i == 1 ? 88 : 83, y = 25 + i * 21;
                Line(0x7c391f, 5, x, y, x + 15, y - 3);
                Line(0xffedd2, 2, x, y - 1, x + 15, y - 4);
            }
            Oval(17, 10, 77, 81, 0xa74318, 0x5d2216);
            Oval(19, 12, 73, 77, 0xffbd55, 0xeb490a);
            Oval(25, 18, 61, 65, 0x54251b, 0xffd18a);
            Oval(28, 21, 55, 59, 0xfffcf2, 0xffce87);
            Oval(63, 58, 12, 12, 0x302d3b, 0x705049);
            for (int i = 0; i < 8; i++)
            {
                float x = 53 + 33 * MathF.Cos(i * MathF.PI / 4), y = 48 + 35 * MathF.Sin(i * MathF.PI / 4);
                Oval(x, y, 5, 5, 0xffffff, 0xb5a198);
            }
            float strike = 40 + 12 * energy;
            Line(0xab571f, 5, 10, 19, 47, strike);
            Line(0xffcd7a, 3, 10, 18, 47, strike - 1);
            Oval(41, strike - 7, 12, 12, 0x595563, 0x232635);
        }

        void Microphone(float energy)
        {
            Oval(40, 77, 48, 13, 0x61738d, 0x172b46);
            Oval(43, 77, 42, 8, 0xd3f8ff, 0x5394ab);
            Box(59, 65, 10, 18, 2, 0x1d354e, 0x6e98af);
            Box(33, 39, 62, 35, 16, 0x16d8ee, 0x03638a);
            Box(39, 35, 50, 32, 13, 0x616c7c, 0xd7e9eb);
            Box(42, 4, 44, 61, 20, 0x38617a, 0x064364);
            Box(44, 6, 40, 56, 18, 0xf2ffff, 0x60daef);
            for (int i = 0; i < 5; i++)
            {
                float x = i == 0 || i == 4 ? 53 : 49, y = 17 + i * 8;
                Line(0x0a4867, 4, x, y, 60, y);
                Line(0x0a4867, 4, 68, y, 128 - x, y);
            }
            Line(0xffffff, 2, 63, 13, 63, 53);
            foreach (int side in new[] { -1, 1 })
            {
                Oval(60 + side * 29, 39, 8, 8, 0xe8ffff, 0x497c9b);
                for (int i = 0; i < 3; i++)
                {
                    float x = 64 + side * (39 + i * 7), h = 3 + (i == 1 ? 17 : 9) * energy;
                    Line(0x08a4c7, 4, x, 40 - h, x, 40 + h);
                }
            }
        }

        void Hats(float energy)
        {
            Oval(42, 77, 44, 11, 0x838897, 0x373e50);
            Line(0x4c5367, 8, 64, 48, 64, 81);
            Line(0xfafcff, 2, 63, 48, 63, 81);
            Oval(15, 43, 98, 25, 0xf6a316, 0x854009);
            Oval(15, 41, 98, 22, 0xffc143, 0xffe87a);
            Oval(21, 43, 86, 17, 0x8d4e17, 0xb16a10);
            g.TranslateTransform(64, 37 - 6 * energy);
            g.RotateTransform(-4 - 10 * energy);
            g.TranslateTransform(-64, -37);
            Oval(12, 23, 104, 31, 0xbf7520, 0x894505);
            Oval(12, 20, 104, 30, 0xe79412, 0xffe96e);
            Oval(16, 22, 96, 26, 0xffe785, 0xffb21a);
            for (int i = 0; i < 3; i++)
            {
                using var pen = new Pen(Ink(0xd58a16), 1);
                g.DrawEllipse(pen, 22 + i * 7, 24 + i * 2, 84 - i * 14, 21 - i * 4);
            }
            Shape(0xfffbbb, 0xffdf68, new(61, 34), new(31, 46), new(51, 48));
            Oval(47, 18, 34, 21, 0xfff7b0, 0xda8107);
            Oval(56, 20, 16, 8, 0x515975, 0x302519);
            Line(0x555566, 6, 64, 7, 64, 22);
            Line(0xfbf6e0, 2, 63, 7, 63, 21);
        }

        void Keys(int key)
        {
            Box(20, 13, 88, 67, 9, 0x334f90, 0x0e1e3a);
            Box(22, 15, 84, 42, 8, 0x538df1, 0x1a3973);
            Box(29, 24, 70, 12, 4, 0x233054, 0x111932);
            for (int j = 0; j < 3; j++)
            {
                Oval(33 + j * 9, 27, 6, 6, 0xffffff, 0x88a6c1);
            }
            Line(0x6bebff, 3, 77, 30, 92, 30);
            Box(11, 63, 106, 24, 5, 0x3c5381, 0x10182b);
            Shape(0x0d203b, 0x151d32, new(11, 70), new(20, 42), new(108, 42), new(117, 70));
            for (int i = 0; i < 10; i++)
            {
                float x = 23 + i * 8.2f, y = 80 + (key == i ? 4 : 0);
                Shape(key == i ? 0x2877f9 : 0xb7cdec, key == i ? 0x62ceff : 0xffffff,
                    new(x, 45), new(x + 7, 45), new(23 + i * 10, y), new(15 + i * 10, y));
            }
            for (int i = 1; i < 10; i++)
            {
                if (i is 3 or 7) { continue; }
                float x = 23 + i * 8.2f, end = 19 + i * 9f;
                Shape(0x172343, 0x020819, new(x - 3, 44), new(x + 3, 44), new(end + 3, 66), new(end - 4, 66));
            }
        }

        void Strings(bool bass, float swing)
        {
            g.TranslateTransform(42, 63);
            g.RotateTransform(-33 - 3 * swing);
            g.ScaleTransform(.94f, .94f);
            g.TranslateTransform(-41, -65);
            using var body = new GraphicsPath();
            if (bass)
            {
                body.AddBezier(12, 65, 12, 42, 30, 31, 48, 43);
                body.AddBezier(48, 43, 60, 50, 66, 33, 76, 43);
                body.AddBezier(76, 43, 69, 54, 48, 59, 68, 76);
                body.AddBezier(68, 76, 52, 72, 54, 86, 39, 88);
                body.AddBezier(39, 88, 23, 89, 12, 81, 12, 65);
            }
            else
            {
                body.AddPolygon(new PointF[] { new(11, 41), new(54, 46), new(76, 36), new(61, 55),
                    new(60, 71), new(73, 84), new(44, 81), new(15, 85), new(24, 65) });
            }
            using var paint = Ramp(33, 60, bass ? 0xcd8bff : 0xff8671, bass ? 0x6019af : 0xba1234);
            using var rim = new Pen(Ink(bass ? 0x451578 : 0x991831), 3);
            g.DrawPath(rim, body);
            g.FillPath(paint, body);
            Shape(0xffffff, 0xe2deef, new(32, 55), new(58, 50), new(52, 59), new(59, 76), new(35, 71));
            Box(51, 56, 72, 15, 2, 0x3e2942, 0x1d1b2a);
            for (int i = 0; i < 8; i++)
            {
                Line(0xaf937e, 1.6f, 58 + 7 * i, 57, 58 + 7 * i, 70);
            }
            Shape(bass ? 0x9941d4 : 0xfa5145, bass ? 0x572195 : 0xb6162e,
                new(112, 57), new(132, 53), new(128, 68), new(113, 71));
            for (int i = 0; i < 3; i++)
            {
                Oval(112 + i * 6, 53 - i, 4, 5, 0xffe9ca, 0x78697a);
            }
            Box(29, 54, 6, 19, 2, 0x655471, 0x211d30);
            Box(42, 54, 6, 19, 2, 0x4f455c, 0x211d30);
            int count = bass ? 4 : 6;
            for (int i = 0; i < count; i++)
            {
                float y = 58 + i * 11f / (count - 1);
                Line(0xffeccc, bass ? 1.3f : .85f, 31, y, 121, y);
            }
            Oval(33, 77, 5, 5, 0xffecab, 0xe6a21b);
        }
    }
}
