import { useState } from 'react';
import { Text, View } from 'react-native';
import { useLocalSearchParams, useRouter } from 'expo-router';
import { useAuth } from '@/auth/AuthContext';
import type { PaymentMethod } from '@/api/types';
import { Button, Card, Chip, ErrorBanner, Field, Screen } from '@/components/ui';
import { METHOD_LABEL, formatTry, parseAmount } from '@/lib/format';
import { describeError } from '@/lib/useQuery';
import { colors } from '@/theme';

const METHODS: PaymentMethod[] = ['Cash', 'CreditCard', 'BankTransfer'];

export default function RecordPayment() {
  const { installmentId, student, course, remaining } = useLocalSearchParams<{ installmentId: string; student: string; course: string; remaining: string }>();
  const { api } = useAuth();
  const router = useRouter();
  const left = Number(remaining ?? 0);
  const [amount, setAmount] = useState(String(left).replace('.', ','));
  const [method, setMethod] = useState<PaymentMethod>('Cash');
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const parsed = parseAmount(amount);
  const fieldError = parsed === null || parsed <= 0 ? 'Geçerli bir tutar girin.' : parsed > left ? `Tutar kalan borcu (${formatTry(left)}) aşamaz.` : undefined;

  const submit = async () => {
    if (fieldError || parsed === null || !installmentId) return;
    setBusy(true); setError(null);
    try { await api.pay(installmentId, parsed, method); router.back(); } catch (e) { setError(describeError(e)); } finally { setBusy(false); }
  };

  return (
    <Screen edges={['bottom']}>
      <Card>
        <Text style={{ fontSize: 16, fontWeight: '600', color: colors.text }}>{student}</Text>
        <Text style={{ fontSize: 13, color: colors.muted }}>{course} · kalan borç {formatTry(left)}</Text>
      </Card>
      <Field label="Tahsil edilen tutar (₺)" value={amount} onChangeText={setAmount} keyboardType="decimal-pad" error={amount.length > 0 ? fieldError : undefined} />
      <View style={{ gap: 6 }}>
        <Text style={{ fontSize: 13, fontWeight: '500', color: colors.text }}>Ödeme yöntemi</Text>
        <View style={{ flexDirection: 'row', gap: 8, flexWrap: 'wrap' }}>
          {METHODS.map((m) => <Chip key={m} label={METHOD_LABEL[m]} selected={method === m} onPress={() => setMethod(m)} />)}
        </View>
      </View>
      {error ? <ErrorBanner message={error} /> : null}
      <Button title="Tahsilatı kaydet" onPress={submit} disabled={!!fieldError} loading={busy} />
    </Screen>
  );
}
