import type { CreateAccountRequest, EnrollRequest, MakeUpRequest, SaveGuardianRequest, SaveStudentRequest, Course, SaveClassroomRequest, SaveCourseRequest, SaveInstructorRequest, CampaignKind, CreateSessionsRequest, DayOfWeekName, DiscountType, SaveCampaignRequest } from '@/api/types';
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

export function buildCampaignRequest(v: CampaignFormValues, isEnabled = true): { request?: SaveCampaignRequest; errors: FormErrors<CampaignFormValues> } {
  const errors: FormErrors<CampaignFormValues> = {};
  if (!v.name.trim()) errors.name = 'Kampanya adı gerekli.';

  const value = parseAmount(v.value) ?? 0;
  if (value <= 0) errors.value = 'İndirim değeri sıfırdan büyük olmalı.';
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
      maxUses: hasMax ? Number(v.maxUses) : null, isEnabled,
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

export interface MakeUpFormValues { date: string; time: string }
export function buildMakeUpRequest(v: MakeUpFormValues, classroomId: string | null): { request?: MakeUpRequest; errors: FormErrors<MakeUpFormValues> } {
  const errors: FormErrors<MakeUpFormValues> = {};
  if (!isValidDateInput(v.date)) errors.date = 'Tarihi yyyy-aa-gg biçiminde yazın (örn. 2026-12-07).';
  if (!isValidTimeInput(v.time)) errors.time = 'Saati ss:dd biçiminde yazın (örn. 09:30).';
  if (Object.keys(errors).length) return { errors };
  return { errors, request: { startsAt: combineDateTime(v.date, v.time), classroomId, instructorId: null } };
}

const EMAIL = /^[^@\s]+@[^@\s]+\.[^@\s]+$/;
const MOBILE = /^[+\d][\d\s()-]{6,}$/;

export interface GuardianFormValues { fullName: string; phone: string; email: string }
export function buildGuardianRequest(v: GuardianFormValues): { request?: SaveGuardianRequest; errors: FormErrors<GuardianFormValues> } {
  const errors: FormErrors<GuardianFormValues> = {};
  if (!v.fullName.trim()) errors.fullName = 'Ad soyad girin.';
  if (!MOBILE.test(v.phone.trim()) || v.phone.trim().length > 30) errors.phone = 'Geçerli bir cep telefonu girin (örn. 0555 111 22 33).';
  if (v.email.trim() && !EMAIL.test(v.email.trim())) errors.email = 'Geçerli bir e-posta girin.';
  if (Object.keys(errors).length) return { errors };
  return { errors, request: { fullName: v.fullName.trim(), phone: v.phone.trim(), email: v.email.trim() || null } };
}

export interface StudentFormValues { fullName: string; phone: string; guardianId: string }
/** Formda doğum tarihi alanı yok; düzenlemede kayıtlı değer korunur. */
export function buildStudentRequest(v: StudentFormValues, birthDate: string | null = null): { request?: SaveStudentRequest; errors: FormErrors<StudentFormValues> } {
  const errors: FormErrors<StudentFormValues> = {};
  if (!v.fullName.trim()) errors.fullName = 'Ad soyad girin.';
  if (v.phone.trim() && !MOBILE.test(v.phone.trim())) errors.phone = 'Geçerli bir telefon girin.';
  if (Object.keys(errors).length) return { errors };
  return { errors, request: { fullName: v.fullName.trim(), birthDate, phone: v.phone.trim() || null, guardianId: v.guardianId || null } };
}

export interface AccountFormValues { email: string; password: string }
export function buildAccountRequest(v: AccountFormValues): { request?: CreateAccountRequest; errors: FormErrors<AccountFormValues> } {
  const errors: FormErrors<AccountFormValues> = {};
  if (!EMAIL.test(v.email.trim())) errors.email = 'Geçerli bir e-posta girin.';
  if (v.password.length < 8) errors.password = 'Şifre en az 8 karakter olmalı.';
  if (Object.keys(errors).length) return { errors };
  return { errors, request: { email: v.email.trim(), password: v.password } };
}

export interface PasswordFormValues { current: string; next: string; repeat: string }
export function validatePasswordChange(v: PasswordFormValues): FormErrors<PasswordFormValues> {
  const errors: FormErrors<PasswordFormValues> = {};
  if (!v.current) errors.current = 'Mevcut şifrenizi girin.';
  if (v.next.length < 8) errors.next = 'Şifre en az 8 karakter olmalı.';
  else if (v.next === v.current) errors.next = 'Yeni şifre mevcut şifreden farklı olmalı.';
  if (v.repeat !== v.next) errors.repeat = 'Şifreler aynı değil.';
  return errors;
}

export interface EnrollFormValues { studentId: string; courseId: string; campaignId: string; installments: string; firstDue: string }
export function buildEnrollRequest(v: EnrollFormValues): { request?: EnrollRequest; errors: FormErrors<EnrollFormValues> } {
  const errors: FormErrors<EnrollFormValues> = {};
  if (!v.studentId) errors.studentId = 'Öğrenci seçin.';
  if (!v.courseId) errors.courseId = 'Kurs seçin.';
  const count = Number(v.installments);
  if (!/^\d+$/.test(v.installments.trim()) || count < 1 || count > 36) errors.installments = 'Taksit sayısı 1 ile 36 arasında olmalı.';
  if (!isValidDateInput(v.firstDue)) errors.firstDue = 'İlk taksit tarihini yyyy-aa-gg biçiminde yazın.';
  if (Object.keys(errors).length) return { errors };
  return { errors, request: { studentId: v.studentId, courseId: v.courseId, campaignId: v.campaignId || null, installmentCount: count, firstDueDate: v.firstDue } };
}
