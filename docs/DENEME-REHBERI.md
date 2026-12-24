# Kurs360 deneme rehberi (Windows)

Bu rehberle backend'i ve mobil uygulamayı kendi bilgisayarınızda ayağa kaldırıp tüm ekranları örnek veriyle deneyebilirsiniz.

## 1. Gerekenler
- .NET 8 SDK
- SQL Server (LocalDB yeterli; Visual Studio ile gelir)
- Node.js 20 veya üstü
- Telefonda **Expo Go** uygulaması (Android/iOS) ya da Android emülatörü

## 2. Backend'i başlatın
1. `src/Kurs360.Api/appsettings.Development.json` içine bağlantı dizesini ekleyin (LocalDB örneği):
   ```json
   "ConnectionStrings": { "Default": "Server=(localdb)\\MSSQLLocalDB;Database=Kurs360;Trusted_Connection=True;TrustServerCertificate=True" }
   ```
2. Gerçek telefonla deneyecekseniz `lan` profiliyle, yalnızca emülatör/bilgisayar için `http` profiliyle başlatın:
   ```bash
   dotnet run --project src/Kurs360.Api --launch-profile lan
   ```
   Geliştirme modunda veritabanı ilk çalıştırmada kendiliğinden oluşur (migration otomatik uygulanır).
3. Tarayıcıda `http://localhost:5118/swagger` açın.
4. **Kurumu oluşturun:** `POST /api/auth/register-institution` ile örnek gövde:
   ```json
   { "institutionName": "Deneme Kursu", "adminFullName": "Ayşe Yönetici", "adminEmail": "admin@deneme.test", "password": "Sifre12345" }
   ```
5. Dönen `token` ile Swagger'ın sağ üstündeki **Authorize** düğmesine `Bearer <token>` yapıştırıp giriş yapın, sonra `POST /api/dev/demo-data` çağırın. Örnek kurs, öğrenci, ders, geciken taksit ve kampanya eklenir. Veli girişi: **veli@demo.test / Demo12345**.
   (Bu uç yalnızca geliştirmede açıktır.)

## 3. Mobil uygulamayı başlatın
```bash
cd mobile
cp .env.example .env.local     # Windows: copy .env.example .env.local
npm install
```
`.env.local` içindeki `EXPO_PUBLIC_API_URL` değerini ayarlayın:

| Nasıl deniyorsunuz | Adres |
| --- | --- |
| Android emülatörü | `http://10.0.2.2:5118` |
| iOS simülatörü | `http://localhost:5118` |
| Gerçek telefon (Expo Go) | `http://<bilgisayarınızın yerel IP'si>:5118` (telefon ve bilgisayar aynı Wi‑Fi'da; Windows güvenlik duvarında 5118 portuna izin verin, backend `lan` profiliyle çalışsın) |

```bash
npx expo start
```
Çıkan QR kodu Expo Go ile okutun (ya da `a` tuşuyla Android emülatörü).

## 4. Denenecekler
Yönetici (`admin@deneme.test`):
- **Ana sayfa:** bugünün dersleri, geciken tutar, doluluk, "Yeni kayıt" ve "Öğrenci ve veliler" kısayolları.
- **Takvim:** hafta görünümü, "+ Ders ekle" (aynı sınıf/eğitmen saatine ikinci ders ekleyip çakışma uyarısını ve boş sınıf önerisini görün), dersi iptal edip **Telafi planla**.
- **Ödemeler:** ay özeti, riske göre geciken liste, bir satıra dokunup tahsilat girme.
- **Kampanyalar:** öneriler (boş kontenjan), kampanya oluşturma, etki raporu.
- **Ayarlar:** modül anahtarları, kurs türü ekleme, "Kurs, eğitmen ve sınıfları yönet" (ekle/düzenle/sil), "Öğrenci ve veliler" (veli/öğrenci ekle, **uygulama girişi oluştur**).
- **Personel:** Ayarlar > "Personel hesapları" ile hesap açın, o hesapla girip yönetici düğmelerinin görünmediğini kontrol edin; hesabı kapatınca açık oturum düşer.
- **Şifre:** herkes kendi şifresini değiştirebilir (yönetici ve personel Ayarlar'dan, veli ana sayfadaki anahtar simgesinden). Şifresini unutana "Şifre sıfırla" ile yenisini verin: veli ve öğrenci için "Öğrenci ve veliler", personel için "Personel hesapları". Yöneticinin unuttuğu şifre için henüz bir yol yok.
- **Düzenleme:** kampanyaları düzenleyin, kapatıp yeniden açın; öğrenci ve velileri düzenleyin, silin (kurs kaydı olan öğrenci ve öğrencisi olan veli silinmez).
- **Yeni kayıt:** öğrenci + kurs + kampanya + taksit sayısı; ardından Ödemeler'de taksitleri görün.

Veli (`veli@demo.test`): sıradaki ders, ödeme durumu, kampanyalar. Yönetici olarak Ayarlar'dan "Veli / öğrenci erişimi"ni kapatıp velinin girişinin engellendiğini, açık oturumun da düştüğünü görün.

## 5. Dış hizmetler (isteğe bağlı, hesap gerektirir)
- **Kartla ödeme (iyzico)** ve **WhatsApp hatırlatma (Meta)** için kök `README.md` içindeki kurulum bölümlerine bakın. Anahtarlar yoksa ilgili düğmeler tıklanınca "yapılandırılmamış" uyarısı verir; diğer her şey çalışır.

## 6. Sorun giderme
- Uygulama "Sunucuya ulaşılamadı" diyorsa: backend çalışıyor mu, adres tabloya uygun mu, telefon aynı ağda mı, güvenlik duvarı portu engelliyor mu kontrol edin.
- `Jwt:Key` boş hatası: Development ortamında çalıştığınızdan emin olun (`launchSettings` profilleri Development kullanır).
