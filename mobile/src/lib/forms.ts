import type { Course, SaveClassroomRequest, SaveCourseRequest, SaveInstructorRequest, CampaignKind, CreateSessionsRequest, DayOfWeekName, DiscountType, SaveCampaignRequest } from '@/api/types';
import { parseAmount } from './format';
import { addDays, combineDateTime, isValidDateInput, isValidTimeInput, parseDateOnly } from './dates';

export interface SessionFormValues {
  courseId: string; instructorId: string; classroomId: string;
  date: string; time: string; duration: string;
  repeat: boolean; days: DayOfWeekName[]; until: string;
}
export type FormErrors<T> = Partial<Record<keyof T, string>>;

export function buildSessionRequest(v: SessionFormValues): { request?: CreateSessionsRequest; errors: FormErrors<SessionFormValues> } {
  const errors: FormErrors<SessionFormValues> = {};
  if (!v.courseId) errors.courseId = 'Kurs seçin.';
  if (!v.instructorId) errors.instructorId = 'Eğitmen seçin.';
  if (!v.classroomId) errors.classroomId = 'Sınıf seçin.';
  if (!isValidDateInput(v.date)) errors.date = 'Tarihi yyyy-aa-gg biçiminde yazın (örn. 2026-12-07).';
  if (!isValidTimeInput(v.time)) errors.time = 'Saati ss:dd biçiminde yazın (örn. 09:30).';

  const duration = Number(v.duration);
  if (!/^\d+$/.test(v.duration.trim()) || duration < 5 || duration > 1440) errors.duration = 'Süre 5 ile 1440 dakika arasında olmalı.';

  if (v.repeat) {
    if (!isValidDateInput(v.until)) errors.until = 'Bitiş tarihini yyyy-aa-gg biçiminde yazın.';
    else if (!errors.date) {
      const start = parseDateOnly(v.date);
      const until = parseDateOnly(v.until);
      if (until < start) errors.until = 'Bitiş tarihi ilk dersten önce olamaz.';
      else if (until > addDays(start, 365)) errors.until = 'En fazla 1 yıl ilerisine planlanabilir.';
    }
  }
  if (Object.keys(errors).length) return { errors };

  return {
    errors,
    request: {
      courseId: v.courseId, instructorId: v.instructorId, classroomId: v.classroomId,
      startsAt: combineDateTime(v.date, v.time), durationMinutes: duration,
      repeat: v.repeat ? { daysOfWeek: v.days.length ? v.days : null, until: v.until } : null,
    },
  };
}

export interface CampaignFormValues {
  name: string; kind: CampaignKind; discountType: DiscountType; value: string;
  startDate: string; endDate: string; maxUses: string; courseIds: string[];
}

export function buildCampaignRequest(v: CampaignFormValues): { request?: SaveCampaignRequest; errors: FormErrors<CampaignFormValues> } {
  const errors: FormErrors<CampaignFormValues> = {};
  if (!v.name.trim()) errors.name = 'Kampanya adı gerekli.';

  const value = Number(v.value.replace(',', '.'));
  if (!v.value.trim() || !Number.isFinite(value) || value <= 0) errors.value = 'İndirim değeri sıfırdan büyük olmalı.';
  else if (v.discountType === 'Percentage' && value > 100) errors.value = 'Yüzde en fazla 100 olabilir.';

  if (!isValidDateInput(v.startDate)) errors.startDate = 'Başlangıcı yyyy-aa-gg biçiminde yazın.';
  const hasEnd = v.endDate.trim() !== '';
  if (hasEnd && !isValidDateInput(v.endDate)) errors.endDate = 'Bitişi yyyy-aa-gg biçiminde yazın ya da boş bırakın.';
  else if (hasEnd && !errors.startDate && v.endDate < v.startDate) errors.endDate = 'Bitiş başlangıçtan önce olamaz.';

  const hasMax = v.maxUses.trim() !== '';
  if (hasMax && !/^\d+$/.test(v.maxUses.trim()) || (hasMax && Number(v.maxUses) < 1)) errors.maxUses = 'Kullanım sınırı 1 ya da daha büyük bir sayı olmalı.';

  if (Object.keys(errors).length) return { errors };
  return {
    errors,
    request: {
      name: v.name.trim(), kind: v.kind, discountType: v.discountType, value,
      startDate: v.startDate, endDate: hasEnd ? v.endDate : null,
      courseIds: v.courseIds.length ? v.courseIds : null,
      maxUses: hasMax ? Number(v.maxUses) : null, isEnabled: true,
    },
  };
}

