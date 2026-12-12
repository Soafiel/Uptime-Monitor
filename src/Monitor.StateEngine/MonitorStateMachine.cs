using Monitor.Contracts;

namespace Monitor.StateEngine;

public enum MonitorStatus
{
    Unknown,
    Up,
    Down
}

public sealed record StateOptions(
    int FailureThreshold = 2,
    int RecoveryThreshold = 2,
    IReadOnlyList<int>? SslWarnDays = null)
{
    public IReadOnlyList<int> SslThresholds =>
        (SslWarnDays ?? new[] { 14, 7, 3 }).Distinct().OrderByDescending(d => d).ToList();
}

public sealed record StateTransition(MonitorStatus From, MonitorStatus To, DateTimeOffset Since);

public sealed record SslAlert(int DaysLeft, int Threshold, DateTimeOffset ExpiresAt);

public sealed record MonitorStateSnapshot(
    MonitorStatus Status,
    int ConsecutiveFailures,
    int ConsecutiveSuccesses,
    DateTimeOffset? FailingSince,
    int SslWarnLevel = 0);

public sealed class MonitorStateMachine
{
    public MonitorStatus Status { get; private set; } = MonitorStatus.Unknown;
    public int ConsecutiveFailures { get; private set; }
    public int ConsecutiveSuccesses { get; private set; }
    public DateTimeOffset? FailingSince { get; private set; }
    public int SslWarnLevel { get; private set; }

    public static MonitorStateMachine FromSnapshot(MonitorStateSnapshot snapshot)
    {
        var machine = new MonitorStateMachine();
        machine.Restore(snapshot);
        return machine;
    }

    public MonitorStateSnapshot Snapshot() =>
        new(Status, ConsecutiveFailures, ConsecutiveSuccesses, FailingSince, SslWarnLevel);

    public void Restore(MonitorStateSnapshot snapshot)
    {
        Status = snapshot.Status;
        ConsecutiveFailures = snapshot.ConsecutiveFailures;
        ConsecutiveSuccesses = snapshot.ConsecutiveSuccesses;
        FailingSince = snapshot.FailingSince;
        SslWarnLevel = snapshot.SslWarnLevel;
    }

    public StateTransition? Apply(CheckCompleted check, StateOptions options) =>
        check.Success ? OnSuccess(check, options) : OnFailure(check, options);

    public SslAlert? EvaluateSsl(CheckCompleted check, StateOptions options)
    {
        if (check.SslDaysLeft is not { } days || check.SslExpiresAt is not { } expiresAt)
            return null;

        var thresholds = options.SslThresholds;
        var level = thresholds.Count(t => days < t);
        var previous = SslWarnLevel;
        SslWarnLevel = level;

        return level > previous
            ? new SslAlert(days, thresholds[level - 1], expiresAt)
            : null;
    }

    private StateTransition? OnFailure(CheckCompleted check, StateOptions options)
    {
        ConsecutiveSuccesses = 0;
        ConsecutiveFailures++;
        FailingSince ??= check.Timestamp;

        if (Status == MonitorStatus.Down || ConsecutiveFailures < options.FailureThreshold)
            return null;

        var from = Status;
        Status = MonitorStatus.Down;
        return new StateTransition(from, MonitorStatus.Down, FailingSince.Value);
    }

    private StateTransition? OnSuccess(CheckCompleted check, StateOptions options)
    {
        if (Status == MonitorStatus.Down)
        {
            ConsecutiveSuccesses++;
            if (ConsecutiveSuccesses < options.RecoveryThreshold)
                return null;

            var since = FailingSince ?? check.Timestamp;
            Status = MonitorStatus.Up;
            ConsecutiveFailures = 0;
            ConsecutiveSuccesses = 0;
            FailingSince = null;
            return new StateTransition(MonitorStatus.Down, MonitorStatus.Up, since);
        }

        var from = Status;
        Status = MonitorStatus.Up;
        ConsecutiveFailures = 0;
        ConsecutiveSuccesses = 0;
        FailingSince = null;
        return from == MonitorStatus.Unknown
            ? new StateTransition(from, MonitorStatus.Up, check.Timestamp)
            : null;
    }
}
