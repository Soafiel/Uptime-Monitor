namespace Monitor.Notifier;

public sealed class NotificationDeduplicator(TimeSpan window)
{
    private readonly object gate = new();
    private readonly Dictionary<string, (NotificationKind Kind, DateTimeOffset At)> last = new();

    private static string Key(Notification n) =>
        n.Kind == NotificationKind.SslExpiring ? $"{n.Monitor}|ssl" : $"{n.Monitor}|state";

    public bool IsDuplicate(Notification n, DateTimeOffset now)
    {
        if (n.Kind == NotificationKind.Test) return false;

        lock (gate)
        {
            return last.TryGetValue(Key(n), out var entry)
                && entry.Kind == n.Kind
                && now - entry.At < window;
        }
    }

    public void MarkSent(Notification n, DateTimeOffset now)
    {
        if (n.Kind == NotificationKind.Test) return;

        lock (gate)
        {
            last[Key(n)] = (n.Kind, now);
        }
    }
}
