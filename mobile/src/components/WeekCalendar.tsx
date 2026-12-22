import { useState } from 'react';
import { Alert, Pressable, StyleSheet, Text, View } from 'react-native';
import { useRouter } from 'expo-router';
import { useAuth } from '@/auth/AuthContext';
import type { LessonSession } from '@/api/types';
import { Async, Button, Card, Empty, ErrorBanner, Header, Pill, Screen } from '@/components/ui';
import { groupByDay } from '@/lib/calendar';
import { DAYS_SHORT, MONTHS, addDays, formatDayLong, formatDayMonth, formatTime, isSameDay, startOfWeek, toDateString, toLocalDateTimeString, weekDays } from '@/lib/dates';
import { reminderSummary } from '@/lib/contact';
import { describeError, useQuery } from '@/lib/useQuery';
import { colors } from '@/theme';

/** Haftalık takvim. Yönetici ve personel ders ekleyip iptal edebilir; veli ve öğrenci yalnızca görür. */
export function WeekCalendar({ canManage }: { canManage: boolean }) {
  const { api } = useAuth();
  const router = useRouter();
  const [selected, setSelected] = useState(() => new Date());
  const [actionError, setActionError] = useState<string | null>(null);
  const weekStart = startOfWeek(selected);
  const key = toDateString(weekStart);

  const q = useQuery(
    () => api.sessions(toLocalDateTimeString(weekStart), toLocalDateTimeString(addDays(weekStart, 7))),
    [key],
  );

  const settings = useQuery(async () => (canManage ? (await api.settings()).whatsAppNotificationsEnabled : false), [canManage]);
  const whatsApp = settings.data === true;
  const remind = (s: LessonSession) => {
    Alert.alert('Ders hatırlatması', `${s.courseName} · ${formatTime(s.startsAt)} dersi için kayıtlı öğrencilerin velilerine WhatsApp mesajı gönderilsin mi?`, [
      { text: 'Vazgeç', style: 'cancel' },
      {
        text: 'Gönder',
        onPress: async () => {
          try { setActionError(null); Alert.alert('WhatsApp', reminderSummary(await api.sendLessonReminder(s.id))); } catch (e) { setActionError(describeError(e)); }
        },
      },
    ]);
  };

  const cancel = (s: LessonSession) => {
    Alert.alert('Dersi iptal et', `${s.courseName} · ${formatTime(s.startsAt)} dersi iptal edilsin mi? Sınıf ve saat boşalır.`, [
      { text: 'Vazgeç', style: 'cancel' },
      {
        text: 'İptal et', style: 'destructive',
        onPress: async () => {
          try { setActionError(null); await api.cancelSession(s.id); await q.reload(); } catch (e) { setActionError(describeError(e)); }
        },
      },
    ]);
  };

  const days = weekDays(selected);
  const rangeLabel = `${days[0].getDate()} ${MONTHS[days[0].getMonth()]} – ${days[6].getDate()} ${MONTHS[days[6].getMonth()]}`;

  return (
    <Screen refreshing={q.refreshing} onRefresh={q.refresh}>
      <Header
        title="Takvim"
        right={canManage ? <Button small title="+ Ders ekle" onPress={() => router.push({ pathname: '/new-session', params: { date: toDateString(selected) } })} /> : undefined}
      />
      <View style={styles.weekNav}>
        <Pressable accessibilityLabel="Önceki hafta" accessibilityRole="button" style={styles.navBtn} onPress={() => setSelected(addDays(selected, -7))}><Text style={styles.navText}>‹</Text></Pressable>
        <Text style={styles.range}>{rangeLabel}</Text>
        <Pressable accessibilityLabel="Sonraki hafta" accessibilityRole="button" style={styles.navBtn} onPress={() => setSelected(addDays(selected, 7))}><Text style={styles.navText}>›</Text></Pressable>
      </View>
      <Async q={q}>
        {(sessions) => {
          const byDay = groupByDay(sessions);
          const list = byDay.get(toDateString(selected)) ?? [];
          return (
            <>
              <View style={styles.strip}>
                {days.map((d) => {
                  const on = isSameDay(d, selected);
                  const has = byDay.has(toDateString(d));
                  return (
                    <Pressable key={toDateString(d)} accessibilityRole="button" accessibilityLabel={formatDayLong(d)} accessibilityState={{ selected: on }}
                      onPress={() => setSelected(d)} style={[styles.day, on && styles.dayOn]}>
                      <Text style={[styles.dayName, on && { color: '#fff' }]}>{DAYS_SHORT[d.getDay()]}</Text>
                      <Text style={[styles.dayNum, on && { color: '#fff' }]}>{d.getDate()}</Text>
                      <View style={[styles.dot, { backgroundColor: has ? (on ? '#fff' : colors.accent) : 'transparent' }]} />
                    </Pressable>
                  );
                })}
              </View>
              {actionError ? <ErrorBanner message={actionError} /> : null}
              <Text style={styles.dayTitle}>{formatDayLong(selected)}</Text>
              {list.length === 0 ? <Empty>Bu gün için ders yok.</Empty> : list.map((s) => {
                const cancelled = s.status === 'Cancelled';
                return (
                  <Card key={s.id} style={cancelled ? { opacity: 0.6 } : undefined}>
                    <View style={styles.row}>
                      <Text style={styles.time}>{formatTime(s.startsAt)}</Text>
                      <View style={{ flex: 1, gap: 2 }}>
                        <Text style={[styles.course, cancelled && { textDecorationLine: 'line-through' }]}>{s.courseName}</Text>
                        <Text style={styles.meta}>{formatTime(s.startsAt)}–{formatTime(s.endsAt)} · {s.classroomName} · {s.instructorName}</Text>
                      </View>
                      {cancelled ? <Pill tone="bad" label="İptal" /> : s.makeUpForSessionId ? <Pill tone="info" label="Telafi" /> : null}
                    </View>
 {canManage && whatsApp && s.status === 'Planned' ? <Button small variant="secondary" title="Veliye hatırlat" onPress={() => remind(s)} /> : null}
 {canManage && cancelled && !sessions.some((x) => x.makeUpForSessionId === s.id && x.status !== 'Cancelled') ? (
                      <Button small variant="secondary" title="Telafi planla" onPress={() => router.push({ pathname: '/make-up', params: { sessionId: s.id, course: s.courseName, when: `${formatDayMonth(s.startsAt.slice(0, 10))} ${formatTime(s.startsAt)}` } })} />
                    ) : null}
                    {canManage && s.status === 'Planned' ? <Button small variant="danger" title="Dersi iptal et" onPress={() => cancel(s)} /> : null}
                  </Card>
                );
              })}
            </>
          );
        }}
      </Async>
    </Screen>
  );
}

const styles = StyleSheet.create({
  weekNav: { flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between' },
  navBtn: { width: 44, height: 44, borderRadius: 22, backgroundColor: '#fff', alignItems: 'center', justifyContent: 'center', borderWidth: 1, borderColor: colors.border },
  navText: { fontSize: 22, color: colors.text },
  range: { fontSize: 15, fontWeight: '600', color: colors.text },
  strip: { flexDirection: 'row', gap: 4, backgroundColor: '#fff', borderRadius: 14, padding: 6 },
  day: { flex: 1, alignItems: 'center', paddingVertical: 8, borderRadius: 10, gap: 2 },
  dayOn: { backgroundColor: colors.accent },
  dayName: { fontSize: 11, color: colors.muted },
  dayNum: { fontSize: 15, fontWeight: '700', color: colors.text },
  dot: { width: 5, height: 5, borderRadius: 3 },
  dayTitle: { fontSize: 16, fontWeight: '600', color: colors.text },
  row: { flexDirection: 'row', gap: 12, alignItems: 'center' },
  time: { width: 44, fontSize: 13, fontWeight: '600', color: colors.text },
  course: { fontSize: 14, fontWeight: '500', color: colors.text },
  meta: { fontSize: 12, color: colors.muted },
});
