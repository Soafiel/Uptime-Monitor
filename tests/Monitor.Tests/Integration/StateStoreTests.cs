using Monitor.StateEngine;
using Xunit;

namespace Monitor.Tests.Integration;

[Collection("timescale")]
[Trait("Category", "Integration")]
public class StateStoreTests(TimescaleFixture db)
{
    private readonly StateStore store = new(db.DataSource);

    private static readonly DateTimeOffset Since = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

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

        await store.SaveAsync(monitor, snapshot, ev, CancellationToken.None);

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
    public async Task SaveAsync_WithoutEvent_DoesNotCreateEventRow()
    {
        var monitor = $"m-{Guid.NewGuid():N}";
        var snapshot = new MonitorStateSnapshot(MonitorStatus.Up, 0, 0, null);

        await store.SaveAsync(monitor, snapshot, null, CancellationToken.None);

        await using var cmd = db.DataSource.CreateCommand(
            "SELECT count(*) FROM monitor_events WHERE monitor = @m");
        cmd.Parameters.AddWithValue("m", monitor);
        Assert.Equal(0L, (long)(await cmd.ExecuteScalarAsync())!);
    }

    [Fact]
    public async Task SaveAsync_UpdatesExistingStateInsteadOfDuplicating()
    {
        var monitor = $"m-{Guid.NewGuid():N}";
        await store.SaveAsync(monitor, new MonitorStateSnapshot(MonitorStatus.Up, 1, 0, Since), null, CancellationToken.None);

        var updated = new MonitorStateSnapshot(MonitorStatus.Down, 2, 0, Since);
        await store.SaveAsync(monitor, updated, null, CancellationToken.None);

        var loaded = await store.LoadAsync(CancellationToken.None);
        Assert.Equal(updated, loaded[monitor]);

        await using var cmd = db.DataSource.CreateCommand(
            "SELECT count(*) FROM monitor_state WHERE monitor = @m");
        cmd.Parameters.AddWithValue("m", monitor);
        Assert.Equal(1L, (long)(await cmd.ExecuteScalarAsync())!);
    }
}
