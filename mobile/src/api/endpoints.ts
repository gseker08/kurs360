import type { ApiClient } from './client';
import type * as T from './types';

export function createApi(c: ApiClient) {
  return {
    login: (email: string, password: string) => c.post<T.AuthResponse>('/api/auth/login', { email, password }),

    settings: () => c.get<T.InstitutionSettings>('/api/institution/settings'),
    saveSettings: (s: T.InstitutionSettings) => c.put<T.InstitutionSettings>('/api/institution/settings', s),
    courseTypes: () => c.get<T.CourseType[]>('/api/course-types'),
    addCourseType: (name: string) => c.post<T.CourseType>('/api/course-types', { name }),

    dashboard: (date: string) => c.get<T.Dashboard>('/api/dashboard', { date }),

    courses: () => c.get<T.Course[]>('/api/courses'),
    instructors: () => c.get<T.Instructor[]>('/api/instructors'),
    classrooms: () => c.get<T.Classroom[]>('/api/classrooms'),
    addClassroom: (r: T.SaveClassroomRequest) => c.post<T.Classroom>('/api/classrooms', r),
    addInstructor: (r: T.SaveInstructorRequest) => c.post<T.Instructor>('/api/instructors', r),
    addCourse: (r: T.SaveCourseRequest) => c.post<T.Course>('/api/courses', r),
    sessions: (from: string, to: string) => c.get<T.LessonSession[]>('/api/sessions', { from, to }),
    createSessions: (r: T.CreateSessionsRequest) => c.post<T.LessonSession[]>('/api/sessions', r),
    cancelSession: (id: string) => c.post<T.LessonSession>(`/api/sessions/${id}/cancel`),

    overdue: () => c.get<T.OverdueItem[]>('/api/payments/overdue'),
    paymentSummary: (month?: string) => c.get<T.PaymentSummary>('/api/payments/summary', { month }),
    pay: (installmentId: string, amount: number, method: T.PaymentMethod) =>
      c.post<T.PaymentResult>(`/api/installments/${installmentId}/payments`, { amount, method }),
    startOnlinePayment: (installmentId: string) => c.post<T.StartOnlinePaymentResponse>(`/api/installments/${installmentId}/online-payment`),
    sendPaymentReminder: (installmentId: string) => c.post<T.ReminderResult>(`/api/installments/${installmentId}/whatsapp-reminder`),
    sendLessonReminder: (sessionId: string) => c.post<T.ReminderResult>(`/api/sessions/${sessionId}/whatsapp-reminder`),
    myInstallments: () => c.get<T.MyInstallment[]>('/api/me/installments'),

    campaigns: () => c.get<T.Campaign[]>('/api/campaigns'),
    campaignReport: () => c.get<T.CampaignReport[]>('/api/campaigns/report'),
    campaignSuggestions: () => c.get<T.CampaignSuggestion[]>('/api/campaigns/suggestions'),
    saveCampaign: (r: T.SaveCampaignRequest, id?: string) =>
      id ? c.put<T.Campaign>(`/api/campaigns/${id}`, r) : c.post<T.Campaign>('/api/campaigns', r),
    myCampaigns: () => c.get<T.CampaignBrief[]>('/api/me/campaigns'),
  };
}

export type Api = ReturnType<typeof createApi>;
