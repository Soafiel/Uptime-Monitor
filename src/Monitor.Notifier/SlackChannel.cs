using System.Net.Http.Json;

namespace Monitor.Notifier;

public sealed class SlackChannel(HttpClient http, string webhookUrl) : INotificationChannel
{
    public string Name => "Slack";

    public async Task SendAsync(Notification n, CancellationToken ct)
    {
        var payload = new
        {
            attachments = new[]
            {
                new
                {
                    fallback = MessageFormat.Title(n),
                    color = MessageFormat.Color(n),
                    title = MessageFormat.Title(n),
                    title_link = n.Url,
                    text = MessageFormat.Description(n),
                    fields = MessageFormat.Fields(n)
                        .Select(f => new { title = f.Name, value = f.Value, @short = true })
                        .ToArray(),
                    ts = n.Timestamp.ToUnixTimeSeconds()
                }
            }
        };

        using var response = await http.PostAsJsonAsync(webhookUrl, payload, ct);
        await response.EnsureDeliveredAsync(ct);
    }
}
