# Uptime Monitor

![CI](https://github.com/Soafiel/Uptime-Monitor/actions/workflows/ci.yml/badge.svg)
![License](https://img.shields.io/badge/license-MIT-green)

Własny system monitoringu w stylu Uptime Kuma: odpytuje adresy HTTP, mierzy czasy odpowiedzi, pilnuje certyfikatów SSL, zapisuje metryki w TimescaleDB i wysyła alerty na Discord, Slack i email. Całość startuje jedną komendą.

**Stack:** .NET 8, NATS, TimescaleDB, React + TypeScript, Grafana, Docker Compose, GitHub Actions.

| Dashboard | Alert na Discordzie |
|---|---|
| ![Dashboard](docs/screenshots/dashboard.png) | ![Discord](docs/screenshots/discord.png) |

## Funkcje

- Scheduler w tle z jitterem i **exponential backoff** przy nieudanych sprawdzeniach
- Pomiary HTTP: kod odpowiedzi, DNS, TCP, TTFB, czas całkowity
- Alerty o wygasających certyfikatach SSL (14, 7 i 3 dni)
- **Maszyna stanów UP/DOWN** z progami, żeby ograniczyć fałszywe alarmy
- **Architektura event-driven:** checker nic nie wie o powiadomieniach, wszystko idzie przez NATS
- Dashboard React z dodawaniem monitorów w locie, dashboard Grafany jako kod, endpoint `/metrics` (Prometheus)
- Opcjonalny klucz API i blokada adresów prywatnych (ochrona przed SSRF)

## Architektura

```mermaid
flowchart LR
    C["Checker"] -->|check.completed| N(["NATS"])
    C -->|pomiary| DB[("TimescaleDB")]
    N --> S["State Engine"]
    S -->|monitor.down / recovered / ssl.expiring| N
    S -->|stan i incydenty| DB
    N --> NT["Notifier"]
    NT --> D["Discord / Slack / Email"]
    DB --> API["API"] --> W["Dashboard React"]
    DB --> G["Grafana"]
```

## Szybki start

Potrzebny jest tylko Docker.

```bash
cp .env.example .env
docker compose up --build -d
```

| Usługa | Adres |
|---|---|
| Dashboard | http://localhost:8080 |
| Grafana (`admin` / hasło z `.env`) | http://localhost:3000 |
| Podgląd maili (Mailpit) | http://localhost:8025 |
| Metryki Prometheus | http://localhost:8080/metrics |

Zmiana danych bazy w `.env` po pierwszym uruchomieniu wymaga `docker compose down -v`.

## Konfiguracja

Najważniejsze zmienne w `.env`:

| Zmienna | Opis |
|---|---|
| `DISCORD_WEBHOOK_URL`, `SLACK_WEBHOOK_URL` | webhooki (puste = kanał wyłączony) |
| `ALERT_EMAIL_TO`, `SMTP_*` | email, domyślnie trafia do Mailpit |
| `API_KEY` | klucz wymagany do dodawania i usuwania monitorów |
| `ALLOW_PRIVATE_TARGETS` | `true` pozwala monitorować adresy z sieci prywatnej |

Progi stanu (`State__FailureThreshold`, `State__RecoveryThreshold`, `State__SslWarnDays`) ustawisz w `docker-compose.yml`. Monitory dodajesz w dashboardzie, a `config/monitors.yaml` to tylko dane startowe.

## Testy i CI

```bash
dotnet test UptimeMonitor.sln --filter "Category!=Integration"
dotnet test UptimeMonitor.sln --filter "Category=Integration"
```

Testy integracyjne uruchamiają TimescaleDB w Testcontainers, więc potrzebują Dockera. GitHub Actions odpala build, testy jednostkowe i integracyjne, typecheck frontendu oraz test end-to-end na całym `docker compose`.

## Decyzje projektowe

- **Dwie warstwy ochrony przed fałszywymi alarmami:** retry z backoffem w checkerze i progi w State Engine.
- **Trwały stan:** po restarcie w trakcie awarii nie poleci drugi alert, a nieudana publikacja zdarzenia jest ponawiana (co najmniej raz).
- **Izolowane kanały powiadomień:** awaria Slacka nie blokuje Discorda ani maila.
- **Zmiany bez restartu:** checker co 5 sekund synchronizuje listę monitorów z bazą.

## Ograniczenia

Zwykły NATS nie przechowuje wiadomości (docelowo JetStream), brak edycji istniejącego monitora, a uwierzytelnianie to jeden wspólny klucz API.

## Licencja

MIT
