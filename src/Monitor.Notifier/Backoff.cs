namespace Monitor.Notifier;

public static class Backoff
{
    public static TimeSpan Delay(int attempt, double baseSeconds = 1, Random? rng = null)
    {
        rng ??= Random.Shared;
        var exp = baseSeconds * 1000 * Math.Pow(2, attempt - 1);
        var half = exp / 2;
        return TimeSpan.FromMilliseconds(half + rng.NextDouble() * half);
    }
}
