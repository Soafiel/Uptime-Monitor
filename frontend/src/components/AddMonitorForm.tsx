import { useState, type FormEvent } from 'react';
import { addMonitor } from '../api';

interface Props {
  onAdded: (name: string) => void;
}

const INTERVALS = [
  { label: 'co 30 s', seconds: 30 },
  { label: 'co 1 min', seconds: 60 },
  { label: 'co 5 min', seconds: 300 },
  { label: 'co 15 min', seconds: 900 }
];

export default function AddMonitorForm({ onAdded }: Props) {
  const [url, setUrl] = useState('');
  const [name, setName] = useState('');
  const [interval, setInterval] = useState(60);
  const [showName, setShowName] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const submit = async (e: FormEvent) => {
    e.preventDefault();
    if (!url.trim() || busy) return;
    setBusy(true);
    setError(null);
    try {
      const created = await addMonitor({
        url: url.trim(),
        name: name.trim() || undefined,
        intervalSeconds: interval
      });
      setUrl('');
      setName('');
      setShowName(false);
      onAdded(created.name);
    } catch (err) {
      setError((err as Error).message);
    } finally {
      setBusy(false);
    }
  };

  return (
    <form className="add-form" onSubmit={submit}>
      <div className="add-row">
        <input
          className="input grow"
          type="text"
          placeholder="Adres strony, np. https://moja-strona.pl"
          value={url}
          onChange={e => setUrl(e.target.value)}
          autoFocus
        />
        {showName && (
          <input
            className="input"
            type="text"
            placeholder="Nazwa (opcjonalnie)"
            value={name}
            onChange={e => setName(e.target.value)}
          />
        )}
        <select className="input" value={interval} onChange={e => setInterval(Number(e.target.value))}>
          {INTERVALS.map(i => (
            <option key={i.seconds} value={i.seconds}>
              {i.label}
            </option>
          ))}
        </select>
        <button className="btn primary" type="submit" disabled={busy || !url.trim()}>
          {busy ? 'Dodawanie…' : 'Dodaj'}
        </button>
      </div>
      <div className="add-meta">
        {!showName && (
          <button type="button" className="link-btn" onClick={() => setShowName(true)}>
            Ustaw własną nazwę
          </button>
        )}
        {error && <span className="form-error">{error}</span>}
      </div>
    </form>
  );
}
