import { useState } from 'react';
import { Text, View } from 'react-native';
import { useLocalSearchParams, useRouter } from 'expo-router';
import { useAuth } from '@/auth/AuthContext';
import type { Campaign, CampaignKind, DiscountType } from '@/api/types';
import { Async, Button, Chip, ErrorBanner, Field, Screen } from '@/components/ui';
import { toDateString } from '@/lib/dates';
import { CAMPAIGN_KIND_LABEL } from '@/lib/format';
import { buildCampaignRequest, type CampaignFormValues, type FormErrors } from '@/lib/forms';
import { describeError, useQuery } from '@/lib/useQuery';
import { colors } from '@/theme';

const KINDS: CampaignKind[] = ['General', 'EarlyBird', 'Sibling', 'Referral', 'EmptySeat'];

/** `id` verilirse var olan kampanyayı düzenler, yoksa yenisini oluşturur (öneriden gelen değerlerle dolu olabilir). */
export default function CampaignForm() {
  const { id } = useLocalSearchParams<{ id?: string }>();
  return id ? <EditCampaign id={id} /> : <Form />;
}

function EditCampaign({ id }: { id: string }) {
  const { api } = useAuth();
  const q = useQuery(() => api.campaign(id), [id]);
  return q.data ? <Form existing={q.data} /> : <Screen edges={['bottom']}><Async q={q}>{() => null}</Async></Screen>;
}

function Form({ existing }: { existing?: Campaign }) {
  const params = useLocalSearchParams<{ name?: string; percent?: string; courseId?: string; kind?: CampaignKind }>();
  const { api } = useAuth();
  const router = useRouter();
  const courses = useQuery(() => api.courses(), []);
  const [v, setV] = useState<CampaignFormValues>(existing ? {
    name: existing.name, kind: existing.kind, discountType: existing.discountType, value: String(existing.value).replace('.', ','),
    startDate: existing.startDate, endDate: existing.endDate ?? '', maxUses: existing.maxUses ? String(existing.maxUses) : '', courseIds: existing.courseIds,
  } : {
    name: params.name ?? '', kind: params.kind ?? 'General', discountType: 'Percentage', value: params.percent ?? '',
    startDate: toDateString(new Date()), endDate: '', maxUses: '', courseIds: params.courseId ? [params.courseId] : [],
  });
  const [errors, setErrors] = useState<FormErrors<CampaignFormValues>>({});
  const [apiError, setApiError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const set = <K extends keyof CampaignFormValues>(k: K, value: CampaignFormValues[K]) => setV((p) => ({ ...p, [k]: value }));
  const toggleCourse = (id: string) => set('courseIds', v.courseIds.includes(id) ? v.courseIds.filter((x) => x !== id) : [...v.courseIds, id]);

  const submit = async () => {
    const { request, errors: e } = buildCampaignRequest(v, existing?.isEnabled ?? true);
    setErrors(e); setApiError(null);
    if (!request) return;
    setBusy(true);
    try { await api.saveCampaign(request, existing?.id); router.back(); } catch (err) { setApiError(describeError(err)); } finally { setBusy(false); }
  };

  return (
    <Screen edges={['bottom']}>
      {existing && existing.usedCount > 0 ? <Text style={{ fontSize: 12, color: colors.muted }}>Bu kampanyayla {existing.usedCount} kayıt yapılmış. Değişiklik yalnızca yeni kayıtları etkiler.</Text> : null}
      <Field label="Kampanya adı" value={v.name} onChangeText={(t) => set('name', t)} error={errors.name} />
      <View style={{ gap: 6 }}>
        <Text style={{ fontSize: 13, fontWeight: '500', color: colors.text }}>Tür</Text>
        <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: 6 }}>
          {KINDS.map((k) => <Chip key={k} label={CAMPAIGN_KIND_LABEL[k]} selected={v.kind === k} onPress={() => set('kind', k)} />)}
        </View>
      </View>
      <View style={{ gap: 6 }}>
        <Text style={{ fontSize: 13, fontWeight: '500', color: colors.text }}>İndirim</Text>
        <View style={{ flexDirection: 'row', gap: 6 }}>
          {([['Percentage', 'Yüzde (%)'], ['FixedAmount', 'Tutar (₺)']] as [DiscountType, string][]).map(([t, label]) => (
            <Chip key={t} label={label} selected={v.discountType === t} onPress={() => set('discountType', t)} />
          ))}
        </View>
      </View>
      <Field label={v.discountType === 'Percentage' ? 'Yüzde' : 'Tutar (₺)'} value={v.value} onChangeText={(t) => set('value', t)} error={errors.value} keyboardType="decimal-pad" />
      <View style={{ flexDirection: 'row', gap: 12 }}>
        <View style={{ flex: 1 }}><Field label="Başlangıç" value={v.startDate} onChangeText={(t) => set('startDate', t)} error={errors.startDate} autoCapitalize="none" keyboardType="numbers-and-punctuation" /></View>
        <View style={{ flex: 1 }}><Field label="Bitiş (ops.)" value={v.endDate} onChangeText={(t) => set('endDate', t)} error={errors.endDate} autoCapitalize="none" placeholder="yyyy-aa-gg" keyboardType="numbers-and-punctuation" /></View>
      </View>
      <Field label="Kullanım sınırı (ops.)" value={v.maxUses} onChangeText={(t) => set('maxUses', t)} error={errors.maxUses} keyboardType="number-pad" />
      <View style={{ gap: 6 }}>
        <Text style={{ fontSize: 13, fontWeight: '500', color: colors.text }}>Geçerli kurslar (seçilmezse tümü)</Text>
        <Async q={courses}>
          {(list) => (
            <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: 6 }}>
              {list.map((c) => <Chip key={c.id} label={c.name} selected={v.courseIds.includes(c.id)} onPress={() => toggleCourse(c.id)} />)}
            </View>
          )}
        </Async>
      </View>
      {apiError ? <ErrorBanner message={apiError} /> : null}
      <Button title={existing ? 'Değişiklikleri kaydet' : 'Kampanyayı oluştur'} onPress={submit} loading={busy} />
    </Screen>
  );
}
