using System.Text.Json;
using Monitor.Contracts;
using NATS.Client.Core;

namespace Monitor.Checker;

public interface IEventPublisher
{
    Task PublishAsync(string subject, object payload, CancellationToken ct);
}

public sealed class NatsEventPublisher : IEventPublisher, IAsyncDisposable
{
    private readonly NatsConnection _nats;
    private readonly ILogger<NatsEventPublisher> _log;

    public NatsEventPublisher(string url, ILogger<NatsEventPublisher> log)
    {
        _log = log;
        _nats = new NatsConnection(new NatsOpts { Url = url, Name = "checker" });
    }

    public async Task PublishAsync(string subject, object payload, CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(payload, payload.GetType());
        await _nats.PublishAsync(subject, json, cancellationToken: ct);
        _log.LogDebug("Published {Subject}", subject);
    }

    public ValueTask DisposeAsync() => _nats.DisposeAsync();
}
