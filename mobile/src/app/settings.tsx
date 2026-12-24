import { useRouter } from 'expo-router';
import { useState } from 'react';
import { StyleSheet, Switch, Text, View } from 'react-native';
import { useAuth } from '@/auth/AuthContext';
import type { InstitutionSettings } from '@/api/types';
import { Async, Button, Card, Chip, ErrorBanner, Field, Screen, SectionTitle } from '@/components/ui';
import { describeError, useQuery } from '@/lib/useQuery';
import { colors } from '@/theme';

const TOGGLES: { key: keyof InstitutionSettings; title: string; hint: string }[] = [
  { key: 'parentAccessEnabled', title: 'Veli / öğrenci erişimi', hint: 'Açıkken veliler takvim, borç ve kampanyaları görür. Kapatınca açık oturumlar da kapanır.' },
  { key: 'onlinePaymentEnabled', title: 'Online ödeme', hint: 'Kartla taksit ödeme (ödeme sağlayıcısı bağlandığında).' },
  { key: 'whatsAppNotificationsEnabled', title: 'WhatsApp bildirimleri', hint: 'Ders hatırlatma ve ödeme linki.' },
  { key: 'campaignSuggestionsEnabled', title: 'Kampanya önerileri', hint: 'Boş kontenjan için otomatik öneri.' },
];

export default function Settings() {
  const router = useRouter();
  const { api, isAdmin, logout, session } = useAuth();
  const q = useQuery(async () => {
    const [settings, types] = await Promise.all([api.settings(), api.courseTypes()]);
    return { settings, types };
  }, []);
  const [override, setOverride] = useState<InstitutionSettings | null>(null);
  const [typeName, setTypeName] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [typeError, setTypeError] = useState<string | null>(null);

  const toggle = async (current: InstitutionSettings, key: keyof InstitutionSettings, value: boolean) => {
    const next = { ...current, [key]: value };
    setOverride(next); setError(null);
    try { setOverride(await api.saveSettings(next)); } catch (e) { setOverride(current); setError(describeError(e)); }
  };

  const addType = async () => {
    if (!typeName.trim()) return;
    try { setTypeError(null); await api.addCourseType(typeName.trim()); setTypeName(''); await q.reload(); } catch (e) { setTypeError(describeError(e)); }
  };

  return (
    <Screen edges={['bottom']}>
      <Async q={q}>
        {({ settings, types }) => {
          const s = override ?? settings;
          return (
            <>
              {error ? <ErrorBanner message={error} /> : null}
              <SectionTitle>Modüller</SectionTitle>
              <Card>
                {TOGGLES.map((t) => (
                  <View key={t.key} style={styles.row}>
                    <View style={{ flex: 1, gap: 2 }}>
                      <Text style={styles.name}>{t.title}</Text>
                      <Text style={styles.meta}>{t.hint}</Text>
                    </View>
                    <Switch accessibilityLabel={t.title} value={s[t.key]} disabled={!isAdmin} onValueChange={(on) => { void toggle(s, t.key, on); }} />
                  </View>
                ))}
                {!isAdmin ? <Text style={styles.meta}>Ayarları yalnızca yönetici değiştirebilir.</Text> : null}
              </Card>

              <SectionTitle>Tanımlar</SectionTitle>
              <Button variant="secondary" title="Kurs, eğitmen ve sınıfları yönet" onPress={() => router.push('/catalog')} />
              <Button variant="secondary" title="Öğrenci ve veliler" onPress={() => router.push('/people')} />
              {isAdmin ? <Button variant="secondary" title="Personel hesapları" onPress={() => router.push('/staff')} /> : null}

              <SectionTitle>Kurs türleri</SectionTitle>
              <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: 8 }}>
                {types.map((t) => <Chip key={t.id} label={t.name} />)}
              </View>
              {isAdmin ? (
                <View style={{ flexDirection: 'row', gap: 8, alignItems: 'flex-end' }}>
                  <View style={{ flex: 1 }}><Field label="Yeni tür" value={typeName} onChangeText={setTypeName} /></View>
                  <Button title="Ekle" onPress={addType} disabled={!typeName.trim()} />
                </View>
              ) : null}

              {typeError ? <ErrorBanner message={typeError} /> : null}

              <SectionTitle>Hesap</SectionTitle>
              <Card>
                <Text style={styles.name}>{session?.fullName}</Text>
                <Text style={styles.meta}>{session?.role === 'Admin' ? 'Yönetici' : 'Personel'}</Text>
                <Button variant="secondary" title="Şifre değiştir" onPress={() => router.push('/change-password')} />
                <Button variant="secondary" title="Çıkış yap" onPress={() => { void logout(); }} />
              </Card>
            </>
          );
        }}
      </Async>
    </Screen>
  );
}

const styles = StyleSheet.create({
  row: { flexDirection: 'row', alignItems: 'center', gap: 12, paddingVertical: 4 },
  name: { fontSize: 14, fontWeight: '500', color: colors.text },
  meta: { fontSize: 12, color: colors.muted },
});
