import { Linking, Platform, Pressable, StyleSheet, Text, View } from 'react-native';
import { Ionicons } from '@expo/vector-icons';
import { useRouter } from 'expo-router';
import { useAuth } from '@/auth/AuthContext';
import { Async, Button, Card, Empty, Header, Pill, Screen, SectionTitle } from '@/components/ui';
import { overdueReminderText, smsUrl, telUrl } from '@/lib/contact';
import { formatDayLong, formatTime, toDateString } from '@/lib/dates';
import { RISK_LABEL, formatDiscount, formatTry, initialOf } from '@/lib/format';
import { useQuery } from '@/lib/useQuery';
import type { OverdueItem } from '@/api/types';
import { colors } from '@/theme';

const riskTone = { High: 'bad', Medium: 'warn', Low: 'info' } as const;

export default function AdminHome() {
  const { api, session } = useAuth();
  const router = useRouter();
  const now = new Date();
  const today = toDateString(now);
  const q = useQuery(() => api.dashboard(today), [today]);
  const firstName = (session?.fullName ?? '').split(' ')[0];

  const remind = (o: OverdueItem) =>
    Linking.openURL(smsUrl(o.guardianPhone!, overdueReminderText(o.courseName, o.number, o.remaining, o.daysOverdue), Platform.OS));

  return (
    <Screen refreshing={q.refreshing} onRefresh={q.refresh}>
      <Header
        subtitle={formatDayLong(now)}
        title={`Merhaba, ${firstName}`}
        right={
          <Pressable accessibilityRole="button" accessibilityLabel="Kurum ayarları" onPress={() => router.push('/settings')} style={styles.iconBtn}>
            <Ionicons name="options-outline" size={20} color={colors.text} />
          </Pressable>
        }
      />
      <Async q={q}>
        {(d) => (
          <>
            <View style={styles.kpis}>
              <Kpi label="Bugün ders" value={String(d.todaySessionCount)} />
              <Kpi label="Geciken" value={formatTry(d.overdueAmount)} danger={d.overdueAmount > 0} />
              <Kpi label="Doluluk" value={`%${d.occupancyPercent}`} />
            </View>

            <View style={{ flexDirection: 'row', gap: 8 }}>
              <View style={{ flex: 1 }}><Button title="Yeni kayıt" onPress={() => router.push('/enroll')} /></View>
              <View style={{ flex: 1 }}><Button variant="secondary" title="Öğrenci ve veliler" onPress={() => router.push('/people')} /></View>
            </View>

            <SectionTitle action={<Pressable accessibilityRole="link" onPress={() => router.push('/calendar')}><Text style={styles.link}>Takvim</Text></Pressable>}>
              Bugünün dersleri
            </SectionTitle>
            <Card>
              {d.todaySessions.length === 0 ? <Empty>Bugün ders yok.</Empty> : d.todaySessions.map((s) => (
                <View key={s.id} style={[styles.row, s.status === 'Cancelled' && { opacity: 0.5 }]}>
                  <Text style={styles.time}>{formatTime(s.startsAt)}</Text>
                  <View style={{ flex: 1, gap: 2 }}>
                    <Text style={[styles.name, s.status === 'Cancelled' && { textDecorationLine: 'line-through' }]}>{s.courseName}</Text>
                    <Text style={styles.meta}>{s.classroomName} · {s.instructorName} · {s.enrolled}/{s.capacity} kişi</Text>
                  </View>
                  {s.status === 'Cancelled' ? <Pill tone="bad" label="İptal" /> : null}
                </View>
              ))}
            </Card>

            <SectionTitle action={<Pressable accessibilityRole="link" onPress={() => router.push('/payments')}><Text style={styles.link}>Tümü</Text></Pressable>}>
              Tahsilat asistanı
            </SectionTitle>
            <Card>
              {d.topOverdue.length === 0 ? <Empty>Geciken ödeme yok.</Empty> : d.topOverdue.map((o) => (
                <View key={o.installmentId} style={{ gap: 8 }}>
                  <Pressable accessibilityRole="button" accessibilityLabel={`${o.studentName} tahsilat gir`}
                    onPress={() => router.push({ pathname: '/record-payment', params: { installmentId: o.installmentId, student: o.studentName, course: o.courseName, remaining: String(o.remaining) } })}
                    style={styles.row}>
                    <View style={styles.avatar}><Text style={styles.avatarText}>{initialOf(o.studentName)}</Text></View>
                    <View style={{ flex: 1, gap: 2 }}>
                      <Text style={styles.name}>{o.studentName}</Text>
                      <Text style={styles.meta}>{o.courseName} · {o.number}/{o.installmentCount} taksit · {o.daysOverdue} gün</Text>
                    </View>
                    <View style={{ alignItems: 'flex-end', gap: 4 }}>
                      <Text style={styles.amount}>{formatTry(o.remaining)}</Text>
                      <Pill tone={riskTone[o.risk]} label={RISK_LABEL[o.risk]} />
                    </View>
                  </Pressable>
                  {o.guardianPhone ? (
                    <View style={{ flexDirection: 'row', gap: 8 }}>
                      <View style={{ flex: 1 }}><Button small variant="secondary" title="Veliyi ara" onPress={() => Linking.openURL(telUrl(o.guardianPhone!))} /></View>
                      <View style={{ flex: 1 }}><Button small variant="secondary" title="SMS hatırlat" onPress={() => remind(o)} /></View>
                    </View>
                  ) : null}
                </View>
              ))}
            </Card>

            {d.activeCampaigns[0] ? (
              <Pressable accessibilityRole="button" onPress={() => router.push('/campaigns')}>
                <Card tone="warn">
                  <Text style={styles.warnKicker}>AKTİF KAMPANYA</Text>
                  <Text style={styles.name}>{d.activeCampaigns[0].name} {formatDiscount(d.activeCampaigns[0])} · {d.activeCampaigns[0].usedCount} kayıt</Text>
                </Card>
              </Pressable>
            ) : null}
          </>
        )}
      </Async>
    </Screen>
  );
}

