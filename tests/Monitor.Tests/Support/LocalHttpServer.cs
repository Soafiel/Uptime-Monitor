using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Monitor.Tests.Support;

public sealed record RecordedRequest(string Method, string Path, string Body);

public sealed class LocalHttpServer : IAsyncDisposable
{
    private readonly WebApplication app;
    private readonly ConcurrentQueue<RecordedRequest> requests = new();

    private LocalHttpServer(WebApplication app)
    {
        this.app = app;
    }

    public string Url { get; private set; } = "";

    public IReadOnlyCollection<RecordedRequest> Requests => requests;

    public static async Task<LocalHttpServer> StartAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");

        var server = new LocalHttpServer(builder.Build());
        server.app.Run(server.HandleAsync);
        await server.app.StartAsync();
        server.Url = server.app.Urls.First().TrimEnd('/');
        return server;
    }

    private async Task HandleAsync(HttpContext ctx)
    {
        using var reader = new StreamReader(ctx.Request.Body);
        var body = await reader.ReadToEndAsync();
        requests.Enqueue(new RecordedRequest(ctx.Request.Method, ctx.Request.Path.Value ?? "", body));

        switch (ctx.Request.Path.Value)
        {
            case "/error":
                ctx.Response.StatusCode = 500;
                break;
            case "/missing":
                ctx.Response.StatusCode = 404;
                break;
            case "/fail":
                ctx.Response.StatusCode = 400;
                await ctx.Response.WriteAsync("bad request");
                return;
            case "/slow":
                await Task.Delay(3000, ctx.RequestAborted);
                break;
        }

        await ctx.Response.WriteAsync("ok");
    }

    public async ValueTask DisposeAsync()
    {
        await app.StopAsync();
        await app.DisposeAsync();
    }
}
