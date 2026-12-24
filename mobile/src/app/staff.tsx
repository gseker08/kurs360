import { useState } from 'react';
import { StyleSheet, Text, View } from 'react-native';
import type { Staff } from '@/api/types';
import { useAuth } from '@/auth/AuthContext';
import { ResetPassword } from '@/components/ResetPassword';
import { Async, Button, Card, Empty, ErrorBanner, Field, Pill, Screen, SectionTitle } from '@/components/ui';
import { buildAccountRequest, type FormErrors } from '@/lib/forms';
import { describeError, useQuery } from '@/lib/useQuery';
import { colors } from '@/theme';

/** Personel hesapları (yalnızca yönetici): ekleme, ad değiştirme, kapatma ve yeniden açma. */
export default function StaffScreen() {
  const { api } = useAuth();
  const q = useQuery(() => api.staff(), []);
  return (
    <Screen edges={['bottom']}>
      <Text style={styles.meta}>Personel takvim, kayıt, ödeme ve tanımları yönetir; kampanya oluşturamaz, kurum ayarlarını ve personel hesaplarını değiştiremez.</Text>
      <Async q={q}>
        {(list) => (
          <>
            <SectionTitle>Personel</SectionTitle>
            {list.length === 0 ? <Empty>Henüz personel hesabı yok.</Empty> : list.map((s) => <StaffCard key={s.id} s={s} onSaved={q.reload} />)}
            <NewStaff onSaved={q.reload} />
          </>
        )}
      </Async>
    </Screen>
  );
}

function StaffCard({ s, onSaved }: { s: Staff; onSaved: () => Promise<unknown> }) {
  const { api } = useAuth();
  const [name, setName] = useState<string | null>(null); // null: düzenlenmiyor
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const save = async (fullName: string, isActive: boolean) => {
    if (!fullName.trim()) { setError('Ad soyad girin.'); return; }
    setBusy(true); setError(null);
    try { await api.updateStaff(s.id, { fullName: fullName.trim(), isActive }); setName(null); await onSaved(); } catch (e) { setError(describeError(e)); } finally { setBusy(false); }
  };
  return (
    <Card>
      <View style={styles.between}>
        <View style={{ flex: 1, gap: 2 }}><Text style={styles.name}>{s.fullName}</Text><Text style={styles.meta}>{s.email}</Text></View>
        <Pill tone={s.isActive ? 'good' : 'neutral'} label={s.isActive ? 'Açık' : 'Kapalı'} />
      </View>
      {name !== null ? <Field label="Personel adı" value={name} onChangeText={setName} /> : null}
      {error ? <ErrorBanner message={error} /> : null}
      <View style={{ flexDirection: 'row', gap: 8 }}>
        {name !== null ? (
          <>
            <Button small title="Adı kaydet" loading={busy} onPress={() => { void save(name, s.isActive); }} />
            <Button small variant="secondary" title="Vazgeç" onPress={() => { setName(null); setError(null); }} />
          </>
        ) : (
          <>
            <Button small variant="secondary" title="Düzenle" onPress={() => setName(s.fullName)} />
            <Button small variant={s.isActive ? 'danger' : 'secondary'} title={s.isActive ? 'Hesabı kapat' : 'Hesabı aç'} loading={busy} onPress={() => { void save(s.fullName, !s.isActive); }} />
          </>
        )}
      </View>
      {name === null ? <ResetPassword reset={(p) => api.resetStaffPassword(s.id, p)} /> : null}
    </Card>
  );
}

function NewStaff({ onSaved }: { onSaved: () => Promise<unknown> }) {
  const { api } = useAuth();
  const empty = { fullName: '', email: '', password: '' };
  const [v, setV] = useState(empty);
  const [errors, setErrors] = useState<FormErrors<typeof v>>({});
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const submit = async () => {
    const r = buildAccountRequest(v);
    const nameError = v.fullName.trim() ? undefined : 'Ad soyad girin.';
    setErrors({ ...r.errors, fullName: nameError }); setError(null);
    if (!r.request || nameError) return;
    setBusy(true);
    try { await api.addStaff({ fullName: v.fullName.trim(), ...r.request }); setV(empty); await onSaved(); } catch (e) { setError(describeError(e)); } finally { setBusy(false); }
  };
  return (
    <>
      <SectionTitle>Yeni personel</SectionTitle>
      <Field label="Ad soyad" value={v.fullName} onChangeText={(t) => setV({ ...v, fullName: t })} error={errors.fullName} />
      <Field label="E-posta" value={v.email} onChangeText={(t) => setV({ ...v, email: t })} error={errors.email} autoCapitalize="none" keyboardType="email-address" />
      <Field label="Şifre (en az 8 karakter)" value={v.password} onChangeText={(t) => setV({ ...v, password: t })} error={errors.password} autoCapitalize="none" secureTextEntry />
      <Text style={styles.meta}>Bu bilgileri personele iletin; personel şifresini sonra uygulamadan değiştirebilir.</Text>
      {error ? <ErrorBanner message={error} /> : null}
      <Button title="Personeli ekle" onPress={submit} loading={busy} />
    </>
  );
}

const styles = StyleSheet.create({
  between: { flexDirection: 'row', alignItems: 'center', gap: 8 },
  name: { fontSize: 15, fontWeight: '600', color: colors.text },
  meta: { fontSize: 12, color: colors.muted },
});
