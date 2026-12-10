using Monitor.Contracts;

namespace Monitor.Checker;

public static class RetryPolicy
{
    public static TimeSpan ComputeDelay(int attempt, TimeSpan baseDelay, Random? rng = null)
    {
        rng ??= Random.Shared;
        var exp = baseDelay.TotalMilliseconds * Math.Pow(2, attempt - 1);
        var half = exp / 2;
        return TimeSpan.FromMilliseconds(half + rng.NextDouble() * half);
    }

    public static async Task<CheckCompleted> ExecuteAsync(
        Func<int, Task<CheckCompleted>> operation,
        int maxAttempts,
        TimeSpan baseDelay,
        CancellationToken ct,
        Func<TimeSpan, CancellationToken, Task>? delay = null)
    {
        delay ??= (d, token) => Task.Delay(d, token);
        CheckCompleted? last = null;

        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            last = await operation(attempt);
            if (last.Success || attempt == maxAttempts) return last;
            await delay(ComputeDelay(attempt, baseDelay), ct);
        }
        return last!;
    }
}
