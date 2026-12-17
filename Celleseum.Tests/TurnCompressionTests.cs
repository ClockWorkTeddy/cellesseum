using System.IO.Compression;
using System.Net.Http.Headers;
using System.Text.Json;
using Celleseum.Web;
using MapProcessing;

namespace Celleseum.Tests;

public class TurnCompressionTests
{
    [Fact]
    public async Task TurnNegotiatesCompressionAndPreservesFrames()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var appHost = await DistributedApplicationTestingBuilder.CreateAsync<Projects.Celleseum_AppHost>(cancellationToken);
        await using var app = await appHost.BuildAsync(cancellationToken);
        await app.StartAsync(cancellationToken);
        await app.ResourceNotifications.WaitForResourceHealthyAsync("apiservice", cancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);

        using var client = app.CreateHttpClient("apiservice");
        foreach (var encoding in new[] { "gzip", "br", "identity" })
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/turn/20/20?terms=1&mode=simple");
            request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue(encoding));
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();
            Assert.Contains("Accept-Encoding", response.Headers.Vary);

            if (encoding == "identity")
                Assert.Empty(response.Content.Headers.ContentEncoding);
            else
                Assert.Equal(encoding, Assert.Single(response.Content.Headers.ContentEncoding));

            await using var content = await response.Content.ReadAsStreamAsync(cancellationToken);
            await using Stream decoded = encoding switch
            {
                "gzip" => new GZipStream(content, CompressionMode.Decompress),
                "br" => new BrotliStream(content, CompressionMode.Decompress),
                _ => content
            };
            var frames = await JsonSerializer.DeserializeAsync<List<AreaData>>(decoded,
                new JsonSerializerOptions(JsonSerializerDefaults.Web), cancellationToken);
            var frame = Assert.Single(Assert.IsType<List<AreaData>>(frames));
            Assert.Equal(400, frame.Types.Length);
            Assert.Equal(400, frame.Saturations.Length);
            Assert.NotNull(frame.SimulationCalculationMilliseconds);
            Assert.True(frame.SimulationCalculationMilliseconds >= 0);
        }

        using var decompressionClient = new HttpClient(new HttpClientHandler
        {
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Brotli
        }) { BaseAddress = client.BaseAddress };
        var mapClient = new MapClient(decompressionClient);
        var streamedFrames = new List<AreaData>();
        await foreach (var frame in mapClient.GetMapStream(20, 20, terms: 2, cancellationToken: cancellationToken))
        {
            streamedFrames.Add(frame);
        }
        Assert.Equal(2, streamedFrames.Count);
        Assert.All(streamedFrames, frame => Assert.Equal(400, frame.Types.Length));
        Assert.All(streamedFrames, frame => Assert.NotNull(frame.SimulationCalculationMilliseconds));
        Assert.True(streamedFrames[1].SimulationCalculationMilliseconds >= streamedFrames[0].SimulationCalculationMilliseconds);

        using var download = new HttpRequestMessage(HttpMethod.Get, "/turn/20/20/download?terms=1");
        download.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("gzip"));
        using var downloadResponse = await client.SendAsync(download, cancellationToken);
        downloadResponse.EnsureSuccessStatusCode();
        Assert.Empty(downloadResponse.Content.Headers.ContentEncoding);
    }
}
