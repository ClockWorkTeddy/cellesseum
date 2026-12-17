using System.Reflection;
using System.Text;
using System.Text.Json;
using Celleseum.Web;
using Celleseum.Web.Components.Pages;
using MapProcessing;
using MapProcessing.Simulations;
using MessagePack;

namespace Celleseum.Tests;

public class SimulationTimingTests
{
    [Fact]
    public void CalculationTimingIsCumulativeAndExcludesSuspensionPerRun()
    {
        var clock = new TestTimeProvider();
        var otherClock = new TestTimeProvider();
        var simulation = new SimpleGameSimulation(false);
        using var frames = simulation.GenerateFrames(new Map(20, 20), 2, clock).GetEnumerator();
        using var otherFrames = simulation.GenerateFrames(new Map(20, 20), 1, otherClock).GetEnumerator();

        Assert.True(frames.MoveNext());
        Assert.Equal(1, frames.Current.SimulationCalculationMilliseconds);
        clock.Advance(1_000_000);
        Assert.True(otherFrames.MoveNext());
        Assert.Equal(1, otherFrames.Current.SimulationCalculationMilliseconds);
        Assert.True(frames.MoveNext());
        Assert.Equal(2, frames.Current.SimulationCalculationMilliseconds);
        Assert.False(frames.MoveNext());
    }

    [Fact]
    public async Task StreamedTimingReachesCopiedTelemetryAndLegacyDataIsUnavailable()
    {
        var clock = new TestTimeProvider();
        var frames = new SimpleGameSimulation(false).GenerateFrames(new Map(20, 20), 2, clock).ToList();
        var json = JsonSerializer.Serialize(frames, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        using var httpClient = new HttpClient(new JsonHandler(json)) { BaseAddress = new Uri("http://localhost") };
        var client = new MapClient(httpClient);
        var streamed = new List<AreaData>();
        await foreach (var frame in client.GetMapStream(20, 20, terms: 2, cancellationToken: TestContext.Current.CancellationToken))
        {
            streamed.Add(frame);
        }

        Assert.Equal(new double?[] { 1, 2 }, streamed.Select(frame => frame.SimulationCalculationMilliseconds));
        var play = new Play();
        var data = (List<AreaData>)typeof(Play).GetField("data", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(play)!;
        var summary = typeof(Play).GetProperty("TransferTimingSummary", BindingFlags.Instance | BindingFlags.NonPublic)!;
        typeof(Play).GetField("gridWidth", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(play, 20);
        typeof(Play).GetField("gridHeight", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(play, 20);
        data.AddRange(streamed);
        var telemetry = (string)summary.GetValue(play)!;
        Assert.Matches(@"\ATimestamp \(UTC\): \d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.\d{7}Z\nFrames:", telemetry);
        Assert.Contains("API simulation calculation ms: 2 for 800 units", telemetry);

        typeof(Play).GetField("gridWidth", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(play, 50000);
        typeof(Play).GetField("gridHeight", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(play, 50000);
        Assert.Contains("for 5000000000 units", (string)summary.GetValue(play)!);

        data.Clear();
        data.Add(JsonSerializer.Deserialize<AreaData>("{}")!);
        Assert.Contains("API simulation calculation ms: unavailable", (string)summary.GetValue(play)!);
    }

    [Fact]
    public void MessagePackTimingIsAdditiveAndLegacyFramesRemainReadable()
    {
        var frame = new AreaData { PlantCount = 3, SimulationCalculationMilliseconds = 42.5 };
        var decoded = MessagePackSerializer.Deserialize<AreaData>(MessagePackSerializer.Serialize(frame));
        Assert.Equal(42.5, decoded.SimulationCalculationMilliseconds);
        Assert.Equal(3, decoded.PlantCount);

        var legacy = new LegacyAreaData { PlantCount = 7 };
        var decodedLegacy = MessagePackSerializer.Deserialize<AreaData>(MessagePackSerializer.Serialize(legacy));
        Assert.Equal(7, decodedLegacy.PlantCount);
        Assert.Null(decodedLegacy.SimulationCalculationMilliseconds);
        var decodedByLegacy = MessagePackSerializer.Deserialize<LegacyAreaData>(MessagePackSerializer.Serialize(frame));
        Assert.Equal(3, decodedByLegacy.PlantCount);
    }

    private sealed class TestTimeProvider : TimeProvider
    {
        private long timestamp;
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => timestamp++;
        public void Advance(long milliseconds) => timestamp += milliseconds;
    }

    private sealed class JsonHandler(string json) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            });
    }

    [MessagePackObject]
    public class LegacyAreaData
    {
        [Key(0)] public int PlantCount { get; set; }
        [Key(1)] public int GrazerCount { get; set; }
        [Key(2)] public int NormalizedScore { get; set; }
        [Key(3)] public int OverallPlantsCount { get; set; }
        [Key(4)] public int OverallGrazersCount { get; set; }
        [Key(5)] public int[]? GrazerCountsBySaturation { get; set; }
        [Key(6)] public byte[] Types { get; set; } = [];
        [Key(7)] public byte[] Saturations { get; set; } = [];
    }
}
