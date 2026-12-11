using System.Text.Json;
using Monitor.Notifier;
using Monitor.Tests.Support;
using Xunit;

namespace Monitor.Tests;

public class NotificationChannelTests
{
    private static readonly Notification Down = new(
        NotificationKind.Down, "api", "https://example.com",
        new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero),
        "Unexpected status 500", null, 2, 500);

    [Fact]
    public async Task Discord_PostsEmbedWithRedColorAndFields()
    {
        await using var server = await LocalHttpServer.StartAsync();
        var channel = new DiscordChannel(new HttpClient(), server.Url + "/ok");

        await channel.SendAsync(Down, CancellationToken.None);

        var request = Assert.Single(server.Requests);
        Assert.Equal("POST", request.Method);

        using var doc = JsonDocument.Parse(request.Body);
        var embed = doc.RootElement.GetProperty("embeds")[0];
        Assert.Contains("api", embed.GetProperty("title").GetString());
        Assert.Equal("Unexpected status 500", embed.GetProperty("description").GetString());
        Assert.Equal(0xED4245, embed.GetProperty("color").GetInt32());

        var names = embed.GetProperty("fields").EnumerateArray()
            .Select(f => f.GetProperty("name").GetString())
            .ToList();
        Assert.Contains("Adres", names);
        Assert.Contains("Kod HTTP", names);
    }

    [Fact]
    public async Task Discord_Throws_WhenWebhookRejectsRequest()
    {
        await using var server = await LocalHttpServer.StartAsync();
        var channel = new DiscordChannel(new HttpClient(), server.Url + "/fail");

        var ex = await Assert.ThrowsAsync<HttpRequestException>(
            () => channel.SendAsync(Down, CancellationToken.None));

        Assert.Contains("400", ex.Message);
    }

    [Fact]
    public async Task Slack_PostsAttachmentWithColorLinkAndShortFields()
    {
        await using var server = await LocalHttpServer.StartAsync();
        var channel = new SlackChannel(new HttpClient(), server.Url + "/ok");

        await channel.SendAsync(Down, CancellationToken.None);

        var request = Assert.Single(server.Requests);
        using var doc = JsonDocument.Parse(request.Body);
        var attachment = doc.RootElement.GetProperty("attachments")[0];

        Assert.Equal("#ED4245", attachment.GetProperty("color").GetString());
        Assert.Equal("https://example.com", attachment.GetProperty("title_link").GetString());
        Assert.True(attachment.GetProperty("fields")[0].GetProperty("short").GetBoolean());
    }

    [Fact]
    public async Task Slack_Throws_WhenWebhookRejectsRequest()
    {
        await using var server = await LocalHttpServer.StartAsync();
        var channel = new SlackChannel(new HttpClient(), server.Url + "/fail");

        await Assert.ThrowsAsync<HttpRequestException>(
            () => channel.SendAsync(Down, CancellationToken.None));
    }

    [Fact]
    public async Task Discord_UsesGreenForRecovery()
    {
        await using var server = await LocalHttpServer.StartAsync();
        var channel = new DiscordChannel(new HttpClient(), server.Url + "/ok");
        var recovered = new Notification(
            NotificationKind.Recovered, "api", "https://example.com",
            Down.Timestamp, null, 185, null, null);

        await channel.SendAsync(recovered, CancellationToken.None);

        using var doc = JsonDocument.Parse(Assert.Single(server.Requests).Body);
        var embed = doc.RootElement.GetProperty("embeds")[0];
        Assert.Equal(0x57F287, embed.GetProperty("color").GetInt32());
        Assert.Contains("3 min 5 s", embed.GetProperty("description").GetString());
    }
}
