import { ActivityIndicator, Pressable, RefreshControl, ScrollView, StyleSheet, Text, TextInput, View, type StyleProp, type TextInputProps, type ViewStyle } from 'react-native';
import { SafeAreaView } from 'react-native-safe-area-context';
import type { ReactNode } from 'react';
import { colors, radius, spacing } from '@/theme';
import type { QueryState } from '@/lib/useQuery';

export function Screen({ children, refreshing, onRefresh, footer, edges }: {
  children: ReactNode; refreshing?: boolean; onRefresh?: () => void; footer?: ReactNode; edges?: ('top' | 'bottom')[];
}) {
  return (
    <SafeAreaView style={styles.screen} edges={edges ?? ['top']}>
      <ScrollView
        contentContainerStyle={styles.content}
        keyboardShouldPersistTaps="handled"
        refreshControl={onRefresh ? <RefreshControl refreshing={!!refreshing} onRefresh={onRefresh} /> : undefined}
      >
        {children}
      </ScrollView>
      {footer}
    </SafeAreaView>
  );
}

export function Header({ title, subtitle, right }: { title: string; subtitle?: string; right?: ReactNode }) {
  return (
    <View style={styles.header}>
      <View style={{ flex: 1, gap: 2 }}>
        {subtitle ? <Text style={styles.subtitle}>{subtitle}</Text> : null}
        <Text accessibilityRole="header" style={styles.title}>{title}</Text>
      </View>
      {right}
    </View>
  );
}

export function Card({ children, style, tone }: { children: ReactNode; style?: StyleProp<ViewStyle>; tone?: 'warn' | 'accent' | 'dark' }) {
  return <View style={[styles.card, tone === 'warn' && styles.cardWarn, tone === 'accent' && styles.cardAccent, tone === 'dark' && styles.cardDark, style]}>{children}</View>;
}

export function SectionTitle({ children, action }: { children: string; action?: ReactNode }) {
  return (
    <View style={styles.sectionRow}>
      <Text accessibilityRole="header" style={styles.section}>{children}</Text>
      {action}
    </View>
  );
}

export function Button({ title, onPress, variant = 'primary', disabled, loading, small }: {
  title: string; onPress: () => void; variant?: 'primary' | 'secondary' | 'danger'; disabled?: boolean; loading?: boolean; small?: boolean;
}) {
  const off = disabled || loading;
  return (
    <Pressable
      accessibilityRole="button"
      accessibilityState={{ disabled: !!off }}
      disabled={off}
      onPress={onPress}
      style={({ pressed }) => [styles.btn, small && styles.btnSmall, variant === 'secondary' && styles.btnSecondary, variant === 'danger' && styles.btnDanger, off && { opacity: 0.5 }, pressed && { opacity: 0.8 }]}
    >
      {loading ? <ActivityIndicator color={variant === 'primary' ? '#fff' : colors.text} /> : (
        <Text style={[styles.btnText, variant !== 'primary' && { color: variant === 'danger' ? colors.danger : colors.text }]}>{title}</Text>
      )}
    </Pressable>
  );
}

export function Chip({ label, selected, onPress }: { label: string; selected?: boolean; onPress?: () => void }) {
  return (
    <Pressable accessibilityRole="button" accessibilityState={{ selected: !!selected }} onPress={onPress}
      style={[styles.chip, selected && styles.chipOn]}>
      <Text style={[styles.chipText, selected && { color: '#fff' }]}>{label}</Text>
    </Pressable>
  );
}

export function Pill({ label, tone = 'neutral' }: { label: string; tone?: 'neutral' | 'good' | 'warn' | 'bad' | 'info' }) {
  const t = pillTones[tone];
  return <View style={[styles.pill, { backgroundColor: t.bg }]}><Text style={[styles.pillText, { color: t.fg }]}>{label}</Text></View>;
}
const pillTones = {
  neutral: { bg: colors.line, fg: colors.muted },
  good: { bg: colors.successSoft, fg: colors.success },
  warn: { bg: '#FFEDD5', fg: '#9A3412' },
  bad: { bg: '#FEE2E2', fg: '#991B1B' },
  info: { bg: '#E0E7FF', fg: '#3730A3' },
};

