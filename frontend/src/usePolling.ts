import { useCallback, useEffect, useState } from 'react';

export function usePolling<T>(load: () => Promise<T>, intervalMs: number, deps: unknown[]) {
  const [data, setData] = useState<T | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [tick, setTick] = useState(0);

  useEffect(() => {
    let active = true;

    const run = async () => {
      try {
        const result = await load();
        if (active) {
          setData(result);
          setError(null);
        }
      } catch (e) {
        if (active) setError((e as Error).message);
      }
    };

    run();
    const id = setInterval(run, intervalMs);
    return () => {
      active = false;
      clearInterval(id);
    };
  }, [...deps, tick]);

  const reload = useCallback(() => setTick(t => t + 1), []);

  return { data, error, reload };
}
