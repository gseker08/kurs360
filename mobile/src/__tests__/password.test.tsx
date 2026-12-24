import { Alert } from 'react-native';
import { fireEvent, render, screen, waitFor } from '@testing-library/react-native';
import { ApiError, createClient } from '@/api/client';

const mockBack = jest.fn();
jest.mock('expo-router', () => ({ useRouter: () => ({ back: mockBack }), useFocusEffect: jest.fn() }));
const mockChange = jest.fn();
jest.mock('@/auth/AuthContext', () => ({ useAuth: () => ({ changePassword: mockChange }) }));

import ChangePassword from '@/app/change-password';
import { ResetPassword } from '@/components/ResetPassword';

let alert: jest.SpyInstance;
beforeEach(() => { jest.clearAllMocks(); alert = jest.spyOn(Alert, 'alert').mockImplementation(() => {}); });

const fill = async (current: string, next: string, repeat: string) => {
  await fireEvent.changeText(screen.getByLabelText('Mevcut şifre'), current);
  await fireEvent.changeText(screen.getByLabelText('Yeni şifre (en az 8 karakter)'), next);
  await fireEvent.changeText(screen.getByLabelText('Yeni şifre (tekrar)'), repeat);
  await fireEvent.press(screen.getByRole('button', { name: 'Şifreyi değiştir' }));
};

test('form kuralları sunucuya gitmeden denetlenir', async () => {
  await render(<ChangePassword />);
  await fill('', 'kisa', 'baska');
  expect(screen.getByText('Mevcut şifrenizi girin.')).toBeTruthy();
  expect(screen.getByText('Şifre en az 8 karakter olmalı.')).toBeTruthy();
  expect(screen.getByText('Şifreler aynı değil.')).toBeTruthy();
  await fill('Sifre12345', 'Sifre12345', 'Sifre12345');
  expect(screen.getByText('Yeni şifre mevcut şifreden farklı olmalı.')).toBeTruthy();
  expect(mockChange).not.toHaveBeenCalled();
});

test('hatalı mevcut şifre gösterilir, doğrusuyla değişir ve ekran kapanır', async () => {
  mockChange.mockRejectedValueOnce(new ApiError(400, 'wrong_password', 'Mevcut şifre hatalı.')).mockResolvedValueOnce(undefined);
  await render(<ChangePassword />);
  await fill('yanlis', 'YeniSifre1', 'YeniSifre1');
  expect(await screen.findByText('Mevcut şifre hatalı.')).toBeTruthy();
  expect(mockBack).not.toHaveBeenCalled();
  await fill('Sifre12345', 'YeniSifre1', 'YeniSifre1');
  await waitFor(() => expect(mockBack).toHaveBeenCalled());
  expect(mockChange).toHaveBeenLastCalledWith('Sifre12345', 'YeniSifre1');
});

test('sıfırlama kısa şifreyi reddeder, sonra giriş e-postasını gösterir', async () => {
  const reset = jest.fn().mockResolvedValue({ email: 'veli@k.co' });
  await render(<ResetPassword reset={reset} />);
  await fireEvent.press(screen.getByRole('button', { name: 'Şifre sıfırla' }));
  await fireEvent.press(screen.getByRole('button', { name: 'Şifreyi kaydet' }));
  expect(screen.getByText('Şifre en az 8 karakter olmalı.')).toBeTruthy();
  expect(reset).not.toHaveBeenCalled();
  await fireEvent.changeText(screen.getByLabelText('Yeni şifre (en az 8 karakter)'), 'YeniSifre1');
  await fireEvent.press(screen.getByRole('button', { name: 'Şifreyi kaydet' }));
  await waitFor(() => expect(alert).toHaveBeenCalledWith('Şifre sıfırlandı', expect.stringContaining('veli@k.co')));
  expect(reset).toHaveBeenCalledWith('YeniSifre1');
  expect(screen.getByRole('button', { name: 'Şifre sıfırla' })).toBeTruthy();
});

test('eski token ile yolda olan isteğin 401 yanıtı yeni oturumu düşürmez', async () => {
  const onUnauthorized = jest.fn();
  let token = 'eski';
  const c = createClient({
    baseUrl: '', getToken: () => token, onUnauthorized,
    fetchImpl: (async () => { token = 'yeni'; return { ok: false, status: 401, text: async () => '' }; }) as unknown as typeof fetch,
  });
  await expect(c.get('/x')).rejects.toThrow();
  expect(onUnauthorized).not.toHaveBeenCalled();
  await expect(c.get('/x')).rejects.toThrow();
  expect(onUnauthorized).toHaveBeenCalledTimes(1);
});
