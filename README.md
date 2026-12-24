# Kurs360

Kurs ve eğitim merkezlerinin ders takvimini, taksitli ödemelerini ve kampanyalarını tek yerden yönettiği mobil uygulama.

- **Backend:** ASP.NET Core 8 Web API, EF Core 8, SQL Server
- **Mobil:** React Native (Expo, TypeScript), bkz. [`mobile/`](mobile/README.md)
- **Analiz ve ekran taslakları:** proje thread'inde paylaşıldı

## Proje yapısı

| Proje | İçerik |
| --- | --- |
| `src/Kurs360.Domain` | Varlıklar (kurum, kurs, ders oturumu, kayıt, taksit, ödeme, kampanya) ve iş kuralları (`InstallmentPlanner`, `ScheduleConflictChecker`, kampanya indirim hesabı) |
| `src/Kurs360.Infrastructure` | `Kurs360DbContext`, kurum bazlı query filter, migration'lar |
| `src/Kurs360.Api` | JWT giriş, roller, kurum modül ayarları, kurs türleri |
| `mobile` | React Native uygulaması (Expo Router) |
| `tests/Kurs360.Tests` | Domain birim testleri ve SQLite ile API entegrasyon testleri |

## Çalıştırma

```bash
# JWT anahtarı (en az 32 karakter) — üretimde user-secrets veya ortam değişkeni kullanın
dotnet user-secrets --project src/Kurs360.Api set "Jwt:Key" "<en-az-32-karakterlik-gizli-anahtar>"

# Bağlantı dizesi appsettings.json içinde (varsayılan: localhost, Trusted_Connection)
dotnet tool install --global dotnet-ef --version 8.0.11
dotnet ef database update -p src/Kurs360.Infrastructure -s src/Kurs360.Api

dotnet run --project src/Kurs360.Api   # Swagger: /swagger
dotnet test
```

## Roller ve modüller

- Roller: `Admin`, `Staff`, `Guardian` (veli), `Student`.
- Her kurum, veli/öğrenci erişimini, online ödemeyi, WhatsApp bildirimlerini ve kampanya önerilerini `PUT /api/institution/settings` ile açıp kapatır.
- Veli/öğrenci erişimi kapatıldığında yeni giriş engellenir, açık oturumlar da bir sonraki istekte 403 alır.
- Tüm kurum verileri `InstitutionId` ile izole edilir; token'daki kurum dışındaki kayıtlar sorgulara hiç gelmez.

## Takvim API'si

| Uç | Açıklama |
| --- | --- |
| `GET/POST /api/classrooms`, `/api/instructors`, `/api/courses` | Takvimin dayandığı tanımlar (yönetici ve personel) |
| `GET /api/sessions?from=&to=` | Aralıktaki dersler; sınıf, eğitmen ve kurs filtresi. Veli ve öğrenci yalnızca kayıtlı olduğu kursları görür |
| `POST /api/sessions` | Tek ya da haftalık tekrarlayan ders planı (`repeat.daysOfWeek`, `repeat.until`) |
| `PUT /api/sessions/{id}` | Dersi başka saate, sınıfa ya da eğitmene taşır |
| `POST /api/sessions/{id}/cancel` | Dersi iptal eder, saat ve sınıf boşalır |
| `POST /api/sessions/{id}/make-up` | İptal edilen ders için telafi planlar. Derslerdeki `hasMakeUp`, telafi başka haftada olsa da doğru döner |

Sınıf ya da eğitmen çakışmasında istek `409` döner, hiçbir ders kaydedilmez ve yanıtta çakışan dersler ile o saatlerde boş olan sınıflar (`freeClassrooms`) yer alır. Enum değerleri JSON'da metin olarak taşınır (`"Planned"`, `"Monday"`).

"Bugün" (gecikme, kampanya durumu, ay özeti) Türkiye saatine göre hesaplanır; `paidAt` gibi kayıt zamanları UTC'dir.

## Ödemeler API'si

