using System.Globalization;

namespace Monitor.Notifier;

public enum NotificationKind
{
    Down,
    Recovered,
    SslExpiring,
    Test
}

public sealed record Notification(
    NotificationKind Kind,
    string Monitor,
    string Url,
    DateTimeOffset Timestamp,
    string? Detail,
    double? DowntimeSeconds,
    int? ConsecutiveFailures,
    int? StatusCode,
    int? DaysLeft = null,
    DateTimeOffset? ExpiresAt = null);

public static class MessageFormat
{
    public static string Title(Notification n) => n.Kind switch
    {
        NotificationKind.Down => $"🔴 {n.Monitor} nie działa",
        NotificationKind.Recovered => $"🟢 {n.Monitor} działa ponownie",
        NotificationKind.SslExpiring when n.DaysLeft <= 0 => $"🟠 {n.Monitor}: certyfikat SSL wygasł",
        NotificationKind.SslExpiring => $"🟠 {n.Monitor}: certyfikat SSL wygasa",
        _ => "🔵 Test powiadomień"
    };

    public static string Description(Notification n) => n.Kind switch
    {
        NotificationKind.Down => string.IsNullOrWhiteSpace(n.Detail)
            ? "Monitor nie odpowiada poprawnie."
            : n.Detail!,
        NotificationKind.Recovered => $"Przestój trwał {Duration(n.DowntimeSeconds)}.",
        NotificationKind.SslExpiring when n.DaysLeft is null => "Certyfikat SSL zbliża się do wygaśnięcia.",
        NotificationKind.SslExpiring when n.DaysLeft <= 0 => "Certyfikat SSL wygasł. Odnów go jak najszybciej.",
        NotificationKind.SslExpiring => $"Certyfikat SSL wygasa za {DaysText(n.DaysLeft!.Value)}. Zaplanuj odnowienie.",
        _ => "Jeśli widzisz tę wiadomość, kanał powiadomień jest skonfigurowany poprawnie."
    };

    public static string Color(Notification n) => n.Kind switch
    {
        NotificationKind.Down => "#ED4245",
        NotificationKind.Recovered => "#57F287",
        NotificationKind.SslExpiring => "#F0883E",
        _ => "#5865F2"
    };

    public static int ColorValue(Notification n) =>
        int.Parse(Color(n)[1..], NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    public static IReadOnlyList<(string Name, string Value)> Fields(Notification n)
    {
        var fields = new List<(string Name, string Value)>
        {
            ("Adres", n.Url),
            ("Czas", n.Timestamp.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture))
        };

        if (n.StatusCode is { } code)
            fields.Add(("Kod HTTP", code.ToString(CultureInfo.InvariantCulture)));
        if (n.ConsecutiveFailures is { } failures)
            fields.Add(("Kolejne porażki", failures.ToString(CultureInfo.InvariantCulture)));
        if (n.DowntimeSeconds is { } downtime)
            fields.Add(("Czas przestoju", Duration(downtime)));
        if (n.DaysLeft is { } days)
            fields.Add(("Dni do wygaśnięcia", days.ToString(CultureInfo.InvariantCulture)));
        if (n.ExpiresAt is { } expires)
            fields.Add(("Wygasa", expires.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));

        return fields;
    }

    public static string DaysText(int days) => days == 1 ? "1 dzień" : $"{days} dni";

    public static string Duration(double? seconds)
    {
        if (seconds is null) return "nieznany czas";
        var s = (int)Math.Round(seconds.Value);
        if (s < 60) return $"{s} s";
        var m = s / 60;
        if (m < 60) return $"{m} min {s % 60} s";
        var h = m / 60;
        if (h < 24) return $"{h} h {m % 60} min";
        return $"{h / 24} d {h % 24} h";
    }
}
