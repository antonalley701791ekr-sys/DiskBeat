using System;
using System.Drawing;
using System.Drawing.Imaging;
using DiskBeat.Configuration;
using DiskBeat.Overlay;
using DiskBeat.Visualization;

// Export the same 11 discrete poses that the native overlay caches. No desktop
// access, Explorer window, audio device or user configuration is involved.
internal static class WebSprites
{
    public static unsafe void Export(string path)
    {
        const int side = 112, poses = 11;
        using var sheet = new Bitmap(side * poses, 6 * side, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(sheet);
        for (int row = 0; row < 6; row++)
        {
            var kind = (Instrument)(row + 1);
            var icon = new InstrumentIcon();
            for (int pose = 0; pose < poses; pose++)
            {
                double energy = pose / 10d, phase = 0;
                if (pose > 0 && kind is Instrument.Bass or Instrument.Guitar)
                {
                    energy = 1;
                    phase = Math.Asin((pose - 5.5) / 4.5) / (kind == Instrument.Bass ? 2 : 4);
                }
                var pixels = icon.Frame(new Performance(kind, energy, pose - 1, phase), side, 0);
                fixed (uint* address = pixels)
                {
                    using var frame = new Bitmap(side, side, side * 4, PixelFormat.Format32bppPArgb, (nint)address);
                    g.DrawImageUnscaled(frame, pose * side, row * side);
                }
            }
        }
        sheet.Save(path, ImageFormat.Png);
    }
}
