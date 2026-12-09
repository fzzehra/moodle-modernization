# Aktarım raporu

Başlangıç: 2026-12-07 20:25:56Z, bitiş: 2026-12-07 20:25:58Z, sonuç: başarılı

| Adım | Durum | Moodle | Eklenen | Güncellenen | Atlanan | Hata |
|---|---|---|---|---|---|---|
| auth.users | Succeeded | 17 | 16 | 0 | 1 | 0 |
| crs.categories | Succeeded | 4 | 4 | 0 | 0 | 0 |
| auth.roles | Succeeded | 2 | 2 | 0 | 0 | 0 |
| crs.courses | Succeeded | 3 | 3 | 0 | 0 | 0 |
| adv.completed_courses | Succeeded | 0 | 0 | 0 | 0 | 0 |
| crs.enrolments | Succeeded | 24 | 24 | 0 | 0 | 0 |
| crs.sections | Succeeded | 15 | 15 | 0 | 0 | 0 |

## Kaybolan bilgi
- **auth.users**
  - user #1 (guest): misafir hesabı hedefte yok, aktarılmadı.
  - Moodle kullanıcı profil alanları (telefon, adres, dil, saat dilimi, resim vb.) hedefte tutulmaz.
- **crs.categories**
  - Kategori açıklaması, idnumber, tema, sıra (sortorder) ve görünürlük alanları hedefte tutulmaz.
- **auth.roles**
  - Moodle'ın özel rol/yetenek tanımları (m_role_capabilities) taşınmaz; yetkiler CapabilityRules ile belirlenir.
- **crs.courses**
  - Ders özeti, biçim (format), ders ayarları, grup modu, dil, tema, bitiş-izleme ve bölüm sırası alanları hedefte tutulmaz.
  - course #1: site dersi (kategori 0) hedefte yok, aktarılmadı.
- **crs.enrolments**
  - EnrolledAt = Moodle timecreated. Kayıt yöntemi (enrol), grup üyelikleri ve kayıt süresi hedefte tutulmaz.
- **crs.sections**
  - Bölüm özeti, görünürlük, kullanılabilirlik koşulları ve etkinlik sırası (sequence) hedefte tutulmaz.
  - Adı boş bölümlere ad verildi: 0 → "Genel", diğerleri → "Bölüm N".

## U-8 salt okunur hedef kontrolü (09.12.2026)

Runbook sorgusu PostgreSQL 17.12 üzerindeki tam şemalı, izole `moodle_k11` veritabanında çalıştırıldı. Bu kopya PR #105 aktarım hedefinin yedeğinden geri yüklendi. `20261207073154_AdvCourseDeletionCleanup` migration kaydı doğrulandı. Bu doğrulama 07.12.2026 tarihli koşunun özgün hedefinden ayrı bir kopyada yapıldı.

| Kontrol | PostgreSQL sonucu |
| --- | --- |
| `transaction_read_only` | `on` |
| CRS ders sayısı | 3 |
| ADV tamamlama sayısı | 0 |
| `CourseDeletedAt` işaretli talep sayısı | 0 |
| Sorgu çıktısı | `(0 rows)` |
| Yetim tamamlama sayısı | 0 |

Bu sonuç sorgunun hedef şemada çalıştığını ve bu kopyada yetim tamamlama bulunmadığını doğrular. Boş tamamlama tablosu, dolu veri veya tarihsel talep senaryolarının doğrulandığı anlamına gelmez. Gerçek Moodle aktarımında kaynak tamamlama kaydı 0 idi. Dolu verinin aktarımı [sentetik testlerle](../../../docs/WBS-4-yeni-islevler-aktarim.md) doğrulandı.

İrem, Zehra ve Seray’ın onayladığı [runbook](../../../docs/WBS-4-yeni-islevler-aktarim.md#u-8-aktarım-sonrası-doğrulama), üretime geçmeden önce ders silmenin kapalı tutulmasını ve hedefte bu kontrolün çalıştırılmasını öngörür. Uygulama bu operasyonel prosedürü kodla zorlamaz. Sorgu veriyi değiştirmez.
