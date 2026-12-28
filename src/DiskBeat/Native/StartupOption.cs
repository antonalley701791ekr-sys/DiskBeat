using Microsoft.Win32;

namespace DiskBeat.Native;

internal enum StartupState { Off, On, Conflict }

// Only manage the exact REG_SZ command written by this copy. A Run value is
// not a preference: opening settings, changing language and resetting are reads.
internal static class StartupOption
{
    const string PathKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Name = "DiskBeat";
    static string Entry => "\"" + (Environment.ProcessPath ?? throw new InvalidOperationException()) + "\"";

    public static StartupState Read()
    {
        using var key = Registry.CurrentUser.OpenSubKey(PathKey);
        return Read(key);
    }

    static StartupState Read(RegistryKey? key)
    {
        // GetValue alone can return null for an existing, unsupported value.
        if (key == null || !key.GetValueNames().Contains(Name, StringComparer.OrdinalIgnoreCase))
        {
            return StartupState.Off;
        }

        var kind = key.GetValueKind(Name);
        var value = kind == RegistryValueKind.String
            ? key.GetValue(Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames) : null;
        return Identify(kind, value);
    }

    internal static StartupState Identify(RegistryValueKind kind, object? value) =>
        kind == RegistryValueKind.String && value is string command && command == Entry
            ? StartupState.On : StartupState.Conflict;

    public static StartupState Change(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(PathKey, true);
        // Another copy or another app may have claimed the name since General opened.
        return Apply(Read(key), enabled, on =>
        {
            if (on) { key.SetValue(Name, Entry, RegistryValueKind.String); }
            else { key.DeleteValue(Name, false); }
        });
    }

    internal static StartupState Apply(StartupState current, bool enabled, Action<bool> write)
    {
        var requested = enabled ? StartupState.On : StartupState.Off;
        if (current == StartupState.Conflict || current == requested) { return current; }
        write(enabled);
        return requested;
    }
}
