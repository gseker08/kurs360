import { useState } from 'react';
import { Alert, StyleSheet, Text, View } from 'react-native';
import { useAuth } from '@/auth/AuthContext';
import type { Guardian, Student } from '@/api/types';
import { ResetPassword } from '@/components/ResetPassword';
import { Async, Button, Card, Chip, Empty, ErrorBanner, Field, Pill, Screen, SectionTitle } from '@/components/ui';
import { buildAccountRequest, buildGuardianRequest, buildStudentRequest, type FormErrors } from '@/lib/forms';
import { describeError, useQuery } from '@/lib/useQuery';
import { colors } from '@/theme';

type Tab = 'students' | 'guardians';

export default function People() {
  const { api } = useAuth();
  const [tab, setTab] = useState<Tab>('students');
  const q = useQuery(async () => {
    const [students, guardians] = await Promise.all([api.students(), api.guardians()]);
    return { students, guardians };
  }, []);

  return (
    <Screen edges={['bottom']}>
      <View style={styles.tabs}>
        <Chip label="Öğrenciler" selected={tab === 'students'} onPress={() => setTab('students')} />
        <Chip label="Veliler" selected={tab === 'guardians'} onPress={() => setTab('guardians')} />
      </View>
      <Async q={q}>
        {({ students, guardians }) => tab === 'students'
          ? <Students list={students} guardians={guardians} onSaved={q.reload} />
          : <Guardians list={guardians} onSaved={q.reload} />}
      </Async>
    </Screen>
  );
}

/** Kişi için mobil uygulama girişi (e-posta + şifre) oluşturan satır içi form. */
function AccountForm({ person, create, onDone }: { person: string; create: (r: { email: string; password: string }) => Promise<unknown>; onDone: () => void }) {
  const [v, setV] = useState({ email: '', password: '' });
  const [errors, setErrors] = useState<FormErrors<typeof v>>({});
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const submit = async () => {
    const r = buildAccountRequest(v);
    setErrors(r.errors); setError(null);
    if (!r.request) return;
    setBusy(true);
    try { await create(r.request); onDone(); } catch (e) { setError(describeError(e)); } finally { setBusy(false); }
  };
  return (
    <View style={{ gap: 8 }}>
      <Text style={styles.meta}>{person} için uygulama girişi. Bu bilgileri kişiye iletin; kişi şifresini sonra uygulamadan değiştirebilir.</Text>
      {error ? <ErrorBanner message={error} /> : null}
      <Field label="E-posta" value={v.email} onChangeText={(t) => setV({ ...v, email: t })} error={errors.email} autoCapitalize="none" keyboardType="email-address" />
      <Field label="Şifre (en az 8 karakter)" value={v.password} onChangeText={(t) => setV({ ...v, password: t })} error={errors.password} autoCapitalize="none" secureTextEntry />
      <View style={{ flexDirection: 'row', gap: 8 }}>
        <Button small title="Hesabı oluştur" onPress={submit} loading={busy} />
        <Button small variant="secondary" title="Vazgeç" onPress={onDone} />
      </View>
    </View>
  );
}

/** Kaydı onay alarak siler; silinemezse nedenini (ör. kurs kaydı var) uyarıyla gösterir. */
function confirmDelete(name: string, hasAccount: boolean, remove: () => Promise<unknown>, onDone: () => void) {
  Alert.alert('Silinsin mi?', `${name}${hasAccount ? ' ve uygulama girişi' : ''} silinecek. Bu işlem geri alınamaz.`, [
    { text: 'Vazgeç', style: 'cancel' },
    {
      text: 'Sil', style: 'destructive',
      onPress: async () => {
        try { await remove(); } catch (e) { Alert.alert('Silinemedi', describeError(e)); return; }
        onDone();
      },
    },
  ]);
}

function Actions({ onEdit, onDelete }: { onEdit: () => void; onDelete: () => void }) {
  return (
    <View style={{ flexDirection: 'row', gap: 8 }}>
      <Button small variant="secondary" title="Düzenle" onPress={onEdit} />
      <Button small variant="danger" title="Sil" onPress={onDelete} />
    </View>
  );
}

