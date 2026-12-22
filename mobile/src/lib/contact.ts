import { formatTry } from './format';

const digits = (phone: string) => phone.replace(/[^\d+]/g, '');

export const telUrl = (phone: string) => `tel:${digits(phone)}`;

/** iOS `&body=`, Android `?body=` bekler. */
export function smsUrl(phone: string, body: string, os: 'ios' | 'android' | string): string {
  const sep = os === 'ios' ? '&' : '?';
  return `sms:${digits(phone)}${sep}body=${encodeURIComponent(body)}`;
}

export function overdueReminderText(course: string, number: number, amount: number, daysOverdue: number): string {
  return `Merhaba, ${course} kursunun ${number}. taksiti (${formatTry(amount)}) ${daysOverdue} gündür ödenmemiş görünüyor. Bilgilerinize sunarız.`;
}

/** Hatırlatma sonucunu kullanıcıya gösterilecek kısa Türkçe metne çevirir. */
export function reminderSummary(r: { sent: number; failed: number; skipped: number; error: string | null }): string {
  const parts: string[] = [];
  if (r.sent > 0) parts.push(`${r.sent} veliye WhatsApp mesajı gönderildi.`);
  if (r.failed > 0) parts.push(`${r.failed} mesaj gönderilemedi${r.error ? ` (${r.error})` : ''}.`);
  if (r.skipped > 0) parts.push(`${r.skipped} kişi atlandı (geçerli cep telefonu yok ya da zaten gönderilmiş).`);
  return parts.length ? parts.join(' ') : 'Gönderilecek kimse bulunamadı.';
}
