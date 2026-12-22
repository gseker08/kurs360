import { useEffect, useState } from 'react';
import { Alert, Text, View } from 'react-native';
import { useRouter } from 'expo-router';
import { useAuth } from '@/auth/AuthContext';
import type { Campaign } from '@/api/types';
import { Async, Button, Chip, Empty, ErrorBanner, Field, Screen } from '@/components/ui';
import { toDateString } from '@/lib/dates';
import { buildEnrollRequest, type EnrollFormValues, type FormErrors } from '@/lib/forms';
import { formatDiscount, formatTry } from '@/lib/format';
import { describeError, useQuery } from '@/lib/useQuery';
import { colors } from '@/theme';

/** Öğrenciyi bir kursa kaydeder; kampanya seçilir, net tutar taksitlere bölünür. */
export default function Enroll() {
  const { api } = useAuth();
  const router = useRouter();
  const q = useQuery(async () => {
    const [students, courses] = await Promise.all([api.students(), api.courses()]);
    return { students, courses };
  }, []);

  const [v, setV] = useState<EnrollFormValues>({ studentId: '', courseId: '', campaignId: '', installments: '3', firstDue: toDateString(new Date()) });
  const [errors, setErrors] = useState<FormErrors<EnrollFormValues>>({});
  const [campaigns, setCampaigns] = useState<Campaign[]>([]);
  const [apiError, setApiError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    let alive = true;
    setCampaigns([]);
    if (v.courseId) api.applicableCampaigns(v.courseId).then((c) => { if (alive) setCampaigns(c); }).catch(() => { if (alive) setCampaigns([]); });
    return () => { alive = false; };
  }, [api, v.courseId]);

  const set = <K extends keyof EnrollFormValues>(k: K, value: EnrollFormValues[K]) => setV((p) => ({ ...p, [k]: value }));

  const submit = async () => {
    const { request, errors: e } = buildEnrollRequest(v);
    setErrors(e); setApiError(null);
    if (!request) return;
    setBusy(true);
    try {
      const res = await api.enroll(request);
      Alert.alert('Kayıt tamamlandı', `${res.studentName} · ${res.courseName}\nNet tutar ${formatTry(res.netPrice)}${res.discountAmount > 0 ? ` (indirim ${formatTry(res.discountAmount)})` : ''}\n${res.installments.length} taksit oluşturuldu.`);
      router.back();
    } catch (err) { setApiError(describeError(err)); } finally { setBusy(false); }
  };

  return (
    <Screen edges={['bottom']}>
      <Async q={q}>
        {({ students, courses }) => (
          <>
            {students.length === 0 || courses.length === 0 ? (
              <Empty>{students.length === 0 ? 'Önce bir öğrenci ekleyin (Ayarlar > Öğrenci ve veliler).' : 'Önce bir kurs ekleyin (Ayarlar > Kurs, eğitmen, sınıf).'}</Empty>
            ) : null}
            <Choice label="Öğrenci" error={errors.studentId} items={students.map((s) => ({ id: s.id, name: s.fullName }))} value={v.studentId} onChange={(id) => set('studentId', id)} />
            <Choice label="Kurs" error={errors.courseId} items={courses.map((c) => ({ id: c.id, name: `${c.name} · ${formatTry(c.price)}` }))} value={v.courseId} onChange={(id) => { setV((p) => ({ ...p, courseId: id, campaignId: '' })); }} />
            {v.courseId ? (
              <Choice label="Kampanya (isteğe bağlı)" items={[{ id: '', name: 'Kampanyasız' }, ...campaigns.map((c) => ({ id: c.id, name: `${c.name} · ${formatDiscount(c)}` }))]}
                value={v.campaignId} onChange={(id) => set('campaignId', id)} />
            ) : null}
            <View style={{ flexDirection: 'row', gap: 12 }}>
              <View style={{ flex: 1 }}><Field label="Taksit sayısı" value={v.installments} onChangeText={(t) => set('installments', t)} error={errors.installments} keyboardType="number-pad" /></View>
              <View style={{ flex: 2 }}><Field label="İlk taksit (yyyy-aa-gg)" value={v.firstDue} onChangeText={(t) => set('firstDue', t)} error={errors.firstDue} autoCapitalize="none" keyboardType="numbers-and-punctuation" /></View>
            </View>
            {apiError ? <ErrorBanner message={apiError} /> : null}
            <Button title="Kaydı oluştur" onPress={submit} loading={busy} />
          </>
        )}
      </Async>
    </Screen>
  );
}

function Choice({ label, items, value, onChange, error }: { label: string; items: { id: string; name: string }[]; value: string; onChange: (id: string) => void; error?: string }) {
  return (
    <View style={{ gap: 6 }}>
      <Text style={{ fontSize: 13, fontWeight: '500', color: colors.text }}>{label}</Text>
      <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: 6 }}>
        {items.map((i) => <Chip key={i.id || 'none'} label={i.name} selected={value === i.id} onPress={() => onChange(i.id)} />)}
      </View>
      {error ? <Text style={{ fontSize: 12, color: colors.danger }}>{error}</Text> : null}
    </View>
  );
}
