namespace Monitor.Notifier;

public sealed class NotificationDeduplicator(TimeSpan window)
{
    private readonly Dictionary<string, (NotificationKind Kind, DateTimeOffset At)> last = new();

    public bool IsDuplicate(Notification n, DateTimeOffset now) =>
        n.Kind != NotificationKind.Test
        && last.TryGetValue(n.Monitor, out var entry)
        && entry.Kind == n.Kind
        && now - entry.At < window;

    public void MarkSent(Notification n, DateTimeOffset now)
    {
        if (n.Kind != NotificationKind.Test)
            last[n.Monitor] = (n.Kind, now);
    }
}
