import type { ApiClient } from './client';
import type * as T from './types';

export function createApi(c: ApiClient) {
  return {
    login: (email: string, password: string) => c.post<T.AuthResponse>('/api/auth/login', { email, password }),
    changePassword: (currentPassword: string, newPassword: string) => c.post<T.AuthResponse>('/api/auth/change-password', { currentPassword, newPassword }),
    resetGuardianPassword: (id: string, password: string) => c.post<{ email: string }>(`/api/guardians/${id}/account/reset-password`, { password }),
    resetStudentPassword: (id: string, password: string) => c.post<{ email: string }>(`/api/students/${id}/account/reset-password`, { password }),
    resetStaffPassword: (id: string, password: string) => c.post<{ email: string }>(`/api/staff/${id}/reset-password`, { password }),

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
    updateClassroom: (id: string, r: T.SaveClassroomRequest) => c.put<T.Classroom>(`/api/classrooms/${id}`, r),
    deleteClassroom: (id: string) => c.del(`/api/classrooms/${id}`),
    updateInstructor: (id: string, r: T.SaveInstructorRequest) => c.put<T.Instructor>(`/api/instructors/${id}`, r),
    deleteInstructor: (id: string) => c.del(`/api/instructors/${id}`),
    updateCourse: (id: string, r: T.SaveCourseRequest) => c.put<T.Course>(`/api/courses/${id}`, r),
    deleteCourse: (id: string) => c.del(`/api/courses/${id}`),
    makeUpSession: (id: string, r: T.MakeUpRequest) => c.post<T.LessonSession>(`/api/sessions/${id}/make-up`, r),
    guardians: () => c.get<T.Guardian[]>('/api/guardians'),
    students: () => c.get<T.Student[]>('/api/students'),
    addGuardian: (r: T.SaveGuardianRequest) => c.post<T.Guardian>('/api/guardians', r),
    addStudent: (r: T.SaveStudentRequest) => c.post<T.Student>('/api/students', r),
    updateGuardian: (id: string, r: T.SaveGuardianRequest) => c.put<T.Guardian>(`/api/guardians/${id}`, r),
    deleteGuardian: (id: string) => c.del(`/api/guardians/${id}`),
    updateStudent: (id: string, r: T.SaveStudentRequest) => c.put<T.Student>(`/api/students/${id}`, r),
    deleteStudent: (id: string) => c.del(`/api/students/${id}`),
    staff: () => c.get<T.Staff[]>('/api/staff'),
    addStaff: (r: { fullName: string } & T.CreateAccountRequest) => c.post<T.Staff>('/api/staff', r),
    updateStaff: (id: string, r: { fullName: string; isActive: boolean }) => c.put<T.Staff>(`/api/staff/${id}`, r),
    createGuardianAccount: (id: string, r: T.CreateAccountRequest) => c.post<{ email: string }>(`/api/guardians/${id}/account`, r),
    createStudentAccount: (id: string, r: T.CreateAccountRequest) => c.post<{ email: string }>(`/api/students/${id}/account`, r),
    enroll: (r: T.EnrollRequest) => c.post<T.Enrollment>('/api/enrollments', r),
    applicableCampaigns: (courseId: string) => c.get<T.Campaign[]>('/api/campaigns/applicable', { courseId }),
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

    campaign: (id: string) => c.get<T.Campaign>(`/api/campaigns/${id}`),
    campaigns: () => c.get<T.Campaign[]>('/api/campaigns'),
    campaignReport: () => c.get<T.CampaignReport[]>('/api/campaigns/report'),
    campaignSuggestions: () => c.get<T.CampaignSuggestion[]>('/api/campaigns/suggestions'),
    saveCampaign: (r: T.SaveCampaignRequest, id?: string) =>
      id ? c.put<T.Campaign>(`/api/campaigns/${id}`, r) : c.post<T.Campaign>('/api/campaigns', r),
    myCampaigns: () => c.get<T.CampaignBrief[]>('/api/me/campaigns'),
  };
}

export type Api = ReturnType<typeof createApi>;
