export class ApiError extends Error {
  constructor(
    public status: number,
    public code: string,
    message: string,
    public body?: unknown,
  ) {
    super(message);
    this.name = 'ApiError';
  }
}

export interface ClientOptions {
  baseUrl: string;
  getToken: () => string | null;
  /** Oturum artık kullanılamadığında çağrılır: 401 ya da kurum veli/öğrenci erişimini kapattığında. */
  onUnauthorized?: () => void;
  fetchImpl?: typeof fetch;
}

export type Query = Record<string, string | number | boolean | undefined | null>;

export function buildUrl(baseUrl: string, path: string, query?: Query): string {
  const url = baseUrl.replace(/\/+$/, '') + path;
  if (!query) return url;
  const parts = Object.entries(query)
    .filter(([, v]) => v !== undefined && v !== null && v !== '')
    .map(([k, v]) => `${encodeURIComponent(k)}=${encodeURIComponent(String(v))}`);
  return parts.length ? `${url}?${parts.join('&')}` : url;
}

export function createClient(opts: ClientOptions) {
  const doFetch = opts.fetchImpl ?? fetch;

  async function request<T>(method: string, path: string, init?: { query?: Query; body?: unknown }): Promise<T> {
    const headers: Record<string, string> = { Accept: 'application/json' };
    const token = opts.getToken();
    if (token) headers.Authorization = `Bearer ${token}`;
    if (init?.body !== undefined) headers['Content-Type'] = 'application/json';

    let res: Response;
    try {
      res = await doFetch(buildUrl(opts.baseUrl, path, init?.query), {
        method,
        headers,
        body: init?.body !== undefined ? JSON.stringify(init.body) : undefined,
      });
    } catch {
      throw new ApiError(0, 'network', 'Sunucuya ulaşılamadı. İnternet bağlantınızı kontrol edin.');
    }

    const text = await res.text();
    let json: unknown = undefined;
    if (text) {
      try { json = JSON.parse(text); } catch { /* JSON olmayan gövde */ }
    }

    if (!res.ok) {
      const b = (json ?? {}) as { error?: string; message?: string };
      // Şifre değişirken eski token'la yolda olan istek 401 alabilir; yeni oturumu düşürmesin.
      if (token && token === opts.getToken() && (res.status === 401 || b.error === 'parent_access_disabled')) opts.onUnauthorized?.();
      throw new ApiError(res.status, b.error ?? `http_${res.status}`, b.message ?? 'Beklenmeyen bir hata oluştu.', json);
    }
    return json as T;
  }

  return {
    get: <T>(path: string, query?: Query) => request<T>('GET', path, { query }),
    post: <T>(path: string, body?: unknown) => request<T>('POST', path, { body }),
    put: <T>(path: string, body?: unknown) => request<T>('PUT', path, { body }),
    del: (path: string) => request<void>('DELETE', path),
  };
}

export type ApiClient = ReturnType<typeof createClient>;
