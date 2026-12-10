import type { MonitorSummary } from '../types';
import { formatMs, formatPercent, timeAgo } from '../format';

interface Props {
  monitor: MonitorSummary;
  active: boolean;
  onSelect: () => void;
  onDelete: () => void;
}

export default function MonitorCard({ monitor: m, active, onSelect, onDelete }: Props) {
  const pending = m.success === null;
  const state = pending ? 'pending' : m.success ? 'up' : 'down';
  const label = pending ? 'OCZEKUJE' : m.success ? 'UP' : 'DOWN';
  const sslWarn = m.sslDaysLeft !== null && m.sslDaysLeft < 14;

  return (
    <div
      role="button"
      tabIndex={0}
      className={`card ${state} ${active ? 'active' : ''}`}
      onClick={onSelect}
      onKeyDown={e => {
        if (e.key === 'Enter' || e.key === ' ') {
          e.preventDefault();
          onSelect();
        }
      }}
    >
      <div className="card-head">
        <span className="dot" />
        <span className="card-name">{m.monitor}</span>
        <span className="badge">{label}</span>
        <button
          className="icon-btn"
          title="Usuń monitor"
          aria-label={`Usuń monitor ${m.monitor}`}
          onClick={e => {
            e.stopPropagation();
            onDelete();
          }}
        >
          ×
        </button>
      </div>
      <div className="card-url">{m.url}</div>

      <div className="card-stats">
        <div>
          <span className="stat-label">Odpowiedź</span>
          <span className="stat-value">{formatMs(m.totalMs)}</span>
        </div>
        <div>
          <span className="stat-label">Uptime 24h</span>
          <span className="stat-value">{formatPercent(m.uptime)}</span>
        </div>
        <div>
          <span className="stat-label">SSL</span>
          <span className={`stat-value ${sslWarn ? 'warn' : ''}`}>
            {m.sslDaysLeft === null ? '–' : `${m.sslDaysLeft} dni`}
          </span>
        </div>
      </div>

      {m.success === false && m.error && <div className="card-error">{m.error}</div>}
      <div className="card-foot">
        {m.time ? `Ostatnie sprawdzenie: ${timeAgo(m.time)}` : 'Czekam na pierwsze sprawdzenie…'}
      </div>
    </div>
  );
}
