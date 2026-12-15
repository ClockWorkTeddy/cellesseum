namespace Celleseum.Web.Services;

public static class FrameBatchTransferEndpoints
{
    public static void MapFrameBatchTransferEndpoint(this WebApplication app)
    {
        app.MapGet("/playback/batch", (HttpContext context, FrameBatchTransferStore store) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            var token = context.Request.Headers["X-Frame-Batch-Token"].ToString();
            if (string.IsNullOrEmpty(token) || !store.TryTake(token, out var payload) || payload is null)
                return Results.NotFound();

            return Results.Stream(async stream =>
            {
                await stream.WriteAsync(payload.First, context.RequestAborted);
                if (payload.Second is not null)
                    await stream.WriteAsync(payload.Second, context.RequestAborted);
            }, "application/octet-stream");
        });
    }
}
