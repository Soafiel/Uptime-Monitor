using Monitor.Checker;
using Xunit;

namespace Monitor.Tests;

public class MonitorConfigLoaderTests
{
    private static IReadOnlyList<MonitorDefinition> Load(string yaml)
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, yaml);
            return MonitorConfigLoader.Load(path);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Load_ParsesUnderscoredKeys()
    {
        var monitors = Load("""
            monitors:
              - name: a
                url: https://example.com
                interval_seconds: 45
                timeout_seconds: 7
                expected_status: 204
                max_attempts: 5
                retry_base_delay_seconds: 2
            """);

        var m = Assert.Single(monitors);
        Assert.Equal("a", m.Name);
        Assert.Equal(45, m.IntervalSeconds);
        Assert.Equal(7, m.TimeoutSeconds);
        Assert.Equal(204, m.ExpectedStatus);
        Assert.Equal(5, m.MaxAttempts);
        Assert.Equal(2, m.RetryBaseDelaySeconds);
    }

    [Fact]
    public void Load_AppliesDefaults()
    {
        var monitors = Load("""
            monitors:
              - name: b
                url: https://example.org
            """);

        var m = Assert.Single(monitors);
        Assert.Equal(30, m.IntervalSeconds);
        Assert.Equal(10, m.TimeoutSeconds);
        Assert.Equal(200, m.ExpectedStatus);
        Assert.Equal(3, m.MaxAttempts);
        Assert.Equal(1, m.RetryBaseDelaySeconds);
    }

    [Fact]
    public void Load_ClampsNonPositiveValues()
    {
        var monitors = Load("""
            monitors:
              - name: c
                url: https://example.org
                interval_seconds: 0
                max_attempts: 0
            """);

        var m = Assert.Single(monitors);
        Assert.Equal(1, m.IntervalSeconds);
        Assert.Equal(1, m.MaxAttempts);
    }

    [Fact]
    public void Load_Throws_ForInvalidUrl()
    {
        Assert.Throws<InvalidOperationException>(() => Load("""
            monitors:
              - name: bad
                url: not-a-url
            """));
    }

    [Fact]
    public void Load_Throws_ForMissingName()
    {
        Assert.Throws<InvalidOperationException>(() => Load("""
            monitors:
              - url: https://example.com
            """));
    }

    [Fact]
    public void Load_ReturnsEmptyList_ForEmptyFile()
    {
        Assert.Empty(Load("monitors: []"));
    }
}
