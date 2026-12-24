import { useState } from 'react';
import { Alert, Text, View } from 'react-native';
import { Button, ErrorBanner, Field } from '@/components/ui';
import { describeError } from '@/lib/useQuery';
import { colors } from '@/theme';

/** Şifresini unutan kişiye yeni şifre verme: düğme, basılınca satır içi forma dönüşür. */
export function ResetPassword({ reset }: { reset: (password: string) => Promise<{ email: string }> }) {
  const [password, setPassword] = useState<string | null>(null); // null: form kapalı
  const [fieldError, setFieldError] = useState<string>();
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const close = () => { setPassword(null); setFieldError(undefined); setError(null); };

  if (password === null) return <Button small variant="secondary" title="Şifre sıfırla" onPress={() => setPassword('')} />;

  const submit = async () => {
    setError(null);
    if (password.length < 8) { setFieldError('Şifre en az 8 karakter olmalı.'); return; }
    setFieldError(undefined); setBusy(true);
    try {
      const { email } = await reset(password);
      close();
      Alert.alert('Şifre sıfırlandı', `Giriş e-postası: ${email}\nYeni şifreyi kişiye iletin. Açık oturumları kapatıldı.`);
    } catch (e) { setError(describeError(e)); } finally { setBusy(false); }
  };
  return (
    <View style={{ gap: 8 }}>
      <Text style={{ fontSize: 12, color: colors.muted }}>Kişinin açık oturumları kapanır ve yeni şifreyle girmesi gerekir.</Text>
      {error ? <ErrorBanner message={error} /> : null}
      <Field label="Yeni şifre (en az 8 karakter)" value={password} onChangeText={setPassword} error={fieldError} autoCapitalize="none" secureTextEntry />
      <View style={{ flexDirection: 'row', gap: 8 }}>
        <Button small title="Şifreyi kaydet" onPress={submit} loading={busy} />
        <Button small variant="secondary" title="Vazgeç" onPress={close} />
      </View>
    </View>
  );
}
