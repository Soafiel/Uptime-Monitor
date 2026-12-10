using Npgsql;

namespace Monitor.Checker;

public sealed class MonitorRepository(NpgsqlDataSource db)
{
    private const string SchemaSql = """
        CREATE TABLE IF NOT EXISTS monitors (
            name                     text PRIMARY KEY,
            url                      text             NOT NULL,
            interval_seconds         int              NOT NULL DEFAULT 60,
            timeout_seconds          int              NOT NULL DEFAULT 10,
            expected_status          int              NOT NULL DEFAULT 200,
            max_attempts             int              NOT NULL DEFAULT 3,
            retry_base_delay_seconds double precision NOT NULL DEFAULT 1,
            created_at               timestamptz      NOT NULL DEFAULT now()
        )
        """;

    private const string InsertSql = """
        INSERT INTO monitors
          (name, url, interval_seconds, timeout_seconds, expected_status, max_attempts, retry_base_delay_seconds)
        VALUES
          (@name, @url, @interval, @timeout, @status, @attempts, @delay)
        ON CONFLICT (name) DO NOTHING
        """;

    private const string ListSql = """
        SELECT name, url, interval_seconds, timeout_seconds, expected_status, max_attempts, retry_base_delay_seconds
        FROM monitors
        ORDER BY created_at, name
        """;

    public async Task EnsureSchemaAsync(CancellationToken ct)
    {
        await using var cmd = db.CreateCommand(SchemaSql);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task SeedIfEmptyAsync(IEnumerable<MonitorDefinition> defs, CancellationToken ct)
    {
        await using var countCmd = db.CreateCommand("SELECT count(*) FROM monitors");
        var count = (long)(await countCmd.ExecuteScalarAsync(ct))!;
        if (count > 0) return;

        foreach (var d in defs)
        {
            await using var cmd = db.CreateCommand(InsertSql);
            cmd.Parameters.AddWithValue("name", d.Name);
            cmd.Parameters.AddWithValue("url", d.Url);
            cmd.Parameters.AddWithValue("interval", d.IntervalSeconds);
            cmd.Parameters.AddWithValue("timeout", d.TimeoutSeconds);
            cmd.Parameters.AddWithValue("status", d.ExpectedStatus);
            cmd.Parameters.AddWithValue("attempts", d.MaxAttempts);
            cmd.Parameters.AddWithValue("delay", d.RetryBaseDelaySeconds);
            await cmd.ExecuteNonQueryAsync(ct);
        }
    }

    public async Task<IReadOnlyList<MonitorDefinition>> ListAsync(CancellationToken ct)
    {
        await using var cmd = db.CreateCommand(ListSql);
        await using var r = await cmd.ExecuteReaderAsync(ct);
        var list = new List<MonitorDefinition>();
        while (await r.ReadAsync(ct))
        {
            list.Add(new MonitorDefinition
            {
                Name = r.GetString(0),
                Url = r.GetString(1),
                IntervalSeconds = r.GetInt32(2),
                TimeoutSeconds = r.GetInt32(3),
                ExpectedStatus = r.GetInt32(4),
                MaxAttempts = r.GetInt32(5),
                RetryBaseDelaySeconds = r.GetDouble(6)
            });
        }
        return list;
    }
}
