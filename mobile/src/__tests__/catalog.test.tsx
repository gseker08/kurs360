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
