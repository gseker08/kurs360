import { createClient } from '@/api/client';
import { buildCampaignRequest, type CampaignFormValues } from '@/lib/forms';
import { parseAmount } from '@/lib/format';

test.each([['1.000', 1000], ['1.250.000', 1250000], ['1.250,50', 1250.5], ['1250.5', 1250.5], ['12.50', 12.5], ['1.00', 1], ['0.500', null], ['1.00.000', null]])('parseAmount(%s)', (input, expected) => {
  expect(parseAmount(input)).toBe(expected);
});

test('tutar indiriminde "1.000" bin lira olarak kaydedilir', () => {
  const v: CampaignFormValues = { name: 'K', kind: 'General', discountType: 'FixedAmount', value: '1.000', startDate: '2026-12-23', endDate: '', maxUses: '', courseIds: [] };
  expect(buildCampaignRequest(v).request?.value).toBe(1000);
  expect(buildCampaignRequest({ ...v, discountType: 'Percentage', value: '12,5' }).request?.value).toBe(12.5);
});

test('kurum veli erişimini kapatınca oturum düşer, diğer 403 yanıtlarında düşmez', async () => {
  const onUnauthorized = jest.fn();
  let error = 'forbidden';
  const c = createClient({
    baseUrl: '', getToken: () => 't', onUnauthorized,
    fetchImpl: (async () => ({ ok: false, status: 403, text: async () => JSON.stringify({ error }) })) as unknown as typeof fetch,
  });
  await expect(c.get('/x')).rejects.toThrow();
  expect(onUnauthorized).not.toHaveBeenCalled();
  error = 'parent_access_disabled';
  await expect(c.get('/x')).rejects.toThrow();
  expect(onUnauthorized).toHaveBeenCalledTimes(1);
});
