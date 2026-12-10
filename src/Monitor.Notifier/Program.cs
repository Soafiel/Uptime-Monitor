using Monitor.Notifier;
using NATS.Client.Core;

var builder = Host.CreateApplicationBuilder(args);
var cfg = builder.Configuration;

var notifier = cfg.GetSection("Notifier").Get<NotifierOptions>() ?? new NotifierOptions();
var discord = cfg.GetSection("Discord").Get<WebhookOptions>() ?? new WebhookOptions();
var slack = cfg.GetSection("Slack").Get<WebhookOptions>() ?? new WebhookOptions();
var email = cfg.GetSection("Email").Get<EmailOptions>() ?? new EmailOptions();

builder.Services.AddSingleton(notifier);
builder.Services.AddSingleton(_ => new NatsConnection(new NatsOpts { Url = cfg["Nats:Url"]!, Name = "notifier" }));
builder.Services.AddSingleton(new HttpClient { Timeout = TimeSpan.FromSeconds(10) });
builder.Services.AddSingleton(new NotificationDeduplicator(TimeSpan.FromMinutes(Math.Max(0, notifier.DedupWindowMinutes))));

if (discord.Enabled)
    builder.Services.AddSingleton<INotificationChannel>(sp =>
        new DiscordChannel(sp.GetRequiredService<HttpClient>(), discord.WebhookUrl!));

if (slack.Enabled)
    builder.Services.AddSingleton<INotificationChannel>(sp =>
        new SlackChannel(sp.GetRequiredService<HttpClient>(), slack.WebhookUrl!));

if (email.Enabled)
    builder.Services.AddSingleton<INotificationChannel>(_ => new EmailChannel(email));

builder.Services.AddHostedService<NotifierService>();

await builder.Build().RunAsync();
