using Monitor.Contracts;
using Monitor.StateEngine;
using Xunit;

namespace Monitor.Tests;

public class MonitorStateMachineTests
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly StateOptions Options = new(FailureThreshold: 2, RecoveryThreshold: 2);

    private static CheckCompleted Check(bool success, int secondsFromStart) =>
        new("m", "https://example.com", Start.AddSeconds(secondsFromStart), success,
            success ? 200 : 500, success ? null : "boom", null, null, null, 100, null, 1);

    [Fact]
    public void FirstSuccess_MovesFromUnknownToUp()
    {
        var machine = new MonitorStateMachine();

        var transition = machine.Apply(Check(true, 0), Options);

        Assert.NotNull(transition);
        Assert.Equal(MonitorStatus.Unknown, transition!.From);
        Assert.Equal(MonitorStatus.Up, transition.To);
        Assert.Equal(MonitorStatus.Up, machine.Status);
    }

    [Fact]
    public void SingleFailure_DoesNotTriggerDown()
    {
        var machine = new MonitorStateMachine();
        machine.Apply(Check(true, 0), Options);

        var transition = machine.Apply(Check(false, 30), Options);

        Assert.Null(transition);
        Assert.Equal(MonitorStatus.Up, machine.Status);
        Assert.Equal(1, machine.ConsecutiveFailures);
    }

    [Fact]
    public void ConsecutiveFailures_TriggerDownWithFirstFailureTime()
    {
        var machine = new MonitorStateMachine();
        machine.Apply(Check(true, 0), Options);
        machine.Apply(Check(false, 30), Options);

        var transition = machine.Apply(Check(false, 60), Options);

        Assert.NotNull(transition);
        Assert.Equal(MonitorStatus.Up, transition!.From);
        Assert.Equal(MonitorStatus.Down, transition.To);
        Assert.Equal(Start.AddSeconds(30), transition.Since);
        Assert.Equal(MonitorStatus.Down, machine.Status);
    }

    [Fact]
    public void SuccessBetweenFailures_ResetsFailureCounter()
    {
        var machine = new MonitorStateMachine();
        machine.Apply(Check(true, 0), Options);
        machine.Apply(Check(false, 30), Options);
        machine.Apply(Check(true, 60), Options);

        var transition = machine.Apply(Check(false, 90), Options);

        Assert.Null(transition);
        Assert.Equal(MonitorStatus.Up, machine.Status);
        Assert.Equal(1, machine.ConsecutiveFailures);
        Assert.Equal(Start.AddSeconds(90), machine.FailingSince);
    }

    [Fact]
    public void FailuresWhileDown_DoNotProduceDuplicateTransitions()
    {
        var machine = new MonitorStateMachine();
        machine.Apply(Check(false, 0), Options);
        machine.Apply(Check(false, 30), Options);

        var next = machine.Apply(Check(false, 60), Options);

        Assert.Null(next);
        Assert.Equal(MonitorStatus.Down, machine.Status);
    }

    [Fact]
    public void Recovery_RequiresConfiguredNumberOfSuccesses()
    {
        var machine = new MonitorStateMachine();
        machine.Apply(Check(false, 0), Options);
        machine.Apply(Check(false, 30), Options);

        var first = machine.Apply(Check(true, 60), Options);
        var second = machine.Apply(Check(true, 90), Options);

        Assert.Null(first);
        Assert.NotNull(second);
        Assert.Equal(MonitorStatus.Down, second!.From);
        Assert.Equal(MonitorStatus.Up, second.To);
        Assert.Equal(Start, second.Since);
        Assert.Equal(MonitorStatus.Up, machine.Status);
        Assert.Null(machine.FailingSince);
    }

    [Fact]
    public void FailureDuringRecovery_ResetsSuccessCounterAndStaysDown()
    {
        var machine = new MonitorStateMachine();
        machine.Apply(Check(false, 0), Options);
        machine.Apply(Check(false, 30), Options);
        machine.Apply(Check(true, 60), Options);
        machine.Apply(Check(false, 90), Options);

        var transition = machine.Apply(Check(true, 120), Options);

        Assert.Null(transition);
        Assert.Equal(MonitorStatus.Down, machine.Status);
        Assert.Equal(1, machine.ConsecutiveSuccesses);
    }

    [Fact]
    public void Snapshot_CanBeRestoredIntoNewMachine()
    {
        var machine = new MonitorStateMachine();
        machine.Apply(Check(false, 0), Options);
        machine.Apply(Check(false, 30), Options);

        var restored = MonitorStateMachine.FromSnapshot(machine.Snapshot());
        var next = restored.Apply(Check(false, 60), Options);

        Assert.Equal(MonitorStatus.Down, restored.Status);
        Assert.Null(next);
        Assert.Equal(Start, restored.FailingSince);
    }
}
