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

    [Fact]
    public void EncodeDeltasKeepsFirstFrameAndUsesOriginalPreviousFrame()
    {
        byte[] frames = [1, 2, 3, 1, 7, 3, 9, 7, 0];

        FrameBatchCompression.EncodeDeltas(frames, 3);

        Assert.Equal(new byte[] { 1, 2, 3, 0, 5, 0, 8, 0, 3 }, frames);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(32)]
    [InlineData(65)]
    public void DeltaEncodingRoundTripsMultipleFrames(int cellCount)
    {
        var random = new Random(42);
        var frames = new byte[cellCount * 4];
        random.NextBytes(frames);
        var original = (byte[])frames.Clone();

        FrameBatchCompression.EncodeDeltas(frames, cellCount);
        for (var i = cellCount; i < frames.Length; i++)
        {
            frames[i] ^= frames[i - cellCount];
        }

        Assert.Equal(original, frames);
    }

    [Fact]
    public void EncodeDeltasHandlesSingleAndEmptyFrames()
    {
        byte[] single = [1, 2, 3];
        FrameBatchCompression.EncodeDeltas(single, 3);
        Assert.Equal(new byte[] { 1, 2, 3 }, single);
        FrameBatchCompression.EncodeDeltas([], 3);
    }

    [Fact]
    public void EncodeDeltasRejectsInvalidFrameSizes()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => FrameBatchCompression.EncodeDeltas([], 0));
        Assert.Throws<ArgumentException>(() => FrameBatchCompression.EncodeDeltas(new byte[5], 3));
    }
}
