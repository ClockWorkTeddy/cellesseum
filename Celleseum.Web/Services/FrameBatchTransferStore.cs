using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace Celleseum.Web.Services;

public sealed class FrameBatchTransferStore
{
    private readonly ConcurrentDictionary<string, FrameBatchPayload> batches = new();

    public string Add(byte[] first, byte[]? second = null)
    {
        ArgumentNullException.ThrowIfNull(first);
        var payload = new FrameBatchPayload(first, second);
        while (true)
        {
            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            if (batches.TryAdd(token, payload)) return token;
        }
    }

    public bool TryTake(string token, out FrameBatchPayload? payload) => batches.TryRemove(token, out payload);

    public void Remove(string token) => batches.TryRemove(token, out _);
}

public sealed record FrameBatchPayload(byte[] First, byte[]? Second);
