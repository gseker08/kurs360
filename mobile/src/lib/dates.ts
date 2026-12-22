import type { DayOfWeekName } from '@/api/types';

const pad = (n: number) => String(n).padStart(2, '0');

export const MONTHS = ['Ocak', 'Şubat', 'Mart', 'Nisan', 'Mayıs', 'Haziran', 'Temmuz', 'Ağustos', 'Eylül', 'Ekim', 'Kasım', 'Aralık'];
export const DAYS_LONG = ['Pazar', 'Pazartesi', 'Salı', 'Çarşamba', 'Perşembe', 'Cuma', 'Cumartesi'];
export const DAYS_SHORT = ['Paz', 'Pzt', 'Sal', 'Çar', 'Per', 'Cum', 'Cmt'];
const DAY_NAMES: DayOfWeekName[] = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'];

/** Yerel tarih → "yyyy-MM-dd" (API'nin DateOnly biçimi). */
export function toDateString(d: Date): string {
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
}

/** "yyyy-MM-dd" → yerel gün başlangıcı. `new Date("yyyy-MM-dd")` UTC sayıldığı için kullanılmaz. */
export function parseDateOnly(s: string): Date {
  const [y, m, d] = s.split('-').map(Number);
  return new Date(y, m - 1, d);
}

/** Sunucunun saat dilimsiz "yyyy-MM-ddTHH:mm:ss" değerini yerel saat olarak okur. */
export function parseLocalDateTime(s: string): Date {
  const [date, time = '00:00:00'] = s.split('T');
  const [y, m, d] = date.split('-').map(Number);
  const [hh, mm, ss = 0] = time.split(':').map(Number);
  return new Date(y, m - 1, d, hh, mm, Math.floor(ss));
}

export function toLocalDateTimeString(d: Date): string {
  return `${toDateString(d)}T${pad(d.getHours())}:${pad(d.getMinutes())}:${pad(d.getSeconds())}`;
}

export function addDays(d: Date, n: number): Date {
  return new Date(d.getFullYear(), d.getMonth(), d.getDate() + n);
}

/** Haftanın pazartesisi. */
export function startOfWeek(d: Date): Date {
  const offset = (d.getDay() + 6) % 7;
  return addDays(new Date(d.getFullYear(), d.getMonth(), d.getDate()), -offset);
}

export function weekDays(d: Date): Date[] {
  const start = startOfWeek(d);
  return Array.from({ length: 7 }, (_, i) => addDays(start, i));
}

export const isSameDay = (a: Date, b: Date) => toDateString(a) === toDateString(b);

export function formatTime(s: string): string {
  const d = parseLocalDateTime(s);
  return `${pad(d.getHours())}:${pad(d.getMinutes())}`;
}

/** "Pazartesi, 7 Aralık" */
export function formatDayLong(d: Date): string {
  return `${DAYS_LONG[d.getDay()]}, ${d.getDate()} ${MONTHS[d.getMonth()]}`;
}

/** "7 Aralık" */
export function formatDayMonth(dateOnly: string): string {
  const d = parseDateOnly(dateOnly);
  return `${d.getDate()} ${MONTHS[d.getMonth()]}`;
}

export function dayOfWeekName(d: Date): DayOfWeekName {
  return DAY_NAMES[d.getDay()];
}

/** Formdaki "yyyy-MM-dd" geçerli bir takvim günü mü? */
export function isValidDateInput(s: string): boolean {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(s)) return false;
  const d = parseDateOnly(s);
  return toDateString(d) === s;
}

/** "HH:mm" 24 saat. */
export function isValidTimeInput(s: string): boolean {
  const m = /^(\d{2}):(\d{2})$/.exec(s);
  return !!m && Number(m[1]) < 24 && Number(m[2]) < 60;
}

export function combineDateTime(date: string, time: string): string {
  return `${date}T${time}:00`;
}
