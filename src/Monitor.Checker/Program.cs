using Monitor.Checker;
using Npgsql;

var builder = Host.CreateApplicationBuilder(args);
var cfg = builder.Configuration;

builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(cfg.GetConnectionString("Db")!));
builder.Services.AddSingleton<IResultStore, TimescaleResultStore>();
builder.Services.AddSingleton<MonitorRepository>();
builder.Services.AddSingleton<IEventPublisher>(sp =>
    new NatsEventPublisher(cfg["Nats:Url"]!, sp.GetRequiredService<ILogger<NatsEventPublisher>>()));
builder.Services.AddSingleton(new HttpChecker(cfg.GetValue("Checker:AllowPrivateTargets", false)));
builder.Services.AddHostedService<SchedulerService>();

await builder.Build().RunAsync();
