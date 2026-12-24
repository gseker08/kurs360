import { Alert } from 'react-native';
import { fireEvent, render, screen, waitFor } from '@testing-library/react-native';
import { ApiError } from '@/api/client';

const mockPush = jest.fn();
const mockBack = jest.fn();
let mockParams: Record<string, string> = {};
jest.mock('expo-router', () => ({ useRouter: () => ({ back: mockBack, push: mockPush }), useLocalSearchParams: () => mockParams, useFocusEffect: jest.fn() }));
const mockApi: Record<string, jest.Mock> = {};
jest.mock('@/auth/AuthContext', () => ({ useAuth: () => ({ api: mockApi, isAdmin: true }) }));

import CampaignForm from '@/app/campaign-form';
import Campaigns from '@/app/(admin)/campaigns';
import People from '@/app/people';
import StaffScreen from '@/app/staff';
import { WeekCalendar } from '@/components/WeekCalendar';
import { toDateString } from '@/lib/dates';

const campaign = { id: 'k1', name: 'Bahar', kind: 'General', discountType: 'FixedAmount', value: 1250.5, startDate: '2026-12-01', endDate: null, courseIds: ['c1'], maxUses: 5, isEnabled: false, status: 'Disabled', usedCount: 2 };
const body = { name: 'Bahar', kind: 'General', discountType: 'FixedAmount', value: 1250.5, startDate: '2026-12-01', endDate: null, courseIds: ['c1'], maxUses: 5 };
const ok = (v: unknown) => jest.fn().mockResolvedValue(v);

beforeEach(() => {
  jest.clearAllMocks();
  mockParams = {};
  for (const k of Object.keys(mockApi)) delete mockApi[k];
});

test('kampanya düzenlenir, kapalı kampanya kapalı kalır', async () => {
  mockParams = { id: 'k1' };
  Object.assign(mockApi, { campaign: ok(campaign), courses: ok([{ id: 'c1', name: 'Piyano' }]), saveCampaign: ok(campaign) });
  await render(<CampaignForm />);
  expect((await screen.findByLabelText('Tutar (₺)')).props.value).toBe('1250,5');
  await fireEvent.changeText(screen.getByLabelText('Kampanya adı'), 'Yaz');
  await fireEvent.press(screen.getByRole('button', { name: 'Değişiklikleri kaydet' }));
  await waitFor(() => expect(mockApi.saveCampaign).toHaveBeenCalledWith({ ...body, name: 'Yaz', isEnabled: false }, 'k1'));
  expect(mockBack).toHaveBeenCalled();
});

test('kampanya listeden açılıp kapatılır', async () => {
  Object.assign(mockApi, { campaigns: ok([campaign]), campaignReport: ok([]), campaignSuggestions: ok([]), saveCampaign: ok(campaign) });
  await render(<Campaigns />);
  await fireEvent.press(await screen.findByRole('button', { name: 'Yeniden aç' }));
  await waitFor(() => expect(mockApi.saveCampaign).toHaveBeenCalledWith({ ...body, isEnabled: true }, 'k1'));
});

test('öğrenci düzenlenirken doğum tarihi korunur, silinemezse nedeni gösterilir', async () => {
  const s = { id: 's1', fullName: 'Deniz', birthDate: '2015-05-01', phone: null, guardianId: null, guardianName: null, hasAccount: false };
  Object.assign(mockApi, { students: ok([s]), guardians: ok([]), updateStudent: ok(s), deleteStudent: jest.fn().mockRejectedValue(new ApiError(409, 'in_use', 'Kaydı var.')) });
  await render(<People />);
  await fireEvent.press(await screen.findByRole('button', { name: 'Düzenle' }));
  await fireEvent.changeText(screen.getByLabelText('Ad soyad'), 'Deniz Y.');
  await fireEvent.press(screen.getByRole('button', { name: 'Değişiklikleri kaydet' }));
  await waitFor(() => expect(mockApi.updateStudent).toHaveBeenCalledWith('s1', { fullName: 'Deniz Y.', birthDate: '2015-05-01', phone: null, guardianId: null }));

  const alert = jest.spyOn(Alert, 'alert').mockImplementation((_t, _m, b) => { b?.find((x) => x.text === 'Sil')?.onPress?.(); });
  await fireEvent.press(await screen.findByRole('button', { name: 'Sil' }));
  await waitFor(() => expect(alert).toHaveBeenLastCalledWith('Silinemedi', 'Kaydı var.'));
});

test('personel eklenir ve hesabı kapatılır', async () => {
  const s = { id: 'p1', fullName: 'Mert', email: 'm@k.co', isActive: true };
  Object.assign(mockApi, { staff: ok([s]), addStaff: ok(s), updateStaff: ok(s) });
  await render(<StaffScreen />);
  await fireEvent.press(await screen.findByRole('button', { name: 'Personeli ekle' }));
  expect(screen.getByText('Ad soyad girin.')).toBeTruthy();
  expect(mockApi.addStaff).not.toHaveBeenCalled();
  await fireEvent.changeText(screen.getByLabelText('Ad soyad'), 'Ali');
  await fireEvent.changeText(screen.getByLabelText('E-posta'), 'ali@k.co');
  await fireEvent.changeText(screen.getByLabelText('Şifre (en az 8 karakter)'), 'Personel1');
  await fireEvent.press(screen.getByRole('button', { name: 'Personeli ekle' }));
  await waitFor(() => expect(mockApi.addStaff).toHaveBeenCalledWith({ fullName: 'Ali', email: 'ali@k.co', password: 'Personel1' }));
  await fireEvent.press(await screen.findByRole('button', { name: 'Hesabı kapat' }));
  await waitFor(() => expect(mockApi.updateStaff).toHaveBeenCalledWith('p1', { fullName: 'Mert', isActive: false }));
});

test.each([[true, 0], [false, 1]])('telafisi başka haftada olsa da (hasMakeUp=%s) düğme doğru görünür', async (hasMakeUp, count) => {
  const startsAt = `${toDateString(new Date())}T10:00:00`;
  Object.assign(mockApi, {
    settings: ok({ whatsAppNotificationsEnabled: false }),
    sessions: ok([{ id: 'l1', courseName: 'Piyano', instructorName: 'E', classroomName: 'S', startsAt, endsAt: startsAt, status: 'Cancelled', makeUpForSessionId: null, hasMakeUp }]),
  });
  await render(<WeekCalendar canManage />);
  await screen.findByText('Piyano');
  expect(screen.queryAllByRole('button', { name: 'Telafi planla' })).toHaveLength(count);
});
