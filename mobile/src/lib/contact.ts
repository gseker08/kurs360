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
