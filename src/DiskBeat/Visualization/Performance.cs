namespace DiskBeat.Visualization;

internal readonly record struct Performance(Instrument Kind, double Energy, int Key, double Phase)
{
    // The first four slots follow the familiar four-band layout. Use the tile
    // index before filtering disabled drives, so muting one never changes the rest.
    public static Instrument Automatic(int index, Role role) => role switch
    {
        Role.Kick => Instrument.Kick,
        Role.Bass => Instrument.Bass,
        Role.Voice => Instrument.Vocal,
        Role.Treble => Instrument.Cymbal,
        _ => (Instrument)(1 + index % 6)
    };

    public static Performance Play(Instrument kind, double energy, int key, long now, bool reduced)
    {
        if (kind == Instrument.Auto)
        {
            return default;
        }
        if (reduced || energy < .01)
        {
            return new(kind, 0, 0, 0);
        }
        return new(kind, Math.Min(energy, 1), key, now % 1000 * Math.Tau / 1000);
    }
}
