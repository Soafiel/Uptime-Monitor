using System.Globalization;
using System.Text;

namespace Monitor.Api;

public static class PrometheusMetrics
{
    public static string Render(IEnumerable<MonitorSummary> monitors)
    {
        var list = monitors.ToList();
        var sb = new StringBuilder();

        Gauge(sb, "uptime_monitor_up", "1 when the last check succeeded, 0 when it failed", list,
            m => m.Success.HasValue ? (m.Success.Value ? 1d : 0d) : (double?)null);
        Gauge(sb, "uptime_monitor_response_time_seconds", "Total response time of the last check", list,
            m => m.TotalMs.HasValue ? m.TotalMs.Value / 1000d : (double?)null);
        Gauge(sb, "uptime_monitor_http_status_code", "HTTP status code of the last check", list,
            m => m.StatusCode.HasValue ? m.StatusCode.Value : (double?)null);
        Gauge(sb, "uptime_monitor_ssl_days_left", "Days until the TLS certificate expires", list,
            m => m.SslDaysLeft.HasValue ? m.SslDaysLeft.Value : (double?)null);
        Gauge(sb, "uptime_monitor_uptime_ratio_24h", "Share of successful checks in the last 24 hours", list,
            m => m.Uptime.HasValue ? m.Uptime.Value / 100d : (double?)null);
        Gauge(sb, "uptime_monitor_last_check_timestamp_seconds", "Unix time of the last check", list,
            m => m.Time.HasValue ? m.Time.Value.ToUnixTimeSeconds() : (double?)null);
        Gauge(sb, "uptime_monitor_check_interval_seconds", "Configured interval between checks", list,
            m => m.IntervalSeconds);

        return sb.ToString();
    }

    private static void Gauge(
        StringBuilder sb, string name, string help, List<MonitorSummary> monitors, Func<MonitorSummary, double?> value)
    {
        sb.Append("# HELP ").Append(name).Append(' ').Append(help).Append('\n');
        sb.Append("# TYPE ").Append(name).Append(" gauge\n");

        foreach (var m in monitors)
        {
            if (value(m) is not { } v) continue;
            sb.Append(name)
              .Append("{monitor=\"").Append(EscapeLabel(m.Monitor)).Append("\"} ")
              .Append(v.ToString("R", CultureInfo.InvariantCulture))
              .Append('\n');
        }
    }

    private static string EscapeLabel(string value) =>
        value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n");
}
