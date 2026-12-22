import type { AuthResponse, Role } from '@/api/types';

export const isStaffRole = (role: Role | undefined): boolean => role === 'Admin' || role === 'Staff';
export const isParentRole = (role: Role | undefined): boolean => role === 'Guardian' || role === 'Student';

/** Saklanan oturum hâlâ geçerli mi? Sunucu token'ı UTC bitiş zamanıyla verir. */
export function isSessionValid(s: AuthResponse | null, now: Date = new Date()): s is AuthResponse {
  if (!s?.token) return false;
  const expires = Date.parse(s.expiresAt.endsWith('Z') ? s.expiresAt : s.expiresAt + 'Z');
  return Number.isFinite(expires) && expires > now.getTime();
}