function Guardians({ list, onSaved }: { list: Guardian[]; onSaved: () => Promise<unknown> | void }) {
  const { api } = useAuth();
  const empty = { fullName: '', phone: '', email: '' };
  const [v, setV] = useState(empty);
  const [errors, setErrors] = useState<FormErrors<typeof v>>({});
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [accountFor, setAccountFor] = useState<string | null>(null);
  // Düzenlerken liste gizlenir; yoksa form uzun listenin altında, ekran dışında kalır.
  const [editing, setEditing] = useState<string | null>(null);
  const reset = () => { setV(empty); setEditing(null); setErrors({}); setError(null); };

  const submit = async () => {
    const r = buildGuardianRequest(v);
    setErrors(r.errors); setError(null);
    if (!r.request) return;
    setBusy(true);
    try { await (editing ? api.updateGuardian(editing, r.request) : api.addGuardian(r.request)); reset(); await onSaved(); } catch (e) { setError(describeError(e)); } finally { setBusy(false); }
  };

  return (
    <>
      {editing ? null : <SectionTitle>Veliler</SectionTitle>}
      {editing ? null : list.length === 0 ? <Empty>Henüz veli yok.</Empty> : list.map((g) => (
        <Card key={g.id}>
          <View style={styles.between}>
            <View style={{ flex: 1, gap: 2 }}><Text style={styles.name}>{g.fullName}</Text><Text style={styles.meta}>{g.phone}{g.email ? ` · ${g.email}` : ''}</Text></View>
            {g.hasAccount ? <Pill tone="good" label="Girişi var" /> : null}
          </View>
          <Actions onEdit={() => { setEditing(g.id); setV({ fullName: g.fullName, phone: g.phone, email: g.email ?? '' }); setErrors({}); setError(null); }}
            onDelete={() => confirmDelete(g.fullName, g.hasAccount, () => api.deleteGuardian(g.id), () => { if (editing === g.id) reset(); void onSaved(); })} />
          {g.hasAccount ? <ResetPassword reset={(p) => api.resetGuardianPassword(g.id, p)} /> : null}
          {!g.hasAccount && accountFor !== g.id ? <Button small variant="secondary" title="Uygulama girişi oluştur" onPress={() => setAccountFor(g.id)} /> : null}
          {accountFor === g.id ? <AccountForm person={g.fullName} create={(r) => api.createGuardianAccount(g.id, r)} onDone={() => { setAccountFor(null); void onSaved(); }} /> : null}
        </Card>
      ))}
      <SectionTitle>{editing ? 'Veliyi düzenle' : 'Yeni veli'}</SectionTitle>
      {error ? <ErrorBanner message={error} /> : null}
      <Field label="Ad soyad" value={v.fullName} onChangeText={(t) => setV({ ...v, fullName: t })} error={errors.fullName} />
      <Field label="Cep telefonu" value={v.phone} onChangeText={(t) => setV({ ...v, phone: t })} error={errors.phone} keyboardType="phone-pad" />
      <Field label="E-posta (isteğe bağlı)" value={v.email} onChangeText={(t) => setV({ ...v, email: t })} error={errors.email} keyboardType="email-address" autoCapitalize="none" />
      <Button title={editing ? 'Değişiklikleri kaydet' : 'Veliyi ekle'} onPress={submit} loading={busy} />
      {editing ? <Button variant="secondary" title="Vazgeç" onPress={reset} /> : null}
    </>
  );
}

