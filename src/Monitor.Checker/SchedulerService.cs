using Monitor.Contracts;

namespace Monitor.Checker;

public sealed class SchedulerService(
    IConfiguration cfg,
    MonitorRepository monitors,
    HttpChecker checker,
    IResultStore store,
    IEventPublisher bus,
    ILogger<SchedulerService> log) : BackgroundService
{
    private readonly Dictionary<string, RunningMonitor> running = new();

    private sealed record RunningMonitor(MonitorDefinition Definition, CancellationTokenSource Cts, Task Loop);

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await monitors.EnsureSchemaAsync(ct);

        var path = cfg["Monitors:Path"] ?? "config/monitors.yaml";
        if (File.Exists(path))
            await monitors.SeedIfEmptyAsync(MonitorConfigLoader.Load(path), ct);

        try
        {
            var initial = true;
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
            do
            {
                await SyncAsync(initial, ct);
                initial = false;
            } while (await timer.WaitForNextTickAsync(ct));
        }
        catch (OperationCanceledException) { }
        finally
        {
            foreach (var name in running.Keys.ToList())
                await StopAsync(name);
        }
    }

    private async Task SyncAsync(bool initial, CancellationToken ct)
    {
        IReadOnlyList<MonitorDefinition> list;
        try
        {
            list = await monitors.ListAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogError(ex, "Nie udało się pobrać listy monitorów");
            return;
        }

        var desired = list.ToDictionary(d => d.Name);

        foreach (var name in running.Keys.ToList())
        {
            if (!desired.TryGetValue(name, out var def) || def != running[name].Definition)
                await StopAsync(name);
        }

        foreach (var def in desired.Values)
        {
            if (!running.ContainsKey(def.Name))
                Start(def, initial, ct);
        }
    }

    private void Start(MonitorDefinition def, bool withJitter, CancellationToken ct)
    {
        var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        running[def.Name] = new RunningMonitor(def, cts, RunMonitorLoopAsync(def, withJitter, cts.Token));
        log.LogInformation("Start monitora {Monitor} ({Url}, co {Interval}s)", def.Name, def.Url, def.IntervalSeconds);
    }

    private async Task StopAsync(string name)
    {
        var monitor = running[name];
        running.Remove(name);
        monitor.Cts.Cancel();
        await monitor.Loop;
        monitor.Cts.Dispose();
        log.LogInformation("Stop monitora {Monitor}", name);
    }

    private async Task RunMonitorLoopAsync(MonitorDefinition def, bool withJitter, CancellationToken ct)
    {
        try
        {
            if (withJitter)
                await Task.Delay(Random.Shared.Next(0, def.IntervalSeconds * 1000), ct);

            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(def.IntervalSeconds));
            do
            {
                await RunOnceAsync(def, ct);
            } while (await timer.WaitForNextTickAsync(ct));
        }
        catch (OperationCanceledException) { }
    }

    private async Task RunOnceAsync(MonitorDefinition def, CancellationToken ct)
    {
        try
        {
            var result = await RetryPolicy.ExecuteAsync(
                attempt => checker.CheckAsync(def, attempt, ct),
                def.MaxAttempts,
                TimeSpan.FromSeconds(def.RetryBaseDelaySeconds),
                ct);

            log.LogInformation("[{Monitor}] {Status} {Code} {Ms:F0}ms (próby: {Attempts}) {Error}",
                result.Monitor, result.Success ? "UP" : "DOWN", result.StatusCode,
                result.TotalMs, result.Attempts, result.Error);

            await store.SaveAsync(result, ct);
            await bus.PublishAsync(Subjects.CheckCompleted, result, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            log.LogError(ex, "[{Monitor}] Błąd podczas przetwarzania sprawdzenia", def.Name);
        }
    }
}
