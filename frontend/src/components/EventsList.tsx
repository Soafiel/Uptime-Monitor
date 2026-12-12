import { fetchEvents } from '../api';
import { formatDuration } from '../format';
import { usePolling } from '../usePolling';

export default function EventsList() {
  const { data } = usePolling(fetchEvents, 10000, []);

  return (
    <section className="panel events">
      <div className="panel-head">
        <h2>Ostatnie zdarzenia</h2>
      </div>

      {!data && <div className="placeholder small">Ładowanie…</div>}
      {data && data.length === 0 && (
        <div className="placeholder small">Brak zdarzeń. Wszystko działa albo monitory dopiero ruszyły.</div>
      )}

      <ul className="event-list">
        {data?.map((e, i) => (
          <li key={`${e.time}-${e.monitor}-${i}`} className={`event ${e.type}`}>
            <span className="event-dot" />
            <div className="event-body">
              <div className="event-title">
                <strong>{e.monitor}</strong>
                {e.type === 'down' && ' przestał działać'}
                {e.type === 'recovered' && ` wrócił do działania po ${formatDuration(e.downtimeSeconds)}`}
                {e.type === 'ssl_expiring' && ' ma wygasający certyfikat SSL'}
              </div>
              <div className="event-meta">
                {e.detail ? `${e.detail} · ` : ''}
                {e.url}
              </div>
            </div>
            <time className="event-time">{new Date(e.time).toLocaleString('pl-PL')}</time>
          </li>
        ))}
      </ul>
    </section>
  );
}
