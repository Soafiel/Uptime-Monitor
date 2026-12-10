using Monitor.Checker;
using Monitor.Contracts;
using Xunit;

namespace Monitor.Tests;

public class RetryPolicyTests
{
    private static CheckCompleted Result(bool success, int attempt) =>
        new("m", "https://example.com", DateTimeOffset.UtcNow, success,
            success ? 200 : 500, success ? null : "boom", null, null, null, 10, null, attempt);

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void ComputeDelay_StaysWithinJitterBounds(int attempt)
    {
        var baseDelay = TimeSpan.FromSeconds(1);
        var expected = baseDelay.TotalMilliseconds * Math.Pow(2, attempt - 1);

        for (var i = 0; i < 200; i++)
        {
            var delay = RetryPolicy.ComputeDelay(attempt, baseDelay).TotalMilliseconds;
            Assert.InRange(delay, expected / 2, expected);
        }
    }

    [Fact]
    public async Task ExecuteAsync_StopsAfterFirstSuccess()
    {
        var delays = new List<TimeSpan>();
        var calls = 0;

        var result = await RetryPolicy.ExecuteAsync(
            attempt =>
            {
                calls++;
                return Task.FromResult(Result(attempt == 2, attempt));
            },
            maxAttempts: 5,
            baseDelay: TimeSpan.FromSeconds(1),
            ct: CancellationToken.None,
            delay: (d, _) =>
            {
                delays.Add(d);
                return Task.CompletedTask;
            });

        Assert.True(result.Success);
        Assert.Equal(2, calls);
        Assert.Single(delays);
    }

    [Fact]
    public async Task ExecuteAsync_ReturnsLastFailureAfterMaxAttempts()
    {
        var delays = new List<TimeSpan>();

        var result = await RetryPolicy.ExecuteAsync(
            attempt => Task.FromResult(Result(false, attempt)),
            maxAttempts: 3,
            baseDelay: TimeSpan.FromSeconds(1),
            ct: CancellationToken.None,
            delay: (d, _) =>
            {
                delays.Add(d);
                return Task.CompletedTask;
            });

        Assert.False(result.Success);
        Assert.Equal(3, result.Attempts);
        Assert.Equal(2, delays.Count);
        Assert.True(delays[1] > delays[0] / 2);
    }
}
