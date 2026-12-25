using System.Drawing;
using System.Windows.Forms;
namespace DiskBeat.UI;

internal sealed class Tray : IDisposable
{
    readonly NotifyIcon icon;
    readonly Icon image;
    readonly ContextMenuStrip menu = new();
    readonly Program app;
    readonly List<Action> refresh = [];
    public Tray(Program app)
    {
        this.app = app;
        image = Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? (Icon)SystemIcons.Application.Clone();
        icon = new NotifyIcon { Icon = image, Text = "DiskBeat", ContextMenuStrip = menu, Visible = true };
        icon.DoubleClick += (_, _) => app.ShowSettings();
        menu.Opening += (_, _) => { foreach (var f in refresh) { f(); } };
        RefreshLanguage();
    }

    public void RefreshLanguage()
    {
        icon.Text = "DiskBeat";
        refresh.Clear();
        while (menu.Items.Count > 0)
        {
            menu.Items[0].Dispose();
        }

        Add("DiskBeat", app.ShowSettings);
        menu.Items.Add(new ToolStripSeparator());
        var state = Add(Strings.Pause, () => app.Command(1));
        refresh.Add(() => state.Text = app.Paused ? Strings.Resume : Strings.Pause);
        Add(Strings.Restore, () => app.Command(3));
        var modes = new ToolStripMenuItem(Strings.Modes);
        menu.Items.Add(modes);
        foreach (var mode in Enum.GetValues<Mode>())
        {
            var item = new ToolStripMenuItem(Labels.Modes[(int)mode]);
            item.Click += (_, _) => app.SelectMode(mode);
            modes.DropDownItems.Add(item);
            refresh.Add(() => item.Checked = app.Mode == mode);
        }
        menu.Items.Add(new ToolStripSeparator());
        Switch(Strings.TrayProximity, p => p.Proximity, p => p.Proximity = !p.Proximity);
        Switch(Strings.TrayBeatFlash, p => p.BeatFlash, p => p.BeatFlash = !p.BeatFlash);
        Switch(Strings.TrayExtreme, p => p.Extreme, p => p.Extreme = !p.Extreme);
        Switch(Strings.TrayColorNumbers, p => p.ColorNumbers, p => p.ColorNumbers = !p.ColorNumbers);
        menu.Items.Add(new ToolStripSeparator());
        Add(Strings.OpenComputer, Program.OpenComputer);
        Add(Strings.Settings, app.ShowSettings);
        Add(Strings.TrayCalibration, () => app.ArmCalibration(null));
        var debug = Add(Strings.TrayDebug, () => app.Command(2));
        refresh.Add(() => debug.Checked = app.Debug);
        menu.Items.Add(new ToolStripSeparator());
        Add(Strings.TrayExit, () => app.Command(4));
    }

    ToolStripMenuItem Add(string label, Action action)
    {
        var item = new ToolStripMenuItem(label);
        item.Click += (_, _) => action();
        menu.Items.Add(item);
        return item;
    }

    void Switch(string label, Func<Preferences, bool> read, Action<Preferences> change)
    {
        var item = Add(label, () => { change(app.Prefs); app.Changed(true); });
        refresh.Add(() => item.Checked = read(app.Prefs));
    }

    public void Notify(string text) => icon.ShowBalloonTip(3500, "DiskBeat", text, ToolTipIcon.Info);
    public void Status(string text)
    {
        string s = "DiskBeat · " + text;
        if (icon.Text != s)
        {
            icon.Text = s[..Math.Min(63, s.Length)];
        }
    }

    public void Dispose()
    {
        icon.Visible = false;
        icon.Dispose();
        menu.Dispose();
        image.Dispose();
    }
}
