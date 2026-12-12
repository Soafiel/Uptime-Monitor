using System.Text.Json;
using Monitor.Contracts;
using NATS.Client.Core;

namespace Monitor.Notifier;

public sealed class NotifierService(
    NatsConnection nats,
    IEnumerable<INotificationChannel> channels,
    NotificationDeduplicator dedup,
    NotifierOptions options,
    ILogger<NotifierService> log) : BackgroundService
{
    private const int MaxAttempts = 3;

    private readonly IReadOnlyList<INotificationChannel> active = channels.ToList();

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (active.Count == 0)
            log.LogWarning("Brak skonfigurowanych kanałów powiadomień. Ustaw webhook Discord/Slack lub SMTP.");
        else
            log.LogInformation("Aktywne kanały: {Channels}", string.Join(", ", active.Select(c => c.Name)));

        if (options.SendTestOnStart && active.Count > 0)
        {
            var test = new Notification(
                NotificationKind.Test, "uptime-monitor", "https://example.com",
                DateTimeOffset.UtcNow, null, null, null, null);
            await DispatchAsync(test, ct);
        }

        await Task.WhenAll(
            SubscribeLoopAsync("monitor.*", ct),
            SubscribeLoopAsync("ssl.*", ct));
    }

    private async Task SubscribeLoopAsync(string subject, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await foreach (var msg in nats.SubscribeAsync<string>(subject, cancellationToken: ct))
                {
                    if (msg.Data is null) continue;

                    Notification? notification;
                    try
                    {
                        notification = Parse(msg.Subject, msg.Data);
                    }
                    catch (JsonException ex)
                    {
                        log.LogWarning(ex, "Pominięto niepoprawne zdarzenie {Subject}", msg.Subject);
                        continue;
                    }

                    if (notification is null) continue;

                    if (dedup.IsDuplicate(notification, DateTimeOffset.UtcNow))
                    {
                        log.LogInformation("[{Monitor}] Pominięto duplikat powiadomienia ({Kind})",
                            notification.Monitor, notification.Kind);
                        continue;
                    }

                    await DispatchAsync(notification, ct);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
            catch (Exception ex)
            {
                log.LogError(ex, "Błąd subskrypcji NATS ({Subject}), ponawiam za 3 s", subject);
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(3), ct);
                }
                catch (OperationCanceledException) { }
            }
        }
    }

    private static Notification? Parse(string subject, string json)
    {
        if (subject == Subjects.MonitorDown)
        {
            var down = JsonSerializer.Deserialize<MonitorDown>(json);
            if (down is null) return null;
            var detail = down.Error ?? (down.StatusCode is { } code ? $"HTTP {code}" : null);
            return new Notification(
                NotificationKind.Down, down.Monitor, down.Url, down.Timestamp,
                detail, null, down.ConsecutiveFailures, down.StatusCode);
        }

        if (subject == Subjects.MonitorRecovered)
        {
            var recovered = JsonSerializer.Deserialize<MonitorRecovered>(json);
            if (recovered is null) return null;
            return new Notification(
                NotificationKind.Recovered, recovered.Monitor, recovered.Url, recovered.Timestamp,
                null, recovered.DowntimeSeconds, null, null);
        }

        if (subject == Subjects.SslExpiring)
        {
            var ssl = JsonSerializer.Deserialize<SslExpiring>(json);
            if (ssl is null) return null;
            return new Notification(
                NotificationKind.SslExpiring, ssl.Monitor, ssl.Url, ssl.Timestamp,
                null, null, null, null, ssl.DaysLeft, ssl.ExpiresAt);
        }

        return null;
    }

    private async Task DispatchAsync(Notification n, CancellationToken ct)
    {
        if (active.Count == 0) return;

        var outcomes = await Task.WhenAll(active.Select(c => SendWithRetryAsync(c, n, ct)));

        if (outcomes.Any(delivered => delivered))
            dedup.MarkSent(n, DateTimeOffset.UtcNow);
        else
            log.LogError("[{Monitor}] Powiadomienie {Kind} nie dotarło do żadnego kanału", n.Monitor, n.Kind);
    }

    private async Task<bool> SendWithRetryAsync(INotificationChannel channel, Notification n, CancellationToken ct)
    {
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            try
            {
                await channel.SendAsync(n, ct);
                log.LogInformation("[{Monitor}] {Kind} wysłano przez {Channel}", n.Monitor, n.Kind, channel.Name);
                return true;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                log.LogWarning(ex, "[{Monitor}] {Channel}: próba {Attempt}/{Max} nieudana",
                    n.Monitor, channel.Name, attempt, MaxAttempts);

                if (attempt < MaxAttempts)
                    await Task.Delay(Backoff.Delay(attempt), ct);
            }
        }

        return false;
    }
}
