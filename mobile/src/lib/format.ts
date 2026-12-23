import type { CampaignBrief, CampaignKind, CampaignStatus, PaymentMethod, PaymentRisk, Campaign } from '@/api/types';

/** 2400 → "₺2.400", 2833.33 → "₺2.833,33" */
export function formatTry(amount: number): string {
  const negative = amount < 0;
  const abs = Math.abs(amount);
  const hasKurus = Math.round(abs * 100) % 100 !== 0;
  const [intPart, frac] = abs.toFixed(hasKurus ? 2 : 0).split('.');
  const grouped = intPart.replace(/\B(?=(\d{3})+(?!\d))/g, '.');
  return `${negative ? '-' : ''}₺${grouped}${frac ? ',' + frac : ''}`;
}

type Discount = Pick<Campaign | CampaignBrief, 'discountType' | 'value'>;

/** "%15" ya da "₺500" */
export function formatDiscount(c: Discount): string {
  return c.discountType === 'Percentage' ? `%${c.value}` : formatTry(c.value);
}

export const RISK_LABEL: Record<PaymentRisk, string> = { High: 'Yüksek risk', Medium: 'Orta risk', Low: 'Düşük risk' };
export const METHOD_LABEL: Record<PaymentMethod, string> = {
  Cash: 'Nakit', CreditCard: 'Kart', BankTransfer: 'Havale', OnlineLink: 'Online link',
};
export const CAMPAIGN_STATUS_LABEL: Record<CampaignStatus, string> = {
  Active: 'Aktif', Planned: 'Planlandı', Ended: 'Bitti', Disabled: 'Kapalı', Exhausted: 'Hakkı doldu',
};
export const CAMPAIGN_KIND_LABEL: Record<CampaignKind, string> = {
  General: 'Genel', EarlyBird: 'Erken kayıt', Sibling: 'Kardeş', Referral: 'Arkadaşını getir', EmptySeat: 'Boş kontenjan',
};

export function initialOf(name: string): string {
  return name.trim().charAt(0).toLocaleUpperCase('tr-TR');
}

/** Virgüllü ya da noktalı girişi sayıya çevirir; geçersizse null. "1.250,50", "1.250" (bin iki yüz elli) ve "1250.5" kabul edilir. */
export function parseAmount(input: string): number | null {
  const s = input.trim().replace(/\s/g, '');
  if (!s) return null;
  const thousands = /^[1-9]\d{0,2}(\.\d{3})+$/.test(s); // virgülsüz binlik ayraç
  const normalized = s.includes(',') || thousands ? s.replace(/\./g, '').replace(',', '.') : s;
  if (!/^\d+(\.\d{1,2})?$/.test(normalized)) return null;
  const n = Number(normalized);
  return Number.isFinite(n) ? n : null;
}
