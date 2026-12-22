import { useState } from 'react';
import { StyleSheet, Text, View } from 'react-native';
import { useAuth } from '@/auth/AuthContext';
import type { Course } from '@/api/types';
import { Async, Button, Card, Chip, Empty, ErrorBanner, Field, Screen, SectionTitle } from '@/components/ui';
import { formatDayMonth, toDateString } from '@/lib/dates';
import { buildClassroomRequest, buildCourseRequest, buildInstructorRequest, type FormErrors } from '@/lib/forms';
import { formatTry } from '@/lib/format';
import { describeError, useQuery } from '@/lib/useQuery';
import { colors } from '@/theme';

type Tab = 'courses' | 'instructors' | 'classrooms';
const TABS: { key: Tab; label: string }[] = [
  { key: 'courses', label: 'Kurslar' },
  { key: 'instructors', label: 'Eğitmenler' },
  { key: 'classrooms', label: 'Sınıflar' },
];
const KINDS: { key: Course['kind']; label: string }[] = [
  { key: 'Group', label: 'Grup' },
  { key: 'Individual', label: 'Bireysel' },
  { key: 'Workshop', label: 'Atölye' },
];
const KIND_LABEL = Object.fromEntries(KINDS.map((k) => [k.key, k.label])) as Record<Course['kind'], string>;

export default function Catalog() {
  const { api } = useAuth();
  const [tab, setTab] = useState<Tab>('courses');
  const q = useQuery(async () => {
    const [courses, instructors, classrooms, types] = await Promise.all([api.courses(), api.instructors(), api.classrooms(), api.courseTypes()]);
    return { courses, instructors, classrooms, types };
  }, []);

  return (
    <Screen edges={['bottom']}>
      <View style={styles.tabs}>
        {TABS.map((t) => <Chip key={t.key} label={t.label} selected={tab === t.key} onPress={() => setTab(t.key)} />)}
      </View>
      <Async q={q}>
        {(data) => (
          <>
            {tab === 'courses' ? <Courses data={data} onSaved={q.reload} /> : null}
            {tab === 'instructors' ? <Instructors list={data.instructors} onSaved={q.reload} /> : null}
            {tab === 'classrooms' ? <Classrooms list={data.classrooms} onSaved={q.reload} /> : null}
          </>
        )}
      </Async>
    </Screen>
  );
}

function useSave(onSaved: () => Promise<unknown> | void) {
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const run = async (fn: () => Promise<unknown>, reset: () => void) => {
    setBusy(true); setError(null);
    try { await fn(); reset(); await onSaved(); } catch (e) { setError(describeError(e)); } finally { setBusy(false); }
  };
  return { error, busy, run };
}

function Classrooms({ list, onSaved }: { list: { id: string; name: string; capacity: number }[]; onSaved: () => Promise<unknown> | void }) {
  const { api } = useAuth();
  const [v, setV] = useState({ name: '', capacity: '' });
  const [errors, setErrors] = useState<FormErrors<typeof v>>({});
  const s = useSave(onSaved);
  const submit = () => {
    const r = buildClassroomRequest(v);
    setErrors(r.errors);
    if (!r.request) return;
    const request = r.request;
    void s.run(() => api.addClassroom(request), () => setV({ name: '', capacity: '' }));
  };
  return (
    <>
      <SectionTitle>Sınıflar</SectionTitle>
      {list.length === 0 ? <Empty>Henüz sınıf yok.</Empty> : list.map((c) => (
        <Card key={c.id}><Text style={styles.name}>{c.name}</Text><Text style={styles.meta}>Kapasite: {c.capacity}</Text></Card>
      ))}
      <SectionTitle>Yeni sınıf</SectionTitle>
      {s.error ? <ErrorBanner message={s.error} /> : null}
      <Field label="Sınıf adı" value={v.name} onChangeText={(t) => setV({ ...v, name: t })} error={errors.name} />
      <Field label="Kapasite" value={v.capacity} onChangeText={(t) => setV({ ...v, capacity: t })} error={errors.capacity} keyboardType="number-pad" />
      <Button title="Sınıfı ekle" onPress={submit} loading={s.busy} />
    </>
  );
}

