using System.Drawing;
using DiskBeat.Explorer;
internal static partial class Program
{
    static Layout TestLayout(int count)
    {
        var items = new DriveTile[count];
        for (int i = 0; i < count; i++)
        {
            var name = (char)('A' + i) + ":";
            items[i] = new(name, name, new(i * 300, 0, 250, 56), new(i * 300 + 77, 21, 169, 14), new(i * 300 + 77, 36, 169, 18), "", false, "Test", (i + 1L) << 40, (i + 1L) << 39);
        }
        return new(0, 0, default, default, "test", 96, items);
    }
    static partial void ExtraTests()
    {
        var rand = new Random(12);
        for (int test = 0; test < 4000; test++)
        {
            int count = rand.Next(1, 27);
            var total = Enumerable.Range(0, count).Select(i => test % 7 == 0 ? long.MaxValue : rand.NextInt64(1, long.MaxValue)).ToArray();
            var real = total.Select(n => test % 5 == 0 ? n : test % 5 == 1 ? 0 : rand.NextInt64(n)).ToArray();
            var free = total.Select(n => test % 3 == 0 ? n : test % 3 == 1 ? 0 : rand.NextInt64(n)).ToArray();
            Redistribution.Balance(total, real, free);
            Assert(free.Sum(n => (decimal)n) == real.Sum(n => (decimal)n) && !free.Where((n, i) => n < 0 || n > total[i]).Any(), "byte conservation");
        }
        foreach (int count in new[] { 1, 2, 3, 4, 6, 26 })
        {
            foreach (Mode mode in Enum.GetValues<Mode>())
            {
                var layout = TestLayout(count);
                var p = new Preferences { Mode = mode, Proximity = true };
                var e = new Engine();
                var f = new AudioFrame { Rate = 48000, Size = 2048, Channels = 2, Rms = .25, Left = .35, Right = .02, Impact = 1 };
                for (int i = 0; i < 100; i++)
                {
                    long now = 10000 + 16 * i;
                    f.LastSound = now;
                    if (i % 24 == 0)
                    {
                        f.Strong = f.Beat = now;
                    }

                    for (int j = 1; j <= 1024; j++)
                    {
                        f.Power[j] = j < (i / 24 + 1) * 4 ? 0 : .0625;
                    }

                    e.Step(layout, f, p, now, i > 60 ? new(122, 24) : new(-50, -40));
                    Assert(layout.Tiles.All(t => e[t].Free >= 0 && e[t].Free <= t.Total && double.IsFinite(e[t].Red)), mode.ToString());
                    if (mode == Mode.Conservation && count > 1)
                    {
                        Assert(layout.Tiles.Sum(t => (decimal)t.Available) == layout.Tiles.Sum(t => (decimal)e[t].Free), "live conservation");
                    }

                    if (mode == Mode.AllRed && i == 5)
                    {
                        Assert(layout.Tiles.All(t => e[t].Used(t.Total) > .99), "all red");
                    }

                    if (mode == Mode.Stereo && count == 2 && i == 17)
                    {
                        Assert(e[layout.Tiles[0]].Used(layout.Tiles[0].Total) > e[layout.Tiles[1]].Used(layout.Tiles[1].Total), "stereo");
                    }
                }
                Assert(e[layout.Tiles[0]].Presence == 0, "nearby");
                if (mode == Mode.Conservation)
                {
                    Assert(layout.Tiles.All(t => e[t].Presence == 0), "restore whole group");
                }
            }
        }

        MoreTests();
    }
    static partial void MoreTests();
}

