import type { ConflictResponse, LessonSession } from '@/api/types';
import { toDateString, parseLocalDateTime, formatTime, formatDayMonth } from './dates';

/** Günlere (yyyy-MM-dd) göre gruplar; her gün saate göre sıralı. */
export function groupByDay(sessions: LessonSession[]): Map<string, LessonSession[]> {
  const map = new Map<string, LessonSession[]>();
  for (const s of [...sessions].sort((a, b) => a.startsAt.localeCompare(b.startsAt))) {
    const key = toDateString(parseLocalDateTime(s.startsAt));
    map.set(key, [...(map.get(key) ?? []), s]);
  }
  return map;
}

/** 409 yanıtını kullanıcıya gösterilecek satırlara çevirir. */
export function describeConflicts(res: ConflictResponse): string[] {
  return res.conflicts.map((c) => {
    const what = c.reason === 'Classroom' ? 'Sınıf dolu' : 'Eğitmen dolu';
    return `${formatDayMonth(c.startsAt.slice(0, 10))} ${formatTime(c.startsAt)}: ${what} (${c.conflictingCourseName})`;
  });
}

export function isConflictResponse(body: unknown): body is ConflictResponse {
  return typeof body === 'object' && body !== null && (body as { error?: string }).error === 'schedule_conflict';
}