export interface ClassroomFormValues { name: string; capacity: string }
export function buildClassroomRequest(v: ClassroomFormValues): { request?: SaveClassroomRequest; errors: FormErrors<ClassroomFormValues> } {
  const errors: FormErrors<ClassroomFormValues> = {};
  if (!v.name.trim()) errors.name = 'Sınıf adı girin.';
  else if (v.name.trim().length > 100) errors.name = 'Ad en fazla 100 karakter olabilir.';
  const capacity = Number(v.capacity);
  if (!/^\d+$/.test(v.capacity.trim()) || capacity < 1 || capacity > 10000) errors.capacity = 'Kapasite 1 ile 10000 arasında bir sayı olmalı.';
  if (Object.keys(errors).length) return { errors };
  return { errors, request: { name: v.name.trim(), capacity } };
}

export interface InstructorFormValues { fullName: string; phone: string; email: string }
export function buildInstructorRequest(v: InstructorFormValues): { request?: SaveInstructorRequest; errors: FormErrors<InstructorFormValues> } {
  const errors: FormErrors<InstructorFormValues> = {};
  if (!v.fullName.trim()) errors.fullName = 'Ad soyad girin.';
  else if (v.fullName.trim().length > 200) errors.fullName = 'Ad en fazla 200 karakter olabilir.';
  const phone = v.phone.trim();
  if (phone && (phone.length > 30 || !/^[+\d][\d\s()-]{6,}$/.test(phone))) errors.phone = 'Geçerli bir telefon numarası girin.';
  const email = v.email.trim();
  if (email && !/^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(email)) errors.email = 'Geçerli bir e-posta girin.';
  if (Object.keys(errors).length) return { errors };
  return { errors, request: { fullName: v.fullName.trim(), phone: phone || null, email: email || null } };
}

export interface CourseFormValues {
  name: string; courseTypeId: string; kind: Course['kind']; price: string; capacity: string; startDate: string; endDate: string;
}
export function buildCourseRequest(v: CourseFormValues): { request?: SaveCourseRequest; errors: FormErrors<CourseFormValues> } {
  const errors: FormErrors<CourseFormValues> = {};
  if (!v.name.trim()) errors.name = 'Kurs adı girin.';
  else if (v.name.trim().length > 200) errors.name = 'Ad en fazla 200 karakter olabilir.';
  if (!v.courseTypeId) errors.courseTypeId = 'Kurs türü seçin.';
  const price = parseAmount(v.price);
  if (price === null || price > 100000000) errors.price = 'Ücreti sayı olarak yazın (örn. 4800 veya 4.800,50).';
  const capacity = Number(v.capacity);
  if (!/^\d+$/.test(v.capacity.trim()) || capacity < 1 || capacity > 10000) errors.capacity = 'Kontenjan 1 ile 10000 arasında bir sayı olmalı.';
  if (!isValidDateInput(v.startDate)) errors.startDate = 'Başlangıcı yyyy-aa-gg biçiminde yazın.';
  const endText = v.endDate.trim();
  if (endText) {
    if (!isValidDateInput(endText)) errors.endDate = 'Bitişi yyyy-aa-gg biçiminde yazın veya boş bırakın.';
    else if (!errors.startDate && parseDateOnly(endText) < parseDateOnly(v.startDate)) errors.endDate = 'Bitiş tarihi başlangıçtan önce olamaz.';
  }
  if (Object.keys(errors).length) return { errors };
  return {
    errors,
    request: { name: v.name.trim(), courseTypeId: v.courseTypeId, kind: v.kind, price: price as number, capacity, startDate: v.startDate, endDate: endText || null },
  };
}
