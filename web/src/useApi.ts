import { useCallback, useEffect, useState } from "react";
import { api } from "./api";

// Loads one API resource. The Worker updates some records a moment after the API,
// so refreshEveryMs keeps the data current while the screen is open.
export function useApi<T>(path: string, refreshEveryMs?: number) {
  const [data, setData] = useState<T | null>(null);
  const [error, setError] = useState<string | null>(null);

  const reload = useCallback(async () => {
    try {
      setData(await api<T>("GET", path));
      setError(null);
    } catch (e) {
      setError((e as Error).message);
    }
  }, [path]);

  useEffect(() => {
    reload();
    if (!refreshEveryMs) return;

    const timer = setInterval(reload, refreshEveryMs);
    return () => clearInterval(timer);
  }, [reload, refreshEveryMs]);

  return { data, error, reload };
}
