import { Tabs } from 'expo-router';
import { tabOptions as tab } from '@/components/tabs';
import { colors } from '@/theme';

export default function AdminTabs() {
  return (
    <Tabs screenOptions={{ headerShown: false, tabBarActiveTintColor: colors.accent, tabBarInactiveTintColor: colors.muted }}>
      <Tabs.Screen name="home" options={tab('Ana sayfa', 'home-outline')} />
      <Tabs.Screen name="calendar" options={tab('Takvim', 'calendar-outline')} />
      <Tabs.Screen name="payments" options={tab('Ödemeler', 'card-outline')} />
      <Tabs.Screen name="campaigns" options={tab('Kampanyalar', 'pricetag-outline')} />
    </Tabs>
  );
}
