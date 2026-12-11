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

Monitory dodajesz i usuwasz bezpośrednio w dashboardzie. Plik `config/monitors.yaml` służy tylko jako dane początkowe, wczytywane, gdy tabela `monitors` jest pusta. Checker wykrywa zmiany co 5 sekund.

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

## Powiadomienia

Kanały włączają się same, gdy są skonfigurowane w `.env`:

| Zmienna | Opis |
|---|---|
| `DISCORD_WEBHOOK_URL` | webhook kanału Discord (Ustawienia kanału, Integracje, Webhooki) |
| `SLACK_WEBHOOK_URL` | Incoming Webhook ze Slacka |
| `ALERT_EMAIL_TO` | odbiorcy, rozdzieleni przecinkami |
| `SMTP_HOST`, `SMTP_PORT`, `SMTP_SSL`, `SMTP_USER`, `SMTP_PASSWORD` | serwer SMTP, domyślnie Mailpit w kontenerze |
| `NOTIFY_TEST_ON_START` | `true` wysyła wiadomość testową przy starcie notifiera |

Po zmianie `.env`: `docker compose up -d notifier`.

