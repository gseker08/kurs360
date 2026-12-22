import { Alert } from 'react-native';
import { fireEvent, render, screen, waitFor } from '@testing-library/react-native';
import { ApiError } from '@/api/client';

jest.mock('expo-router', () => ({ useRouter: () => ({ push: jest.fn() }), useFocusEffect: jest.fn() }));
const mockApi: Record<string, jest.Mock> = {};
jest.mock('@/auth/AuthContext', () => ({ useAuth: () => ({ api: mockApi }) }));

import Payments from '@/app/(admin)/payments';

const overdueItem = {
  installmentId: 'i1', studentId: 's1', studentName: 'Deniz Yılmaz', guardianPhone: '05551112233', courseName: 'İngilizce',
  number: 1, installmentCount: 3, dueDate: '2026-11-20', amount: 2400, remaining: 2400, daysOverdue: 12, risk: 'High',
};
const summary = { month: '2026-12', expected: 9600, collected: 2400, pending: 4800, overdue: 2400, overdueCount: 1 };

beforeEach(() => {
  jest.restoreAllMocks();
  mockApi.paymentSummary = jest.fn().mockResolvedValue(summary);
  mockApi.overdue = jest.fn().mockResolvedValue([overdueItem]);
});

describe('Payments WhatsApp reminder', () => {
  it('is hidden when the institution has WhatsApp off', async () => {
    mockApi.settings = jest.fn().mockResolvedValue({ whatsAppNotificationsEnabled: false });
    await render(<Payments />);
    expect(await screen.findByText('Deniz Yılmaz')).toBeTruthy();
    expect(screen.queryByRole('button', { name: 'WhatsApp ile hatırlat' })).toBeNull();
  });

  it('sends the reminder and reports the result', async () => {
    const alert = jest.spyOn(Alert, 'alert').mockImplementation(() => {});
    mockApi.settings = jest.fn().mockResolvedValue({ whatsAppNotificationsEnabled: true });
    mockApi.sendPaymentReminder = jest.fn().mockResolvedValue({ sent: 1, failed: 0, skipped: 0, error: null });
    await render(<Payments />);
    await fireEvent.press(await screen.findByRole('button', { name: 'WhatsApp ile hatırlat' }));
    await waitFor(() => expect(mockApi.sendPaymentReminder).toHaveBeenCalledWith('i1'));
    await waitFor(() => expect(alert).toHaveBeenCalledWith('WhatsApp', '1 veliye WhatsApp mesajı gönderildi.'));
  });

  it('shows the server reason when the reminder is refused', async () => {
    mockApi.settings = jest.fn().mockResolvedValue({ whatsAppNotificationsEnabled: true });
    mockApi.sendPaymentReminder = jest.fn().mockRejectedValue(new ApiError(409, 'recently_sent', 'Bu taksit için son 24 saatte hatırlatma gönderilmiş.'));
    await render(<Payments />);
    await fireEvent.press(await screen.findByRole('button', { name: 'WhatsApp ile hatırlat' }));
    expect(await screen.findByText('Bu taksit için son 24 saatte hatırlatma gönderilmiş.')).toBeTruthy();
  });
});
