using System.IO.Compression;
using System.Numerics;

namespace Celleseum.Web.Services;

public static class FrameBatchCompression
{
    public static byte[] Compress(byte[] types, byte[] saturations)
    {
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Fastest, leaveOpen: true))
        {
            gzip.Write(types);
            gzip.Write(saturations);
        }

        return output.ToArray();
    }

    // Each array starts with a full frame, followed by (zero-run, literal-run, literals)
    // records. Run lengths are unsigned base-128 integers; values are XOR deltas.
    public static byte[]? CompressSparseDeltas(byte[] types, byte[] saturations, int cellCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cellCount);
        if (types.Length != saturations.Length || types.Length % cellCount != 0)
        {
            throw new ArgumentException("Type and saturation data must contain matching whole frames.");
        }

        if (types.Length <= cellCount)
        {
            return null;
        }

        using var encoded = new MemoryStream();
        var limit = (long)types.Length + saturations.Length;
        foreach (var frames in new[] { types, saturations })
        {
            encoded.Write(frames.AsSpan(0, cellCount));
            var position = cellCount;
            while (position < frames.Length)
            {
                var start = position;
                var nonzero = frames.AsSpan(position).IndexOfAnyExcept((byte)0);
                position += nonzero >= 0 ? nonzero : frames.Length - position;
                WriteRunLength(encoded, position - start);
                start = position;
                var zero = frames.AsSpan(position).IndexOf((byte)0);
                position += zero >= 0 ? zero : frames.Length - position;
                WriteRunLength(encoded, position - start);
                if (encoded.Length + position - start >= limit)
                {
                    return null;
                }

                encoded.Write(frames.AsSpan(start, position - start));
            }
        }

        return encoded.Length < limit ? Compress(encoded.ToArray(), []) : null;
    }

    private static void WriteRunLength(Stream output, int length)
    {
        while (length >= 128)
        {
            output.WriteByte((byte)((length & 127) | 128));
            length >>= 7;
        }

        output.WriteByte((byte)length);
    }

    public static void EncodeDeltas(byte[] frames, int cellCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cellCount);
        if (frames.Length % cellCount != 0)
        {
            throw new ArgumentException("Frame data must contain whole frames.", nameof(frames));
        }

        // Work backwards so each difference uses the original previous frame.
        for (var offset = frames.Length - cellCount; offset >= cellCount; offset -= cellCount)
        {
            var current = frames.AsSpan(offset, cellCount);
            var previous = frames.AsSpan(offset - cellCount, cellCount);
            var i = 0;
            if (Vector.IsHardwareAccelerated)
            {
                for (; i <= cellCount - Vector<byte>.Count; i += Vector<byte>.Count)
                {
                    (new Vector<byte>(current.Slice(i)) ^ new Vector<byte>(previous.Slice(i))).CopyTo(current.Slice(i));
                }
            }

            for (; i < cellCount; i++)
            {
                current[i] ^= previous[i];
            }
        }
    }
}