function Instructors({ list, onSaved }: { list: { id: string; fullName: string; phone: string | null; email: string | null }[]; onSaved: () => Promise<unknown> | void }) {
  const { api } = useAuth();
  const empty = { fullName: '', phone: '', email: '' };
  const [v, setV] = useState(empty);
  const [errors, setErrors] = useState<FormErrors<typeof v>>({});
  const s = useSave(onSaved);
  const submit = () => {
    const r = buildInstructorRequest(v);
    setErrors(r.errors);
    if (!r.request) return;
    const request = r.request;
    void s.run(() => api.addInstructor(request), () => setV(empty));
  };
  return (
    <>
      <SectionTitle>Eğitmenler</SectionTitle>
      {list.length === 0 ? <Empty>Henüz eğitmen yok.</Empty> : list.map((i) => (
        <Card key={i.id}>
          <Text style={styles.name}>{i.fullName}</Text>
          {i.phone || i.email ? <Text style={styles.meta}>{[i.phone, i.email].filter(Boolean).join(' · ')}</Text> : null}
        </Card>
      ))}
      <SectionTitle>Yeni eğitmen</SectionTitle>
      {s.error ? <ErrorBanner message={s.error} /> : null}
      <Field label="Ad soyad" value={v.fullName} onChangeText={(t) => setV({ ...v, fullName: t })} error={errors.fullName} />
      <Field label="Telefon (isteğe bağlı)" value={v.phone} onChangeText={(t) => setV({ ...v, phone: t })} error={errors.phone} keyboardType="phone-pad" />
      <Field label="E-posta (isteğe bağlı)" value={v.email} onChangeText={(t) => setV({ ...v, email: t })} error={errors.email} keyboardType="email-address" autoCapitalize="none" />
      <Button title="Eğitmeni ekle" onPress={submit} loading={s.busy} />
    </>
  );
}

function Courses({ data, onSaved }: { data: { courses: Course[]; types: { id: string; name: string }[] }; onSaved: () => Promise<unknown> | void }) {
  const { api } = useAuth();
  const blank = () => ({ name: '', courseTypeId: '', kind: 'Group' as Course['kind'], price: '', capacity: '', startDate: toDateString(new Date()), endDate: '' });
  const [v, setV] = useState(blank);
  const [errors, setErrors] = useState<FormErrors<ReturnType<typeof blank>>>({});
  const s = useSave(onSaved);
  const submit = () => {
    const r = buildCourseRequest(v);
    setErrors(r.errors);
    if (!r.request) return;
    const request = r.request;
    void s.run(() => api.addCourse(request), () => setV(blank()));
  };
  return (
    <>
      <SectionTitle>Kurslar</SectionTitle>
      {data.courses.length === 0 ? <Empty>Henüz kurs yok.</Empty> : data.courses.map((c) => (
        <Card key={c.id}>
          <Text style={styles.name}>{c.name}</Text>
          <Text style={styles.meta}>
            {c.courseTypeName} · {KIND_LABEL[c.kind]} · {formatTry(c.price)} · {c.capacity} kişi · {formatDayMonth(c.startDate)}
            {c.endDate ? ` – ${formatDayMonth(c.endDate)}` : ''}
          </Text>
        </Card>
      ))}
      <SectionTitle>Yeni kurs</SectionTitle>
      {s.error ? <ErrorBanner message={s.error} /> : null}
      <Field label="Kurs adı" value={v.name} onChangeText={(t) => setV({ ...v, name: t })} error={errors.name} />
      <Text style={styles.label}>Kurs türü</Text>
      {data.types.length === 0 ? <Text style={styles.meta}>Önce Ayarlar'dan bir kurs türü ekleyin.</Text> : (
        <View style={styles.wrap}>{data.types.map((t) => <Chip key={t.id} label={t.name} selected={v.courseTypeId === t.id} onPress={() => setV({ ...v, courseTypeId: t.id })} />)}</View>
      )}
      {errors.courseTypeId ? <Text style={styles.err}>{errors.courseTypeId}</Text> : null}
      <Text style={styles.label}>Ders biçimi</Text>
      <View style={styles.wrap}>{KINDS.map((k) => <Chip key={k.key} label={k.label} selected={v.kind === k.key} onPress={() => setV({ ...v, kind: k.key })} />)}</View>
      <Field label="Ücret (₺)" value={v.price} onChangeText={(t) => setV({ ...v, price: t })} error={errors.price} keyboardType="decimal-pad" />
      <Field label="Kontenjan" value={v.capacity} onChangeText={(t) => setV({ ...v, capacity: t })} error={errors.capacity} keyboardType="number-pad" />
      <Field label="Başlangıç (yyyy-aa-gg)" value={v.startDate} onChangeText={(t) => setV({ ...v, startDate: t })} error={errors.startDate} autoCapitalize="none" keyboardType="numbers-and-punctuation" />
      <Field label="Bitiş (isteğe bağlı)" value={v.endDate} onChangeText={(t) => setV({ ...v, endDate: t })} error={errors.endDate} autoCapitalize="none" keyboardType="numbers-and-punctuation" />
      <Button title="Kursu ekle" onPress={submit} loading={s.busy} />
    </>
  );
}

const styles = StyleSheet.create({
  tabs: { flexDirection: 'row', gap: 8 },
  wrap: { flexDirection: 'row', flexWrap: 'wrap', gap: 8 },
  name: { fontSize: 15, fontWeight: '600', color: colors.text },
  meta: { fontSize: 12, color: colors.muted },
  label: { fontSize: 13, fontWeight: '600', color: colors.text },
  err: { fontSize: 12, color: '#B91C1C' },
});
