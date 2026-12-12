using Monitor.Api;
using Xunit;

namespace Monitor.Tests;

public class PrometheusMetricsTests
{
    private static readonly DateTimeOffset Checked = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static MonitorSummary Up(string name) =>
        new(name, "https://example.com", 30, Checked, true, 200, null, 250.0, 40, 240.0, 99.5);

    private static MonitorSummary Down(string name) =>
        new(name, "https://example.com", 30, Checked, false, 500, "boom", 90.0, null, null, 0.0);

    private static MonitorSummary Pending(string name) =>
        new(name, "https://example.com", 30, null, null, null, null, null, null, null, null);

    [Fact]
    public void Render_ContainsGaugeValuesForHealthyMonitor()
    {
        var text = PrometheusMetrics.Render(new[] { Up("a") });

        Assert.Contains("uptime_monitor_up{monitor=\"a\"} 1\n", text);
        Assert.Contains("uptime_monitor_response_time_seconds{monitor=\"a\"} 0.25\n", text);
        Assert.Contains("uptime_monitor_http_status_code{monitor=\"a\"} 200\n", text);
        Assert.Contains("uptime_monitor_ssl_days_left{monitor=\"a\"} 40\n", text);
        Assert.Contains("uptime_monitor_uptime_ratio_24h{monitor=\"a\"} 0.995\n", text);
        Assert.Contains("uptime_monitor_last_check_timestamp_seconds{monitor=\"a\"} 1767268800\n", text);
        Assert.Contains("uptime_monitor_check_interval_seconds{monitor=\"a\"} 30\n", text);
    }

    [Fact]
    public void Render_ReportsZeroForFailedMonitor()
    {
        var text = PrometheusMetrics.Render(new[] { Down("b") });

        Assert.Contains("uptime_monitor_up{monitor=\"b\"} 0\n", text);
        Assert.DoesNotContain("uptime_monitor_ssl_days_left{monitor=\"b\"}", text);
    }

    [Fact]
    public void Render_SkipsMetricsForMonitorsThatWereNeverChecked()
    {
        var text = PrometheusMetrics.Render(new[] { Pending("p") });

        Assert.DoesNotContain("uptime_monitor_up{monitor=\"p\"}", text);
        Assert.Contains("uptime_monitor_check_interval_seconds{monitor=\"p\"} 30\n", text);
    }

    [Fact]
    public void Render_EscapesLabelValues()
    {
        var text = PrometheusMetrics.Render(new[] { Up("we\"ird\\name") });

        Assert.Contains("monitor=\"we\\\"ird\\\\name\"", text);
    }

    [Fact]
    public void Render_EmitsHelpAndTypeOncePerMetric()
    {
        var text = PrometheusMetrics.Render(new[] { Up("a"), Up("b") });

        var occurrences = text.Split("# TYPE uptime_monitor_up gauge").Length - 1;
        Assert.Equal(1, occurrences);
        Assert.Contains("# HELP uptime_monitor_up ", text);
    }

    [Fact]
    public void Render_EndsWithNewline()
    {
        Assert.EndsWith("\n", PrometheusMetrics.Render(new[] { Up("a") }));
    }
}
