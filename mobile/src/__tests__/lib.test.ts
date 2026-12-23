import { addDays, combineDateTime, formatTime, isValidDateInput, isValidTimeInput, parseDateOnly, parseLocalDateTime, startOfWeek, toDateString, toLocalDateTimeString, weekDays, formatDayLong, dayOfWeekName } from '@/lib/dates';
import { formatTry, formatDiscount, parseAmount, initialOf } from '@/lib/format';
import { describeConflicts, groupByDay, isConflictResponse } from '@/lib/calendar';
import type { ConflictResponse, LessonSession } from '@/api/types';

describe('dates', () => {
  it('reads DateOnly as local day, not UTC', () => {
    const d = parseDateOnly('2026-12-07');
    expect([d.getFullYear(), d.getMonth(), d.getDate()]).toEqual([2026, 11, 7]);
    expect(toDateString(d)).toBe('2026-12-07');
  });

  it('round-trips the server wall-clock time without timezone shifts', () => {
    const d = parseLocalDateTime('2026-12-07T09:30:00');
    expect([d.getHours(), d.getMinutes()]).toEqual([9, 30]);
    expect(toLocalDateTimeString(d)).toBe('2026-12-07T09:30:00');
    expect(formatTime('2026-12-07T17:05:00')).toBe('17:05');
  });

  it('starts the week on Monday, including Sundays', () => {
    expect(toDateString(startOfWeek(parseDateOnly('2026-12-07')))).toBe('2026-12-07'); // pazartesi
    expect(toDateString(startOfWeek(parseDateOnly('2026-12-13')))).toBe('2026-12-07'); // pazar
    expect(weekDays(parseDateOnly('2026-12-10')).map((d) => d.getDate())).toEqual([7, 8, 9, 10, 11, 12, 13]);
  });

  it('adds days across month ends and names weekdays', () => {
    expect(toDateString(addDays(parseDateOnly('2026-12-30'), 3))).toBe('2027-01-02');
    expect(formatDayLong(parseDateOnly('2026-12-07'))).toBe('Pazartesi, 7 Aralık');
    expect(dayOfWeekName(parseDateOnly('2026-12-07'))).toBe('Monday');
  });

  it('validates form inputs', () => {
    expect(isValidDateInput('2026-12-07')).toBe(true);
    expect(isValidDateInput('2026-02-30')).toBe(false);
    expect(isValidDateInput('7.12.2026')).toBe(false);
    expect(isValidTimeInput('09:30')).toBe(true);
    expect(isValidTimeInput('24:00')).toBe(false);
    expect(isValidTimeInput('9:30')).toBe(false);
    expect(combineDateTime('2026-12-07', '09:30')).toBe('2026-12-07T09:30:00');
  });
});

describe('format', () => {
  it('formats Turkish lira', () => {
    expect(formatTry(2400)).toBe('₺2.400');
    expect(formatTry(2833.33)).toBe('₺2.833,33');
    expect(formatTry(1234567)).toBe('₺1.234.567');
    expect(formatTry(0)).toBe('₺0');
    expect(formatTry(-50)).toBe('-₺50');
  });

  it('formats discounts', () => {
    expect(formatDiscount({ discountType: 'Percentage', value: 15 })).toBe('%15');
    expect(formatDiscount({ discountType: 'FixedAmount', value: 500 })).toBe('₺500');
  });

  it('parses amounts typed with comma or dot', () => {
    expect(parseAmount('2400')).toBe(2400);
    expect(parseAmount('1.250,50')).toBe(1250.5);
    expect(parseAmount('1250.5')).toBe(1250.5);
    expect(parseAmount('')).toBeNull();
    expect(parseAmount('abc')).toBeNull();
    expect(parseAmount('12,345')).toBeNull();
  });

  it('uppercases Turkish initials', () => {
    expect(initialOf('ilker')).toBe('İ');
    expect(initialOf(' ece')).toBe('E');
  });
});

describe('calendar', () => {
  const s = (id: string, startsAt: string): LessonSession => ({
    id, courseId: 'c', courseName: 'Almanca A1', instructorId: 'i', instructorName: 'Elif', classroomId: 'r', classroomName: 'Sınıf 2',
    startsAt, endsAt: startsAt, status: 'Planned', makeUpForSessionId: null, hasMakeUp: false,
  });

  it('groups sessions per day, sorted by time', () => {
    const groups = groupByDay([s('c', '2026-12-08T10:00:00'), s('b', '2026-12-07T14:00:00'), s('a', '2026-12-07T09:30:00')]);
    expect([...groups.keys()]).toEqual(['2026-12-07', '2026-12-08']);
    expect(groups.get('2026-12-07')!.map((x) => x.id)).toEqual(['a', 'b']);
  });

  it('describes a schedule conflict response', () => {
    const body: ConflictResponse = {
      error: 'schedule_conflict', message: 'dolu',
      conflicts: [{ startsAt: '2026-12-07T16:00:00', endsAt: '2026-12-07T17:30:00', reason: 'Classroom', conflictingSessionId: 'x', conflictingCourseName: 'Resim atölyesi' }],
      freeClassrooms: [{ id: 'r3', name: 'Sınıf 3', capacity: 12 }],
    };
    expect(isConflictResponse(body)).toBe(true);
    expect(isConflictResponse({ error: 'other' })).toBe(false);
    expect(describeConflicts(body)).toEqual(['7 Aralık 16:00: Sınıf dolu (Resim atölyesi)']);
  });
});
