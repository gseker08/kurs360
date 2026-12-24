import { Stack } from 'expo-router';
import { StatusBar } from 'expo-status-bar';
import { ActivityIndicator, View } from 'react-native';
import { SafeAreaProvider } from 'react-native-safe-area-context';
import { AuthProvider, useAuth } from '@/auth/AuthContext';
import { colors } from '@/theme';

function Routes() {
  const { status, isStaff, isParent, isAdmin } = useAuth();
  if (status === 'loading') {
    return <View style={{ flex: 1, alignItems: 'center', justifyContent: 'center' }}><ActivityIndicator /></View>;
  }
  const signedIn = status === 'signedIn';
  const modal = { headerShown: true, presentation: 'modal' as const, headerTintColor: colors.text };
  return (
    <Stack screenOptions={{ headerShown: false, contentStyle: { backgroundColor: colors.bg } }}>
      <Stack.Protected guard={!signedIn}>
        <Stack.Screen name="login" />
        {/* Girişte "index" de kapanır ve yönlendirici rolün ilk ekranına (yönetici ya da veli) kendisi geçer. */}
        <Stack.Screen name="index" />
      </Stack.Protected>
      <Stack.Protected guard={signedIn && isStaff}>
        <Stack.Screen name="(admin)" />
        <Stack.Screen name="settings" options={{ headerShown: true, title: 'Kurum ayarları', headerTintColor: colors.text }} />
        <Stack.Screen name="catalog" options={{ headerShown: true, title: 'Kurs, eğitmen, sınıf', headerTintColor: colors.text }} />
        <Stack.Screen name="new-session" options={{ ...modal, title: 'Ders ekle' }} />
        <Stack.Screen name="people" options={{ headerShown: true, title: 'Öğrenci ve veliler', headerTintColor: colors.text }} />
        <Stack.Screen name="enroll" options={{ ...modal, title: 'Yeni kayıt' }} />
        <Stack.Screen name="make-up" options={{ ...modal, title: 'Telafi dersi' }} />
        <Stack.Screen name="record-payment" options={{ ...modal, title: 'Tahsilat gir' }} />
      </Stack.Protected>
      <Stack.Protected guard={signedIn && isAdmin}>
        <Stack.Screen name="campaign-form" options={({ route }) => ({ ...modal, title: (route.params as { id?: string } | undefined)?.id ? 'Kampanyayı düzenle' : 'Yeni kampanya' })} />
        <Stack.Screen name="staff" options={{ headerShown: true, title: 'Personel hesapları', headerTintColor: colors.text }} />
      </Stack.Protected>
      <Stack.Protected guard={signedIn && isParent}>
        <Stack.Screen name="(parent)" />
      </Stack.Protected>
      {/* Rol ekranlarından sonra gelmeli: girişten sonra ilk açık ekran gösterilir. */}
      <Stack.Protected guard={signedIn}>
        <Stack.Screen name="change-password" options={{ ...modal, title: 'Şifre değiştir' }} />
      </Stack.Protected>
    </Stack>
  );
}

export default function RootLayout() {
  return (
    <SafeAreaProvider>
      <AuthProvider>
        <StatusBar style="dark" />
        <Routes />
      </AuthProvider>
    </SafeAreaProvider>
  );
}
