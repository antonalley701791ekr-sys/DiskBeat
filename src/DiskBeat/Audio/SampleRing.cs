using NAudio.Wave;
using System.Buffers.Binary;
namespace DiskBeat.Audio;

// Only the most recent window is retained. No PCM reaches the dispatcher.
internal sealed class SampleRing
{
    readonly float[] left, right;
    readonly bool floating;
    readonly int step, channels, bytes;
    int next, unread;
    long last;
    public int Size => left.Length;
    public SampleRing(WaveFormat format)
    {
        int size = Analyzer.WindowSize(format.SampleRate);
        left = new float[size];
        right = new float[size];
        step = format.BlockAlign;
        channels = format.Channels;
        bytes = format.BitsPerSample / 8;
        floating = format.Encoding == WaveFormatEncoding.IeeeFloat || (format is WaveFormatExtensible ext && ext.SubFormat == new Guid("00000003-0000-0010-8000-00aa00389b71"));
        if (channels < 1 || step < channels * bytes || (floating ? bytes is not (4 or 8) : bytes is < 1 or > 4)
            || (!floating && format.Encoding != WaveFormatEncoding.Pcm && !(format is WaveFormatExtensible pcm && pcm.SubFormat == new Guid("00000001-0000-0010-8000-00aa00389b71"))))
        {
            throw new NotSupportedException(format.ToString());
        }
    }
    float Decode(ReadOnlySpan<byte> s)
    {
        if (floating)
        {
            float v = bytes == 4 ? BinaryPrimitives.ReadSingleLittleEndian(s) : (float)BinaryPrimitives.ReadDoubleLittleEndian(s);
            return float.IsFinite(v) ? Math.Clamp(v, -1, 1) : 0;
        }
        return bytes switch
        {
            1 => (s[0] - 128) / 128f,
            2 => BinaryPrimitives.ReadInt16LittleEndian(s) / 32768f,
            3 => ((s[0] << 8) | (s[1] << 16) | (s[2] << 24)) / 2147483648f,
            _ => BinaryPrimitives.ReadInt32LittleEndian(s) / 2147483648f
        };
    }

    public void Push(ReadOnlySpan<byte> data, long now)
    {
        lock (left)
        {
            if (now - last > 150)
            {
                Array.Clear(left);
                Array.Clear(right);
                next = 0;
            }
            for (int pos = Math.Max(0, data.Length / step - Size) * step; pos + step <= data.Length; pos += step)
            {
                float l = Decode(data[pos..]), r = channels > 1 ? Decode(data[(pos + bytes)..]) : l;
                if (channels > 2)
                {
                    float sum = 0;
                    for (int c = 2; c < channels; c++)
                    {
                        sum += Decode(data[(pos + c * bytes)..]);
                    }

                    l = (2 * l + sum) / channels;
                    r = (2 * r + sum) / channels;
                }
                left[next] = l;
                right[next] = r;
                next = (next + 1) & (Size - 1);
            }
            last = now;
            unread = 1;
        }
    }

    public long Take(float[] l, float[] r)
    {
        lock (left)
        {
            if (unread == 0)
            {
                return 0;
            }

            unread = 0;
            Array.Copy(left, next, l, 0, Size - next);
            Array.Copy(left, 0, l, Size - next, next);
            Array.Copy(right, next, r, 0, Size - next);
            Array.Copy(right, 0, r, Size - next, next);
            return last;
        }
    }
}
