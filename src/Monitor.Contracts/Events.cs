namespace Monitor.Contracts;

public static class Subjects
{
    public const string CheckCompleted = "check.completed";
    public const string MonitorDown = "monitor.down";
    public const string MonitorRecovered = "monitor.recovered";
    public const string SslExpiring = "ssl.expiring";
}

public sealed record CheckCompleted(
    string Monitor,
    string Url,
    DateTimeOffset Timestamp,
    bool Success,
    int? StatusCode,
    string? Error,
    double? DnsMs,
    double? ConnectMs,
    double? TtfbMs,
    double? TotalMs,
    DateTimeOffset? SslExpiresAt,
    int Attempts)
{
    public int? SslDaysLeft =>
        SslExpiresAt is null ? null : (int)Math.Floor((SslExpiresAt.Value - Timestamp).TotalDays);
}

public sealed record MonitorDown(
    string Monitor,
    string Url,
    DateTimeOffset Timestamp,
    int ConsecutiveFailures,
    string? Error,
    int? StatusCode);

public sealed record MonitorRecovered(
    string Monitor,
    string Url,
    DateTimeOffset Timestamp,
    DateTimeOffset DownSince,
    double DowntimeSeconds,
    double? TotalMs);

public sealed record SslExpiring(
    string Monitor,
    string Url,
    DateTimeOffset Timestamp,
    int DaysLeft,
    int Threshold,
    DateTimeOffset ExpiresAt);