function Students({ list, guardians, onSaved }: { list: Student[]; guardians: Guardian[]; onSaved: () => Promise<unknown> | void }) {
  const { api } = useAuth();
  const empty = { fullName: '', phone: '', guardianId: '' };
  const [v, setV] = useState(empty);
  const [errors, setErrors] = useState<FormErrors<typeof v>>({});
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [accountFor, setAccountFor] = useState<string | null>(null);
  const [editing, setEditing] = useState<string | null>(null);
  const reset = () => { setV(empty); setEditing(null); setErrors({}); setError(null); };

  const submit = async () => {
    const r = buildStudentRequest(v, list.find((s) => s.id === editing)?.birthDate ?? null);
    setErrors(r.errors); setError(null);
    if (!r.request) return;
    setBusy(true);
    try { await (editing ? api.updateStudent(editing, r.request) : api.addStudent(r.request)); reset(); await onSaved(); } catch (e) { setError(describeError(e)); } finally { setBusy(false); }
  };

  return (
    <>
      {editing ? null : <SectionTitle>Öğrenciler</SectionTitle>}
      {editing ? null : list.length === 0 ? <Empty>Henüz öğrenci yok.</Empty> : list.map((s) => (
        <Card key={s.id}>
          <View style={styles.between}>
            <View style={{ flex: 1, gap: 2 }}><Text style={styles.name}>{s.fullName}</Text><Text style={styles.meta}>{s.guardianName ? `Veli: ${s.guardianName}` : 'Velisi yok'}</Text></View>
            {s.hasAccount ? <Pill tone="good" label="Girişi var" /> : null}
          </View>
          <Actions onEdit={() => { setEditing(s.id); setV({ fullName: s.fullName, phone: s.phone ?? '', guardianId: s.guardianId ?? '' }); setErrors({}); setError(null); }}
            onDelete={() => confirmDelete(s.fullName, s.hasAccount, () => api.deleteStudent(s.id), () => { if (editing === s.id) reset(); void onSaved(); })} />
          {s.hasAccount ? <ResetPassword reset={(p) => api.resetStudentPassword(s.id, p)} /> : null}
          {!s.hasAccount && accountFor !== s.id ? <Button small variant="secondary" title="Öğrenci girişi oluştur" onPress={() => setAccountFor(s.id)} /> : null}
          {accountFor === s.id ? <AccountForm person={s.fullName} create={(r) => api.createStudentAccount(s.id, r)} onDone={() => { setAccountFor(null); void onSaved(); }} /> : null}
        </Card>
      ))}
      <SectionTitle>{editing ? 'Öğrenciyi düzenle' : 'Yeni öğrenci'}</SectionTitle>
      {error ? <ErrorBanner message={error} /> : null}
      <Field label="Ad soyad" value={v.fullName} onChangeText={(t) => setV({ ...v, fullName: t })} error={errors.fullName} />
      <Field label="Telefon (isteğe bağlı)" value={v.phone} onChangeText={(t) => setV({ ...v, phone: t })} error={errors.phone} keyboardType="phone-pad" />
      <Text style={styles.label}>Veli</Text>
      {guardians.length === 0 ? <Text style={styles.meta}>Önce "Veliler" sekmesinden veli ekleyebilirsiniz (isteğe bağlı).</Text> : (
        <View style={styles.wrap}>
          <Chip label="Velisi yok" selected={v.guardianId === ''} onPress={() => setV({ ...v, guardianId: '' })} />
          {guardians.map((g) => <Chip key={g.id} label={g.fullName} selected={v.guardianId === g.id} onPress={() => setV({ ...v, guardianId: g.id })} />)}
        </View>
      )}
      <Button title={editing ? 'Değişiklikleri kaydet' : 'Öğrenciyi ekle'} onPress={submit} loading={busy} />
      {editing ? <Button variant="secondary" title="Vazgeç" onPress={reset} /> : null}
    </>
  );
}

const styles = StyleSheet.create({
  tabs: { flexDirection: 'row', gap: 8 },
  wrap: { flexDirection: 'row', flexWrap: 'wrap', gap: 8 },
  between: { flexDirection: 'row', alignItems: 'center', gap: 8 },
  name: { fontSize: 15, fontWeight: '600', color: colors.text },
  meta: { fontSize: 12, color: colors.muted },
  label: { fontSize: 13, fontWeight: '600', color: colors.text },
});
