import { useRouter } from 'expo-router';
import { useState } from 'react';
import { Alert, Text } from 'react-native';
import { useAuth } from '@/auth/AuthContext';
import { Button, ErrorBanner, Field, Screen } from '@/components/ui';
import { validatePasswordChange, type FormErrors, type PasswordFormValues } from '@/lib/forms';
import { describeError } from '@/lib/useQuery';
import { colors } from '@/theme';

/** Giriş yapan herkes (yönetici, personel, veli, öğrenci) kendi şifresini değiştirir. */
export default function ChangePassword() {
  const { changePassword } = useAuth();
  const router = useRouter();
  const [v, setV] = useState<PasswordFormValues>({ current: '', next: '', repeat: '' });
  const [errors, setErrors] = useState<FormErrors<PasswordFormValues>>({});
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const submit = async () => {
    const e = validatePasswordChange(v);
    setErrors(e); setError(null);
    if (Object.keys(e).length) return;
    setBusy(true);
    try {
      await changePassword(v.current, v.next);
      Alert.alert('Şifreniz değişti', 'Diğer cihazlardaki oturumlarınız kapatıldı.');
      router.back();
    } catch (err) { setError(describeError(err)); } finally { setBusy(false); }
  };

  return (
    <Screen edges={['bottom']}>
      <Field label="Mevcut şifre" value={v.current} onChangeText={(t) => setV({ ...v, current: t })} error={errors.current} autoCapitalize="none" secureTextEntry textContentType="password" />
      <Field label="Yeni şifre (en az 8 karakter)" value={v.next} onChangeText={(t) => setV({ ...v, next: t })} error={errors.next} autoCapitalize="none" secureTextEntry textContentType="newPassword" />
      <Field label="Yeni şifre (tekrar)" value={v.repeat} onChangeText={(t) => setV({ ...v, repeat: t })} error={errors.repeat} autoCapitalize="none" secureTextEntry textContentType="newPassword" />
      <Text style={{ fontSize: 12, color: colors.muted }}>Değiştirince diğer cihazlardaki oturumlarınız kapanır.</Text>
      {error ? <ErrorBanner message={error} /> : null}
      <Button title="Şifreyi değiştir" onPress={submit} loading={busy} />
    </Screen>
  );
}
