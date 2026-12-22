import { ApiError, buildUrl, createClient } from '@/api/client';
import { createApi } from '@/api/endpoints';

function fakeFetch(status: number, body: unknown) {
  return jest.fn(async () => new Response(body === undefined ? '' : JSON.stringify(body), { status }));
}

describe('api client', () => {
  it('builds urls and skips empty query values', () => {
    expect(buildUrl('http://x:5000/', '/api/a', { from: '2026-12-07', to: undefined, q: '' })).toBe('http://x:5000/api/a?from=2026-12-07');
    expect(buildUrl('http://x', '/api/a', { n: 'a b' })).toBe('http://x/api/a?n=a%20b');
  });

  it('sends the bearer token and json body', async () => {
    const f = fakeFetch(200, { ok: true });
    const api = createApi(createClient({ baseUrl: 'http://x', getToken: () => 'tok', fetchImpl: f as unknown as typeof fetch }));
    await api.pay('inst-1', 100, 'Cash');
    const [url, init] = f.mock.calls[0] as unknown as [string, RequestInit];
    expect(url).toBe('http://x/api/installments/inst-1/payments');
    expect(init.method).toBe('POST');
    expect((init.headers as Record<string, string>).Authorization).toBe('Bearer tok');
    expect(JSON.parse(init.body as string)).toEqual({ amount: 100, method: 'Cash' });
  });

  it('turns error responses into ApiError with server message', async () => {
    const client = createClient({ baseUrl: 'http://x', getToken: () => null, fetchImpl: fakeFetch(409, { error: 'already_paid', message: 'Bu taksit zaten ödenmiş.' }) as unknown as typeof fetch });
    await expect(client.post('/api/x')).rejects.toMatchObject({ status: 409, code: 'already_paid', message: 'Bu taksit zaten ödenmiş.' });
  });

  it('keeps the response body so conflict details are available', async () => {
    const body = { error: 'schedule_conflict', message: 'dolu', conflicts: [], freeClassrooms: [] };
    const client = createClient({ baseUrl: 'http://x', getToken: () => null, fetchImpl: fakeFetch(409, body) as unknown as typeof fetch });
    const err = await client.post('/api/sessions', {}).catch((e) => e);
    expect(err).toBeInstanceOf(ApiError);
    expect((err as ApiError).body).toEqual(body);
  });

  it('calls onUnauthorized only when a token was sent', async () => {
    const onUnauthorized = jest.fn();
    const withToken = createClient({ baseUrl: 'http://x', getToken: () => 't', onUnauthorized, fetchImpl: fakeFetch(401, undefined) as unknown as typeof fetch });
    await withToken.get('/api/x').catch(() => undefined);
    expect(onUnauthorized).toHaveBeenCalledTimes(1);

    const login = createClient({ baseUrl: 'http://x', getToken: () => null, onUnauthorized, fetchImpl: fakeFetch(401, { error: 'invalid_credentials', message: 'E-posta veya şifre hatalı.' }) as unknown as typeof fetch });
    await expect(login.post('/api/auth/login', {})).rejects.toMatchObject({ code: 'invalid_credentials' });
    expect(onUnauthorized).toHaveBeenCalledTimes(1);
  });

  it('reports network failures in Turkish', async () => {
    const failing = jest.fn(async () => { throw new TypeError('Network request failed'); });
    const client = createClient({ baseUrl: 'http://x', getToken: () => null, fetchImpl: failing as unknown as typeof fetch });
    await expect(client.get('/api/x')).rejects.toMatchObject({ status: 0, code: 'network' });
  });
});
