using System.Net;
using System.Net.Sockets;
using Monitor.Checker;
using Monitor.Tests.Support;
using Xunit;

namespace Monitor.Tests;

public class HttpCheckerTests
{
    private readonly HttpChecker checker = new(allowPrivateTargets: true);

    private static MonitorDefinition Def(string url, int timeoutSeconds = 5, int expectedStatus = 200) =>
        new() { Name = "test", Url = url, TimeoutSeconds = timeoutSeconds, ExpectedStatus = expectedStatus };

    private static int UnusedPort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    [Fact]
    public async Task Check_ReturnsSuccessAndTimings_ForExpectedStatus()
    {
        await using var server = await LocalHttpServer.StartAsync();

        var result = await checker.CheckAsync(Def(server.Url + "/ok"), 1, CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal(200, result.StatusCode);
        Assert.Null(result.Error);
        Assert.NotNull(result.DnsMs);
        Assert.NotNull(result.ConnectMs);
        Assert.NotNull(result.TtfbMs);
        Assert.NotNull(result.TotalMs);
        Assert.True(result.TotalMs >= result.TtfbMs);
        Assert.Null(result.SslExpiresAt);
    }

    [Fact]
    public async Task Check_Fails_WhenStatusDiffersFromExpected()
    {
        await using var server = await LocalHttpServer.StartAsync();

        var result = await checker.CheckAsync(Def(server.Url + "/error"), 1, CancellationToken.None);

        Assert.False(result.Success);
        Assert.Equal(500, result.StatusCode);
        Assert.Contains("Unexpected status 500", result.Error);
    }

    [Fact]
    public async Task Check_Succeeds_WhenNonDefaultStatusIsExpected()
    {
        await using var server = await LocalHttpServer.StartAsync();

        var result = await checker.CheckAsync(Def(server.Url + "/missing", expectedStatus: 404), 1, CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal(404, result.StatusCode);
    }

    [Fact]
    public async Task Check_ReportsTimeout_WhenServerIsTooSlow()
    {
        await using var server = await LocalHttpServer.StartAsync();

        var result = await checker.CheckAsync(Def(server.Url + "/slow", timeoutSeconds: 1), 1, CancellationToken.None);

        Assert.False(result.Success);
        Assert.Equal("Timeout", result.Error);
        Assert.Null(result.StatusCode);
    }

    [Fact]
    public async Task Check_Fails_WhenConnectionIsRefused()
    {
        var result = await checker.CheckAsync(Def($"http://127.0.0.1:{UnusedPort()}/"), 1, CancellationToken.None);

        Assert.False(result.Success);
        Assert.False(string.IsNullOrWhiteSpace(result.Error));
    }

    [Fact]
    public async Task Check_CarriesAttemptNumberAndMonitorName()
    {
        await using var server = await LocalHttpServer.StartAsync();

        var result = await checker.CheckAsync(Def(server.Url + "/ok"), 3, CancellationToken.None);

        Assert.Equal(3, result.Attempts);
        Assert.Equal("test", result.Monitor);
    }

    [Fact]
    public async Task Check_PropagatesCancellation_WhenCallerCancels()
    {
        await using var server = await LocalHttpServer.StartAsync();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => checker.CheckAsync(Def(server.Url + "/ok"), 1, cts.Token));
    }

    [Fact]
    public async Task Check_BlocksPrivateTargets_ByDefault()
    {
        await using var server = await LocalHttpServer.StartAsync();
        var strict = new HttpChecker();

        var result = await strict.CheckAsync(Def(server.Url + "/ok"), 1, CancellationToken.None);

        Assert.False(result.Success);
        Assert.Contains("private", result.Error);
        Assert.Empty(server.Requests);
    }
}
