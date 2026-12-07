# Aktarım raporu (DENEME, hiçbir şey yazılmadı)

Başlangıç: 2026-12-07 20:25:54Z, bitiş: 2026-12-07 20:25:55Z, sonuç: başarılı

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
