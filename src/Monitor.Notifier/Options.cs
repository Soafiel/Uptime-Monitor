namespace Monitor.Notifier;

public sealed class NotifierOptions
{
    public int DedupWindowMinutes { get; set; } = 10;
    public bool SendTestOnStart { get; set; }
}

public sealed class WebhookOptions
{
    public string? WebhookUrl { get; set; }

    public bool Enabled => !string.IsNullOrWhiteSpace(WebhookUrl);
}

public sealed class EmailOptions
{
    public string? Host { get; set; }
    public int Port { get; set; } = 1025;
    public bool UseSsl { get; set; }
    public string? User { get; set; }
    public string? Password { get; set; }
    public string From { get; set; } = "monitor@uptime.local";
    public string? To { get; set; }

    public bool Enabled => !string.IsNullOrWhiteSpace(Host) && !string.IsNullOrWhiteSpace(To);
}
