/**
 * API adresi. Geliştirmede Android emülatörü için http://10.0.2.2:5118, iOS simülatörü ve web için
 * http://localhost:5118 kullanın. `.env.local` içinde EXPO_PUBLIC_API_URL ile verilir.
 */
export const API_URL = process.env.EXPO_PUBLIC_API_URL ?? 'http://localhost:5118';
