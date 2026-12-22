import { useCallback, useEffect, useRef, useState } from 'react';
import { useFocusEffect } from 'expo-router';
import { ApiError } from '@/api/client';

export function describeError(e: unknown): string {
  if (e instanceof ApiError) return e.message;
  return 'Beklenmeyen bir hata oluştu.';
}

export interface QueryState<T> {
  data: T | undefined;
  error: string | null;
  loading: boolean;
  refreshing: boolean;
  reload: () => Promise<void>;
  refresh: () => Promise<void>;
}

/**
 * Ekran her odaklandığında ve `deps` değiştiğinde veriyi yükler. Eski isteklerin sonucu yeni
 * istek başladıysa yok sayılır.
 */
export function useQuery<T>(fn: () => Promise<T>, deps: unknown[]): QueryState<T> {
  const [data, setData] = useState<T | undefined>(undefined);
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);
  const [refreshing, setRefreshing] = useState(false);
  const seq = useRef(0);
  const fnRef = useRef(fn);
  fnRef.current = fn;

  const run = useCallback(async (mode: 'load' | 'refresh') => {
    const id = ++seq.current;
    if (mode === 'load') setLoading(true); else setRefreshing(true);
    try {
      const result = await fnRef.current();
      if (id !== seq.current) return;
      setData(result);
      setError(null);
    } catch (e) {
      if (id !== seq.current) return;
      setError(describeError(e));
    } finally {
      if (id === seq.current) { setLoading(false); setRefreshing(false); }
    }
  }, []);

  // eslint-disable-next-line react-hooks/exhaustive-deps
  useEffect(() => { void run('load'); }, deps);
  // Başka ekrandan dönüldüğünde sessizce yenile (yeni ders, tahsilat vb. görünsün).
  const first = useRef(true);
  useFocusEffect(useCallback(() => {
    if (first.current) { first.current = false; return; }
    void run('refresh');
  }, [run]));

  return {
    data, error, loading, refreshing,
    reload: () => run('load'),
    refresh: () => run('refresh'),
  };
}
