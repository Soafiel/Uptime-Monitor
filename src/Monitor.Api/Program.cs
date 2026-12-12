using System.Text.RegularExpressions;
using Monitor.Api;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(builder.Configuration.GetConnectionString("Db")!));

var app = builder.Build();

var apiKey = app.Configuration["Api:Key"] ?? "";
var allowPrivateTargets = app.Configuration.GetValue("Api:AllowPrivateTargets", false);
var namePattern = new Regex(@"^[\p{L}\p{N} ._\-]{1,60}$");

await MonitorQueries.EnsureSchemaAsync(app.Services.GetRequiredService<NpgsqlDataSource>(), CancellationToken.None);

if (apiKey.Length == 0)
    app.Logger.LogWarning("Api:Key is empty, write endpoints are open. Set API_KEY before exposing the service.");

app.Use(async (ctx, next) =>
{
    var isRead = HttpMethods.IsGet(ctx.Request.Method)
        || HttpMethods.IsHead(ctx.Request.Method)
        || HttpMethods.IsOptions(ctx.Request.Method);

    if (apiKey.Length > 0 && !isRead && ctx.Request.Path.StartsWithSegments("/api"))
    {
        var provided = ctx.Request.Headers["X-Api-Key"].ToString();
        if (!ApiKey.Matches(provided, apiKey))
        {
            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await ctx.Response.WriteAsJsonAsync(new { error = "Wymagany poprawny klucz API (nagłówek X-Api-Key)." });
            return;
        }
    }

    await next();
});

app.MapGet("/api/health", async (NpgsqlDataSource db, CancellationToken ct) =>
    await MonitorQueries.PingAsync(db, ct)
        ? Results.Ok(new { status = "ok" })
        : Results.Json(new { status = "database unavailable" }, statusCode: StatusCodes.Status503ServiceUnavailable));

app.MapGet("/api/config", () => Results.Ok(new { authRequired = apiKey.Length > 0 }));

app.MapGet("/metrics", async (NpgsqlDataSource db, CancellationToken ct) =>
    Results.Text(
        PrometheusMetrics.Render(await MonitorQueries.LoadSummariesAsync(db, ct)),
        "text/plain; version=0.0.4; charset=utf-8"));

app.MapGet("/api/monitors", async (NpgsqlDataSource db, CancellationToken ct) =>
    Results.Ok(await MonitorQueries.LoadSummariesAsync(db, ct)));

app.MapPost("/api/monitors", async (CreateMonitorRequest req, NpgsqlDataSource db, CancellationToken ct) =>
{
    var raw = (req.Url ?? "").Trim();
    if (raw.Length == 0)
        return Results.BadRequest(new { error = "Podaj adres strony." });

    if (!raw.Contains("://"))
        raw = "https://" + raw;

    if (!Uri.TryCreate(raw, UriKind.Absolute, out var uri)
        || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
        || string.IsNullOrEmpty(uri.Host))
        return Results.BadRequest(new { error = "Niepoprawny adres URL." });

    var name = string.IsNullOrWhiteSpace(req.Name)
        ? (uri.Host.Length > 60 ? uri.Host[..60] : uri.Host)
        : req.Name.Trim();

    if (!namePattern.IsMatch(name))
        return Results.BadRequest(new { error = "Nazwa może zawierać litery, cyfry, spacje oraz . _ - (maks. 60 znaków). Podaj własną nazwę." });

    if (!allowPrivateTargets && await TargetValidator.ResolvesToPrivateAddressAsync(uri.Host, ct))
        return Results.BadRequest(new { error = "Ten adres wskazuje na sieć prywatną lub lokalną i jest zablokowany. Ustaw ALLOW_PRIVATE_TARGETS=true, jeśli to zamierzone." });

    var interval = Math.Clamp(req.IntervalSeconds ?? 60, 10, 86400);

    if (!await MonitorQueries.InsertMonitorAsync(db, name, uri.ToString(), interval, ct))
        return Results.Conflict(new { error = $"Monitor o nazwie „{name}” już istnieje. Podaj inną nazwę." });

    return Results.Created($"/api/monitors/{Uri.EscapeDataString(name)}", new { name });
});

app.MapDelete("/api/monitors/{name}", async (string name, NpgsqlDataSource db, CancellationToken ct) =>
    await MonitorQueries.DeleteMonitorAsync(db, name, ct) ? Results.NoContent() : Results.NotFound());

app.MapGet("/api/monitors/{name}/history", async (string name, int? minutes, NpgsqlDataSource db, CancellationToken ct) =>
    Results.Ok(await MonitorQueries.LoadHistoryAsync(db, name, minutes, ct)));

app.MapGet("/api/events", async (int? limit, NpgsqlDataSource db, CancellationToken ct) =>
    Results.Ok(await MonitorQueries.LoadEventsAsync(db, limit, ct)));

app.Run();
