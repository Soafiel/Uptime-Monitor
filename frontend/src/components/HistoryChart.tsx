import {
  CartesianGrid,
  Legend,
  Line,
  LineChart,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis
} from 'recharts';
import { fetchHistory } from '../api';
import { formatMs, formatTick } from '../format';
import { usePolling } from '../usePolling';

interface Props {
  monitor: string;
  minutes: number;
}

export default function HistoryChart({ monitor, minutes }: Props) {
  const { data, error } = usePolling(() => fetchHistory(monitor, minutes), 15000, [monitor, minutes]);

  if (error) return <div className="placeholder">Błąd pobierania danych: {error}</div>;
  if (!data) return <div className="placeholder">Ładowanie…</div>;
  if (data.length === 0) return <div className="placeholder">Brak danych w wybranym zakresie</div>;

  return (
    <ResponsiveContainer width="100%" height={340}>
      <LineChart data={data} margin={{ top: 8, right: 16, bottom: 0, left: 0 }}>
        <CartesianGrid stroke="var(--grid)" strokeDasharray="3 3" />
        <XAxis
          dataKey="time"
          tickFormatter={(t: string) => formatTick(t, minutes)}
          stroke="var(--muted)"
          fontSize={12}
          minTickGap={48}
        />
        <YAxis
          stroke="var(--muted)"
          fontSize={12}
          width={64}
          tickFormatter={(v: number) => formatMs(v)}
        />
        <Tooltip
          contentStyle={{
            background: 'var(--panel)',
            border: '1px solid var(--border)',
            borderRadius: 8
          }}
          labelFormatter={(t: string) => new Date(t).toLocaleString('pl-PL')}
          formatter={(v: number) => formatMs(v)}
        />
        <Legend />
        <Line type="monotone" dataKey="totalMs" name="Całość" stroke="var(--accent)" dot={false} strokeWidth={2} />
        <Line type="monotone" dataKey="ttfbMs" name="TTFB" stroke="var(--accent-2)" dot={false} strokeWidth={1.5} />
        <Line type="monotone" dataKey="connectMs" name="TCP" stroke="var(--accent-3)" dot={false} strokeWidth={1.5} />
        <Line type="monotone" dataKey="dnsMs" name="DNS" stroke="var(--accent-4)" dot={false} strokeWidth={1.5} />
      </LineChart>
    </ResponsiveContainer>
  );
}
