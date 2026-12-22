import { createContext, useCallback, useContext, useEffect, useMemo, useRef, useState, type ReactNode } from 'react';
import { createClient } from '@/api/client';
import { createApi, type Api } from '@/api/endpoints';
import type { AuthResponse } from '@/api/types';
import { API_URL } from '@/config';
import { clearSession, loadSession, saveSession } from './storage';
import { isParentRole, isSessionValid, isStaffRole } from './session';

type Status = 'loading' | 'signedOut' | 'signedIn';

interface AuthValue {
  status: Status;
  session: AuthResponse | null;
  isStaff: boolean;
  isParent: boolean;
  isAdmin: boolean;
  api: Api;
  login: (email: string, password: string) => Promise<void>;
  logout: () => Promise<void>;
}

const AuthContext = createContext<AuthValue | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const [status, setStatus] = useState<Status>('loading');
  const [session, setSession] = useState<AuthResponse | null>(null);
  const tokenRef = useRef<string | null>(null);

  const logout = useCallback(async () => {
    tokenRef.current = null;
    setSession(null);
    setStatus('signedOut');
    await clearSession();
  }, []);

  const api = useMemo(
    () => createApi(createClient({ baseUrl: API_URL, getToken: () => tokenRef.current, onUnauthorized: () => { void logout(); } })),
    [logout],
  );

  useEffect(() => {
    (async () => {
      const stored = await loadSession();
      if (isSessionValid(stored)) {
        tokenRef.current = stored.token;
        setSession(stored);
        setStatus('signedIn');
      } else {
        await clearSession();
        setStatus('signedOut');
      }
    })();
  }, []);

  const login = useCallback(async (email: string, password: string) => {
    const res = await api.login(email.trim(), password);
    tokenRef.current = res.token;
    await saveSession(res);
    setSession(res);
    setStatus('signedIn');
  }, [api]);

  const value = useMemo<AuthValue>(() => ({
    status, session, api, login, logout,
    isStaff: isStaffRole(session?.role),
    isParent: isParentRole(session?.role),
    isAdmin: session?.role === 'Admin',
  }), [status, session, api, login, logout]);

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthValue {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error('useAuth, AuthProvider içinde kullanılmalı.');
  return ctx;
}
