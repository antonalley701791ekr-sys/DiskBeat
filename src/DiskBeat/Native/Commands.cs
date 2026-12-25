using System.Windows.Forms;
using Microsoft.Win32;
namespace DiskBeat.Native;

internal sealed class Commands : NativeWindow, IDisposable
{
    [DllImport(Win.User)] static extern bool RegisterHotKey(nint h, int id, uint modifiers, uint key);
    [DllImport(Win.User)] static extern bool UnregisterHotKey(nint h, int id);
    [DllImport(Win.User, CharSet = CharSet.Unicode)] static extern nint FindWindow(string? cls, string title);
    [DllImport(Win.User)] static extern bool PostMessage(nint hwnd, int msg, nint w, nint l);
    public static void ActivateExisting()
    {
        var hwnd = FindWindow(null, "DiskBeat.Commands");
        if (hwnd != 0)
        {
            PostMessage(hwnd, 0x8040, 0, 0);
        }
    }
    readonly Action<int> command;
    string? conflictingKeys;
    public bool HasConflicts => !string.IsNullOrEmpty(conflictingKeys);
    public string Status => conflictingKeys switch
    {
        null => Strings.ShortcutsOff,
        "" => Strings.ShortcutsActive,
        _ => string.Format(Strings.ShortcutConflict, conflictingKeys)
    };
    public Commands(Action<int> callback)
    {
        command = callback;
        CreateHandle(new CreateParams { Caption = "DiskBeat.Commands", ExStyle = 0x08000080 });
    }

    public void Configure(Preferences prefs)
    {
        for (int key = 1; key <= 4; key++)
        {
            UnregisterHotKey(Handle, key);
        }

        if (!prefs.Shortcuts)
        {
            conflictingKeys = null;
            return;
        }
        List<string> conflicts = [];
        int[] keys = [prefs.PauseKey, 8, 9, 10];
        for (int i = 0; i < keys.Length; i++)
        {
            if (!RegisterHotKey(Handle, i + 1, 0x4003, (uint)(0x6f + keys[i])))
            {
                conflicts.Add("F" + keys[i]);
            }
        }

        conflictingKeys = string.Join(" / ", conflicts);
    }
    protected override void WndProc(ref Message m)
    {
        switch (m.Msg)
        {
            case 0x8040:
                command(7);
                break;
            case 0x312:
                command(m.WParam.ToInt32());
                break; // WM_HOTKEY
            case 0x7e:
            case 0x1a:
            case 0x31a:
                command(5);
                break; // display/theme
            case 0x218 when m.WParam is 7 or 18:
            case 0x219:
                command(6);
                break;
            case 0x10:
                command(4);
                return;
        }
        base.WndProc(ref m);
    }

    public void Dispose()
    {
        for (int i = 1; i <= 4; i++)
        {
            UnregisterHotKey(Handle, i);
        }

        DestroyHandle();
    }
}

// Only invoked by a deliberate change to the opt-in checkbox. Never apply a
// startup preference read from disk or replace a different program's entry.
internal static class StartupOption
{
    const string PathKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    static string Entry => "\"" + Environment.ProcessPath + "\"";
    public static bool Enabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(PathKey);
            return key?.GetValue("DiskBeat") as string == Entry;
        }
    }

    public static void Change(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(PathKey, true);
        if (key.GetValue("DiskBeat") is string previous && previous != Entry)
        {
            throw new InvalidOperationException(Strings.StartupConflict);
        }

        if (enabled)
        {
            key.SetValue("DiskBeat", Entry);
        }
        else
        {
            key.DeleteValue("DiskBeat", false);
        }
    }
}
