using BrowserBenchmark;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
var app = builder.Build();
app.MapGet("/js/cellgrid.js", () => Results.File("D:\\Work\\Celleseum\\Celleseum.Web\\wwwroot\\js\\cellgrid.js", "text/javascript"));
app.MapGet("/benchmark.js", () => Results.File("D:\\Work\\Celleseum\\session-state\\files\\browser-benchmark\\benchmark.js", "text/javascript"));
app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
await app.RunAsync();
