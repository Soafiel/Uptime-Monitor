import type { ApiConfig, HistoryPoint, MonitorEvent, MonitorSummary, NewMonitor } from './types';

const KEY_STORAGE = 'uptime-monitor-api-key';

export function getApiKey(): string {
  try {
    return localStorage.getItem(KEY_STORAGE) ?? '';
  } catch {
    return '';
  }
}

export function setApiKey(key: string): void {
  try {
    if (key) localStorage.setItem(KEY_STORAGE, key);
    else localStorage.removeItem(KEY_STORAGE);
  } catch { }
}

async function request(url: string, init?: RequestInit): Promise<Response> {
  const headers = new Headers(init?.headers);
  const key = getApiKey();
  if (key) headers.set('X-Api-Key', key);

  const res = await fetch(url, { ...init, headers });
  if (!res.ok) {
    let message = `HTTP ${res.status}`;
    try {
      const body = await res.json();
      if (body?.error) message = body.error;
    } catch { }
    throw new Error(message);
  }
  return res;
}

export async function fetchConfig(): Promise<ApiConfig> {
  const res = await request('/api/config');
  return res.json();
}

export async function fetchMonitors(): Promise<MonitorSummary[]> {
  const res = await request('/api/monitors');
  return res.json();
}

export async function fetchHistory(name: string, minutes: number): Promise<HistoryPoint[]> {
  const res = await request(`/api/monitors/${encodeURIComponent(name)}/history?minutes=${minutes}`);
  return res.json();
}

export async function addMonitor(monitor: NewMonitor): Promise<{ name: string }> {
  const res = await request('/api/monitors', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(monitor)
  });
  return res.json();
}

export async function deleteMonitor(name: string): Promise<void> {
  await request(`/api/monitors/${encodeURIComponent(name)}`, { method: 'DELETE' });
}

export async function fetchEvents(): Promise<MonitorEvent[]> {
  const res = await request('/api/events?limit=30');
  return res.json();
}
