import { buildCampaignRequest, buildSessionRequest, type CampaignFormValues, type SessionFormValues } from '@/lib/forms';
import { overdueReminderText, smsUrl, telUrl } from '@/lib/contact';
import { isParentRole, isSessionValid, isStaffRole } from '@/auth/session';
import type { AuthResponse } from '@/api/types';

const session: SessionFormValues = {
  courseId: 'c', instructorId: 'i', classroomId: 'r', date: '2026-12-07', time: '09:30', duration: '90', repeat: false, days: [], until: '',
};

describe('session form', () => {
  it('builds a single-lesson request', () => {
    const { request, errors } = buildSessionRequest(session);
    expect(errors).toEqual({});
    expect(request).toEqual({ courseId: 'c', instructorId: 'i', classroomId: 'r', startsAt: '2026-12-07T09:30:00', durationMinutes: 90, repeat: null });
  });

  it('builds a weekly repeat; empty days means same weekday', () => {
    const weekly = buildSessionRequest({ ...session, repeat: true, until: '2026-12-28' }).request!;
    expect(weekly.repeat).toEqual({ daysOfWeek: null, until: '2026-12-28' });
    const two = buildSessionRequest({ ...session, repeat: true, days: ['Monday', 'Thursday'], until: '2026-12-28' }).request!;
    expect(two.repeat!.daysOfWeek).toEqual(['Monday', 'Thursday']);
  });

  it('reports every invalid field', () => {
    const { request, errors } = buildSessionRequest({ ...session, courseId: '', date: '07.12.2026', time: '9:30', duration: '2', repeat: true, until: 'x' });
    expect(request).toBeUndefined();
    expect(Object.keys(errors).sort()).toEqual(['courseId', 'date', 'duration', 'time', 'until']);
  });

  it('rejects repeat end before start or beyond a year', () => {
    expect(buildSessionRequest({ ...session, repeat: true, until: '2026-12-01' }).errors.until).toMatch(/önce/);
    expect(buildSessionRequest({ ...session, repeat: true, until: '2028-01-01' }).errors.until).toMatch(/1 yıl/);
  });
});

const camp: CampaignFormValues = {
  name: ' Kardeş indirimi ', kind: 'Sibling', discountType: 'Percentage', value: '15', startDate: '2026-12-07', endDate: '', maxUses: '', courseIds: [],
};

describe('campaign form', () => {
  it('builds an open-ended percentage campaign for all courses', () => {
    const { request } = buildCampaignRequest(camp);
    expect(request).toEqual({
      name: 'Kardeş indirimi', kind: 'Sibling', discountType: 'Percentage', value: 15, startDate: '2026-12-07',
      endDate: null, courseIds: null, maxUses: null, isEnabled: true,
    });
  });

  it('accepts comma decimals, end date, limits and course scope', () => {
    const { request } = buildCampaignRequest({ ...camp, discountType: 'FixedAmount', value: '250,5', endDate: '2026-12-31', maxUses: '20', courseIds: ['a'] });
    expect(request).toMatchObject({ value: 250.5, endDate: '2026-12-31', maxUses: 20, courseIds: ['a'] });
  });

  it('validates value, dates and limits', () => {
    expect(buildCampaignRequest({ ...camp, value: '120' }).errors.value).toMatch(/100/);
    expect(buildCampaignRequest({ ...camp, value: '0' }).errors.value).toBeDefined();
    expect(buildCampaignRequest({ ...camp, name: ' ' }).errors.name).toBeDefined();
    expect(buildCampaignRequest({ ...camp, endDate: '2026-12-01' }).errors.endDate).toMatch(/önce/);
    expect(buildCampaignRequest({ ...camp, maxUses: '0' }).errors.maxUses).toBeDefined();
    expect(buildCampaignRequest({ ...camp, maxUses: 'iki' }).errors.maxUses).toBeDefined();
  });
});

describe('contact helpers', () => {
  it('builds tel and sms links per platform', () => {
    expect(telUrl('0555 111 22 33')).toBe('tel:05551112233');
    expect(smsUrl('0555 111 22 33', 'Merhaba, tamam', 'ios')).toBe('sms:05551112233&body=Merhaba%2C%20tamam');
    expect(smsUrl('0555 111 22 33', 'x', 'android')).toBe('sms:05551112233?body=x');
  });

  it('writes the reminder in Turkish with amount and days', () => {
    expect(overdueReminderText('İngilizce B1', 3, 2400, 12)).toBe('Merhaba, İngilizce B1 kursunun 3. taksiti (₺2.400) 12 gündür ödenmemiş görünüyor. Bilgilerinize sunarız.');
  });
});

describe('session helpers', () => {
  const base: AuthResponse = { token: 't', expiresAt: '2026-12-08T10:00:00', userId: 'u', fullName: 'A', role: 'Admin', institutionId: 'i' };
  it('treats expiry as UTC and rejects expired or empty sessions', () => {
    expect(isSessionValid(base, new Date('2026-12-08T09:59:00Z'))).toBe(true);
    expect(isSessionValid(base, new Date('2026-12-08T10:01:00Z'))).toBe(false);
    expect(isSessionValid({ ...base, token: '' })).toBe(false);
    expect(isSessionValid(null)).toBe(false);
  });
  it('splits roles into staff and parents', () => {
    expect(isStaffRole('Admin') && isStaffRole('Staff')).toBe(true);
    expect(isParentRole('Guardian') && isParentRole('Student')).toBe(true);
    expect(isStaffRole('Guardian') || isParentRole('Admin') || isStaffRole(undefined)).toBe(false);
  });
});
