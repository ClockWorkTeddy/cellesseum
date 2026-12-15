using Celleseum.Web.Services;

namespace Celleseum.Tests;

public class FrameBatchTransferStoreTests
{
    [Fact]
    public void TakeReturnsPayloadOnlyOnce()
    {
        var store = new FrameBatchTransferStore();
        byte[] first = [1, 2, 3];
        byte[] second = [4, 5];
        var token = store.Add(first, second);

        Assert.False(store.TryTake("wrong-token", out _));
        Assert.True(store.TryTake(token, out var payload));
        Assert.NotNull(payload);
        Assert.Same(first, payload.First);
        Assert.Same(second, payload.Second);
        Assert.False(store.TryTake(token, out _));
    }

    [Fact]
    public void RemoveDiscardsUnclaimedPayload()
    {
        var store = new FrameBatchTransferStore();
        var token = store.Add([1]);

        store.Remove(token);

        Assert.False(store.TryTake(token, out _));
    }

    [Fact]
    public async Task ConcurrentReadersCannotBothClaimTheSamePayload()
    {
        var store = new FrameBatchTransferStore();
        var token = store.Add([1]);
        var readers = Enumerable.Range(0, 20)
            .Select(index => Task.Run(() => store.TryTake(token, out _)));

        var results = await Task.WhenAll(readers);

        Assert.Single(results.Where(result => result));
    }

    [Fact]
    public void TokensAreDistinctAndCryptographicallySized()
    {
        var store = new FrameBatchTransferStore();
        var first = store.Add([1]);
        var second = store.Add([2]);

        Assert.NotEqual(first, second);
        Assert.Equal(64, first.Length);
        Assert.All(first, character => Assert.True(Uri.IsHexDigit(character)));
    }
}
