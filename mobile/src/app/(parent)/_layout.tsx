import { Tabs } from 'expo-router';
import { tabOptions as tab } from '@/components/tabs';
import { colors } from '@/theme';

export default function ParentTabs() {
  return (
    <Tabs screenOptions={{ headerShown: false, tabBarActiveTintColor: colors.accent, tabBarInactiveTintColor: colors.muted }}>
      <Tabs.Screen name="family" options={tab('Ana sayfa', 'home-outline')} />
      <Tabs.Screen name="family-calendar" options={tab('Takvim', 'calendar-outline')} />
      <Tabs.Screen name="family-payments" options={tab('Ödemeler', 'card-outline')} />
    </Tabs>
  );
}
