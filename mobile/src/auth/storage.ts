import * as SecureStore from 'expo-secure-store';
import type { AuthResponse } from '@/api/types';

const KEY = 'kurs360.session';
let memory: string | null = null; // SecureStore'un olmadığı ortamlar (web) için yedek

export async function loadSession(): Promise<AuthResponse | null> {
  let raw: string | null = memory;
  try { raw = await SecureStore.getItemAsync(KEY); } catch { /* yedeğe düş */ }
  if (!raw) return null;
  try { return JSON.parse(raw) as AuthResponse; } catch { return null; }
}

export async function saveSession(session: AuthResponse): Promise<void> {
  const raw = JSON.stringify(session);
  memory = raw;
  try { await SecureStore.setItemAsync(KEY, raw); } catch { /* yalnızca bellekte tut */ }
}

export async function clearSession(): Promise<void> {
  memory = null;
  try { await SecureStore.deleteItemAsync(KEY); } catch { /* yoksay */ }
}
