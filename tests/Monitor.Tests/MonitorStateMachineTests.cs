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

    private static CheckCompleted Ssl(int daysLeft, int secondsFromStart = 0)
    {
        var timestamp = Start.AddSeconds(secondsFromStart);
        return new("m", "https://example.com", timestamp, true, 200, null,
            null, null, null, 100, timestamp.AddDays(daysLeft), 1);
    }

    [Fact]
    public void Ssl_NoAlert_WhenFarFromExpiry()
    {
        var machine = new MonitorStateMachine();

        Assert.Null(machine.EvaluateSsl(Ssl(30), Options));
        Assert.Equal(0, machine.SslWarnLevel);
    }

    [Fact]
    public void Ssl_NoAlert_WhenCheckHasNoCertificate()
    {
        var machine = new MonitorStateMachine();

        Assert.Null(machine.EvaluateSsl(Check(true, 0), Options));
    }

    [Fact]
    public void Ssl_AlertsOnceWhenFirstThresholdIsCrossed()
    {
        var machine = new MonitorStateMachine();

        var first = machine.EvaluateSsl(Ssl(13), Options);
        var second = machine.EvaluateSsl(Ssl(12, 60), Options);

        Assert.NotNull(first);
        Assert.Equal(13, first!.DaysLeft);
        Assert.Equal(14, first.Threshold);
        Assert.Null(second);
    }

    [Fact]
    public void Ssl_AlertsAgainWhenNextThresholdIsCrossed()
    {
        var machine = new MonitorStateMachine();
        machine.EvaluateSsl(Ssl(13), Options);

        var alert = machine.EvaluateSsl(Ssl(6, 60), Options);

        Assert.NotNull(alert);
        Assert.Equal(7, alert!.Threshold);
    }

    [Fact]
    public void Ssl_JumpingStraightToLowestThreshold_AlertsOnce()
    {
        var machine = new MonitorStateMachine();

        var alert = machine.EvaluateSsl(Ssl(2), Options);

        Assert.NotNull(alert);
        Assert.Equal(3, alert!.Threshold);
        Assert.Null(machine.EvaluateSsl(Ssl(1, 60), Options));
    }

    [Fact]
    public void Ssl_RenewalResetsLevelAndAllowsNewAlerts()
    {
        var machine = new MonitorStateMachine();
        machine.EvaluateSsl(Ssl(13), Options);

        Assert.Null(machine.EvaluateSsl(Ssl(80, 60), Options));
        Assert.Equal(0, machine.SslWarnLevel);
        Assert.NotNull(machine.EvaluateSsl(Ssl(13, 120), Options));
    }

    [Fact]
    public void Ssl_ExpiredCertificate_AlertsWithNonPositiveDays()
    {
        var machine = new MonitorStateMachine();

        var alert = machine.EvaluateSsl(Ssl(-1), Options);

        Assert.NotNull(alert);
        Assert.Equal(-1, alert!.DaysLeft);
    }

    [Fact]
    public void Ssl_CustomThresholdsAreRespected()
    {
        var machine = new MonitorStateMachine();
        var options = new StateOptions(SslWarnDays: new[] { 30 });

        Assert.NotNull(machine.EvaluateSsl(Ssl(29), options));
    }

    [Fact]
    public void Ssl_EmptyThresholdListDisablesAlerts()
    {
        var machine = new MonitorStateMachine();
        var options = new StateOptions(SslWarnDays: Array.Empty<int>());

        Assert.Null(machine.EvaluateSsl(Ssl(1), options));
    }

    [Fact]
    public void Snapshot_IncludesSslWarnLevel()
    {
        var machine = new MonitorStateMachine();
        machine.EvaluateSsl(Ssl(6), Options);

        var restored = MonitorStateMachine.FromSnapshot(machine.Snapshot());

        Assert.Equal(2, restored.SslWarnLevel);
        Assert.Null(restored.EvaluateSsl(Ssl(5, 60), Options));
    }
}
