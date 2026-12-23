import { fireEvent, render, screen, waitFor } from '@testing-library/react-native';

const mockApi: Record<string, jest.Mock> = {};
jest.mock('@/auth/AuthContext', () => ({ useAuth: () => ({ api: mockApi }) }));
jest.mock('expo-router', () => ({ useFocusEffect: jest.fn() }));

import Catalog from '@/app/catalog';

beforeEach(() => {
  mockApi.courses = jest.fn().mockResolvedValue([]);
  mockApi.instructors = jest.fn().mockResolvedValue([]);
  mockApi.classrooms = jest.fn().mockResolvedValue([{ id: 'r1', name: 'Sınıf 1', capacity: 10 }]);
  mockApi.courseTypes = jest.fn().mockResolvedValue([{ id: 't1', name: 'Dil kursu' }]);
  mockApi.addClassroom = jest.fn().mockResolvedValue({ id: 'r2', name: 'Sınıf 2', capacity: 14 });
});

it('lists classrooms and adds a new one after validation', async () => {
  await render(<Catalog />);
  await fireEvent.press(await screen.findByRole('button', { name: 'Sınıflar' }));
  expect(await screen.findByText('Kapasite: 10')).toBeTruthy();

  await fireEvent.press(screen.getByRole('button', { name: 'Sınıfı ekle' }));
  expect(await screen.findByText('Sınıf adı girin.')).toBeTruthy();
  expect(mockApi.addClassroom).not.toHaveBeenCalled();

  await fireEvent.changeText(screen.getByLabelText('Sınıf adı'), 'Sınıf 2');
  await fireEvent.changeText(screen.getByLabelText('Kapasite'), '14');
  await fireEvent.press(screen.getByRole('button', { name: 'Sınıfı ekle' }));
  await waitFor(() => expect(mockApi.addClassroom).toHaveBeenCalledWith({ name: 'Sınıf 2', capacity: 14 }));
  await waitFor(() => expect(mockApi.classrooms).toHaveBeenCalledTimes(2));
});

import { Alert } from 'react-native';
import { ApiError } from '@/api/client';

describe('editing and deleting', () => {
  it('loads a classroom into the form, saves the change with PUT and goes back to add mode', async () => {
    mockApi.updateClassroom = jest.fn().mockResolvedValue({ id: 'r1', name: 'Büyük Sınıf', capacity: 20 });
    await render(<Catalog />);
    await fireEvent.press(await screen.findByRole('button', { name: 'Sınıflar' }));
    await fireEvent.press(await screen.findByRole('button', { name: 'Düzenle' }));
    expect(screen.getByLabelText('Sınıf adı').props.value).toBe('Sınıf 1');
    await fireEvent.changeText(screen.getByLabelText('Sınıf adı'), 'Büyük Sınıf');
    await fireEvent.changeText(screen.getByLabelText('Kapasite'), '20');
    await fireEvent.press(screen.getByRole('button', { name: 'Değişiklikleri kaydet' }));
    await waitFor(() => expect(mockApi.updateClassroom).toHaveBeenCalledWith('r1', { name: 'Büyük Sınıf', capacity: 20 }));
    expect(await screen.findByRole('button', { name: 'Sınıfı ekle' })).toBeTruthy();
  });

  it('asks for confirmation before deleting and shows why a used item cannot be deleted', async () => {
    mockApi.deleteClassroom = jest.fn().mockRejectedValue(new ApiError(409, 'in_use', 'Bu sınıfta planlanmış dersler var, silinemez.'));
    const alert = jest.spyOn(Alert, 'alert').mockImplementation((_t, _m, buttons) => { buttons?.find((b) => b.text === 'Sil')?.onPress?.(); });
    await render(<Catalog />);
    await fireEvent.press(await screen.findByRole('button', { name: 'Sınıflar' }));
    await fireEvent.press(await screen.findByRole('button', { name: 'Sil' }));
    expect(alert).toHaveBeenCalled();
    await waitFor(() => expect(mockApi.deleteClassroom).toHaveBeenCalledWith('r1'));
    await waitFor(() => expect(alert).toHaveBeenLastCalledWith('Silinemedi', 'Bu sınıfta planlanmış dersler var, silinemez.'));
  });
});
