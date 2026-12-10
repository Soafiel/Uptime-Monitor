using Monitor.Contracts;

namespace Monitor.StateEngine;

public enum MonitorStatus
{
    Unknown,
    Up,
    Down
}

public sealed record StateOptions(int FailureThreshold = 2, int RecoveryThreshold = 2);

public sealed record StateTransition(MonitorStatus From, MonitorStatus To, DateTimeOffset Since);

public sealed record MonitorStateSnapshot(
    MonitorStatus Status,
    int ConsecutiveFailures,
    int ConsecutiveSuccesses,
    DateTimeOffset? FailingSince);

public sealed class MonitorStateMachine
{
    public MonitorStatus Status { get; private set; } = MonitorStatus.Unknown;
    public int ConsecutiveFailures { get; private set; }
    public int ConsecutiveSuccesses { get; private set; }
    public DateTimeOffset? FailingSince { get; private set; }

    public static MonitorStateMachine FromSnapshot(MonitorStateSnapshot snapshot)
    {
        var machine = new MonitorStateMachine();
        machine.Restore(snapshot);
        return machine;
    }

    public MonitorStateSnapshot Snapshot() =>
        new(Status, ConsecutiveFailures, ConsecutiveSuccesses, FailingSince);

    public void Restore(MonitorStateSnapshot snapshot)
    {
        Status = snapshot.Status;
        ConsecutiveFailures = snapshot.ConsecutiveFailures;
        ConsecutiveSuccesses = snapshot.ConsecutiveSuccesses;
        FailingSince = snapshot.FailingSince;
    }

    public StateTransition? Apply(CheckCompleted check, StateOptions options) =>
        check.Success ? OnSuccess(check, options) : OnFailure(check, options);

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
