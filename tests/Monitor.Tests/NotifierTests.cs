using Monitor.Notifier;
using Xunit;

namespace Monitor.Tests;

public class NotifierTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static Notification Make(NotificationKind kind, string monitor = "m") =>
        new(kind, monitor, "https://example.com", Now, "boom", 90, 2, 500);

    [Fact]
    public void Deduplicator_SkipsSameKindInsideWindow()
    {
        var dedup = new NotificationDeduplicator(TimeSpan.FromMinutes(10));
        var down = Make(NotificationKind.Down);
        dedup.MarkSent(down, Now);

        Assert.True(dedup.IsDuplicate(down, Now.AddMinutes(2)));
    }

    [Fact]
    public void Deduplicator_AllowsSameKindAfterWindow()
    {
        var dedup = new NotificationDeduplicator(TimeSpan.FromMinutes(10));
        var down = Make(NotificationKind.Down);
        dedup.MarkSent(down, Now);

        Assert.False(dedup.IsDuplicate(down, Now.AddMinutes(11)));
    }

    [Fact]
    public void Deduplicator_AllowsDifferentKind()
    {
        var dedup = new NotificationDeduplicator(TimeSpan.FromMinutes(10));
        dedup.MarkSent(Make(NotificationKind.Down), Now);

        Assert.False(dedup.IsDuplicate(Make(NotificationKind.Recovered), Now.AddSeconds(30)));
    }

    [Fact]
    public void Deduplicator_TracksMonitorsIndependently()
    {
        var dedup = new NotificationDeduplicator(TimeSpan.FromMinutes(10));
        dedup.MarkSent(Make(NotificationKind.Down, "a"), Now);

        Assert.False(dedup.IsDuplicate(Make(NotificationKind.Down, "b"), Now.AddSeconds(5)));
    }

    [Fact]
    public void Deduplicator_NeverSuppressesTestMessages()
    {
        var dedup = new NotificationDeduplicator(TimeSpan.FromMinutes(10));
        var test = Make(NotificationKind.Test);
        dedup.MarkSent(test, Now);

        Assert.False(dedup.IsDuplicate(test, Now.AddSeconds(1)));
    }

    [Theory]
    [InlineData(45, "45 s")]
    [InlineData(192, "3 min 12 s")]
    [InlineData(7500, "2 h 5 min")]
    [InlineData(97200, "1 d 3 h")]
    public void Duration_IsFormattedHumanReadable(double seconds, string expected)
    {
        Assert.Equal(expected, MessageFormat.Duration(seconds));
    }

    [Fact]
    public void Title_ContainsMonitorNameAndState()
    {
        Assert.Contains("m", MessageFormat.Title(Make(NotificationKind.Down)));
        Assert.Contains("nie działa", MessageFormat.Title(Make(NotificationKind.Down)));
        Assert.Contains("ponownie", MessageFormat.Title(Make(NotificationKind.Recovered)));
    }

    [Fact]
    public void Fields_ForDownIncludeStatusAndFailures()
    {
        var fields = MessageFormat.Fields(Make(NotificationKind.Down));

        Assert.Contains(fields, f => f.Name == "Kod HTTP" && f.Value == "500");
        Assert.Contains(fields, f => f.Name == "Kolejne porażki" && f.Value == "2");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Backoff_StaysWithinJitterBounds(int attempt)
    {
        var expected = 1000 * Math.Pow(2, attempt - 1);

        for (var i = 0; i < 100; i++)
        {
            var delay = Backoff.Delay(attempt).TotalMilliseconds;
            Assert.InRange(delay, expected / 2, expected);
        }
    }

    private static Notification Ssl(int daysLeft) =>
        new(NotificationKind.SslExpiring, "m", "https://example.com", Now, null, null, null, null,
            daysLeft, Now.AddDays(daysLeft));

    [Fact]
    public void Deduplicator_TracksSslSeparatelyFromState()
    {
        var dedup = new NotificationDeduplicator(TimeSpan.FromMinutes(10));
        dedup.MarkSent(Make(NotificationKind.Down), Now);

        Assert.False(dedup.IsDuplicate(Ssl(7), Now.AddSeconds(5)));
    }

    [Fact]
    public void Deduplicator_SkipsRepeatedSslAlertInsideWindow()
    {
        var dedup = new NotificationDeduplicator(TimeSpan.FromMinutes(10));
        dedup.MarkSent(Ssl(7), Now);

        Assert.True(dedup.IsDuplicate(Ssl(7), Now.AddMinutes(1)));
    }

    [Fact]
    public void SslNotification_UsesOrangeAndMentionsDays()
    {
        var n = Ssl(7);

        Assert.Equal("#F0883E", MessageFormat.Color(n));
        Assert.Contains("certyfikat SSL", MessageFormat.Title(n));
        Assert.Contains("7 dni", MessageFormat.Description(n));
        Assert.Contains(MessageFormat.Fields(n), f => f.Name == "Dni do wygaśnięcia" && f.Value == "7");
    }

    [Fact]
    public void SslNotification_UsesSingularForOneDay()
    {
        Assert.Contains("1 dzień", MessageFormat.Description(Ssl(1)));
    }

    [Fact]
    public void SslNotification_ForExpiredCertificateSaysItExpired()
    {
        Assert.Contains("wygasł", MessageFormat.Title(Ssl(0)));
        Assert.Contains("wygasł", MessageFormat.Description(Ssl(-2)));
    }
}
