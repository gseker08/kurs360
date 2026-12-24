import { useState } from 'react';
import { KeyboardAvoidingView, Platform, StyleSheet, Text, View } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';
import { useAuth } from '@/auth/AuthContext';
import { Button, ErrorBanner, Field } from '@/components/ui';
import { describeError } from '@/lib/useQuery';
import { colors } from '@/theme';

export default function Login() {
  const { login } = useAuth();
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const submit = async () => {
    if (!email.trim() || !password) { setError('E-posta ve şifre girin.'); return; }
    setBusy(true); setError(null);
    try { await login(email, password); } catch (e) { setError(describeError(e)); } finally { setBusy(false); }
  };

  return (
    <SafeAreaView style={styles.screen}>
      <KeyboardAvoidingView behavior={Platform.OS === 'ios' ? 'padding' : undefined} style={styles.body}>
        <View style={{ gap: 4 }}>
          <Text style={styles.brand}>Kurs360</Text>
          <Text style={styles.tagline}>Takvim, ödeme ve kampanyalar tek uygulamada.</Text>
        </View>
        <View style={{ gap: 14 }}>
          <Field label="E-posta" value={email} onChangeText={setEmail} autoCapitalize="none" autoComplete="email" keyboardType="email-address" textContentType="username" />
          <Field label="Şifre" value={password} onChangeText={setPassword} secureTextEntry autoComplete="password" textContentType="password" onSubmitEditing={submit} />
          {error ? <ErrorBanner message={error} /> : null}
          <Button title="Giriş yap" onPress={submit} loading={busy} />
          <Text style={styles.hint}>Şifrenizi mi unuttunuz? Kurumunuz size yeni bir şifre verebilir.</Text>
        </View>
      </KeyboardAvoidingView>
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  screen: { flex: 1, backgroundColor: colors.bg },
  body: { flex: 1, justifyContent: 'center', padding: 24, gap: 32 },
  brand: { fontSize: 32, fontWeight: '800', color: colors.accent },
  hint: { fontSize: 13, color: colors.muted, textAlign: 'center' },
  tagline: { fontSize: 15, color: colors.muted },
});
