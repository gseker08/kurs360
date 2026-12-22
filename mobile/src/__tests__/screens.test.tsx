import { fireEvent, render, screen, waitFor } from '@testing-library/react-native';
import { ApiError } from '@/api/client';

const mockBack = jest.fn();
const mockPush = jest.fn();
let mockParams: Record<string, string> = {};
jest.mock('expo-router', () => ({
  useRouter: () => ({ back: mockBack, push: mockPush }),
  useLocalSearchParams: () => mockParams,
  useFocusEffect: jest.fn(),
  Redirect: () => null,
}));

const mockOpenBrowser = jest.fn();
jest.mock('expo-web-browser', () => ({ openBrowserAsync: (...a: unknown[]) => mockOpenBrowser(...a) }));

const mockApi: Record<string, jest.Mock> = {};
const mockLogin = jest.fn();
jest.mock('@/auth/AuthContext', () => ({
  useAuth: () => ({ api: mockApi, login: mockLogin, isAdmin: true, isStaff: true, session: { fullName: 'Ayşe Yönetici', role: 'Admin' }, logout: jest.fn() }),
}));

import Login from '@/app/login';
import RecordPayment from '@/app/record-payment';
import NewSession from '@/app/new-session';
import FamilyPayments from '@/app/(parent)/family-payments';
import MakeUp from '@/app/make-up';

beforeEach(() => {
  jest.clearAllMocks();
  mockParams = {};
  for (const k of Object.keys(mockApi)) delete mockApi[k];
});

describe('Login', () => {
  it('asks for both fields before calling the server', async () => {
    await render(<Login />);
    await fireEvent.press(screen.getByRole('button', { name: 'Giriş yap' }));
    expect(screen.getByText('E-posta ve şifre girin.')).toBeTruthy();
    expect(mockLogin).not.toHaveBeenCalled();
  });

  it('logs in with a trimmed email and shows the server message on failure', async () => {
    mockLogin.mockRejectedValueOnce(new ApiError(401, 'invalid_credentials', 'E-posta veya şifre hatalı.'));
    await render(<Login />);
    await fireEvent.changeText(screen.getByLabelText('E-posta'), '  ayse@kurs.test ');
    await fireEvent.changeText(screen.getByLabelText('Şifre'), 'yanlis');
    await fireEvent.press(screen.getByRole('button', { name: 'Giriş yap' }));
    expect(await screen.findByText('E-posta veya şifre hatalı.')).toBeTruthy();
    expect(mockLogin).toHaveBeenCalledWith('  ayse@kurs.test ', 'yanlis');
  });
});

describe('RecordPayment', () => {
  beforeEach(() => { mockParams = { installmentId: 'inst-1', student: 'Deniz Yılmaz', course: 'İngilizce B1', remaining: '2400' }; });

  it('starts with the remaining debt and records a cash payment', async () => {
    mockApi.pay = jest.fn().mockResolvedValue({});
    await render(<RecordPayment />);
    expect(screen.getByLabelText('Tahsil edilen tutar (₺)').props.value).toBe('2400');
    await fireEvent.changeText(screen.getByLabelText('Tahsil edilen tutar (₺)'), '1.000,50');
    await fireEvent.press(screen.getByRole('button', { name: 'Tahsilatı kaydet' }));
    await waitFor(() => expect(mockApi.pay).toHaveBeenCalledWith('inst-1', 1000.5, 'Cash'));
    expect(mockBack).toHaveBeenCalled();
  });

  it('blocks amounts above the remaining debt', async () => {
    await render(<RecordPayment />);
    await fireEvent.changeText(screen.getByLabelText('Tahsil edilen tutar (₺)'), '2500');
    expect(screen.getByText('Tutar kalan borcu (₺2.400) aşamaz.')).toBeTruthy();
    expect(screen.getByRole('button', { name: 'Tahsilatı kaydet' }).props.accessibilityState.disabled).toBe(true);
  });

  it('shows the server error and stays open', async () => {
    mockApi.pay = jest.fn().mockRejectedValue(new ApiError(409, 'already_paid', 'Bu taksit zaten ödenmiş.'));
    await render(<RecordPayment />);
    await fireEvent.press(screen.getByRole('button', { name: 'Tahsilatı kaydet' }));
    expect(await screen.findByText('Bu taksit zaten ödenmiş.')).toBeTruthy();
    expect(mockBack).not.toHaveBeenCalled();
  });
});

