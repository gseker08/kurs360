import { useState } from 'react';
import { Text, View } from 'react-native';
import { useLocalSearchParams, useRouter } from 'expo-router';
import { useAuth } from '@/auth/AuthContext';
import { ApiError } from '@/api/client';
import type { Classroom, DayOfWeekName } from '@/api/types';
import { Async, Button, Card, Chip, Empty, ErrorBanner, Field, Screen } from '@/components/ui';
import { describeConflicts, isConflictResponse } from '@/lib/calendar';
import { toDateString } from '@/lib/dates';
import { buildSessionRequest, type FormErrors, type SessionFormValues } from '@/lib/forms';
import { describeError, useQuery } from '@/lib/useQuery';
import { colors } from '@/theme';

const DAY_CHOICES: { name: DayOfWeekName; label: string }[] = [
  { name: 'Monday', label: 'Pzt' }, { name: 'Tuesday', label: 'Sal' }, { name: 'Wednesday', label: 'Çar' }, { name: 'Thursday', label: 'Per' },
  { name: 'Friday', label: 'Cum' }, { name: 'Saturday', label: 'Cmt' }, { name: 'Sunday', label: 'Paz' },
];

export default function NewSession() {
  const { date } = useLocalSearchParams<{ date?: string }>();
  const { api } = useAuth();
  const router = useRouter();
  const q = useQuery(async () => {
    const [courses, instructors, classrooms] = await Promise.all([api.courses(), api.instructors(), api.classrooms()]);
    return { courses, instructors, classrooms };
  }, []);

  const [v, setV] = useState<SessionFormValues>({
    courseId: '', instructorId: '', classroomId: '', date: date ?? toDateString(new Date()), time: '09:00', duration: '90',
    repeat: false, days: [], until: '',
  });
  const [errors, setErrors] = useState<FormErrors<SessionFormValues>>({});
  const [apiError, setApiError] = useState<string | null>(null);
  const [conflict, setConflict] = useState<{ lines: string[]; free: Classroom[]; instructorBusy: boolean } | null>(null);
  const [busy, setBusy] = useState(false);

  const set = <K extends keyof SessionFormValues>(k: K, value: SessionFormValues[K]) => setV((p) => ({ ...p, [k]: value }));
  const toggleDay = (d: DayOfWeekName) => set('days', v.days.includes(d) ? v.days.filter((x) => x !== d) : [...v.days, d]);

  const submit = async () => {
    const { request, errors: e } = buildSessionRequest(v);
    setErrors(e); setApiError(null); setConflict(null);
    if (!request) return;
    setBusy(true);
    try {
      await api.createSessions(request);
      router.back();
    } catch (err) {
      if (err instanceof ApiError && isConflictResponse(err.body)) setConflict({ lines: describeConflicts(err.body), free: err.body.freeClassrooms, instructorBusy: err.body.conflicts.some((c) => c.reason === 'Instructor') });
      else setApiError(describeError(err));
    } finally { setBusy(false); }
  };

  return (
    <Screen edges={['bottom']}>
      <Async q={q}>
        {({ courses, instructors, classrooms }) => (
          <>
            {courses.length === 0 || instructors.length === 0 || classrooms.length === 0 ? (
              <Card tone="warn">
                <Text style={{ color: '#7C2D12', fontSize: 13 }}>Ders planlamak için önce en az bir kurs, eğitmen ve sınıf tanımlı olmalı.</Text>
                <Button small variant="secondary" title="Tanımlara git" onPress={() => router.push('/catalog')} />
              </Card>
            ) : null}
            <Picker label="Kurs" error={errors.courseId} items={courses.map((c) => ({ id: c.id, name: c.name }))} value={v.courseId} onChange={(id) => set('courseId', id)} />
            <Picker label="Eğitmen" error={errors.instructorId} items={instructors.map((i) => ({ id: i.id, name: i.fullName }))} value={v.instructorId} onChange={(id) => set('instructorId', id)} />
            <Picker label="Sınıf" error={errors.classroomId} items={classrooms.map((c) => ({ id: c.id, name: c.name }))} value={v.classroomId} onChange={(id) => { set('classroomId', id); setConflict(null); }} />
            <Field label="Tarih (yyyy-aa-gg)" value={v.date} onChangeText={(t) => set('date', t)} error={errors.date} autoCapitalize="none" keyboardType="numbers-and-punctuation" />
            <View style={{ flexDirection: 'row', gap: 12 }}>
              <View style={{ flex: 1 }}><Field label="Saat (ss:dd)" value={v.time} onChangeText={(t) => set('time', t)} error={errors.time} keyboardType="numbers-and-punctuation" /></View>
              <View style={{ flex: 1 }}><Field label="Süre (dakika)" value={v.duration} onChangeText={(t) => set('duration', t)} error={errors.duration} keyboardType="number-pad" /></View>
            </View>
            <View style={{ flexDirection: 'row', gap: 8 }}>
              <Chip label="Tek ders" selected={!v.repeat} onPress={() => set('repeat', false)} />
              <Chip label="Her hafta tekrarla" selected={v.repeat} onPress={() => set('repeat', true)} />
            </View>
            {v.repeat ? (
              <>
                <View style={{ gap: 6 }}>
                  <Text style={{ fontSize: 13, fontWeight: '500', color: colors.text }}>Günler (boşsa ilk dersin günü)</Text>
                  <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: 6 }}>
                    {DAY_CHOICES.map((d) => <Chip key={d.name} label={d.label} selected={v.days.includes(d.name)} onPress={() => toggleDay(d.name)} />)}
                  </View>
                </View>
                <Field label="Şu tarihe kadar (yyyy-aa-gg)" value={v.until} onChangeText={(t) => set('until', t)} error={errors.until} autoCapitalize="none" keyboardType="numbers-and-punctuation" />
              </>
            ) : null}

            {conflict ? (
              <Card tone="warn">
                <Text style={{ fontSize: 13, fontWeight: '600', color: '#7C2D12' }}>Çakışma var, hiçbir ders kaydedilmedi</Text>
                {conflict.lines.slice(0, 5).map((l) => <Text key={l} style={{ fontSize: 12, color: '#7C2D12' }}>{l}</Text>)}
                {conflict.lines.length > 5 ? <Text style={{ fontSize: 12, color: '#7C2D12' }}>… ve {conflict.lines.length - 5} çakışma daha</Text> : null}
                {conflict.instructorBusy ? (
            <Text style={{ fontSize: 12, color: '#7C2D12' }}>Eğitmen o saatte başka derste; saati ya da eğitmeni değiştirin.</Text>
          ) : conflict.free.length > 0 ? (
                  <>
                    <Text style={{ fontSize: 12, color: '#7C2D12' }}>O saatlerde boş sınıflar (dokunup seçin):</Text>
                    <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: 6 }}>
                      {conflict.free.map((c) => <Chip key={c.id} label={c.name} onPress={() => { set('classroomId', c.id); setConflict(null); }} />)}
                    </View>
                  </>
                ) : <Text style={{ fontSize: 12, color: '#7C2D12' }}>Boş sınıf yok; saati ya da eğitmeni değiştirin.</Text>}
              </Card>
            ) : null}
            {apiError ? <ErrorBanner message={apiError} /> : null}
            <Button title={v.repeat ? 'Dersleri planla' : 'Dersi planla'} onPress={submit} loading={busy} />
          </>
        )}
      </Async>
    </Screen>
  );
}

function Picker({ label, items, value, onChange, error }: { label: string; items: { id: string; name: string }[]; value: string; onChange: (id: string) => void; error?: string }) {
  return (
    <View style={{ gap: 6 }}>
      <Text style={{ fontSize: 13, fontWeight: '500', color: colors.text }}>{label}</Text>
      {items.length === 0 ? <Empty>Kayıt yok.</Empty> : (
        <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: 6 }}>
          {items.map((i) => <Chip key={i.id} label={i.name} selected={value === i.id} onPress={() => onChange(i.id)} />)}
        </View>
      )}
      {error ? <Text style={{ fontSize: 12, color: colors.danger }}>{error}</Text> : null}
    </View>
  );
}
