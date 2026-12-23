import { useState } from 'react';
import { StyleSheet, Text, View } from 'react-native';
import { useRouter } from 'expo-router';
import { useAuth } from '@/auth/AuthContext';
import type { Campaign, CampaignReport, CampaignStatus } from '@/api/types';
import { Async, Button, Card, Empty, ErrorBanner, Header, Pill, Screen, SectionTitle } from '@/components/ui';
import { formatDayMonth } from '@/lib/dates';
import { CAMPAIGN_KIND_LABEL, CAMPAIGN_STATUS_LABEL, formatDiscount, formatTry } from '@/lib/format';
import { describeError, useQuery } from '@/lib/useQuery';
import { colors } from '@/theme';

const statusTone: Record<CampaignStatus, 'good' | 'info' | 'neutral' | 'warn'> = {
  Active: 'good', Planned: 'info', Ended: 'neutral', Disabled: 'neutral', Exhausted: 'warn',
};

export default function Campaigns() {
  const { api, isAdmin } = useAuth();
  const router = useRouter();
  const q = useQuery(async () => {
    const [campaigns, report, suggestions] = await Promise.all([api.campaigns(), api.campaignReport(), api.campaignSuggestions()]);
    return { campaigns, report: new Map(report.map((r) => [r.campaignId, r])), suggestions };
  }, []);

  const [busyId, setBusyId] = useState<string | null>(null);
  const [error, setError] = useState<{ id: string; message: string } | null>(null);
  const toggle = async (c: Campaign) => {
    setBusyId(c.id); setError(null);
    try {
      await api.saveCampaign({
        name: c.name, kind: c.kind, discountType: c.discountType, value: c.value, startDate: c.startDate, endDate: c.endDate,
        courseIds: c.courseIds.length ? c.courseIds : null, maxUses: c.maxUses, isEnabled: !c.isEnabled,
      }, c.id);
      await q.reload();
    } catch (e) { setError({ id: c.id, message: describeError(e) }); } finally { setBusyId(null); }
  };
  const card = (c: Campaign, r?: CampaignReport, compact?: boolean) => (
    <CampaignCard key={c.id} c={c} r={r} compact={compact} busy={busyId === c.id} error={error?.id === c.id ? error.message : null}
      onEdit={isAdmin ? () => router.push({ pathname: '/campaign-form', params: { id: c.id } }) : undefined} onToggle={() => { void toggle(c); }} />
  );

  return (
    <Screen refreshing={q.refreshing} onRefresh={q.refresh}>
      <Header title="Kampanyalar" right={isAdmin ? <Button small title="+ Kampanya" onPress={() => router.push('/campaign-form')} /> : undefined} />
      <Async q={q}>
        {({ campaigns, report, suggestions }) => {
          const active = campaigns.filter((c) => c.status === 'Active');
          const others = campaigns.filter((c) => c.status !== 'Active');
          const s = suggestions[0];
          return (
            <>
              {s ? (
                <Card tone="accent">
                  <Text style={styles.kicker}>ÖNERİ · BOŞ KONTENJAN</Text>
                  <Text style={styles.name}>{s.courseName} kursunda {s.freeSeats} boş yer var</Text>
                  <Text style={styles.meta}>
                    Doluluk {s.enrolled}/{s.capacity}. %{s.suggestedPercent} erken kayıt indirimi önerilir
                    {s.nextSessionAt ? ` · sonraki ders ${formatDayMonth(s.nextSessionAt.slice(0, 10))}` : ''}.
                    {suggestions.length > 1 ? ` (+${suggestions.length - 1} öneri daha)` : ''}
                  </Text>
                  {isAdmin ? (
                    <Button small title="Kampanyayı başlat" onPress={() => router.push({ pathname: '/campaign-form', params: { name: `${s.courseName} erken kayıt`, percent: String(s.suggestedPercent), courseId: s.courseId, kind: 'EmptySeat' } })} />
                  ) : null}
                </Card>
              ) : null}

              <SectionTitle>Aktif kampanyalar</SectionTitle>
              {active.length === 0 ? <Empty>Aktif kampanya yok.</Empty> : active.map((c) => card(c, report.get(c.id)))}

              {others.length > 0 ? <SectionTitle>Diğer kampanyalar</SectionTitle> : null}
              {others.map((c) => card(c, report.get(c.id), true))}
            </>
          );
        }}
      </Async>
    </Screen>
  );
}

function CampaignCard({ c, r, compact, busy, error, onEdit, onToggle }: { c: Campaign; r?: CampaignReport; compact?: boolean; busy: boolean; error: string | null; onEdit?: () => void; onToggle: () => void }) {
  return (
    <Card>
      <View style={styles.between}>
        <View style={{ flex: 1, gap: 2 }}>
          <Text style={styles.name}>{c.name}</Text>
          <Text style={styles.meta}>
            {formatDiscount(c)} · {CAMPAIGN_KIND_LABEL[c.kind]} · {c.courseIds.length === 0 ? 'tüm kurslar' : `${c.courseIds.length} kurs`}
            {c.endDate ? ` · ${formatDayMonth(c.endDate)}'a kadar` : ''}
            {c.maxUses ? ` · ${c.usedCount}/${c.maxUses} hak` : ''}
          </Text>
        </View>
        <Pill tone={statusTone[c.status]} label={CAMPAIGN_STATUS_LABEL[c.status]} />
      </View>
      {!compact && r ? (
        <View style={styles.stats}>
          <Stat label="Kayıt" value={String(r.enrollmentCount)} />
          <Stat label="Net gelir" value={formatTry(r.netRevenue)} />
          <Stat label="İndirim" value={formatTry(r.discountGiven)} />
        </View>
      ) : null}
      {error ? <ErrorBanner message={error} /> : null}
      {onEdit ? (
        <View style={{ flexDirection: 'row', gap: 8 }}>
          <Button small variant="secondary" title="Düzenle" onPress={onEdit} />
          <Button small variant={c.isEnabled ? 'danger' : 'secondary'} title={c.isEnabled ? 'Kapat' : 'Yeniden aç'} loading={busy} onPress={onToggle} />
        </View>
      ) : null}
    </Card>
  );
}

function Stat({ label, value }: { label: string; value: string }) {
  return <View style={{ flex: 1, gap: 2 }}><Text style={styles.meta}>{label}</Text><Text style={styles.statValue} numberOfLines={1} adjustsFontSizeToFit>{value}</Text></View>;
}

const styles = StyleSheet.create({
  kicker: { fontSize: 12, fontWeight: '600', color: '#3730A3' },
  name: { fontSize: 14, fontWeight: '600', color: colors.text },
  meta: { fontSize: 12, color: colors.muted },
  between: { flexDirection: 'row', justifyContent: 'space-between', alignItems: 'flex-start', gap: 8 },
  stats: { flexDirection: 'row', gap: 8 },
  statValue: { fontSize: 16, fontWeight: '700', color: colors.text },
});
