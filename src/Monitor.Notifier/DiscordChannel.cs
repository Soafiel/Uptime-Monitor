using System.Net.Http.Json;

namespace Monitor.Notifier;

public sealed class DiscordChannel(HttpClient http, string webhookUrl) : INotificationChannel
{
    public string Name => "Discord";

    public async Task SendAsync(Notification n, CancellationToken ct)
    {
        var payload = new
        {
            username = "Uptime Monitor",
            embeds = new[]
            {
                new
                {
                    title = MessageFormat.Title(n),
                    description = MessageFormat.Description(n),
                    url = n.Url,
                    color = MessageFormat.ColorValue(n),
                    timestamp = n.Timestamp.UtcDateTime.ToString("o"),
                    fields = MessageFormat.Fields(n)
                        .Select(f => new { name = f.Name, value = f.Value, inline = true })
                        .ToArray()
                }
            }
        };

        using var response = await http.PostAsJsonAsync(webhookUrl, payload, ct);
        await response.EnsureDeliveredAsync(ct);
    }
}
