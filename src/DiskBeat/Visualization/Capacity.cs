using System.Globalization;
using System.Text.RegularExpressions;
namespace DiskBeat.Visualization;

internal static class Capacity
{
    internal static long Free(long total, double used)
    {
        if (total <= 0)
        {
            return 0;
        }

        if (!double.IsFinite(used))
        {
            throw new ArgumentOutOfRangeException(nameof(used));
        }

        return total - (long)decimal.Round(total * (decimal)Math.Clamp(used, 0, 1), 0, MidpointRounding.AwayFromZero);
    }

    internal static bool IsRed(long total, long free, bool red, double trigger = 10, double clear = 12)
    {
        long boundary = (long)decimal.Round(total * (decimal)(red ? clear : trigger) / 100m, 0, MidpointRounding.AwayFromZero);
        return red ? free < boundary : free <= boundary;
    }
    static readonly string[] Units = ["B", "KB", "MB", "GB", "TB", "PB", "EB"];
    public static bool Chinese => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh";
    public static string Space(long available, long total, bool autoUnit = true) =>
        string.Format(Strings.Space, Format(available, autoUnit), Format(total));

    public static string Format(long bytes, bool autoUnit = true, bool nativeUnits = false)
    {
        decimal n = Math.Max(0, bytes);
        int i = 0;
        while (n >= 1024 && i < Units.Length - 1)
        {
            n /= 1024;
            i++;
        }
        if (!autoUnit)
        {
            n = Math.Max(0, bytes) / 1073741824m;
            i = 3;
        }
        if (i == 0)
        {
            // A real drive keeps Explorer's own localized suffix, even if the app uses a different language.
            return nativeUnits ? $"{n} {(Chinese ? "字节" : n == 1 ? "byte" : "bytes")}" :
                string.Format(n == 1 ? Strings.OneByte : Strings.Bytes, n);
        }

        int places = n >= 100 ? 0 : n >= 10 ? 1 : 2;
        return decimal.Round(n, places, MidpointRounding.ToZero).ToString(places switch
        {
            0 => "F0",
            1 => "F1",
            _ => "F2"
        }, CultureInfo.CurrentCulture) + " " + Units[i];
    }

    static readonly Regex Prefix = new(@"^[\s\u200e\u200f]*[\d.,\s\u00a0]+(?:[KMGTPE]B|bytes?|字节|位元組|[KMGTPE]o|[КМГТП]Б)\s*", RegexOptions.IgnoreCase);
    public static (string Value, string Suffix) Parts(DriveTile tile)
    {
        var match = Prefix.Match(tile.NativeText);
        if (match.Success && match.Length < tile.NativeText.Length)
        {
            return (match.Value.Trim(), tile.NativeText[match.Length..]);
        }

        return (Format(tile.Available, nativeUnits: true), (Chinese ? "可用，共 " : "free of ") + Format(tile.Total, nativeUnits: true));
    }
}

// The only mutable quantity that both text and bar consume is free bytes.
internal readonly record struct Visual(long Free, double Red, double Presence = 1, Performance Music = default)
{
    // Playback strength and visibility of the static theme are independent. In particular,
    // zero presence also occurs for disabled, selected and temporarily revealed drives.
    public bool AtRest { get; init; }
    public bool Visible(Preferences p) => AtRest ? p.StaticBand : Presence > 0 && p.HasPlaybackVisuals;
    public double Used(long total) => 1 - Math.Clamp(Free, 0, total) / (double)total;
}
