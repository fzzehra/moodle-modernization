# Aktarım raporu (DENEME, hiçbir şey yazılmadı)

Başlangıç: 2026-12-06 17:49:05Z, bitiş: 2026-12-06 17:49:25Z, sonuç: başarılı

| Adım | Durum | Moodle | Eklenen | Güncellenen | Atlanan | Hata |
|---|---|---|---|---|---|---|
| auth.users | Succeeded | 5 | 4 | 0 | 1 | 0 |
| crs.categories | Succeeded | 2 | 2 | 0 | 0 | 0 |
| crs.courses | Succeeded | 2 | 2 | 0 | 0 | 0 |
| adv.completed_courses | Succeeded | 3 | 1 | 0 | 2 | 0 |

## Kaybolan bilgi
- **auth.users**
  - user #1 (guest): misafir hesabı hedefte yok, aktarılmadı.
  - 1 kullanıcının parola özeti $6$ (SHA-512 crypt) biçiminde değil; parola boş bırakıldı ve ilk girişte parola değişikliği zorunlu (parola sıfırlama gerekir).
  - 1 kullanıcıda auth yöntemi 'manual' değil; hedefte yalnızca yerel parola girişi var (nologin → askıya alınmış).
  - 1 silinmiş kullanıcı Deleted=true olarak taşındı.
  - Moodle kullanıcı profil alanları (telefon, adres, dil, saat dilimi, resim vb.) hedefte tutulmaz.
- **crs.categories**
  - Kategori açıklaması, idnumber, tema, sıra (sortorder) ve görünürlük alanları hedefte tutulmaz.
- **crs.courses**
  - Ders özeti, biçim (format), ders ayarları, grup modu, dil, tema, bitiş-izleme ve bölüm sırası alanları hedefte tutulmaz.
  - course #1: site dersi (kategori 0) hedefte yok, aktarılmadı.
- **adv.completed_courses**
  - course_completions #7003: kullanıcı veya ders eşlemesi yok.
  - Moodle tamamlama kaydının timeenrolled, timestarted ve reaggregate alanları hedefte tutulmaz.
