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
- `Monitor.StateEngine`: subskrybuje `check.completed`, trzyma stan UP/DOWN każdego monitora (progi konfigurowalne), publikuje `monitor.down` i `monitor.recovered`, zapisuje stan i zdarzenia w bazie
- `Monitor.Api`: minimalne API tylko do odczytu dla frontendu
- `frontend`: React + Vite + Recharts, serwowany przez nginx z proxy `/api`
- `Monitor.Contracts`: wspólne zdarzenia


## Progi stanu

W `docker-compose.yml`, usługa `state-engine`:

| Zmienna | Znaczenie | Domyślnie |
|---|---|---|
| `State__FailureThreshold` | ile kolejnych nieudanych sprawdzeń (po retry) daje DOWN | 2 |
| `State__RecoveryThreshold` | ile kolejnych udanych daje powrót do UP | 2 |
