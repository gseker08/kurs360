# Kurs360

Kurs ve eğitim merkezlerinin ders takvimini, taksitli ödemelerini ve kampanyalarını tek yerden yönettiği mobil uygulama.

- **Backend:** ASP.NET Core 8 Web API, EF Core 8, SQL Server
- **Mobil:** React Native (TypeScript), sonraki adımda eklenecek
- **Analiz ve ekran taslakları:** proje thread'inde paylaşıldı

## Proje yapısı

| Proje | İçerik |
| --- | --- |
| `src/Kurs360.Domain` | Varlıklar (kurum, kurs, ders oturumu, kayıt, taksit, ödeme, kampanya) ve iş kuralları (`InstallmentPlanner`, `ScheduleConflictChecker`, kampanya indirim hesabı) |
| `src/Kurs360.Infrastructure` | `Kurs360DbContext`, kurum bazlı query filter, migration'lar |
| `src/Kurs360.Api` | JWT giriş, roller, kurum modül ayarları, kurs türleri |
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
| `POST /api/sessions/{id}/make-up` | İptal edilen ders için telafi planlar |

Sınıf ya da eğitmen çakışmasında istek `409` döner, hiçbir ders kaydedilmez ve yanıtta çakışan dersler ile o saatlerde boş olan sınıflar (`freeClassrooms`) yer alır. Enum değerleri JSON'da metin olarak taşınır (`"Planned"`, `"Monday"`).

## Yol haritası

1. Backend temeli ve veri modeli (tamamlandı)
2. Takvim: ders programı API'si ve çakışma kontrolü (tamamlandı), mobil takvim ekranı (sırada)
3. Ödemeler: taksit planı, tahsilat, akıllı tahsilat asistanı, online ödeme
4. Kampanyalar ve ana ekran: kampanya stüdyosu, etki raporu, boş kontenjan önerisi
