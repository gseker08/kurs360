import { StyleSheet, Text, View } from 'react-native';
import { useAuth } from '@/auth/AuthContext';
import { Async, Card, Empty, Header, Pill, Screen } from '@/components/ui';
import { formatDayMonth } from '@/lib/dates';
import { formatTry } from '@/lib/format';
import { summarizePayments } from '@/lib/family';
import { useQuery } from '@/lib/useQuery';
import { colors } from '@/theme';

export default function FamilyPayments() {
  const { api } = useAuth();
  const q = useQuery(async () => summarizePayments(await api.myInstallments()), []);

  return (
    <Screen refreshing={q.refreshing} onRefresh={q.refresh}>
      <Header title="Ödemeler" />
      <Async q={q}>
        {(groups) => groups.length === 0 ? <Empty>Kayıtlı kurs ya da taksit yok.</Empty> : (
          <>
            {groups.map((g) => (
              <Card key={g.key}>
                <View style={styles.between}>
                  <View style={{ flex: 1, gap: 2 }}>
                    <Text style={styles.name}>{g.studentName}</Text>
                    <Text style={styles.meta}>{g.courseName}</Text>
                  </View>
                  <Text style={styles.amount}>{formatTry(g.remaining)}</Text>
                </View>
                {g.installments.map((i) => (
                  <View key={i.id} style={[styles.between, styles.line]}>
                    <Text style={styles.name}>{i.number}. taksit</Text>
                    <Text style={styles.meta}>{formatDayMonth(i.dueDate)}</Text>
                    <Text style={styles.name}>{formatTry(i.amount)}</Text>
                    {i.remaining <= 0 ? <Pill tone="good" label="Ödendi" /> : i.isOverdue ? <Pill tone="bad" label={`${i.daysOverdue} gün gecikti`} /> : i.paidAmount > 0 ? <Pill tone="warn" label={`Kalan ${formatTry(i.remaining)}`} /> : <Pill tone="neutral" label="Bekliyor" />}
                  </View>
                ))}
              </Card>
            ))}
            <Text style={styles.meta}>Ödeme için kurumunuzla iletişime geçebilirsiniz.</Text>
          </>
        )}
      </Async>
    </Screen>
  );
}

const styles = StyleSheet.create({
  between: { flexDirection: 'row', justifyContent: 'space-between', alignItems: 'center', gap: 8 },
  line: { borderTopWidth: 1, borderTopColor: colors.line, paddingTop: 8 },
  name: { fontSize: 14, fontWeight: '500', color: colors.text },
  meta: { fontSize: 12, color: colors.muted },
  amount: { fontSize: 16, fontWeight: '700', color: colors.text },
});
