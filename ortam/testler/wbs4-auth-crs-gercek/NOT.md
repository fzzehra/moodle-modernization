# WBS-4 §4: AUTH/CRS aktarımının gerçek Moodle verisiyle koşusu (07.12.2026)

- Kaynak: izole Moodle 5.3.1 (`moodle/moodle` cfe123f2, `moodlehq/moodle-docker`, `COMPOSE_PROJECT_NAME=crs-izole`, PostgreSQL 17), `install_database.php` + `ortam/ornek-veri.feature` (`runtestscenario.php`, 14/14 adım).
- Hedef: boş PostgreSQL 17; şema `Database__Initialize=true` ile Api'nin migration'larıyla kuruldu, örnek veri yüklenmedi (`AspNetUsers` = 0).
- Araç: main `d734aee`, `dotnet run --project src/Moodle.Migration -- --source <moodle> --target <hedef> [--dry-run] --report-dir <klasör>`; tüm kayıtlı adımlar (AUTH, CRS, `adv.completed_courses`).
- Sıra: deneme (`dry-*`), ilk koşu (`ilk-*`), tekrar (`tekrar-*`). Üçü de çıkış kodu 0; süreler 2,1 / 2,7 / 2,5 sn (`dotnet run` başlangıcı dahil).
- Bağımsız sayım: `kaynak-ozet.sql` (Moodle tablo sayısı + içerik md5, koşudan önce/sonra aynı), `kaynak-kayip.sql` (kaybolan bilgi maddelerinin Moodle'daki satır sayısı), `hedef.sql` (hedef sayımları).
- Alan karşılaştırması (Moodle ↔ hedef, id sırasıyla `diff`): kullanıcı (id, kullanıcı adı, e-posta, ad, soyad, parola özeti) 16/16, kategori (id, üst, ad) 4/4, ders (id, kategori, ad, kısa ad) 3/3, bölüm (id, ders) 15/15, kayıt (id, ders, kullanıcı, `modifierid`→`EnrolledBy`, `timecreated`→`EnrolledAt`) 24/24 aynı.
