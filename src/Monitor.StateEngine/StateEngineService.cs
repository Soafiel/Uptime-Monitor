using System.Text.Json;
using Monitor.Contracts;
using NATS.Client.Core;

namespace Monitor.StateEngine;

public sealed class StateEngineService(
    NatsConnection nats,
    StateStore store,
    StateOptions options,
    ILogger<StateEngineService> log) : BackgroundService
{
    private readonly Dictionary<string, MonitorStateMachine> machines = new();

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await store.EnsureSchemaAsync(ct);

        foreach (var (monitor, snapshot) in await store.LoadAsync(ct))
            machines[monitor] = MonitorStateMachine.FromSnapshot(snapshot);

        log.LogInformation(
            "State Engine gotowy. Przywrócono {Count} monitorów. Progi: DOWN po {Failures} porażkach, UP po {Successes} sukcesach",
            machines.Count, options.FailureThreshold, options.RecoveryThreshold);

        while (!ct.IsCancellationRequested)
        {
            try
            {
                await foreach (var msg in nats.SubscribeAsync<string>(Subjects.CheckCompleted, cancellationToken: ct))
                {
                    if (msg.Data is null) continue;

                    CheckCompleted? check;
                    try
                    {
                        check = JsonSerializer.Deserialize<CheckCompleted>(msg.Data);
                    }
                    catch (JsonException ex)
                    {
                        log.LogWarning(ex, "Pominięto niepoprawne zdarzenie");
                        continue;
                    }

                    if (check is null) continue;
                    await HandleAsync(check, ct);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
            catch (Exception ex)
            {
                log.LogError(ex, "Błąd subskrypcji NATS, ponawiam za 3 s");
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(3), ct);
                }
                catch (OperationCanceledException) { }
            }
        }
    }

    private async Task HandleAsync(CheckCompleted check, CancellationToken ct)
    {
        if (!machines.TryGetValue(check.Monitor, out var machine))
        {
            machine = new MonitorStateMachine();
            machines[check.Monitor] = machine;
        }

        var before = machine.Snapshot();
        var transition = machine.Apply(check, options);

        try
        {
            StoredEvent? stored = null;

            if (transition is { To: MonitorStatus.Down })
            {
                var ev = new MonitorDown(
                    check.Monitor, check.Url, check.Timestamp,
                    machine.ConsecutiveFailures, check.Error, check.StatusCode);

                await PublishAsync(Subjects.MonitorDown, ev, ct);
                stored = new StoredEvent(
                    check.Timestamp, check.Monitor, "down", check.Url,
                    check.Error ?? (check.StatusCode is { } code ? $"HTTP {code}" : null), null);

                log.LogWarning("[{Monitor}] DOWN od {Since:u}: {Error}", check.Monitor, transition.Since, check.Error);
            }
            else if (transition is { From: MonitorStatus.Down, To: MonitorStatus.Up })
            {
                var downtime = Math.Max(0, (check.Timestamp - transition.Since).TotalSeconds);
                var ev = new MonitorRecovered(
                    check.Monitor, check.Url, check.Timestamp, transition.Since, downtime, check.TotalMs);

                await PublishAsync(Subjects.MonitorRecovered, ev, ct);
                stored = new StoredEvent(
                    check.Timestamp, check.Monitor, "recovered", check.Url, null, downtime);

                log.LogInformation("[{Monitor}] UP po {Downtime:F0}s przestoju", check.Monitor, downtime);
            }

            await store.SaveAsync(check.Monitor, machine.Snapshot(), stored, ct);
        }
        catch (Exception ex)
        {
            machine.Restore(before);
            if (ex is OperationCanceledException) throw;
            log.LogError(ex, "[{Monitor}] Nie udało się zapisać zmiany stanu, zostanie ponowiona", check.Monitor);
        }
    }

    private async Task PublishAsync(string subject, object payload, CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(payload, payload.GetType());
        await nats.PublishAsync(subject, json, cancellationToken: ct);
    }
}