describe('NewSession', () => {
  const lists = () => {
    mockApi.courses = jest.fn().mockResolvedValue([{ id: 'c1', name: 'Almanca A1' }]);
    mockApi.instructors = jest.fn().mockResolvedValue([{ id: 'i1', fullName: 'Elif Kaya' }]);
    mockApi.classrooms = jest.fn().mockResolvedValue([{ id: 'r2', name: 'Sınıf 2', capacity: 12 }, { id: 'r3', name: 'Sınıf 3', capacity: 12 }]);
  };

  it('validates before calling the server', async () => {
    lists();
    mockApi.createSessions = jest.fn();
    await render(<NewSession />);
    await fireEvent.press(await screen.findByRole('button', { name: 'Dersi planla' }));
    expect(await screen.findByText('Kurs seçin.')).toBeTruthy();
    expect(mockApi.createSessions).not.toHaveBeenCalled();
  });

  it('shows conflicts and lets the user pick a free room, then saves', async () => {
    lists();
    mockParams = { date: '2026-12-07' };
    const conflict = {
      error: 'schedule_conflict', message: 'dolu',
      conflicts: [{ startsAt: '2026-12-07T09:00:00', endsAt: '2026-12-07T10:30:00', reason: 'Classroom', conflictingSessionId: 'x', conflictingCourseName: 'Resim atölyesi' }],
      freeClassrooms: [{ id: 'r3', name: 'Sınıf 3', capacity: 12 }],
    };
    mockApi.createSessions = jest.fn()
      .mockRejectedValueOnce(new ApiError(409, 'schedule_conflict', 'dolu', conflict))
      .mockResolvedValueOnce([]);
    await render(<NewSession />);

    await fireEvent.press(await screen.findByRole('button', { name: 'Almanca A1' }));
    await fireEvent.press(screen.getByRole('button', { name: 'Elif Kaya' }));
    await fireEvent.press(screen.getByRole('button', { name: 'Sınıf 2' }));
    await fireEvent.press(screen.getByRole('button', { name: 'Dersi planla' }));

    expect(await screen.findByText('Çakışma var, hiçbir ders kaydedilmedi')).toBeTruthy();
    expect(screen.getByText('7 Aralık 09:00: Sınıf dolu (Resim atölyesi)')).toBeTruthy();

    // Çakışma kartındaki "Sınıf 3" ve listedeki "Sınıf 3" ayrı düğmeler; ilki öneridir.
    await fireEvent.press(screen.getAllByRole('button', { name: 'Sınıf 3' })[0]);
    await waitFor(() => expect(screen.queryByText('Çakışma var, hiçbir ders kaydedilmedi')).toBeNull());
    await fireEvent.press(screen.getByRole('button', { name: 'Dersi planla' }));

    await waitFor(() => expect(mockApi.createSessions).toHaveBeenCalledTimes(2));
    expect(mockApi.createSessions.mock.calls[1][0]).toMatchObject({ courseId: 'c1', instructorId: 'i1', classroomId: 'r3', startsAt: '2026-12-07T09:00:00', durationMinutes: 90, repeat: null });
    expect(mockBack).toHaveBeenCalled();
  });
});

