# Kurs360 mobil uygulama

React Native (Expo SDK 58, TypeScript, Expo Router). Backend: `../src/Kurs360.Api`.

## Çalıştırma

```bash
cd mobile
cp .env.example .env.local      # EXPO_PUBLIC_API_URL değerini backend adresine ayarlayın
npm install
npx expo start                  # Expo Go ya da emülatör
npm run typecheck
npm test
```

Backend'i ayrı terminalde başlatın (`dotnet run --project src/Kurs360.Api`) ve yönetici hesabını `POST /api/auth/register-institution` ile oluşturun (Swagger: `/swagger`).

## Yapı

| Klasör | İçerik |
| --- | --- |
| `src/app` | Expo Router ekranları. `(admin)` yönetici/personel sekmeleri, `(parent)` veli/öğrenci sekmeleri; oturum ve rol `_layout.tsx` içindeki `Stack.Protected` ile ayrılır |
| `src/api` | Tipli API istemcisi (`client.ts`, `endpoints.ts`) ve backend sözleşmeleri (`types.ts`) |
| `src/auth` | Oturum (token SecureStore'da), rol yardımcıları |
| `src/lib` | Saf yardımcılar: tarih/saat, para biçimi, form doğrulama, takvim ve veli özetleri |
| `src/components` | Ortak arayüz bileşenleri ve haftalık takvim |

## Ekranlar

- **Yönetici ve personel:** ana sayfa (bugünün dersleri, tahsilat asistanı, aktif kampanya), takvim (hafta görünümü, ders ekleme, çakışma uyarısı ve boş sınıf önerisi, iptal), ödemeler (ay özeti, riske göre geciken liste, tahsilat girişi), kampanyalar (öneri, aktif kampanyalar ve etki, yeni kampanya), kurum ayarları (modül anahtarları, kurs türleri, kurs/eğitmen/sınıf ekleme, çıkış).
- **Veli ve öğrenci:** ana sayfa (sıradaki ders, ödeme durumu, kampanya), takvim, ödemeler. Kurum veli erişimini kapatırsa giriş ve açık oturumlar `403` ile reddedilir.

## Bilinen sınırlar

- Öğrenci/veli ekleme, veli ve öğrenci giriş hesabı oluşturma (Ayarlar > Öğrenci ve veliler) ve yeni kayıt (ana sayfadaki "Yeni kayıt") ekranları vardır. Şifre sıfırlama/değiştirme yok.
- Kurs, eğitmen ve sınıf tanımları Ayarlar > "Kurs, eğitmen ve sınıfları yönet" ekranından eklenir, düzenlenir ve (kullanımda değilse) silinir.
- Kartla ödeme iyzico'nun sayfasını tarayıcıda açar (kurum ayarı açıksa); sonuç sunucuda işlenir, ekran dönüşte yenilenir. Backend'de iyzico anahtarları ve `PublicBaseUrl` tanımlı olmalı (kök README).
- Tarih ve saat alanları metin girişi (`yyyy-aa-gg`, `ss:dd`); yerel tarih seçici sonraki iyileştirme.
- Saatler kurumun yerel saati olarak gönderilir/okunur (saat dilimi bilgisi yok).

- Tahsilat asistanında "WhatsApp ile hatırlat", takvimde "Veliye hatırlat" düğmeleri kurumda WhatsApp açıksa görünür; Meta şablon kurulumu kök README'de.
