# Mini Uptime Monitor (C# / .NET 8 + React)

Monitor HTTP + SSL z metrykami w TimescaleDB, szyną zdarzeń NATS, dashboardem React i Grafaną.

## Start

```bash
docker compose up --build
```

| Usługa | Adres |
|---|---|
| Dashboard React | http://localhost:8080 |
| Grafana | http://localhost:3000 |
| NATS monitoring | http://localhost:8222 |


## Architektura

- `Monitor.Checker`: scheduler, sprawdzenia HTTP, backoff, zapis do TimescaleDB, publikacja `check.completed` na NATS
- `Monitor.Api`: minimalne API tylko do odczytu dla frontendu
- `frontend`: React + Vite + Recharts, serwowany przez nginx z proxy `/api`
- `Monitor.Contracts`: wspólne zdarzenia

