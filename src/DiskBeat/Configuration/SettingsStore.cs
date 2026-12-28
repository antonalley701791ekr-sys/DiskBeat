using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Threading;
namespace DiskBeat.Configuration;

internal sealed partial class Preferences
{
    public Dictionary<string, Calibration> Calibrations { get; set; } = [];
    public bool Shortcuts { get; set; } = true;
    public int PauseKey { get; set; } = 7;
    public bool ShowSettings { get; set; }
    public bool ReducedMotion { get; set; }
    public void Validate()
    {
        static double Limit(double v, double min, double max) => double.IsFinite(v) ? Math.Clamp(v, min, max) : min;
        if (!Enum.IsDefined(Language))
        {
            Language = UiLanguage.System;
        }

        if (!Enum.IsDefined(Mode))
        {
            Mode = Mode.Spectrum;
        }

        if (!Enum.IsDefined(WaveDirection))
        {
            WaveDirection = Direction.Forward;
        }

        if (PauseKey is < 1 or > 7)
        {
            PauseKey = 7;
        }

        EndpointId ??= "";
        RedAt = Limit(RedAt, 1, 49);
        BlueAt = Limit(BlueAt, RedAt + 1, 60);
        GateDb = Limit(GateDb, -90, -20);
        Sensitivity = Limit(Sensitivity, .1, 4);
        BeatSensitivity = Limit(BeatSensitivity, .25, 3);
        BassBoost = Limit(BassBoost, .25, 3);
        Attack = Limit(Attack, 5, 120);
        Release = Limit(Release, 40, 800);
        PeakHold = Limit(PeakHold, 0, 240);
        Intensity = Limit(Intensity, .1, 2);
        Elasticity = Limit(Elasticity, 0, .3);
        Silence = Limit(Silence, 250, 4000);
        MinUsed = Limit(MinUsed, 0, 97);
        MaxUsed = Limit(MaxUsed, MinUsed + 1, 100);
        ColorTime = Limit(ColorTime, 5, 300);
        Radius = Limit(Radius, 0, 150);
        ReturnTime = Limit(ReturnTime, 20, 500);
        LeaveWait = Limit(LeaveWait, 0, 1500);
        WaveDelay = Limit(WaveDelay, 20, 400);
        SwitchSeconds = Limit(SwitchSeconds, 5, 600);
        DropHold = Limit(DropHold, 30, 600);
        Cooldown = Limit(Cooldown, Math.Max(200, DropHold), 8000);
        DropSensitivity = Limit(DropSensitivity, .5, 2);
        VirtualDriveCount = Math.Clamp(VirtualDriveCount, 0, 12);
        VirtualDriveSizeGb = Math.Clamp(VirtualDriveSizeGb, 1, MaxVirtualSizeGb);
        VirtualDriveFreePercent = Limit(VirtualDriveFreePercent, 1, 99);
        if (!ValidHex(Blue))
        {
            Blue = "#26A0DA";
        }

        if (!ValidHex(Red))
        {
            Red = "#DA2626";
        }

        Rotation ??= [];
        Rotation.RemoveWhere(m => !Enum.IsDefined(m));
        Drives ??= [];
        Calibrations ??= [];
        foreach (var (key, drive) in Drives.ToArray())
        {
            if (drive == null || !ValidDrive(key))
            {
                Drives.Remove(key);
                continue;
            }
            drive.VirtualSizeGb = IsVirtualDrive(key) && drive.VirtualSizeGb is long size
                ? Math.Clamp(size, 1, MaxVirtualSizeGb) : null;
            drive.Low = Limit(drive.Low, 10, 19980);
            drive.High = Limit(drive.High, drive.Low + 20, 20000);
            drive.Gain = Limit(drive.Gain, .1, 4);
            drive.Intensity = Limit(drive.Intensity, .1, 2);
            if (!Enum.IsDefined(drive.Role))
            {
                drive.Role = Role.Auto;
            }
            if (!Enum.IsDefined(drive.Instrument))
            {
                drive.Instrument = Instrument.Auto;
            }
        }
        foreach (var (key, c) in Calibrations.ToArray())
        {
            if (c == null || !ValidPhysicalDrive(key) || !c.Valid)
            {
                Calibrations.Remove(key);
            }
        }
    }

    static bool ValidPhysicalDrive(string s) => s.Length == 2 && s[0] is >= 'A' and <= 'Z' && s[1] == ':';
    static bool ValidDrive(string s) => ValidPhysicalDrive(s) || Preferences.IsVirtualDrive(s);
    public static bool ValidHex(string? text) => text is { Length: 7 } && text[0] == '#' && text.AsSpan(1).IndexOfAnyExcept("0123456789ABCDEFabcdef") < 0;
}

internal sealed class SettingsStore : IDisposable
{
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };
    public static readonly string DirectoryPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DiskBeat");
    readonly string path;
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(400) };
    Preferences? pending;
    bool malformed, writeFailed;
    public bool IsReadOnly { get; private set; }
    public string? Error => IsReadOnly ? Strings.SettingsReadOnly : writeFailed ? Strings.WriteError : malformed ? Strings.ReadError : null;
    public bool FirstRun { get; private set; }
    public SettingsStore(string? file = null)
    {
        path = file ?? Path.Combine(DirectoryPath, "settings.json");
        timer.Tick += (_, _) => Flush();
    }

    public Preferences Load()
    {
        FirstRun = IsReadOnly = malformed = writeFailed = false;
        try
        {
            var p = JsonSerializer.Deserialize<Preferences>(File.ReadAllText(path), Json) ?? throw new JsonException();
            p.Validate();
            return p;
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            FirstRun = true;
            return Preferences.Fresh();
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            malformed = e is JsonException;
            // A sharing violation can clear before the next autosave. Never let
            // defaults replace a profile we did not actually read.
            IsReadOnly = !malformed;
            return Preferences.Fresh();
        }
    }

    public void Schedule(Preferences value)
    {
        if (IsReadOnly) { return; }
        pending = value;
        timer.Stop();
        timer.Start();
    }

    public void Flush()
    {
        timer.Stop();
        if (pending == null || IsReadOnly)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            if (malformed && File.Exists(path))
            {
                File.Copy(path, path + ".invalid-" + DateTime.UtcNow.Ticks);
                malformed = false;
            }
            File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(pending, Json));
            File.Move(path + ".tmp", path, true);
            pending = null;
            writeFailed = false;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { writeFailed = true; }
    }

    public void Dispose() => Flush();
}
