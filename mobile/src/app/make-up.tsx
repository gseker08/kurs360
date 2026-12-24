import { useState } from 'react';
import { Text, View } from 'react-native';
import { useLocalSearchParams, useRouter } from 'expo-router';
import { useAuth } from '@/auth/AuthContext';
import { ApiError } from '@/api/client';
import type { Classroom } from '@/api/types';
import { Button, Card, Chip, ErrorBanner, Field, Screen } from '@/components/ui';
import { describeConflicts, isConflictResponse } from '@/lib/calendar';
import { buildMakeUpRequest, type FormErrors, type MakeUpFormValues } from '@/lib/forms';
import { toDateString } from '@/lib/dates';
import { describeError } from '@/lib/useQuery';
import { colors } from '@/theme';

/** İptal edilen bir ders için telafi dersi planlar. Süre, eğitmen ve sınıf iptal edilen dersten gelir. */
export default function MakeUp() {
  const { sessionId, course, when } = useLocalSearchParams<{ sessionId: string; course?: string; when?: string }>();
  const { api } = useAuth();
  const router = useRouter();
  const [v, setV] = useState<MakeUpFormValues>({ date: toDateString(new Date()), time: '09:00' });
  const [classroomId, setClassroomId] = useState<string | null>(null);
  const [errors, setErrors] = useState<FormErrors<MakeUpFormValues>>({});
  const [apiError, setApiError] = useState<string | null>(null);
  const [conflict, setConflict] = useState<{ lines: string[]; free: Classroom[]; instructorBusy: boolean } | null>(null);
  const [busy, setBusy] = useState(false);

  const submit = async () => {
    const { request, errors: e } = buildMakeUpRequest(v, classroomId);
    setErrors(e); setApiError(null); setConflict(null);
    if (!request) return;
    setBusy(true);
    try {
      await api.makeUpSession(sessionId, request);
      router.back();
    } catch (err) {
      if (err instanceof ApiError && err.status === 409 && isConflictResponse(err.body)) {
        setConflict({ lines: describeConflicts(err.body), free: err.body.freeClassrooms, instructorBusy: err.body.conflicts.some((c) => c.reason === 'Instructor') });
      } else setApiError(describeError(err));
    } finally { setBusy(false); }
  };

  return (
    <Screen edges={['bottom']}>
      <Card>
        <Text style={{ fontSize: 14, fontWeight: '600', color: colors.text }}>{course ?? 'Ders'}</Text>
        <Text style={{ fontSize: 12, color: colors.muted }}>İptal edilen ders: {when}. Telafi aynı sürede, aynı eğitmen ve sınıfla planlanır.</Text>
      </Card>
      <Field label="Tarih (yyyy-aa-gg)" value={v.date} onChangeText={(t) => setV({ ...v, date: t })} error={errors.date} autoCapitalize="none" keyboardType="numbers-and-punctuation" />
      <Field label="Saat (ss:dd)" value={v.time} onChangeText={(t) => setV({ ...v, time: t })} error={errors.time} keyboardType="numbers-and-punctuation" />
      {conflict ? (
        <Card tone="warn">
          <Text style={{ fontSize: 13, fontWeight: '600', color: '#7C2D12' }}>Çakışma var, telafi kaydedilmedi</Text>
          {conflict.lines.slice(0, 5).map((l) => <Text key={l} style={{ fontSize: 12, color: '#7C2D12' }}>{l}</Text>)}
          {conflict.instructorBusy ? (
            <Text style={{ fontSize: 12, color: '#7C2D12' }}>Eğitmen o saatte başka derste; saati değiştirin.</Text>
          ) : conflict.free.length > 0 ? (
            <>
              <Text style={{ fontSize: 12, color: '#7C2D12' }}>O saatte boş sınıflar (dokunup seçin):</Text>
              <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: 6 }}>
                {conflict.free.map((c) => <Chip key={c.id} label={c.name} selected={classroomId === c.id} onPress={() => { setClassroomId(c.id); setConflict(null); }} />)}
              </View>
            </>
          ) : <Text style={{ fontSize: 12, color: '#7C2D12' }}>Boş sınıf yok; başka bir saat deneyin.</Text>}
        </Card>
      ) : null}
      {classroomId && !conflict ? <Text style={{ fontSize: 12, color: colors.muted }}>Seçilen boş sınıf kullanılacak. Tekrar "Telafiyi planla"ya basın.</Text> : null}
      {apiError ? <ErrorBanner message={apiError} /> : null}
      <Button title="Telafiyi planla" onPress={submit} loading={busy} />
    </Screen>
  );
}
