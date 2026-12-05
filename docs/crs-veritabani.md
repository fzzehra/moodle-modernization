# CRS veritabanı ve migration

CRS, PostgreSQL üzerinde `crs_categories`, `crs_courses` ve `crs_enrolments`
tablolarını kullanır. `InitialCrs` migration'ı bu tabloları, yabancı anahtarları
ve benzersiz indeksleri oluşturur. Uygulama başlangıcında otomatik migration
çalıştırılmaz; veritabanı güncellemesi açıkça yapılır.

## Kaydı yapan ve kayıt zamanı (ADV-BR-01)

`20261205134752_CrsEnrolmentAudit` migration'ı `crs_enrolments` tablosuna iki
sütun ekler:

| Sütun | Tür | Boş olabilir | Varsayılan | Anlamı |
| --- | --- | --- | --- | --- |
| `EnrolledBy` | `integer` | Evet | Yok | Kaydı oluşturan kullanıcı (AUTH kullanıcı kimliği). Kullanıcı AUTH bağlamında olduğundan FK yok. |
| `EnrolledAt` | `timestamp with time zone` | Evet | Yok | Kaydın oluşturulduğu an (UTC, mikrosaniye). |

- Sütunlar varsayılan değer almaz. Migration öncesindeki kayıtlar `null` kalır;
  geçmiş bilgi uydurulmaz.
- Değerleri yalnızca `CrsService.EnrolAsync` yazar, o da yalnızca kayıt oluşturulurken.
  Rol, durum ve tarih güncellemeleri bu sütunlara dokunmaz.
- Örnek veri yükleyicisinin (`CrsSeedContributor`) eklediği kayıtlarda iki sütun `null` kalır.
- Moodle aktarımında `user_enrolments.modifierid` ve `timecreated` buraya
  taşınacaktır. Bu, Seray'ın aktarım işinin kapsamındadır.
- CRS olay tetikleyicisi yeni sütunları `enrolment.created` olayının
  `ChangedFields` listesine ekler. Güncelleme olaylarında görünmezler, çünkü değişmezler.

**YZ kaydı (05.12.2026, Sinem, `sinem/crs-enrolment-audit`).**
- **Araç ve bağlam:** Claude Code (Claude Opus 5.5). Bağlam: WBS-4–7 iş bölümündeki ADV-BR-01 ekip kararı, [ADV ortak sözleşmeleri](ADV-Ortak-Sozlesmeler-v3.md) U-1 ve U-10, mevcut CRS kodu ve testleri.
- **İnsan kararları:**
  - Kapsam: yalnız CRS alanları ve elle kayıt ucu; `ICourseEnrolmentCommand`, ADV servisleri ve K-1…K-7 hariç.
  - Eski kayıtlar için bilgi uydurulmaması.
  - Seray'ın aktarım koduna dokunulmaması.
- **YZ'nin seçimleri:**
  - Alanların yalnız serviste, oluşturma sırasında yazılması.
  - Zamanın veritabanı hassasiyetine kırpılması.
  - Migration'ın `dotnet ef` ile üretilip gözden geçirilmesi.
- **Doğrulama:** Bu bölümün başındaki testler. Süre ayrıca ölçülmedi.

## Yerel kurulum (PowerShell)

Depo kökünde, .NET 10 SDK ve çalışan Docker Desktop ile:

```powershell
dotnet tool restore
docker compose -f docker/docker-compose.yml up -d modern-db
$env:CRS_CONNECTION_STRING = 'Host=localhost;Port=55432;Database=moodle_modern;Username=moodle;Password=local_dev_only'
dotnet ef database update --project src/Moodle.Infrastructure --startup-project src/Moodle.Infrastructure --context CrsDbContext
dotnet ef migrations list --project src/Moodle.Infrastructure --startup-project src/Moodle.Infrastructure --context CrsDbContext
```

`MODERN_DB_PASSWORD` ile Docker parolasını değiştirdiysen bağlantı dizesinde de
aynı parolayı kullan. PostgreSQL portu yalnızca `127.0.0.1:55432` üzerinden açılır.
PowerShell'de ayarlanan değişkenler yalnızca ilgili terminal ve alt süreçleri için geçerlidir.

Bağlantı önceliği hem çalışma zamanında hem EF araçlarında aynıdır:

1. `CRS_CONNECTION_STRING`
2. `ConnectionStrings__Default` (Docker Compose uygulamaya bunu verir)
3. Önceki geliştirme varsayılanı: localhost:5432, veritabanı/kullanıcı/parola `moodle`.

## Yeni migration oluşturma

```powershell
dotnet ef migrations add DegisiklikAdi --project src/Moodle.Infrastructure --startup-project src/Moodle.Infrastructure --context CrsDbContext --output-dir Courses/Migrations
```

Üretilen migration'ı gözden geçirdikten sonra `database update` çalıştır.
Design-time factory sayesinde web uygulamasını başlatmak gerekmez.

## Gerçek PostgreSQL testleri

```powershell
dotnet test Moodle.slnx
```

`CrsPostgresTests`, Testcontainers ile ayrı ve geçici bir PostgreSQL 17 açar ve
`EnsureCreated` yerine gerçek migration'ları uygular. Testler yerel geliştirme
veritabanını kullanmaz. Şunları doğrular:

- Migration'ın uygulanması ve bekleyen migration kalmaması.
- Kategori ve ders oluşturma, okuma, güncelleme ve silme.
- Kayıt oluşturma, aktiflik sorgusu, askıya alma, rol güncelleme ve kayıt silme.
- Dolu kategorinin silinememesi ve ders silinince kayıtların silinmesi.
- Ders kısa adı, kimlik numarası ve ders/kullanıcı kaydı benzersizliği.
- Olmayan üst kategoriye ilişkin yabancı anahtar kısıtı.

Her test kendi veritabanı işlemini geri alır; geçici konteyner test sonunda
temizlenir. Bu kontroller API, Blazor veya AUTH entegrasyonunu kapsamaz.
`EnrolAsync` hâlâ YZ taslağıdır; test edilmiş olması elle geliştirilmiş olduğu
anlamına gelmez.

## Doğrulama kaydı — 17 Kasım 2026

- `20261117094833_InitialCrs`, yerel `moodle_modern` veritabanına uygulandı.
- PostgreSQL 17.12 üzerinde üç CRS tablosu ve migration geçmişi SQL ile görüldü.
- İkinci `database update`: veritabanı güncel, yeni migration uygulanmadı.
- `migrations has-pending-model-changes`: model farkı yok.
- `dotnet test Moodle.slnx --no-restore`: 11 birim + 12 entegrasyon testi
  başarılı; başarısız veya atlanan test yok. Bunların 5'i yeni CRS PostgreSQL
  testidir.
