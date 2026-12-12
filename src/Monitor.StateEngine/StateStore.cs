using Npgsql;

namespace Monitor.StateEngine;

public sealed record StoredEvent(
    DateTimeOffset Time,
    string Monitor,
    string Type,
    string Url,
    string? Detail,
    double? DowntimeSeconds);

public sealed class StateStore(NpgsqlDataSource db)
{
    private const string SchemaSql = """
        CREATE TABLE IF NOT EXISTS monitor_state (
            monitor               text PRIMARY KEY,
            status                text        NOT NULL,
            consecutive_failures  int         NOT NULL,
            consecutive_successes int         NOT NULL,
            failing_since         timestamptz,
            ssl_warn_level        int         NOT NULL DEFAULT 0,
            updated_at            timestamptz NOT NULL DEFAULT now()
        );

        ALTER TABLE monitor_state ADD COLUMN IF NOT EXISTS ssl_warn_level int NOT NULL DEFAULT 0;

        CREATE TABLE IF NOT EXISTS monitor_events (
            id               bigserial PRIMARY KEY,
            time             timestamptz NOT NULL,
            monitor          text        NOT NULL,
            type             text        NOT NULL,
            url              text        NOT NULL,
            detail           text,
            downtime_seconds double precision
        );

        CREATE INDEX IF NOT EXISTS idx_monitor_events_time ON monitor_events (time DESC);
        """;

    private const string UpsertSql = """
        INSERT INTO monitor_state
          (monitor, status, consecutive_failures, consecutive_successes, failing_since, ssl_warn_level, updated_at)
        VALUES
          (@monitor, @status, @failures, @successes, @since, @ssl, now())
        ON CONFLICT (monitor) DO UPDATE SET
          status = EXCLUDED.status,
          consecutive_failures = EXCLUDED.consecutive_failures,
          consecutive_successes = EXCLUDED.consecutive_successes,
          failing_since = EXCLUDED.failing_since,
          ssl_warn_level = EXCLUDED.ssl_warn_level,
          updated_at = now()
        """;

    private const string InsertEventSql = """
        INSERT INTO monitor_events (time, monitor, type, url, detail, downtime_seconds)
        VALUES (@time, @monitor, @type, @url, @detail, @downtime)
        """;

    public async Task EnsureSchemaAsync(CancellationToken ct)
    {
        await using var cmd = db.CreateCommand(SchemaSql);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task<Dictionary<string, MonitorStateSnapshot>> LoadAsync(CancellationToken ct)
    {
        const string sql = """
            SELECT monitor, status, consecutive_failures, consecutive_successes, failing_since, ssl_warn_level
            FROM monitor_state
            """;

        await using var cmd = db.CreateCommand(sql);
        await using var r = await cmd.ExecuteReaderAsync(ct);
        var result = new Dictionary<string, MonitorStateSnapshot>();
        while (await r.ReadAsync(ct))
        {
            var status = Enum.Parse<MonitorStatus>(r.GetString(1), ignoreCase: true);
            DateTimeOffset? since = r.IsDBNull(4) ? null : r.GetFieldValue<DateTimeOffset>(4);
            result[r.GetString(0)] = new MonitorStateSnapshot(status, r.GetInt32(2), r.GetInt32(3), since, r.GetInt32(5));
        }
        return result;
    }

    public async Task SaveAsync(string monitor, MonitorStateSnapshot s, IReadOnlyList<StoredEvent> events, CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        await using (var cmd = new NpgsqlCommand(UpsertSql, conn, tx))
        {
            cmd.Parameters.AddWithValue("monitor", monitor);
            cmd.Parameters.AddWithValue("status", s.Status.ToString().ToLowerInvariant());
            cmd.Parameters.AddWithValue("failures", s.ConsecutiveFailures);
            cmd.Parameters.AddWithValue("successes", s.ConsecutiveSuccesses);
            cmd.Parameters.AddWithValue("since", (object?)s.FailingSince ?? DBNull.Value);
            cmd.Parameters.AddWithValue("ssl", s.SslWarnLevel);
            await cmd.ExecuteNonQueryAsync(ct);
        }

        foreach (var ev in events)
        {
            await using var evCmd = new NpgsqlCommand(InsertEventSql, conn, tx);
            evCmd.Parameters.AddWithValue("time", ev.Time);
            evCmd.Parameters.AddWithValue("monitor", ev.Monitor);
            evCmd.Parameters.AddWithValue("type", ev.Type);
            evCmd.Parameters.AddWithValue("url", ev.Url);
            evCmd.Parameters.AddWithValue("detail", (object?)ev.Detail ?? DBNull.Value);
            evCmd.Parameters.AddWithValue("downtime", (object?)ev.DowntimeSeconds ?? DBNull.Value);
            await evCmd.ExecuteNonQueryAsync(ct);
        }

        await tx.CommitAsync(ct);
    }
}
