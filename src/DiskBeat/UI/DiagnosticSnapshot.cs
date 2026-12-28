namespace DiskBeat.UI;

internal enum ViewState { Waiting, Suspended, NeedsTiles, NoDrives, OutOfView, Unlocated, Disabled, Partial, Ready }
internal enum OverlayState { Active, ForegroundOnly, VisualsOff, Outlines, Paused, Calibrating }

// Only count tiles that the renderer could use. Never retain Explorer's title,
// drive identifiers, volume labels, capacity, screen coordinates or device IDs.
internal readonly record struct ViewCheck(ViewState State, int Dpi = 0, int Physical = 0, int Virtual = 0,
    int Visible = 0, int Usable = 0)
{
    public static ViewCheck Inspect(Layout? layout, bool needsTiles, Preferences preferences)
    {
        if (layout == null) { return new(needsTiles ? ViewState.NeedsTiles : ViewState.Waiting); }
        int physical = 0, visible = 0, located = 0, usable = 0;
        foreach (var tile in layout.Tiles)
        {
            if (!tile.IsVirtual) { physical++; }
            if (!layout.Viewport.Contains(tile.Item)) { continue; }
            visible++;
            if (!tile.Located) { continue; }
            located++;
            // Drive() creates preferences for unseen drives. A check must not do that.
            if (preferences.Drives.GetValueOrDefault(tile.Letter)?.Enabled != false) { usable++; }
        }
        var state = layout.Tiles.Length == 0 ? ViewState.NoDrives :
            visible == 0 ? ViewState.OutOfView : located == 0 ? ViewState.Unlocated :
            usable == 0 ? ViewState.Disabled : located < visible ? ViewState.Partial : ViewState.Ready;
        return new(state, layout.Dpi, physical, layout.Tiles.Length - physical, visible, usable);
    }
}

internal readonly record struct DiagnosticSnapshot(PlaybackCheck Playback, ViewCheck View, OverlayState Overlay,
    Mode Mode, bool DiskBand, bool DefaultOutput, bool ShortcutConflict, bool SettingsError)
{
    public static OverlayState OverlayFor(Preferences prefs, bool paused, bool debug, bool calibrating) =>
        calibrating ? OverlayState.Calibrating : paused ? OverlayState.Paused : debug ? OverlayState.Outlines :
        !prefs.HasPlaybackVisuals ? OverlayState.VisualsOff :
        prefs.AnimateInBackground ? OverlayState.Active : OverlayState.ForegroundOnly;

    // An allowlist, not a redaction pass over logs or the settings file. Use stable
    // field names so reports from either language are searchable in one tracker.
    public string Summary()
    {
        string version = typeof(DiagnosticSnapshot).Assembly.GetName().Version!.ToString(3);
        string language = Strings.Culture?.TwoLetterISOLanguageName == "zh" ? "zh-Hans" : "en";
        string scale = View.Dpi > 0 ? FormattableString.Invariant($"{View.Dpi} DPI ({View.Dpi * 100d / 96:0}%)") : "unknown";
        return FormattableString.Invariant($"""
            DiskBeat {version} ({RuntimeInformation.ProcessArchitecture}) | Windows build {Environment.OSVersion.Version.Build} ({RuntimeInformation.OSArchitecture}) | UI: {language}
            Audio: {Playback} ({(DefaultOutput ? "default" : "selected")}) | Overlay: {Overlay} | {(DiskBand ? "Disk Band" : "Windows")} / {Mode}
            This PC: {View.State} | Explorer scale: {scale}
            Drives: {View.Physical} physical, {View.Virtual} virtual | Visible: {View.Visible}, usable: {View.Usable}
            Shortcut conflict: {ShortcutConflict} | Settings error: {SettingsError}
            """);
    }
}
