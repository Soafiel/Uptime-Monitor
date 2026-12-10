using Monitor.Contracts;
using Npgsql;

namespace Monitor.Checker;

public interface IResultStore
{
    Task SaveAsync(CheckCompleted r, CancellationToken ct);
}

public sealed class TimescaleResultStore(NpgsqlDataSource db) : IResultStore
{
    private const string Sql = """
        INSERT INTO check_results
          (time, monitor, url, success, status_code, error, dns_ms, connect_ms, ttfb_ms, total_ms,
           ssl_expires_at, ssl_days_left, attempts)
        VALUES
          (@time, @monitor, @url, @success, @status, @error, @dns, @connect, @ttfb, @total,
           @ssl, @days, @attempts)
        """;

    public async Task SaveAsync(CheckCompleted r, CancellationToken ct)
    {
        await using var cmd = db.CreateCommand(Sql);
        cmd.Parameters.AddWithValue("time", r.Timestamp);
        cmd.Parameters.AddWithValue("monitor", r.Monitor);
        cmd.Parameters.AddWithValue("url", r.Url);
        cmd.Parameters.AddWithValue("success", r.Success);
        cmd.Parameters.AddWithValue("status", (object?)r.StatusCode ?? DBNull.Value);
        cmd.Parameters.AddWithValue("error", (object?)r.Error ?? DBNull.Value);
        cmd.Parameters.AddWithValue("dns", (object?)r.DnsMs ?? DBNull.Value);
        cmd.Parameters.AddWithValue("connect", (object?)r.ConnectMs ?? DBNull.Value);
        cmd.Parameters.AddWithValue("ttfb", (object?)r.TtfbMs ?? DBNull.Value);
        cmd.Parameters.AddWithValue("total", (object?)r.TotalMs ?? DBNull.Value);
        cmd.Parameters.AddWithValue("ssl", (object?)r.SslExpiresAt ?? DBNull.Value);
        cmd.Parameters.AddWithValue("days", (object?)r.SslDaysLeft ?? DBNull.Value);
        cmd.Parameters.AddWithValue("attempts", r.Attempts);
        await cmd.ExecuteNonQueryAsync(ct);
    }
}
