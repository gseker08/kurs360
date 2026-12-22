import { Redirect } from 'expo-router';
import { useAuth } from '@/auth/AuthContext';

/** Açılış: oturum yoksa girişe, rolüne göre yönetici ya da veli ana ekranına yönlendirir. */
export default function Index() {
  const { status, isStaff } = useAuth();
  if (status !== 'signedIn') return <Redirect href="/login" />;
  return <Redirect href={isStaff ? '/home' : '/family'} />;
}
