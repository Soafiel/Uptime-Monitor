import type { HistoryPoint, MonitorEvent, MonitorSummary, NewMonitor } from './types';

async function request(url: string, init?: RequestInit): Promise<Response> {
  const res = await fetch(url, init);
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
