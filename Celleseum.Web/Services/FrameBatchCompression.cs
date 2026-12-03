using System.IO.Compression;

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
}
