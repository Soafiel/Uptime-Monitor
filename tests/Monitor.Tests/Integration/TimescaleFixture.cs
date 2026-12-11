using Npgsql;
using Testcontainers.PostgreSql;
using Xunit;

namespace Monitor.Tests.Integration;

public sealed class TimescaleFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer container = new PostgreSqlBuilder()
        .WithImage("timescale/timescaledb:latest-pg16")
        .WithDatabase("monitor")
        .WithUsername("monitor")
        .WithPassword("monitor")
        .Build();

    public NpgsqlDataSource DataSource { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await container.StartAsync();
        DataSource = NpgsqlDataSource.Create(container.GetConnectionString());

        var sql = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "init.sql"));
        await using var cmd = DataSource.CreateCommand(sql);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task DisposeAsync()
    {
        await DataSource.DisposeAsync();
        await container.DisposeAsync();
    }
}

[CollectionDefinition("timescale")]
public sealed class TimescaleCollection : ICollectionFixture<TimescaleFixture>
{
}
