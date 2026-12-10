namespace Monitor.Notifier;

public interface INotificationChannel
{
    string Name { get; }

    Task SendAsync(Notification notification, CancellationToken ct);
}

public static class HttpResponseExtensions
{
    public static async Task EnsureDeliveredAsync(this HttpResponseMessage response, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode) return;

        var body = await response.Content.ReadAsStringAsync(ct);
        if (body.Length > 300) body = body[..300];
        throw new HttpRequestException($"HTTP {(int)response.StatusCode}: {body}");
    }
}
