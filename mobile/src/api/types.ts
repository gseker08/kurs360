// Backend (Kurs360.Api) sözleşmeleriyle birebir. JSON camelCase, enum'lar metin, tarihler "yyyy-MM-dd",
// ders saatleri saat dilimi olmadan "yyyy-MM-ddTHH:mm:ss" (kurumun yerel saati).

export type Role = 'Admin' | 'Staff' | 'Guardian' | 'Student';

export interface AuthResponse {
  token: string;
  expiresAt: string;
  userId: string;
  fullName: string;
  role: Role;
  institutionId: string;
}

export interface InstitutionSettings {
  parentAccessEnabled: boolean;
  onlinePaymentEnabled: boolean;
  whatsAppNotificationsEnabled: boolean;
  campaignSuggestionsEnabled: boolean;
}

export interface CourseType { id: string; name: string }
export interface Classroom { id: string; name: string; capacity: number }
export interface Instructor { id: string; fullName: string; phone: string | null; email: string | null }
export interface Course {
  id: string; name: string; courseTypeId: string; courseTypeName: string;
  kind: 'Group' | 'Individual' | 'Workshop'; price: number; capacity: number; startDate: string; endDate: string | null;
}

export interface SaveClassroomRequest { name: string; capacity: number }
export interface SaveInstructorRequest { fullName: string; phone: string | null; email: string | null }
export interface SaveCourseRequest {
  name: string; courseTypeId: string; kind: Course['kind']; price: number; capacity: number; startDate: string; endDate: string | null;
}

export interface StartOnlinePaymentResponse { attemptId: string; paymentPageUrl: string; amount: number }

export interface ReminderResult { sent: number; failed: number; skipped: number; error: string | null }

export interface MakeUpRequest { startsAt: string; classroomId: string | null; instructorId: string | null }

export interface Guardian { id: string; fullName: string; phone: string; email: string | null; hasAccount: boolean }
export interface Student { id: string; fullName: string; birthDate: string | null; phone: string | null; guardianId: string | null; guardianName: string | null; hasAccount: boolean }
export interface SaveGuardianRequest { fullName: string; phone: string; email: string | null }
export interface SaveStudentRequest { fullName: string; birthDate: string | null; phone: string | null; guardianId: string | null }
export interface Staff { id: string; fullName: string; email: string; isActive: boolean }
export interface CreateAccountRequest { email: string; password: string }
export interface EnrollRequest { studentId: string; courseId: string; campaignId: string | null; installmentCount: number; firstDueDate: string }
export interface Enrollment {
  id: string; studentName: string; courseName: string; campaignName: string | null;
  listPrice: number; discountAmount: number; netPrice: number; installments: Installment[];
}

export type SessionStatus = 'Planned' | 'Completed' | 'Cancelled';

export interface LessonSession {
  id: string; courseId: string; courseName: string; instructorId: string; instructorName: string;
  classroomId: string; classroomName: string; startsAt: string; endsAt: string;
  status: SessionStatus; makeUpForSessionId: string | null;
  /** İptal edilen dersin, hangi haftada olursa olsun, geçerli bir telafisi var. */
  hasMakeUp: boolean;
}

export type DayOfWeekName = 'Sunday' | 'Monday' | 'Tuesday' | 'Wednesday' | 'Thursday' | 'Friday' | 'Saturday';

export interface CreateSessionsRequest {
  courseId: string; instructorId: string; classroomId: string;
  startsAt: string; durationMinutes: number;
  repeat: { daysOfWeek: DayOfWeekName[] | null; until: string } | null;
}

export interface ConflictItem {
  startsAt: string; endsAt: string; reason: 'Classroom' | 'Instructor';
  conflictingSessionId: string; conflictingCourseName: string;
}
export interface ConflictResponse {
  error: 'schedule_conflict'; message: string; conflicts: ConflictItem[]; freeClassrooms: Classroom[];
}

export interface Installment {
  id: string; enrollmentId: string; number: number; dueDate: string; amount: number; paidAmount: number;
  remaining: number; isOverdue: boolean; daysOverdue: number;
}
export interface MyInstallment {
  studentId: string; studentName: string; courseName: string; installmentCount: number; installment: Installment;
}

export type PaymentRisk = 'Low' | 'Medium' | 'High';
export type PaymentMethod = 'Cash' | 'CreditCard' | 'BankTransfer' | 'OnlineLink';

export interface OverdueItem {
  installmentId: string; studentId: string; studentName: string; guardianPhone: string | null; courseName: string;
  number: number; installmentCount: number; dueDate: string; remaining: number; daysOverdue: number; risk: PaymentRisk;
}
export interface PaymentSummary {
  month: string; expected: number; collected: number; pending: number; overdue: number; overdueCount: number;
}
export interface PaymentResult { id: string; installmentId: string; amount: number; method: PaymentMethod; paidAt: string; installment: Installment }

export type DiscountType = 'Percentage' | 'FixedAmount';
export type CampaignKind = 'General' | 'EarlyBird' | 'Sibling' | 'Referral' | 'EmptySeat';
export type CampaignStatus = 'Disabled' | 'Planned' | 'Active' | 'Ended' | 'Exhausted';

export interface Campaign {
  id: string; name: string; kind: CampaignKind; discountType: DiscountType; value: number;
  startDate: string; endDate: string | null; courseIds: string[]; maxUses: number | null; isEnabled: boolean;
  status: CampaignStatus; usedCount: number;
}
export interface SaveCampaignRequest {
  name: string; kind: CampaignKind; discountType: DiscountType; value: number;
  startDate: string; endDate: string | null; courseIds: string[] | null; maxUses: number | null; isEnabled: boolean;
}
export interface CampaignReport {
  campaignId: string; name: string; status: CampaignStatus; usedCount: number; enrollmentCount: number;
  listRevenue: number; discountGiven: number; netRevenue: number; collected: number; averageDiscountPercent: number;
}
export interface CampaignSuggestion {
  courseId: string; courseName: string; capacity: number; enrolled: number; freeSeats: number;
  suggestedPercent: number; courseStartDate: string; nextSessionAt: string | null;
}
export interface CampaignBrief {
  id: string; name: string; discountType: DiscountType; value: number; endDate: string | null; usedCount: number;
}

export interface DashboardSession {
  id: string; courseName: string; startsAt: string; endsAt: string; classroomName: string; instructorName: string;
  enrolled: number; capacity: number; status: SessionStatus;
}
export interface Dashboard {
  date: string; todaySessionCount: number; todaySessions: DashboardSession[];
  overdueAmount: number; overdueCount: number; topOverdue: OverdueItem[];
  occupancyPercent: number; activeCampaigns: CampaignBrief[];
}
