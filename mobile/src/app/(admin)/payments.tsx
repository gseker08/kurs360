import { Pressable, StyleSheet, Text, View } from 'react-native';
import { useRouter } from 'expo-router';
import { useAuth } from '@/auth/AuthContext';
import { Async, Card, Empty, Header, Pill, Screen, SectionTitle } from '@/components/ui';
import { formatDayMonth } from '@/lib/dates';
import { RISK_LABEL, formatTry, initialOf } from '@/lib/format';
import { useQuery } from '@/lib/useQuery';
import { colors } from '@/theme';

const riskTone = { High: 'bad', Medium: 'warn', Low: 'info' } as const;

export default function Payments() {
  const { api } = useAuth();
  const router = useRouter();
  const q = useQuery(async () => {
    const [summary, overdue] = await Promise.all([api.paymentSummary(), api.overdue()]);
    return { summary, overdue };
  }, []);

  return (
    <Screen refreshing={q.refreshing} onRefresh={q.refresh}>
      <Header title="Ödemeler" />
      <Async q={q}>
        {({ summary, overdue }) => {
          const pct = summary.expected > 0 ? Math.min(100, Math.round((summary.collected / summary.expected) * 100)) : 0;
          return (
            <>
              <Card tone="dark">
                <Text style={styles.darkMeta}>{summary.month} tahsilat durumu</Text>
                <View style={styles.rowBetween}>
                  <Text style={styles.darkBig}>{formatTry(summary.collected)}</Text>
                  <Text style={styles.darkMeta}>/ {formatTry(summary.expected)} beklenen</Text>
                </View>
                <View accessibilityRole="progressbar" accessibilityValue={{ min: 0, max: 100, now: pct }} style={styles.track}>
                  <View style={[styles.fill, { width: `${pct}%` }]} />
                </View>
                <View style={styles.wrap}>
                  <Text style={styles.darkMeta}>Tahsil edildi %{pct}</Text>
                  <Text style={styles.darkMeta}>Bekleyen {formatTry(summary.pending)}</Text>
                  <Text style={[styles.darkMeta, { color: '#FDBA74' }]}>Geciken {formatTry(summary.overdue)} ({summary.overdueCount})</Text>
                </View>
              </Card>

              <SectionTitle action={<Text style={styles.meta}>Riske göre</Text>}>Geciken ödemeler</SectionTitle>
              <Card>
                {overdue.length === 0 ? <Empty>Geciken ödeme yok.</Empty> : overdue.map((o) => (
                  <Pressable key={o.installmentId} accessibilityRole="button" accessibilityLabel={`${o.studentName} tahsilat gir`}
                    onPress={() => router.push({ pathname: '/record-payment', params: { installmentId: o.installmentId, student: o.studentName, course: o.courseName, remaining: String(o.remaining) } })}
                    style={styles.row}>
                    <View style={styles.avatar}><Text style={styles.avatarText}>{initialOf(o.studentName)}</Text></View>
                    <View style={{ flex: 1, gap: 2 }}>
                      <Text style={styles.name}>{o.studentName}</Text>
                      <Text style={styles.meta}>{o.courseName} · {o.number}/{o.installmentCount} taksit · vade {formatDayMonth(o.dueDate)} · {o.daysOverdue} gün</Text>
                    </View>
                    <View style={{ alignItems: 'flex-end', gap: 4 }}>
                      <Text style={styles.amount}>{formatTry(o.remaining)}</Text>
                      <Pill tone={riskTone[o.risk]} label={RISK_LABEL[o.risk]} />
                    </View>
                  </Pressable>
                ))}
              </Card>
            </>
          );
        }}
      </Async>
    </Screen>
  );
}

const styles = StyleSheet.create({
  darkMeta: { fontSize: 12, color: '#C9CED6' },
  darkBig: { fontSize: 26, fontWeight: '700', color: '#fff' },
  rowBetween: { flexDirection: 'row', justifyContent: 'space-between', alignItems: 'baseline', flexWrap: 'wrap', gap: 4 },
  track: { height: 8, borderRadius: 4, backgroundColor: '#3A3F4A' },
  fill: { height: 8, borderRadius: 4, backgroundColor: '#4ADE80' },
  wrap: { flexDirection: 'row', flexWrap: 'wrap', columnGap: 12, rowGap: 4 },
  row: { flexDirection: 'row', gap: 12, alignItems: 'center', paddingVertical: 6 },
  avatar: { width: 36, height: 36, borderRadius: 18, backgroundColor: colors.accentSoft, alignItems: 'center', justifyContent: 'center' },
  avatarText: { fontSize: 13, fontWeight: '700', color: colors.accent },
  name: { fontSize: 14, fontWeight: '500', color: colors.text },
  meta: { fontSize: 12, color: colors.muted },
  amount: { fontSize: 14, fontWeight: '700', color: colors.text },
});