function Kpi({ label, value, danger }: { label: string; value: string; danger?: boolean }) {
  return (
    <View style={styles.kpi}>
      <Text style={styles.meta}>{label}</Text>
      <Text style={[styles.kpiValue, danger && { color: colors.danger }]} numberOfLines={1} adjustsFontSizeToFit>{value}</Text>
    </View>
  );
}

const styles = StyleSheet.create({
  iconBtn: { width: 44, height: 44, borderRadius: 22, backgroundColor: '#fff', borderWidth: 1, borderColor: colors.border, alignItems: 'center', justifyContent: 'center' },
  kpis: { flexDirection: 'row', gap: 8 },
  kpi: { flex: 1, backgroundColor: '#fff', borderRadius: 14, padding: 12, gap: 4 },
  kpiValue: { fontSize: 18, fontWeight: '700', color: colors.text },
  link: { fontSize: 13, fontWeight: '500', color: colors.accent },
  row: { flexDirection: 'row', gap: 12, alignItems: 'center', paddingVertical: 4 },
  time: { width: 44, fontSize: 13, fontWeight: '600', color: colors.text },
  name: { fontSize: 14, fontWeight: '500', color: colors.text },
  meta: { fontSize: 12, color: colors.muted },
  amount: { fontSize: 14, fontWeight: '700', color: colors.text },
  avatar: { width: 36, height: 36, borderRadius: 18, backgroundColor: colors.accentSoft, alignItems: 'center', justifyContent: 'center' },
  avatarText: { fontSize: 13, fontWeight: '700', color: colors.accent },
  warnKicker: { fontSize: 12, fontWeight: '600', color: '#9A3412' },
});
