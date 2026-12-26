using System.Drawing;
using System.Globalization;
using DiskBeat.UI;

namespace DiskBeat.Overlay;

internal sealed unsafe partial class Layer
{
    (string Instrument, string Name, string Letter, string? Label, Size Size, bool Virtual)? titleKey;
    string? fittedTitle;

    // The alias is an overlay only. Never guess the bounds of Explorer's title
    // or replace a real label when the volume could not be queried.
    internal string? InstrumentTitle(DriveTile tile, Instrument kind)
    {
        var title = tile.Title;
        if (kind == Instrument.Auto || tile.Selected || title.Width <= TextInset || title.Height <= 0 ||
            !tile.Item.Contains(title) || title.Bottom > tile.Bar.Top || title.IntersectsWith(tile.Icon) ||
            (!tile.IsVirtual && tile.VolumeLabel == null))
        {
            return null;
        }

        var instrument = Labels.Instruments[(int)kind];
        var key = (instrument, tile.Name, tile.Letter, tile.VolumeLabel, title.Size, tile.IsVirtual);
        if (titleKey != key)
        {
            titleKey = key;
            // VirtualTiles appends the visible '(E:)' or a slot number after a
            // space. Its internal V1: key must never leak into the visible title.
            string suffix = tile.IsVirtual ? tile.Name[(tile.Name.LastIndexOf(' ') + 1)..] : $"({tile.Letter})";
            fittedTitle = FitTitle(instrument, tile.IsVirtual ? null : tile.VolumeLabel, suffix, title.Size);
        }
        return fittedTitle;
    }

    string? FitTitle(string instrument, string? label, string suffix, Size room)
    {
        int available = room.Width - TextInset * 2;
        string shortTitle = $"{instrument} {suffix}";
        var size = Measure(shortTitle);
        if (size.Width > available || size.Height > room.Height + 2)
        {
            return null;
        }
        if (string.IsNullOrWhiteSpace(label))
        {
            return shortTitle;
        }

        // Trim only the description and only at grapheme boundaries. DT_END_ELLIPSIS
        // on the entire string would discard the drive letter first.
        string full = $"{instrument} · {label} {suffix}";
        if (Measure(full).Width <= available)
        {
            return full;
        }
        var starts = StringInfo.ParseCombiningCharacters(label);
        for (int i = starts.Length - 1; i > 0; i--)
        {
            string shortened = $"{instrument} · {label[..starts[i]]}… {suffix}";
            if (Measure(shortened).Width <= available)
            {
                return shortened;
            }
        }
        return shortTitle;
    }

    void DrawTitle(Rectangle title, string name)
    {
        // Explorer aligns the name to the top of System.ItemNameDisplay, not to the bar.
        var rect = new Win.Rect { L = title.Left + TextInset, T = title.Top, R = title.Right, B = title.Bottom };
        Win.SetTextColor(dc, (background & 0xff0000) < 0x800000 ? 0xffffffu : 0u);
        const uint singleLine = 0x20, noPrefix = 0x800, endEllipsis = 0x8000;
        Win.DrawText(dc, name, name.Length, ref rect, singleLine | noPrefix | endEllipsis);
    }
}
