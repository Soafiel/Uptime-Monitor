using Monitor.Checker;
using Monitor.Contracts;
using Xunit;

namespace Monitor.Tests.Integration;

[Collection("timescale")]
[Trait("Category", "Integration")]
public class ResultStoreTests(TimescaleFixture db)
{
    [Fact]
    public async Task InitScript_CreatesCheckResultsHypertable()
    {
        await using var cmd = db.DataSource.CreateCommand(
            "SELECT count(*) FROM timescaledb_information.hypertables WHERE hypertable_name = 'check_results'");

        var count = (long)(await cmd.ExecuteScalarAsync())!;

        Assert.Equal(1, count);
    }

    [Fact]
    public async Task SaveAsync_PersistsAllFields()
    {
        var store = new TimescaleResultStore(db.DataSource);
        var monitor = $"m-{Guid.NewGuid():N}";
        var now = DateTimeOffset.UtcNow;
        var check = new CheckCompleted(
            monitor, "https://example.com", now, true, 200, null,
            1.5, 2.5, 30, 40, now.AddDays(30), 2);

        await store.SaveAsync(check, CancellationToken.None);

        await using var cmd = db.DataSource.CreateCommand(
            "SELECT success, status_code, total_ms, ssl_days_left, attempts, error FROM check_results WHERE monitor = @m");
        cmd.Parameters.AddWithValue("m", monitor);
        await using var r = await cmd.ExecuteReaderAsync();

        Assert.True(await r.ReadAsync());
        Assert.True(r.GetBoolean(0));
        Assert.Equal(200, r.GetInt32(1));
        Assert.Equal(40, r.GetDouble(2));
        Assert.Equal(30, r.GetInt32(3));
        Assert.Equal(2, r.GetInt32(4));
        Assert.True(r.IsDBNull(5));
        Assert.False(await r.ReadAsync());
    }

    [Fact]
    public async Task SaveAsync_StoresFailureWithNullTimings()
    {
        var store = new TimescaleResultStore(db.DataSource);
        var monitor = $"m-{Guid.NewGuid():N}";
        var check = new CheckCompleted(
            monitor, "https://example.com", DateTimeOffset.UtcNow, false, null, "Timeout",
            null, null, null, null, null, 3);

        await store.SaveAsync(check, CancellationToken.None);

        await using var cmd = db.DataSource.CreateCommand(
            "SELECT success, status_code, error, total_ms, ssl_days_left FROM check_results WHERE monitor = @m");
        cmd.Parameters.AddWithValue("m", monitor);
        await using var r = await cmd.ExecuteReaderAsync();

        Assert.True(await r.ReadAsync());
        Assert.False(r.GetBoolean(0));
        Assert.True(r.IsDBNull(1));
        Assert.Equal("Timeout", r.GetString(2));
        Assert.True(r.IsDBNull(3));
        Assert.True(r.IsDBNull(4));
    }
}
