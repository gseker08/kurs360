import { nextLesson, summarizePayments } from '@/lib/family';
import type { Installment, LessonSession, MyInstallment } from '@/api/types';

const lesson = (id: string, startsAt: string, status: LessonSession['status'] = 'Planned'): LessonSession => ({
  id, courseId: 'c', courseName: 'Almanca', instructorId: 'i', instructorName: 'Elif', classroomId: 'r', classroomName: 'Sınıf 2',
  startsAt, endsAt: startsAt, status, makeUpForSessionId: null, hasMakeUp: false,
});

describe('nextLesson', () => {
  const now = new Date(2026, 11, 7, 12, 0);
  it('skips past and cancelled lessons and picks the earliest upcoming one', () => {
    const list = [lesson('past', '2026-12-07T09:30:00'), lesson('cancelled', '2026-12-07T14:00:00', 'Cancelled'), lesson('later', '2026-12-09T09:30:00'), lesson('soon', '2026-12-07T17:30:00')];
    expect(nextLesson(list, now)?.id).toBe('soon');
  });
  it('returns undefined when nothing is planned', () => {
    expect(nextLesson([lesson('past', '2026-12-01T09:30:00')], now)).toBeUndefined();
  });
});

const inst = (n: number, due: string, amount: number, paid: number, overdue = false): Installment => ({
  id: `i${n}`, enrollmentId: 'e', number: n, dueDate: due, amount, paidAmount: paid, remaining: amount - paid, isOverdue: overdue, daysOverdue: overdue ? 12 : 0,
});
const my = (student: string, course: string, installment: Installment, count = 3): MyInstallment => ({ studentId: student, studentName: student, courseName: course, installmentCount: count, installment });

describe('summarizePayments', () => {
  it('groups per student and course with paid count, remaining and next due', () => {
    const [g] = summarizePayments([
      my('Deniz', 'İngilizce', inst(3, '2027-01-07', 2400, 0)),
      my('Deniz', 'İngilizce', inst(1, '2026-11-07', 2400, 2400)),
      my('Deniz', 'İngilizce', inst(2, '2026-12-07', 2400, 0, true)),
    ]);
    expect(g.paidCount).toBe(1);
    expect(g.remaining).toBe(4800);
    expect(g.overdueCount).toBe(1);
    expect(g.nextDue?.number).toBe(2);
    expect(g.installments.map((i) => i.number)).toEqual([1, 2, 3]);
  });

  it('lists children with overdue payments first and has no nextDue when fully paid', () => {
    const groups = summarizePayments([
      my('Ada', 'Piyano', inst(1, '2026-11-07', 1000, 1000), 1),
      my('Can', 'Resim', inst(1, '2026-11-07', 1000, 0, true), 1),
    ]);
    expect(groups.map((g) => g.studentName)).toEqual(['Can', 'Ada']);
    expect(groups[1].nextDue).toBeUndefined();
  });
});
