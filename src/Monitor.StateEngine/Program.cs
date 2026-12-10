using Monitor.StateEngine;
using NATS.Client.Core;
using Npgsql;

var builder = Host.CreateApplicationBuilder(args);
var cfg = builder.Configuration;

var options = new StateOptions(
    Math.Max(1, cfg.GetValue("State:FailureThreshold", 2)),
    Math.Max(1, cfg.GetValue("State:RecoveryThreshold", 2)));

builder.Services.AddSingleton(options);
builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(cfg.GetConnectionString("Db")!));
builder.Services.AddSingleton(_ => new NatsConnection(new NatsOpts { Url = cfg["Nats:Url"]!, Name = "state-engine" }));
builder.Services.AddSingleton<StateStore>();
builder.Services.AddHostedService<StateEngineService>();

await builder.Build().RunAsync();
