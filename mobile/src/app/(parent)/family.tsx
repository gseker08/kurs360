import { Pressable, StyleSheet, Text, View } from 'react-native';
import { Ionicons } from '@expo/vector-icons';
import { useRouter } from 'expo-router';
import { useAuth } from '@/auth/AuthContext';
import { Async, Card, Empty, Header, Pill, Screen, SectionTitle } from '@/components/ui';
import { DAYS_LONG, addDays, formatDayLong, formatDayMonth, formatTime, parseLocalDateTime, toLocalDateTimeString } from '@/lib/dates';
import { formatDiscount, formatTry } from '@/lib/format';
import { nextLesson, summarizePayments } from '@/lib/family';
import { useQuery } from '@/lib/useQuery';
import { colors } from '@/theme';

export default function FamilyHome() {
  const { api, session, logout } = useAuth();
  const router = useRouter();
  const now = new Date();
  const q = useQuery(async () => {
    const from = new Date(now.getFullYear(), now.getMonth(), now.getDate());
    const [sessions, installments, campaigns] = await Promise.all([
      api.sessions(toLocalDateTimeString(from), toLocalDateTimeString(addDays(from, 14))),
      api.myInstallments(),
      api.myCampaigns(),
    ]);
    return { sessions, payments: summarizePayments(installments), campaigns };
  }, []);

  const next = (sessions: Parameters<typeof nextLesson>[0]) => nextLesson(sessions, new Date());
  const firstName = (session?.fullName ?? '').split(' ')[0];

  return (
    <Screen refreshing={q.refreshing} onRefresh={q.refresh}>
      <Header
        subtitle={formatDayLong(now)}
        title={`Merhaba, ${firstName}`}
        right={
          <View style={{ flexDirection: 'row', gap: 8 }}>
            <Pressable accessibilityRole="button" accessibilityLabel="Şifre değiştir" onPress={() => router.push('/change-password')} style={styles.iconBtn}>
              <Ionicons name="key-outline" size={20} color={colors.text} />
            </Pressable>
            <Pressable accessibilityRole="button" accessibilityLabel="Çıkış yap" onPress={() => { void logout(); }} style={styles.iconBtn}>
              <Ionicons name="log-out-outline" size={20} color={colors.text} />
            </Pressable>
          </View>
        }
      />
      <Async q={q}>
        {({ sessions, payments, campaigns }) => {
          const n = next(sessions);
          const upcoming = sessions.filter((s) => s.status === 'Planned' && s.id !== n?.id && parseLocalDateTime(s.startsAt) >= now).slice(0, 4);
          return (
            <>
              <Card tone="accent">
                <Text style={styles.kicker}>SIRADAKİ DERS</Text>
                {n ? (
                  <>
                    <Text style={styles.big}>{n.courseName}</Text>
                    <Text style={styles.meta}>{DAYS_LONG[parseLocalDateTime(n.startsAt).getDay()]} {formatTime(n.startsAt)} · {n.classroomName} · {n.instructorName}</Text>
                  </>
                ) : <Text style={styles.meta}>Önümüzdeki 14 günde planlı ders yok.</Text>}
              </Card>

              <SectionTitle>Ödeme durumu</SectionTitle>
              {payments.length === 0 ? <Empty>Kayıtlı kurs ya da taksit yok.</Empty> : payments.map((p) => (
                <Card key={p.key} tone={p.overdueCount > 0 ? 'warn' : undefined}>
                  <View style={styles.between}>
                    <View style={{ flex: 1, gap: 2 }}>
                      <Text style={styles.name}>{p.studentName}</Text>
                      <Text style={styles.meta}>{p.courseName} · {p.paidCount}/{p.total} taksit ödendi</Text>
                    </View>
                    <Text style={styles.amount}>{formatTry(p.remaining)}</Text>
                  </View>
                  <View style={styles.track}><View style={[styles.fill, { width: `${Math.round((p.paidCount / p.total) * 100)}%` }]} /></View>
                  {p.nextDue ? (
                    <Text style={[styles.meta, p.nextDue.isOverdue && { color: colors.danger, fontWeight: '600' }]}>
                      {p.nextDue.number}. taksit {formatTry(p.nextDue.remaining)} · {p.nextDue.isOverdue ? `${p.nextDue.daysOverdue} gün gecikti` : `vade ${formatDayMonth(p.nextDue.dueDate)}`}
                    </Text>
                  ) : <Pill tone="good" label="Borç yok" />}
                </Card>
              ))}
              {payments.some((p) => p.remaining > 0) ? <Text style={styles.meta}>Ödeme için kurumunuzla iletişime geçebilirsiniz.</Text> : null}

              {upcoming.length > 0 ? (
                <>
                  <SectionTitle action={<Pressable accessibilityRole="link" onPress={() => router.push('/family-calendar')}><Text style={styles.link}>Takvim</Text></Pressable>}>Sonraki dersler</SectionTitle>
                  <Card>
                    {upcoming.map((s) => (
                      <View key={s.id} style={styles.between}>
                        <Text style={styles.name}>{s.courseName}</Text>
                        <Text style={styles.meta}>{formatDayMonth(s.startsAt.slice(0, 10))} · {formatTime(s.startsAt)}</Text>
                      </View>
                    ))}
                  </Card>
                </>
              ) : null}

              {campaigns[0] ? (
                <Card tone="warn">
                  <Text style={[styles.kicker, { color: '#9A3412' }]}>SİZE ÖZEL KAMPANYA</Text>
                  <Text style={styles.name}>{campaigns[0].name} · {formatDiscount(campaigns[0])} indirim</Text>
                  {campaigns[0].endDate ? <Text style={styles.meta}>{formatDayMonth(campaigns[0].endDate)}'a kadar geçerli</Text> : null}
                </Card>
              ) : null}
            </>
          );
        }}
      </Async>
    </Screen>
  );
}

const styles = StyleSheet.create({
  iconBtn: { width: 44, height: 44, borderRadius: 22, backgroundColor: '#fff', borderWidth: 1, borderColor: colors.border, alignItems: 'center', justifyContent: 'center' },
  kicker: { fontSize: 12, fontWeight: '600', color: '#3730A3' },
  big: { fontSize: 18, fontWeight: '700', color: colors.text },
  name: { fontSize: 14, fontWeight: '500', color: colors.text },
  meta: { fontSize: 12, color: colors.muted },
  amount: { fontSize: 16, fontWeight: '700', color: colors.text },
  between: { flexDirection: 'row', justifyContent: 'space-between', alignItems: 'center', gap: 8 },
  track: { height: 8, borderRadius: 4, backgroundColor: colors.line },
  fill: { height: 8, borderRadius: 4, backgroundColor: '#0F766E' },
  link: { fontSize: 13, fontWeight: '500', color: colors.accent },
});
