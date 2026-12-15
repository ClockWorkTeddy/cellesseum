using Celleseum.Web.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Celleseum.Tests;

public class FrameBatchTransferEndpointTests
{
    [Fact]
    public async Task EndpointStreamsBytesOnceAndRejectsMissingOrWrongTokens()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton<FrameBatchTransferStore>();
        await using var app = builder.Build();
        app.MapFrameBatchTransferEndpoint();
        await app.StartAsync(TestContext.Current.CancellationToken);
        using var client = new HttpClient { BaseAddress = new Uri(Assert.Single(app.Urls)) };
        var store = app.Services.GetRequiredService<FrameBatchTransferStore>();
        var token = store.Add([1, 2, 3], [4, 5]);

        using var missing = await client.GetAsync("/playback/batch");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        using var wrong = new HttpRequestMessage(HttpMethod.Get, "/playback/batch");
        wrong.Headers.Add("X-Frame-Batch-Token", "wrong-token");
        using var wrongResponse = await client.SendAsync(wrong);
        Assert.Equal(HttpStatusCode.NotFound, wrongResponse.StatusCode);

        using var request = new HttpRequestMessage(HttpMethod.Get, "/playback/batch");
        request.Headers.Add("X-Frame-Batch-Token", token);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/octet-stream", response.Content.Headers.ContentType?.MediaType);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal(new byte[] { 1, 2, 3, 4, 5 }, await response.Content.ReadAsByteArrayAsync());

        using var replay = new HttpRequestMessage(HttpMethod.Get, "/playback/batch");
        replay.Headers.Add("X-Frame-Batch-Token", token);
        using var replayResponse = await client.SendAsync(replay);
        Assert.Equal(HttpStatusCode.NotFound, replayResponse.StatusCode);
    }
}
