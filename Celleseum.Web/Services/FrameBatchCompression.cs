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
