CREATE EXTENSION IF NOT EXISTS timescaledb;

CREATE TABLE IF NOT EXISTS check_results (
    time            timestamptz      NOT NULL,
    monitor         text             NOT NULL,
    url             text             NOT NULL,
    success         boolean          NOT NULL,
    status_code     int,
    error           text,
    dns_ms          double precision,
    connect_ms      double precision,
    ttfb_ms         double precision,
    total_ms        double precision,
    ssl_expires_at  timestamptz,
    ssl_days_left   int,
    attempts        int              NOT NULL DEFAULT 1
);

SELECT create_hypertable('check_results', 'time', if_not_exists => TRUE);
CREATE INDEX IF NOT EXISTS idx_check_results_monitor_time ON check_results (monitor, time DESC);

SELECT add_retention_policy('check_results', INTERVAL '30 days', if_not_exists => TRUE);

CREATE TABLE IF NOT EXISTS monitors (
    name                     text PRIMARY KEY,
    url                      text             NOT NULL,
    interval_seconds         int              NOT NULL DEFAULT 60,
    timeout_seconds          int              NOT NULL DEFAULT 10,
    expected_status          int              NOT NULL DEFAULT 200,
    max_attempts             int              NOT NULL DEFAULT 3,
    retry_base_delay_seconds double precision NOT NULL DEFAULT 1,
    created_at               timestamptz      NOT NULL DEFAULT now()
);

CREATE TABLE IF NOT EXISTS monitor_state (
    monitor               text PRIMARY KEY,
    status                text        NOT NULL,
    consecutive_failures  int         NOT NULL,
    consecutive_successes int         NOT NULL,
    failing_since         timestamptz,
    ssl_warn_level        int         NOT NULL DEFAULT 0,
    updated_at            timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE IF NOT EXISTS monitor_events (
    id               bigserial PRIMARY KEY,
    time             timestamptz NOT NULL,
    monitor          text        NOT NULL,
    type             text        NOT NULL,
    url              text        NOT NULL,
    detail           text,
    downtime_seconds double precision
);

CREATE INDEX IF NOT EXISTS idx_monitor_events_time ON monitor_events (time DESC);