| Uç | Açıklama |
| --- | --- |
| `GET/POST /api/guardians`, `/api/students` | Veli ve öğrenci kayıtları (yönetici ve personel) |
| `POST /api/enrollments` | Kayıt: kampanya indirimi uygulanır, net tutar aylık eşit taksitlere bölünür. Aynı kursa mükerrer kayıt, dolu kontenjan ve geçersiz kampanya `409` döner |
| `GET /api/enrollments/{id}` | Kayıt ve taksit planı |
| `PUT/DELETE /api/classrooms|instructors|courses/{id}` | Tanım düzenleme ve silme. Kullanımdaki kayıt (planlı ders/kayıt) silinemez (409); kontenjan kayıtlı sayısından az olamaz |
| `PUT/DELETE /api/guardians|students/{id}` | Veli ve öğrenci düzenleme, silme (giriş hesabıyla birlikte). Öğrencisi olan veli ve kurs kaydı olan öğrenci silinemez (409) |
| `GET/POST /api/staff`, `PUT /api/staff/{id}` | Personel hesapları (yalnızca yönetici): ekleme, ad değiştirme, kapatma ve açma. Kapatılan hesabın açık oturumu hemen 401 alır |
| `POST /api/auth/change-password` | Giriş yapan herkes kendi şifresini değiştirir. Diğer cihazlardaki oturumlar düşer, yanıttaki yeni token ile devam edilir |
| `POST /api/guardians|students/{id}/account/reset-password` | Yönetici ve personel, şifresini unutan veli ya da öğrenciye yeni şifre verir. Açık oturumları düşer |
| `POST /api/staff/{id}/reset-password` | Yönetici, personele yeni şifre verir |
| `POST /api/guardians/{id}/account`, `POST /api/students/{id}/account` | Veli/öğrenci için mobil giriş hesabı oluşturur (e-posta + en az 8 karakter şifre) |
| `POST /api/dev/demo-data` | Yalnızca `Demo:Enabled=true` (Development) iken: boş kuruma örnek veri ve `veli@demo.test` hesabı ekler |
| `POST /api/installments/{id}/online-payment` | Veli/öğrenci: kalan tutar için iyzico ödeme sayfasını başlatır (kurumda online ödeme açık olmalı) |
| `POST /api/online-payments/callback` | iyzico'nun yönlendirdiği adres (kimliksiz). Belirteç iyzico'dan sunucuda doğrulanır, taksit yalnızca tutar ve kimlik eşleşirse ödenir |
| `POST /api/installments/{id}/whatsapp-reminder` | Personel: veliye WhatsApp ödeme hatırlatması (24 saatte bir, kurumda WhatsApp açık olmalı) |
| `POST /api/sessions/{id}/whatsapp-reminder` | Personel: planlı dersin kayıtlı öğrencilerinin velilerine ders hatırlatması (aynı numaraya bir kez) |
| `POST /api/installments/{id}/payments` | Tahsilat girişi (nakit, kart, havale, online link). Kalan borçtan fazlası reddedilir |
| `GET /api/payments/overdue` | Tahsilat asistanı: geciken taksitler riske göre sıralı (3 gün ve üstü orta, 10 gün ve üstü yüksek) |
| `GET /api/payments/summary?month=yyyy-MM` | Ayın beklenen, tahsil edilen ve bekleyen tutarı; geciken tutar tüm geçmişi kapsar |
| `GET /api/students/{id}/installments` | Öğrencinin taksitleri (yönetici ve personel) |
| `GET /api/me/installments` | Veli ya da öğrencinin kendi borç özeti |

## Kampanyalar ve ana ekran API'si

