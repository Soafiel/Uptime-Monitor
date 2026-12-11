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
| Mailpit (podgląd maili) | http://localhost:8025 |

## Architektura

- `Monitor.Checker`: scheduler, sprawdzenia HTTP, backoff, zapis do TimescaleDB, publikacja `check.completed` na NATS
- `Monitor.StateEngine`: subskrybuje `check.completed`, trzyma stan UP/DOWN każdego monitora (progi konfigurowalne), publikuje `monitor.down` i `monitor.recovered`, zapisuje stan i zdarzenia w bazie
- `Monitor.Notifier`: subskrybuje `monitor.down` i `monitor.recovered`, wysyła powiadomienia na Discord, Slack i email (retry z backoffem, deduplikacja)
- `Monitor.Api`: minimalne API tylko do odczytu dla frontendu
- `frontend`: React + Vite + Recharts, serwowany przez nginx z proxy `/api`
- `Monitor.Contracts`: wspólne zdarzenia

## Progi stanu

W `docker-compose.yml`, usługa `state-engine`:

| Zmienna | Znaczenie | Domyślnie |
|---|---|---|
| `State__FailureThreshold` | ile kolejnych nieudanych sprawdzeń (po retry) daje DOWN | 2 |
| `State__RecoveryThreshold` | ile kolejnych udanych daje powrót do UP | 2 |

## Grafana

Dashboard `Uptime Monitor` ładuje się automatycznie z `grafana/provisioning/dashboards/json/uptime-monitor.json` i jest ustawiony jako strona startowa. Zawiera statusy, czas odpowiedzi, uptime, oś dostępności, rozbicie DNS/TCP/TTFB, daty wygaśnięcia SSL oraz tabelę incydentów. Zmiany zrobione w UI są tymczasowe: żeby je zachować, wyeksportuj JSON (Share, Export) i nadpisz plik w repozytorium.

## Testy

```bash
dotnet test UptimeMonitor.sln --filter "Category!=Integration"
dotnet test UptimeMonitor.sln --filter "Category=Integration"
```

