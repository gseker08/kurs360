import { Alert } from 'react-native';
import { fireEvent, render, screen, waitFor } from '@testing-library/react-native';
import { ApiError } from '@/api/client';

const mockBack = jest.fn();
jest.mock('expo-router', () => ({ useRouter: () => ({ back: mockBack, push: jest.fn() }), useFocusEffect: jest.fn() }));
const mockApi: Record<string, jest.Mock> = {};
jest.mock('@/auth/AuthContext', () => ({ useAuth: () => ({ api: mockApi }) }));

import People from '@/app/people';
import Enroll from '@/app/enroll';

const guardian = { id: 'g1', fullName: 'Selin Hanım', phone: '0555 111 22 33', email: null, hasAccount: false };
const student = { id: 's1', fullName: 'Deniz', birthDate: null, phone: null, guardianId: 'g1', guardianName: 'Selin Hanım', hasAccount: false };

beforeEach(() => {
  jest.clearAllMocks();
  mockApi.students = jest.fn().mockResolvedValue([student]);
  mockApi.guardians = jest.fn().mockResolvedValue([guardian]);
});

describe('People', () => {
  it('adds a guardian after validation', async () => {
    mockApi.addGuardian = jest.fn().mockResolvedValue(guardian);
    await render(<People />);
    await fireEvent.press(await screen.findByRole('button', { name: 'Veliler' }));
    await fireEvent.press(await screen.findByRole('button', { name: 'Veliyi ekle' }));
    expect(await screen.findByText('Ad soyad girin.')).toBeTruthy();
    expect(mockApi.addGuardian).not.toHaveBeenCalled();
    await fireEvent.changeText(screen.getByLabelText('Ad soyad'), 'Ayten Yılmaz');
    await fireEvent.changeText(screen.getByLabelText('Cep telefonu'), '0532 111 22 33');
    await fireEvent.press(screen.getByRole('button', { name: 'Veliyi ekle' }));
    await waitFor(() => expect(mockApi.addGuardian).toHaveBeenCalledWith({ fullName: 'Ayten Yılmaz', phone: '0532 111 22 33', email: null }));
  });

  it('creates an app login for a guardian and reports a duplicate email', async () => {
    mockApi.createGuardianAccount = jest.fn()
      .mockRejectedValueOnce(new ApiError(409, 'email_taken', 'Bu e-posta zaten kayıtlı.'))
      .mockResolvedValueOnce({ email: 'veli@k.com' });
    await render(<People />);
    await fireEvent.press(await screen.findByRole('button', { name: 'Veliler' }));
    await fireEvent.press(await screen.findByRole('button', { name: 'Uygulama girişi oluştur' }));
    await fireEvent.changeText(screen.getByLabelText('E-posta'), 'veli@k.com');
    await fireEvent.changeText(screen.getByLabelText('Şifre (en az 8 karakter)'), 'kisa');
    await fireEvent.press(screen.getByRole('button', { name: 'Hesabı oluştur' }));
    expect(await screen.findByText('Şifre en az 8 karakter olmalı.')).toBeTruthy();
    await fireEvent.changeText(screen.getByLabelText('Şifre (en az 8 karakter)'), 'Veli12345');
    await fireEvent.press(screen.getByRole('button', { name: 'Hesabı oluştur' }));
    expect(await screen.findByText('Bu e-posta zaten kayıtlı.')).toBeTruthy();
    await fireEvent.press(screen.getByRole('button', { name: 'Hesabı oluştur' }));
    await waitFor(() => expect(mockApi.createGuardianAccount).toHaveBeenLastCalledWith('g1', { email: 'veli@k.com', password: 'Veli12345' }));
  });

  it('adds a student linked to a guardian', async () => {
    mockApi.addStudent = jest.fn().mockResolvedValue(student);
    await render(<People />);
    await fireEvent.changeText(await screen.findByLabelText('Ad soyad'), 'Ece');
    await fireEvent.press(screen.getAllByRole('button', { name: 'Selin Hanım' })[0]);
    await fireEvent.press(screen.getByRole('button', { name: 'Öğrenciyi ekle' }));
    await waitFor(() => expect(mockApi.addStudent).toHaveBeenCalledWith({ fullName: 'Ece', birthDate: null, phone: null, guardianId: 'g1' }));
  });
});

describe('Enroll', () => {
  beforeEach(() => {
    mockApi.courses = jest.fn().mockResolvedValue([{ id: 'c1', name: 'İngilizce B1', price: 4800 }]);
    mockApi.applicableCampaigns = jest.fn().mockResolvedValue([{ id: 'k1', name: 'Erken kayıt', discountType: 'Percentage', value: 10 }]);
  });

  it('enrolls the student with the chosen campaign and installments', async () => {
    const alert = jest.spyOn(Alert, 'alert').mockImplementation(() => {});
    mockApi.enroll = jest.fn().mockResolvedValue({ studentName: 'Deniz', courseName: 'İngilizce B1', netPrice: 4320, discountAmount: 480, installments: [{}, {}, {}] });
    await render(<Enroll />);
    await fireEvent.press(await screen.findByRole('button', { name: 'Deniz' }));
    await fireEvent.press(screen.getByRole('button', { name: /İngilizce B1/ }));
    await fireEvent.press(await screen.findByRole('button', { name: /Erken kayıt/ }));
    await fireEvent.changeText(screen.getByLabelText('Taksit sayısı'), '3');
    await fireEvent.changeText(screen.getByLabelText('İlk taksit (yyyy-aa-gg)'), '2026-12-22');
    await fireEvent.press(screen.getByRole('button', { name: 'Kaydı oluştur' }));
    await waitFor(() => expect(mockApi.enroll).toHaveBeenCalledWith({ studentId: 's1', courseId: 'c1', campaignId: 'k1', installmentCount: 3, firstDueDate: '2026-12-22' }));
    expect(alert).toHaveBeenCalled();
    expect(mockBack).toHaveBeenCalled();
  });

  it('validates the selection and shows server rules such as a full course', async () => {
    mockApi.enroll = jest.fn().mockRejectedValue(new ApiError(409, 'course_full', 'Kontenjan dolu.'));
    await render(<Enroll />);
    await fireEvent.press(await screen.findByRole('button', { name: 'Kaydı oluştur' }));
    expect(await screen.findByText('Öğrenci seçin.')).toBeTruthy();
    expect(mockApi.enroll).not.toHaveBeenCalled();
    await fireEvent.press(screen.getByRole('button', { name: 'Deniz' }));
    await fireEvent.press(screen.getByRole('button', { name: /İngilizce B1/ }));
    await fireEvent.press(screen.getByRole('button', { name: 'Kaydı oluştur' }));
    expect(await screen.findByText('Kontenjan dolu.')).toBeTruthy();
    expect(mockBack).not.toHaveBeenCalled();
  });
});