| Uç | Açıklama |
| --- | --- |
| `GET /api/campaigns?status=` | Kampanyalar; durum: `Active`, `Planned`, `Ended`, `Disabled`, `Exhausted` (kullanım hakkı bitti). Yönetici ve personel okur |
| `POST /api/campaigns`, `PUT /api/campaigns/{id}` | Kampanya stüdyosu (yalnızca yönetici): yüzde ya da tutar indirimi, tarih aralığı, kurs bazlı kural, en fazla kullanım. Kapatmak için `isEnabled=false` |
| `GET /api/campaigns/applicable?courseId=` | Kayıt ekranında, o kurs için bugün geçerli kampanyalar |
| `GET /api/campaigns/report` | Etki raporu: kayıt, liste geliri, verilen indirim, net gelir, tahsilat, ortalama indirim yüzdesi |
| `GET /api/campaigns/suggestions` | Boş kontenjan önerileri (en az 3 boş yer, doluluk %70'in altı, aktif kampanyası yok). Kurum `campaignSuggestionsEnabled` kapatırsa boş döner |
| `GET /api/dashboard?date=yyyy-MM-dd` | Yönetici ana ekranı: bugünün dersleri, geciken tutar ve ilk 3 geciken, doluluk, aktif kampanyalar. `date` kurumun yerel günüdür |
| `GET /api/me/campaigns` | Veli ve öğrenci ana ekranı için şu an geçerli kampanyalar |

## Yol haritası

1. Backend temeli ve veri modeli (tamamlandı)
2. Takvim: ders programı API'si ve çakışma kontrolü (tamamlandı), mobil takvim ekranı (sırada)
3. Ödemeler: kayıt, taksit planı, tahsilat, tahsilat asistanı (backend tamamlandı); online ödeme (iyzico) ve mobil ekranlar eklendi
4. Kampanyalar ve ana ekran: kampanya stüdyosu, etki raporu, boş kontenjan önerisi, ana ekran özeti (backend tamamlandı); mobil ekranlar sırada

Deneme için adım adım rehber: [docs/DENEME-REHBERI.md](docs/DENEME-REHBERI.md).

## iyzico (online ödeme) kurulumu

`Iyzico` yapılandırma bölümü (anahtarları ortam değişkeni veya user-secrets ile verin, depoya yazmayın):

| Anahtar | Açıklama |
| --- | --- |
| `Iyzico:ApiKey`, `Iyzico:SecretKey` | iyzico paneli API anahtarları (önce sandbox hesabı) |
| `Iyzico:BaseUrl` | Sandbox `https://sandbox-api.iyzipay.com`, canlı `https://api.iyzipay.com` |
| `Iyzico:PublicBaseUrl` | API'nin internetten erişilen **https** adresi. iyzico, ödeme sonrası `{PublicBaseUrl}/api/online-payments/callback` adresine yönlendirir |
| `Iyzico:DefaultIdentityNumber` | iyzico alıcıdan TC kimlik no ister; toplamadığımız için sabit bir değer gönderilir |

Örnek: `Iyzico__ApiKey=...`. Kurumda `onlinePaymentEnabled` açık olmalı. Kart bilgisi iyzico'nun ödeme sayfasında girilir, sunucumuza uğramaz. Ödeme sağlayıcıda çekilip taksite uygulanamayan durumlar `OnlinePaymentAttempts.FailureReason` alanına yazılır ve elle mutabakat ister.

## WhatsApp hatırlatma kurulumu

Mesajlar yalnızca personel "hatırlat" düğmesine bastığında gider (otomatik gönderim yok). Meta WhatsApp Business Cloud API kullanılır; mesajı başlatmak için **onaylı şablon** gerekir. Meta Business hesabında şu iki şablonu (dil: Türkçe, kategori: Utility) oluşturup onaylatın. Gövde değişkenleri sırayla `{{1}}`, `{{2}}`... olarak beklenir:

| Şablon adı | Gövde değişkenleri | Örnek metin |
| --- | --- | --- |
| `odeme_hatirlatma` | 1 veli adı, 2 öğrenci, 3 kurs, 4 kalan tutar, 5 vade | Merhaba {{1}}, {{2}} için {{3}} kursunun {{4}} tutarındaki taksiti ({{5}} vadeli) ödenmemiş görünüyor. |
| `ders_hatirlatma` | 1 veli adı, 2 öğrenci, 3 kurs, 4 tarih ve saat, 5 sınıf | Merhaba {{1}}, {{2}} için {{3}} dersi {{4}} tarihinde {{5}} sınıfında. |

| Anahtar | Açıklama |
| --- | --- |
| `WhatsApp:PhoneNumberId` | Meta panelindeki "Phone number ID" |
| `WhatsApp:AccessToken` | Kalıcı sistem kullanıcısı belirteci (ortam değişkeni ile verin: `WhatsApp__AccessToken`) |
| `WhatsApp:PaymentTemplate`, `WhatsApp:LessonTemplate` | Şablon adları (varsayılanlar yukarıdaki gibi) |
| `WhatsApp:Language`, `WhatsApp:ApiVersion` | Varsayılan `tr`, `v21.0` |

Kurumda `whatsAppNotificationsEnabled` açık olmalı. Veliye ait cep telefonu yoksa öğrencinin numarası, o da yoksa kişi atlanır. Gönderim kayıtları `WhatsAppMessages` tablosundadır. Velilerin mesaj almayı kabul etmesi (opt-in) ve KVKK aydınlatma yükümlülüğü kurumun sorumluluğundadır.
