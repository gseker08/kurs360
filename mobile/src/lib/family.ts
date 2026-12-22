import type { LessonSession, MyInstallment } from '@/api/types';
import { parseLocalDateTime } from './dates';

/** Şu andan sonra başlayacak ilk planlanmış ders. */
export function nextLesson(sessions: LessonSession[], now: Date): LessonSession | undefined {
  return [...sessions]
    .filter((s) => s.status === 'Planned' && parseLocalDateTime(s.startsAt) >= now)
    .sort((a, b) => a.startsAt.localeCompare(b.startsAt))[0];
}

export interface CoursePayment {
  key: string;
  studentName: string;
  courseName: string;
  total: number;
  paidCount: number;
  remaining: number;
  nextDue?: MyInstallment['installment'];
  overdueCount: number;
  installments: MyInstallment['installment'][];
}

/** Taksitleri öğrenci + kurs bazında özetler: kaç taksit ödendi, kalan tutar, sıradaki vade. */
export function summarizePayments(items: MyInstallment[]): CoursePayment[] {
  const groups = new Map<string, CoursePayment>();
  for (const it of items) {
    const key = `${it.studentId}|${it.courseName}`;
    const g = groups.get(key) ?? {
      key, studentName: it.studentName, courseName: it.courseName, total: it.installmentCount,
      paidCount: 0, remaining: 0, overdueCount: 0, installments: [],
    };
    g.installments.push(it.installment);
    if (it.installment.remaining <= 0) g.paidCount += 1;
    else {
      g.remaining += it.installment.remaining;
      if (it.installment.isOverdue) g.overdueCount += 1;
    }
    groups.set(key, g);
  }
  return [...groups.values()].map((g) => {
    const sorted = [...g.installments].sort((a, b) => a.dueDate.localeCompare(b.dueDate));
    return { ...g, installments: sorted, nextDue: sorted.find((i) => i.remaining > 0) };
  }).sort((a, b) => b.overdueCount - a.overdueCount || a.studentName.localeCompare(b.studentName, 'tr'));
}