export function Field({ label, error, ...input }: TextInputProps & { label: string; error?: string }) {
  return (
    <View style={{ gap: 4 }}>
      <Text style={styles.label}>{label}</Text>
      <TextInput accessibilityLabel={label} placeholderTextColor="#8A909B" {...input} style={[styles.input, error ? { borderColor: colors.danger } : null]} />
      {error ? <Text style={styles.error}>{error}</Text> : null}
    </View>
  );
}

export function ErrorBanner({ message }: { message: string }) {
  return <View accessibilityRole="alert" style={styles.errorBanner}><Text style={styles.errorBannerText}>{message}</Text></View>;
}

export function Empty({ children }: { children: string }) {
  return <Text style={styles.empty}>{children}</Text>;
}

/** Yükleme ve hata durumlarını tek yerde yönetir; veri geldiğinde içeriği çizer. */
export function Async<T>({ q, children }: { q: QueryState<T>; children: (data: T) => ReactNode }) {
  // Yenileme başarısızsa eldeki veri kalır ama güncel olmadığı söylenir.
  if (q.data !== undefined) return <>{q.error ? <ErrorBanner message={`Güncellenemedi: ${q.error}`} /> : null}{children(q.data)}</>;
  if (q.loading) return <View style={{ padding: 32 }}><ActivityIndicator /></View>;
  return (
    <View style={{ gap: spacing.md, padding: spacing.lg }}>
      <ErrorBanner message={q.error ?? 'Veri yüklenemedi.'} />
      <Button title="Tekrar dene" variant="secondary" onPress={() => { void q.reload(); }} />
    </View>
  );
}

export const styles = StyleSheet.create({
  screen: { flex: 1, backgroundColor: colors.bg },
  content: { padding: spacing.xl, gap: spacing.lg, paddingBottom: 40 },
  header: { flexDirection: 'row', alignItems: 'center', gap: spacing.md },
  subtitle: { fontSize: 13, color: colors.muted },
  title: { fontSize: 22, fontWeight: '700', color: colors.text },
  card: { backgroundColor: colors.card, borderRadius: radius.md, padding: 14, gap: 10 },
  cardWarn: { backgroundColor: colors.dangerSoft, borderWidth: 1, borderColor: colors.dangerBorder },
  cardAccent: { backgroundColor: colors.accentSoft, borderWidth: 1, borderColor: '#C7D2FE' },
  cardDark: { backgroundColor: colors.dark },
  sectionRow: { flexDirection: 'row', justifyContent: 'space-between', alignItems: 'baseline' },
  section: { fontSize: 16, fontWeight: '600', color: colors.text },
  btn: { minHeight: 44, borderRadius: radius.sm, backgroundColor: colors.accent, alignItems: 'center', justifyContent: 'center', paddingHorizontal: 16 },
  btnSmall: { minHeight: 40, paddingHorizontal: 14 },
  btnSecondary: { backgroundColor: '#fff', borderWidth: 1, borderColor: '#D5D9E0' },
  btnDanger: { backgroundColor: '#fff', borderWidth: 1, borderColor: colors.dangerBorder },
  btnText: { color: '#fff', fontSize: 14, fontWeight: '600' },
  chip: { minHeight: 36, paddingHorizontal: 14, borderRadius: 18, borderWidth: 1, borderColor: '#D5D9E0', backgroundColor: '#fff', alignItems: 'center', justifyContent: 'center' },
  chipOn: { backgroundColor: colors.dark, borderColor: colors.dark },
  chipText: { fontSize: 13, fontWeight: '500', color: colors.text },
  pill: { paddingHorizontal: 8, paddingVertical: 4, borderRadius: 10, alignSelf: 'flex-start' },
  pillText: { fontSize: 11, fontWeight: '600' },
  label: { fontSize: 13, fontWeight: '500', color: colors.text },
  input: { minHeight: 44, borderWidth: 1, borderColor: '#D5D9E0', borderRadius: radius.sm, backgroundColor: '#fff', paddingHorizontal: 12, fontSize: 15, color: colors.text },
  error: { fontSize: 12, color: colors.danger },
  errorBanner: { backgroundColor: '#FEE2E2', borderRadius: radius.sm, padding: 12 },
  errorBannerText: { color: '#991B1B', fontSize: 13 },
  empty: { fontSize: 13, color: colors.muted, textAlign: 'center', paddingVertical: 16 },
});
