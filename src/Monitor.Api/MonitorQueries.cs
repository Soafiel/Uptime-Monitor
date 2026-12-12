using Npgsql;

namespace Monitor.Api;

public static class MonitorQueries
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
        );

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

    private const string SummarySql = """
        WITH latest AS (
            SELECT DISTINCT ON (monitor)
                   monitor, time, success, status_code, error, total_ms, ssl_days_left
            FROM check_results
            ORDER BY monitor, time DESC
        ),
        stats AS (
            SELECT monitor,
                   avg(total_ms) FILTER (WHERE success) AS avg_ms,
                   (100.0 * count(*) FILTER (WHERE success) / count(*))::double precision AS uptime
            FROM check_results
            WHERE time > now() - interval '24 hours'
            GROUP BY monitor
        )
        SELECT m.name, m.url, m.interval_seconds,
               l.time, l.success, l.status_code, l.error, l.total_ms, l.ssl_days_left,
               s.avg_ms, s.uptime
        FROM monitors m
        LEFT JOIN latest l ON l.monitor = m.name
        LEFT JOIN stats s ON s.monitor = m.name
        ORDER BY m.created_at, m.name
        """;

    private const string HistorySql = """
        SELECT time_bucket(make_interval(secs => @bucket), time) AS t,
               avg(total_ms) FILTER (WHERE success),
               avg(dns_ms) FILTER (WHERE success),
               avg(connect_ms) FILTER (WHERE success),
               avg(ttfb_ms) FILTER (WHERE success),
               (count(*) FILTER (WHERE success))::double precision / count(*)
        FROM check_results
        WHERE monitor = @name AND time > now() - make_interval(mins => @window)
        GROUP BY t
        ORDER BY t
        """;

    public static async Task EnsureSchemaAsync(NpgsqlDataSource db, CancellationToken ct)
    {
        await using var cmd = db.CreateCommand(SchemaSql);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public static async Task<bool> PingAsync(NpgsqlDataSource db, CancellationToken ct)
    {
        try
        {
            await using var cmd = db.CreateCommand("SELECT 1");
            await cmd.ExecuteScalarAsync(ct);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return false;
        }
    }

    public static async Task<List<MonitorSummary>> LoadSummariesAsync(NpgsqlDataSource db, CancellationToken ct)
    {
        await using var cmd = db.CreateCommand(SummarySql);
        await using var r = await cmd.ExecuteReaderAsync(ct);
        var items = new List<MonitorSummary>();
        while (await r.ReadAsync(ct))
        {
            items.Add(new MonitorSummary(
                r.GetString(0),
                r.GetString(1),
                r.GetInt32(2),
                r.Opt<DateTimeOffset>(3),
                r.Opt<bool>(4),
                r.Opt<int>(5),
                r.IsDBNull(6) ? null : r.GetString(6),
                r.Opt<double>(7),
                r.Opt<int>(8),
                r.Opt<double>(9),
                r.Opt<double>(10)));
        }
        return items;
    }

    public static async Task<List<HistoryPoint>> LoadHistoryAsync(
        NpgsqlDataSource db, string name, int? minutes, CancellationToken ct)
    {
        var window = Math.Clamp(minutes ?? 60, 5, 10080);
        var bucket = Math.Max(30.0, window * 60.0 / 240.0);

        await using var cmd = db.CreateCommand(HistorySql);
        cmd.Parameters.AddWithValue("bucket", bucket);
        cmd.Parameters.AddWithValue("name", name);
        cmd.Parameters.AddWithValue("window", window);

        await using var r = await cmd.ExecuteReaderAsync(ct);
        var points = new List<HistoryPoint>();
        while (await r.ReadAsync(ct))
        {
            points.Add(new HistoryPoint(
                r.GetFieldValue<DateTimeOffset>(0),
                r.Opt<double>(1),
                r.Opt<double>(2),
                r.Opt<double>(3),
                r.Opt<double>(4),
                r.GetDouble(5)));
        }
        return points;
    }

    public static async Task<List<MonitorEvent>> LoadEventsAsync(NpgsqlDataSource db, int? limit, CancellationToken ct)
    {
        await using var cmd = db.CreateCommand("""
            SELECT time, monitor, type, url, detail, downtime_seconds
            FROM monitor_events
            ORDER BY time DESC
            LIMIT @limit
            """);
        cmd.Parameters.AddWithValue("limit", Math.Clamp(limit ?? 50, 1, 200));

        await using var r = await cmd.ExecuteReaderAsync(ct);
        var events = new List<MonitorEvent>();
        while (await r.ReadAsync(ct))
        {
            events.Add(new MonitorEvent(
                r.GetFieldValue<DateTimeOffset>(0),
                r.GetString(1),
                r.GetString(2),
                r.GetString(3),
                r.IsDBNull(4) ? null : r.GetString(4),
                r.Opt<double>(5)));
        }
        return events;
    }

    public static async Task<bool> InsertMonitorAsync(
        NpgsqlDataSource db, string name, string url, int intervalSeconds, CancellationToken ct)
    {
        await using var cmd = db.CreateCommand("""
            INSERT INTO monitors (name, url, interval_seconds)
            VALUES (@name, @url, @interval)
            ON CONFLICT (name) DO NOTHING
            """);
        cmd.Parameters.AddWithValue("name", name);
        cmd.Parameters.AddWithValue("url", url);
        cmd.Parameters.AddWithValue("interval", intervalSeconds);
        return await cmd.ExecuteNonQueryAsync(ct) > 0;
    }

    public static async Task<bool> DeleteMonitorAsync(NpgsqlDataSource db, string name, CancellationToken ct)
    {
        await using var del = db.CreateCommand("DELETE FROM monitors WHERE name = @name");
        del.Parameters.AddWithValue("name", name);
        if (await del.ExecuteNonQueryAsync(ct) == 0)
            return false;

        await using var clean = db.CreateCommand("""
            DELETE FROM check_results WHERE monitor = @name;
            DELETE FROM monitor_state WHERE monitor = @name;
            DELETE FROM monitor_events WHERE monitor = @name
            """);
        clean.Parameters.AddWithValue("name", name);
        await clean.ExecuteNonQueryAsync(ct);
        return true;
    }
}

public static class ReaderExtensions
{
    public static T? Opt<T>(this NpgsqlDataReader r, int i) where T : struct =>
        r.IsDBNull(i) ? null : r.GetFieldValue<T>(i);
}