describe('FamilyPayments online payment', () => {
  const item = (remaining: number) => ({
    studentId: 's1', studentName: 'Deniz', courseName: 'İngilizce', installmentCount: 1,
    installment: { id: 'i1', enrollmentId: 'e1', number: 1, dueDate: '2026-12-07', amount: 2400, paidAmount: 2400 - remaining, remaining, isOverdue: false, daysOverdue: 0 },
  });

  it('hides the pay button when the institution has online payment off', async () => {
    mockApi.myInstallments = jest.fn().mockResolvedValue([item(2400)]);
    mockApi.settings = jest.fn().mockResolvedValue({ onlinePaymentEnabled: false });
    await render(<FamilyPayments />);
    expect(await screen.findByText('Ödeme için kurumunuzla iletişime geçebilirsiniz.')).toBeTruthy();
    expect(screen.queryByRole('button', { name: 'Kartla öde' })).toBeNull();
  });

  it('starts the payment, opens the provider page and refreshes the balance', async () => {
    mockApi.myInstallments = jest.fn().mockResolvedValue([item(2400)]);
    mockApi.settings = jest.fn().mockResolvedValue({ onlinePaymentEnabled: true });
    mockApi.startOnlinePayment = jest.fn().mockResolvedValue({ attemptId: 'a1', paymentPageUrl: 'https://pay.test/x', amount: 2400 });
    await render(<FamilyPayments />);
    await fireEvent.press(await screen.findByRole('button', { name: 'Kartla öde' }));
    await waitFor(() => expect(mockOpenBrowser).toHaveBeenCalledWith('https://pay.test/x'));
    await waitFor(() => expect(mockApi.myInstallments).toHaveBeenCalledTimes(2));
  });

  it('shows the server message when payment cannot start', async () => {
    mockApi.myInstallments = jest.fn().mockResolvedValue([item(2400)]);
    mockApi.settings = jest.fn().mockResolvedValue({ onlinePaymentEnabled: true });
    mockApi.startOnlinePayment = jest.fn().mockRejectedValue(new ApiError(503, 'online_payment_not_configured', 'Online ödeme henüz yapılandırılmamış.'));
    await render(<FamilyPayments />);
    await fireEvent.press(await screen.findByRole('button', { name: 'Kartla öde' }));
    expect(await screen.findByText('Online ödeme henüz yapılandırılmamış.')).toBeTruthy();
  });
});

describe('MakeUp', () => {
  beforeEach(() => { mockParams = { sessionId: 's9', course: 'Almanca A1', when: '7 Aralık 09:00' }; });

  it('plans the make-up lesson and closes', async () => {
    mockApi.makeUpSession = jest.fn().mockResolvedValue({});
    await render(<MakeUp />);
    await fireEvent.changeText(screen.getByLabelText('Tarih (yyyy-aa-gg)'), '2026-12-14');
    await fireEvent.changeText(screen.getByLabelText('Saat (ss:dd)'), '10:30');
    await fireEvent.press(screen.getByRole('button', { name: 'Telafiyi planla' }));
    await waitFor(() => expect(mockApi.makeUpSession).toHaveBeenCalledWith('s9', { startsAt: '2026-12-14T10:30:00', classroomId: null, instructorId: null }));
    expect(mockBack).toHaveBeenCalled();
  });

  it('shows the conflict and lets the user choose a free room', async () => {
    const conflict = {
      error: 'schedule_conflict', message: 'dolu',
      conflicts: [{ startsAt: '2026-12-14T10:30:00', endsAt: '2026-12-14T12:00:00', reason: 'Classroom', conflictingSessionId: 'x', conflictingCourseName: 'Resim' }],
      freeClassrooms: [{ id: 'r3', name: 'Sınıf 3', capacity: 12 }],
    };
    mockApi.makeUpSession = jest.fn().mockRejectedValueOnce(new ApiError(409, 'schedule_conflict', 'dolu', conflict)).mockResolvedValueOnce({});
    await render(<MakeUp />);
    await fireEvent.changeText(screen.getByLabelText('Tarih (yyyy-aa-gg)'), '2026-12-14');
    await fireEvent.press(screen.getByRole('button', { name: 'Telafiyi planla' }));
    expect(await screen.findByText('Çakışma var, telafi kaydedilmedi')).toBeTruthy();
    await fireEvent.press(screen.getByRole('button', { name: 'Sınıf 3' }));
    await fireEvent.press(screen.getByRole('button', { name: 'Telafiyi planla' }));
    await waitFor(() => expect(mockApi.makeUpSession).toHaveBeenLastCalledWith('s9', expect.objectContaining({ classroomId: 'r3' })));
    expect(mockBack).toHaveBeenCalled();
  });
});
