using System.IO.Compression;
using Celleseum.Web.Services;

namespace Celleseum.Tests;

public class FrameBatchCompressionTests
{
    [Fact]
    public void CompressPreservesTypeAndSaturationArraysInOrder()
    {
        byte[] types = [0, 1, 2, 0, 2, 1];
        byte[] saturations = [0, 8, 15, 0, 255, 3];

        var compressed = FrameBatchCompression.Compress(types, saturations);
        using var source = new MemoryStream(compressed);
        using var gzip = new GZipStream(source, CompressionMode.Decompress);
        using var result = new MemoryStream();
        gzip.CopyTo(result);

        Assert.Equal(types.Concat(saturations).ToArray(), result.ToArray());
    }

    [Fact]
    public void CompressHandlesEmptyArrays()
    {
        var compressed = FrameBatchCompression.Compress([], []);
        using var source = new MemoryStream(compressed);
        using var gzip = new GZipStream(source, CompressionMode.Decompress);

        Assert.Equal(-1, gzip.ReadByte());
    }
}
