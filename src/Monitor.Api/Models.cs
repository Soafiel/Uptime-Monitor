namespace Monitor.Api;

public record CreateMonitorRequest(string? Url, string? Name, int? IntervalSeconds);

public record MonitorSummary(
    string Monitor,
    string Url,
    int IntervalSeconds,
    DateTimeOffset? Time,
    bool? Success,
    int? StatusCode,
    string? Error,
    double? TotalMs,
    int? SslDaysLeft,
    double? AvgMs,
    double? Uptime);

public record HistoryPoint(
    DateTimeOffset Time,
    double? TotalMs,
    double? DnsMs,
    double? ConnectMs,
    double? TtfbMs,
    double UpRatio);

public record MonitorEvent(
    DateTimeOffset Time,
    string Monitor,
    string Type,
    string Url,
    string? Detail,
    double? DowntimeSeconds);
