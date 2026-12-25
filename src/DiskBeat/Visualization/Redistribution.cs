namespace DiskBeat.Visualization;

internal static class Redistribution
{
    // Project onto the bounded sum plane in byte space. Each round either
    // saturates a drive or removes the integer quotient; the last few bytes
    // are distributed in drive order. No double sums or 64-bit overflow.
    public static void Balance(ReadOnlySpan<long> total, ReadOnlySpan<long> actual, Span<long> free)
    {
        Int128 delta = 0;
        for (int i = 0; i < total.Length; i++)
        {
            free[i] = Math.Clamp(free[i], 0, total[i]);
            delta += (Int128)Math.Clamp(actual[i], 0, total[i]) - free[i];
        }
        bool add = delta > 0;
        Int128 left = Int128.Abs(delta);
        while (left > 0)
        {
            int receivers = 0;
            for (int i = 0; i < total.Length; i++)
            {
                if (add ? free[i] < total[i] : free[i] > 0)
                {
                    receivers++;
                }
            }
            if (receivers == 0)
            {
                throw new InvalidOperationException("Infeasible drive allocation");
            }

            Int128 share = Int128.Max(1, left / receivers);
            for (int i = 0; i < total.Length && left > 0; i++)
            {
                long room = add ? total[i] - free[i] : free[i];
                long bytes = (long)Int128.Min(room, Int128.Min(share, left));
                free[i] += add ? bytes : -bytes;
                left -= bytes;
            }
        }
    }
}
