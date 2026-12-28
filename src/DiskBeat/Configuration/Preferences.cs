namespace DiskBeat.Configuration;

internal enum UiLanguage
{
    System, SimplifiedChinese, English
}
internal enum Mode
{
    Native, Spectrum, Panic, Wave, Stereo, Conservation, Battle, Snake, Breathing, AllRed
}
internal enum Role
{
    Auto, Kick, Bass, Voice, Treble, Drop, Left, Right, Custom
}
internal enum Instrument
{
    Auto, Kick, Bass, Vocal, Cymbal, Piano, Guitar
}
internal enum Direction
{
    Forward, Reverse, Bounce
}
internal sealed class DrivePreferences
{
    // Null keeps the shared capacity used by older settings files.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public long? VirtualSizeGb { get; set; }
    public bool Enabled { get; set; } = true;
    public Role Role { get; set; }
    public Instrument Instrument { get; set; }
    public double Low { get; set; } = 20;
    public double High { get; set; } = 120;
    public double Gain { get; set; } = 1;
    public double Intensity { get; set; } = 1;
}
internal sealed partial class Preferences
{
    // Keep the property initializers below for older JSON files with omitted keys.
    // A new or reset profile must not change Explorer's view or sort order on its own.
    public static Preferences Fresh() => new() { AutoTiles = false, HideOtherDevices = false };

    public UiLanguage Language { get; set; } = UiLanguage.System;
    public Mode Mode { get; set; } = Mode.Spectrum;
    public bool DiskBand { get; set; }
    public bool ShowInstrumentNames { get; set; } = true;
    public bool KeepBandWhenSilent { get; set; } = true;
    internal bool StaticBand => DiskBand && KeepBandWhenSilent;
    internal bool HasPlaybackVisuals => DiskBand || AnimateBar || AnimateText;
    public bool AnimateBar { get; set; } = true;
    public bool AnimateText { get; set; } = true;
    public bool ColorNumbers { get; set; } = true;
    public bool AutoUnits { get; set; } = true;
    public bool ColorChange { get; set; } = true;
    public bool SmoothColor { get; set; } = true;
    public double ColorTime { get; set; } = 45;
    public double RedAt { get; set; } = 10;
    public double BlueAt { get; set; } = 12;
    public string Blue { get; set; } = "#26A0DA";
    public string Red { get; set; } = "#DA2626";
    public string EndpointId { get; set; } = "";
    public bool Agc { get; set; } = true;
    public double Sensitivity { get; set; } = 1;
    public double BassBoost { get; set; } = 1.16;
    public double GateDb { get; set; } = -65;
    public double BeatSensitivity { get; set; } = 1;
    public double Attack { get; set; } = 19;
    public double Release { get; set; } = 165;
    public double PeakHold { get; set; } = 42;
    public double Intensity { get; set; } = 1;
    public double MinUsed { get; set; } = 1;
    public double MaxUsed { get; set; } = 100;
    public double Elasticity { get; set; } = .08;
    public bool LowPower { get; set; }
    public double Silence { get; set; } = 1000;
    public bool AnimateInBackground { get; set; } = true;
    public bool AutoTiles { get; set; } = true;
    public bool HideOtherDevices { get; set; } = true;
    public bool Proximity { get; set; } = false;
    public bool AllNearby { get; set; }
    public double Radius { get; set; } = 10;
    public double ReturnTime { get; set; } = 100;
    public double LeaveWait { get; set; } = 240;
    public bool BeatFlash { get; set; } = true;
    public bool GlobalFlash { get; set; }
    public bool Extreme { get; set; }
    public bool AutoSwitch { get; set; }
    public double SwitchSeconds { get; set; } = 30;
    public HashSet<Mode> Rotation { get; set; } = [.. Enum.GetValues<Mode>()];
    public Direction WaveDirection { get; set; }
    public bool SyncWave { get; set; } = true;
    public double WaveDelay { get; set; } = 90;
    public double DropHold { get; set; } = 105;
    public double Cooldown { get; set; } = 950;
    public double DropSensitivity { get; set; } = 1;
    public Dictionary<string, DrivePreferences> Drives { get; set; } = [];
    public int VirtualDriveCount { get; set; }
    public const long MaxVirtualSizeGb = 65536;
    public long VirtualDriveSizeGb { get; set; } = 500;
    public double VirtualDriveFreePercent { get; set; } = 70;
    public long VirtualSizeGb(string key) => Math.Clamp(Drives.GetValueOrDefault(key)?.VirtualSizeGb ?? VirtualDriveSizeGb, 1, MaxVirtualSizeGb);
    public static string VirtualDriveKey(int index) => "V" + (index + 1) + ":";
    public static bool IsVirtualDrive(string key)
    {
        return key.Length is >= 3 and <= 4 && key[0] == 'V' && key[^1] == ':'
            && int.TryParse(key.AsSpan(1, key.Length - 2), out int n) && n is >= 1 and <= 99;
    }
    public DrivePreferences Drive(string letter)
    {
        if (!Drives.TryGetValue(letter, out var prefs))
        {
            Drives[letter] = prefs = new();
        }

        return prefs;
    }
}

