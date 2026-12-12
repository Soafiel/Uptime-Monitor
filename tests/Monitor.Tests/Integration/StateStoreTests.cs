using Monitor.StateEngine;
using Xunit;

namespace Monitor.Tests.Integration;

[Collection("timescale")]
[Trait("Category", "Integration")]
public class StateStoreTests(TimescaleFixture db)
{
    private readonly StateStore store = new(db.DataSource);

    private static readonly DateTimeOffset Since = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static readonly IReadOnlyList<StoredEvent> NoEvents = Array.Empty<StoredEvent>();

    private async Task<long> CountAsync(string table, string monitor)
    {
        await using var cmd = db.DataSource.CreateCommand($"SELECT count(*) FROM {table} WHERE monitor = @m");
        cmd.Parameters.AddWithValue("m", monitor);
        return (long)(await cmd.ExecuteScalarAsync())!;
    }

    [Fact]
    public async Task EnsureSchema_IsIdempotent()
    {
        await store.EnsureSchemaAsync(CancellationToken.None);
        await store.EnsureSchemaAsync(CancellationToken.None);
    }

    [Fact]
    public async Task SaveAsync_PersistsStateAndEvent()
    {
        var monitor = $"m-{Guid.NewGuid():N}";
        var snapshot = new MonitorStateSnapshot(MonitorStatus.Down, 2, 0, Since);
        var ev = new StoredEvent(Since.AddMinutes(1), monitor, "down", "https://example.com", "boom", null);

        await store.SaveAsync(monitor, snapshot, new[] { ev }, CancellationToken.None);

        var loaded = await store.LoadAsync(CancellationToken.None);
        Assert.Equal(snapshot, loaded[monitor]);

        await using var cmd = db.DataSource.CreateCommand(
            "SELECT type, detail FROM monitor_events WHERE monitor = @m");
        cmd.Parameters.AddWithValue("m", monitor);
        await using var r = await cmd.ExecuteReaderAsync();
        Assert.True(await r.ReadAsync());
        Assert.Equal("down", r.GetString(0));
        Assert.Equal("boom", r.GetString(1));
        Assert.False(await r.ReadAsync());
    }

    [Fact]
    public async Task SaveAsync_PersistsMultipleEventsInOneTransaction()
    {
        var monitor = $"m-{Guid.NewGuid():N}";
        var snapshot = new MonitorStateSnapshot(MonitorStatus.Down, 2, 0, Since, 2);
        var events = new[]
        {
            new StoredEvent(Since, monitor, "down", "https://example.com", "boom", null),
            new StoredEvent(Since, monitor, "ssl_expiring", "https://example.com", "Certyfikat SSL wygasa za 6 dni", null)
        };

        await store.SaveAsync(monitor, snapshot, events, CancellationToken.None);

        Assert.Equal(2L, await CountAsync("monitor_events", monitor));
    }

    [Fact]
    public async Task SaveAsync_WithoutEvents_DoesNotCreateEventRows()
    {
        var monitor = $"m-{Guid.NewGuid():N}";
        var snapshot = new MonitorStateSnapshot(MonitorStatus.Up, 0, 0, null);

        await store.SaveAsync(monitor, snapshot, NoEvents, CancellationToken.None);

        Assert.Equal(0L, await CountAsync("monitor_events", monitor));
    }

    [Fact]
    public async Task SaveAsync_UpdatesExistingStateInsteadOfDuplicating()
    {
        var monitor = $"m-{Guid.NewGuid():N}";
        await store.SaveAsync(monitor, new MonitorStateSnapshot(MonitorStatus.Up, 1, 0, Since), NoEvents, CancellationToken.None);

        var updated = new MonitorStateSnapshot(MonitorStatus.Down, 2, 0, Since);
        await store.SaveAsync(monitor, updated, NoEvents, CancellationToken.None);

        var loaded = await store.LoadAsync(CancellationToken.None);
        Assert.Equal(updated, loaded[monitor]);
        Assert.Equal(1L, await CountAsync("monitor_state", monitor));
    }

    [Fact]
    public async Task SaveAsync_PersistsSslWarnLevel()
    {
        var monitor = $"m-{Guid.NewGuid():N}";
        var snapshot = new MonitorStateSnapshot(MonitorStatus.Up, 0, 0, null, 3);

        await store.SaveAsync(monitor, snapshot, NoEvents, CancellationToken.None);

        var loaded = await store.LoadAsync(CancellationToken.None);
        Assert.Equal(3, loaded[monitor].SslWarnLevel);
    }
}
