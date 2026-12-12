import { useState } from 'react';
import { deleteMonitor, fetchConfig, fetchMonitors } from './api';
import AddMonitorForm from './components/AddMonitorForm';
import ApiKeyButton from './components/ApiKeyButton';
import EventsList from './components/EventsList';
import HistoryChart from './components/HistoryChart';
import MonitorCard from './components/MonitorCard';
import type { Range } from './types';
import { usePolling } from './usePolling';

const RANGES: Range[] = [
  { label: '1 h', minutes: 60 },
  { label: '6 h', minutes: 360 },
  { label: '24 h', minutes: 1440 },
  { label: '7 dni', minutes: 10080 }
];

export default function App() {
  const { data: monitors, error, reload } = usePolling(fetchMonitors, 10000, []);
  const { data: config } = usePolling(fetchConfig, 60000, []);
  const [selected, setSelected] = useState<string | null>(null);
  const [range, setRange] = useState<Range>(RANGES[0]);
  const [actionError, setActionError] = useState<string | null>(null);

  const selectedExists = monitors?.some(m => m.monitor === selected) ?? false;
  const active = selectedExists ? selected : monitors?.[0]?.monitor ?? null;

  const upCount = monitors?.filter(m => m.success === true).length ?? 0;
  const downCount = monitors?.filter(m => m.success === false).length ?? 0;
  const pendingCount = monitors?.filter(m => m.success === null).length ?? 0;

  const handleAdded = (name: string) => {
    setSelected(name);
    setActionError(null);
    reload();
  };

  const handleDelete = async (name: string) => {
    if (!window.confirm(`Usunąć monitor „${name}” razem z historią pomiarów?`)) return;
    try {
      await deleteMonitor(name);
      if (selected === name) setSelected(null);
      setActionError(null);
      reload();
    } catch (e) {
      setActionError((e as Error).message);
    }
  };

  return (
    <div className="app">
      <header className="topbar">
        <h1>Uptime Monitor</h1>
        <div className="summary">
          {config?.authRequired && <ApiKeyButton />}
        </div>
        {monitors && (
          <div className="summary">
            <span className="pill up">{upCount} działa</span>
            <span className={`pill ${downCount > 0 ? 'down' : 'muted'}`}>{downCount} nie działa</span>
            {pendingCount > 0 && <span className="pill muted">{pendingCount} oczekuje</span>}
          </div>
        )}
      </header>

      <AddMonitorForm onAdded={handleAdded} />

      {error && <div className="banner">Brak połączenia z API: {error}</div>}
      {actionError && <div className="banner">{actionError}</div>}
      {!monitors && !error && <div className="placeholder">Ładowanie…</div>}
      {monitors && monitors.length === 0 && (
        <div className="placeholder">Nie ma jeszcze żadnych monitorów. Dodaj pierwszy adres powyżej.</div>
      )}

      <section className="grid">
        {monitors?.map(m => (
          <MonitorCard
            key={m.monitor}
            monitor={m}
            active={m.monitor === active}
            onSelect={() => setSelected(m.monitor)}
            onDelete={() => handleDelete(m.monitor)}
          />
        ))}
      </section>

      {active && (
        <section className="panel">
          <div className="panel-head">
            <h2>{active}</h2>
            <div className="ranges">
              {RANGES.map(r => (
                <button
                  key={r.minutes}
                  className={r.minutes === range.minutes ? 'range active' : 'range'}
                  onClick={() => setRange(r)}
                >
                  {r.label}
                </button>
              ))}
            </div>
          </div>
          <HistoryChart key={`${active}-${range.minutes}`} monitor={active} minutes={range.minutes} />
        </section>
      )}

      <EventsList />
    </div>
  );
}
