using System.Globalization;
namespace DiskBeat.UI;

internal static class Labels
{
    public static string[] Modes { get; private set; } = [];
    public static string[] Descriptions { get; private set; } = [];
    public static string[] Roles { get; private set; } = [];
    public static string[] Instruments { get; private set; } = [];
    public static string[] Pages => [Strings.PageGeneral, Strings.PageAudio, Strings.PageMotion, Strings.PageAppearance,
        Strings.PageDrives, Strings.PageEffects, Strings.PageDiagnostics];

    public static bool Apply(UiLanguage language)
    {
        // Only override DiskBeat's resources. Explorer and regional number formats belong to Windows.
        bool chinese = language == UiLanguage.SimplifiedChinese ||
            (language == UiLanguage.System && CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh");
        var culture = CultureInfo.GetCultureInfo(chinese ? "zh-Hans" : "en");
        if (Strings.Culture == culture)
        {
            return false;
        }

        Strings.Culture = culture;
        Modes = [Strings.ModeNative, Strings.ModeSpectrum, Strings.ModePanic, Strings.ModeWave, Strings.ModeStereo,
            Strings.ModeConservation, Strings.ModeBattle, Strings.ModeSnake, Strings.ModeBreathing, Strings.ModeAllRed];
        Descriptions = [Strings.DescriptionNative, Strings.DescriptionSpectrum, Strings.DescriptionPanic,
            Strings.DescriptionWave, Strings.DescriptionStereo, Strings.DescriptionConservation, Strings.DescriptionBattle,
            Strings.DescriptionSnake, Strings.DescriptionBreathing, Strings.DescriptionAllRed];
        Instruments = [Strings.InstrumentAuto, Strings.InstrumentKick, Strings.InstrumentBass, Strings.InstrumentVocal,
            Strings.InstrumentCymbal, Strings.InstrumentPiano, Strings.InstrumentGuitar];
        Roles = [Strings.AutoRole, Strings.Kick, Strings.Bass, Strings.Vocals, Strings.Treble, Strings.Drop,
            Strings.Left, Strings.Right, Strings.CustomBand];
        return true;
    }
}
