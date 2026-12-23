import { act, fireEvent, screen } from '@testing-library/react-native';
import { renderRouter } from 'expo-router/testing-library';

let mockStored: string | null = null;
jest.mock('expo-secure-store', () => ({
  getItemAsync: async () => mockStored,
  setItemAsync: async () => {},
  deleteItemAsync: async () => {},
}));
jest.mock('@expo/vector-icons', () => ({ Ionicons: () => null }));

const session = (role: string) => ({ token: 't', expiresAt: '2099-01-01T00:00:00Z', userId: 'u', fullName: 'Ayşe Y', role, institutionId: 'i' });
const dashboard = { date: '2026-12-23', todaySessionCount: 0, todaySessions: [], overdueAmount: 0, overdueCount: 0, topOverdue: [], occupancyPercent: 0, activeCampaigns: [] };

const settle = async () => {
  for (let i = 0; i < 15; i++) await act(async () => { jest.advanceTimersByTime(200); await Promise.resolve(); });
};
const start = async (role: string, stored: boolean) => {
  mockStored = stored ? JSON.stringify(session(role)) : null;
  globalThis.fetch = jest.fn(async (url: string) => {
    const body = url.includes('/auth/login') ? session(role) : url.includes('/dashboard') ? dashboard : [];
    return { ok: true, status: 200, text: async () => JSON.stringify(body) };
  }) as unknown as typeof fetch;
  await renderRouter('./src/app', { initialUrl: '/' });
  await settle();
};
const signIn = async () => {
  await fireEvent.changeText(screen.getByLabelText('E-posta'), 'a@b.c');
  await fireEvent.changeText(screen.getByLabelText('Şifre'), 'Sifre12345');
  await fireEvent.press(screen.getByText('Giriş yap'));
  await settle();
};

describe.each([['Admin'], ['Staff'], ['Guardian'], ['Student']])('%s', (role) => {
  test('girişten sonra ana sayfa açılır', async () => {
    await start(role, false);
    await signIn();
    expect(screen.getByText('Merhaba, Ayşe')).toBeTruthy();
  });

  test('saklı oturumla doğrudan ana sayfa açılır', async () => {
    await start(role, true);
    expect(screen.getByText('Merhaba, Ayşe')).toBeTruthy();
  });
});

test('çıkış yapınca giriş ekranı gelir ve yeniden girilebilir', async () => {
  await start('Guardian', true);
  await fireEvent.press(screen.getByLabelText('Çıkış yap'));
  await settle();
  expect(screen.getByText('Giriş yap')).toBeTruthy();
  await signIn();
  expect(screen.getByText('Merhaba, Ayşe')).toBeTruthy();
});
