export interface MonitorSummary {
  monitor: string;
  url: string;
  intervalSeconds: number;
  time: string | null;
  success: boolean | null;
  statusCode: number | null;
  error: string | null;
  totalMs: number | null;
  sslDaysLeft: number | null;
  avgMs: number | null;
  uptime: number | null;
}

export interface HistoryPoint {
  time: string;
  totalMs: number | null;
  dnsMs: number | null;
  connectMs: number | null;
  ttfbMs: number | null;
  upRatio: number;
}

export interface Range {
  label: string;
  minutes: number;
}

export interface NewMonitor {
  url: string;
  name?: string;
  intervalSeconds: number;
}

export interface MonitorEvent {
  time: string;
  monitor: string;
  type: 'down' | 'recovered' | 'ssl_expiring';
  url: string;
  detail: string | null;
  downtimeSeconds: number | null;
}

export interface ApiConfig {
  authRequired: boolean;
}
