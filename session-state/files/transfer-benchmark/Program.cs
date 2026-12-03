using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using MapProcessing;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;

var size = args.Length > 0 ? int.Parse(args[0]) : 500;
var terms = args.Length > 1 ? int.Parse(args[1]) : 500;
var reps = args.Length > 2 ? int.Parse(args[2]) : 2;
var jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
var builder = WebApplication.CreateSlimBuilder();
builder.Logging.ClearProviders();
builder.WebHost.UseUrls("http://127.0.0.1:0");
var app = builder.Build();
List<AreaData> frames = new();
app.MapGet("/static", () => frames.AsEnumerable());
app.MapGet("/dynamic", () => Proccessor.ProcessMapFrames(new Map(size, size), terms, Proccessor.GameMode.Simple, false, 2));
await app.StartAsync();
var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
using var client = new HttpClient { BaseAddress = new Uri(address), Timeout = TimeSpan.FromMinutes(10) };

async Task<int> Receive(string path)
{
    var result = new List<AreaData>();
    await foreach (var frame in client.GetFromJsonAsAsyncEnumerable<AreaData>(path))
        if (frame is not null) result.Add(frame);
    GC.KeepAlive(result);
    return result.Count;
}

foreach (var unused in Proccessor.ProcessMapFrames(new Map(50, 50), 10, Proccessor.GameMode.Simple)) { }
frames = Proccessor.ProcessMapFrames(new Map(50, 50), 10, Proccessor.GameMode.Simple).ToList();
await Receive("/static");
Console.WriteLine($"size={size}, requested_frames={terms}, repetitions={reps}, transport=HTTP loopback, mode=simple, smartGrazer=false");
for (var r = 1; r <= reps; r++)
{
    frames = new List<AreaData>();
    GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
    var sw = Stopwatch.StartNew();
    frames = Proccessor.ProcessMapFrames(new Map(size, size), terms, Proccessor.GameMode.Simple, false, 2).ToList();
    sw.Stop();
    Console.WriteLine($"run={r} simulation_and_snapshots_s={sw.Elapsed.TotalSeconds:F3} frames={frames.Count} raw_array_MB={frames.Sum(f => (long)f.Types.Length + f.Saturations.Length) / 1_000_000.0:F2}");
    sw.Restart();
    using (var json = new MemoryStream())
    {
        await JsonSerializer.SerializeAsync(json, frames, jsonOptions);
        sw.Stop();
        Console.WriteLine($"run={r} serialize_json_s={sw.Elapsed.TotalSeconds:F3} json_MB={json.Length / 1_000_000.0:F2}");
    }
    GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
    sw.Restart();
    var staticCount = await Receive("/static");
    sw.Stop();
    Console.WriteLine($"run={r} precomputed_http_json_receive_s={sw.Elapsed.TotalSeconds:F3} frames={staticCount}");
    sw.Restart();
    var dynamicCount = await Receive("/dynamic");
    sw.Stop();
    Console.WriteLine($"run={r} actual_pattern_simulation_http_json_receive_s={sw.Elapsed.TotalSeconds:F3} frames={dynamicCount}");
}
await app.StopAsync();
