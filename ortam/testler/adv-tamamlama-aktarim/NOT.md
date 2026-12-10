# ADV tamamlama aktarımı: kontrollü yerel Moodle verisiyle uçtan uca doğrulama (10.12.2026)

**Kapsam ve sınır:** Bu koşu **kontrollü yerel Moodle verisiyle** yapıldı. Kaynak, ekip örnek verisinin izole bir kopyasıdır. Tamamlama kayıtları bu kopyada test için oluşturuldu. **Gerçek üretim verisi değildir.** Bu koşu üretim aktarımının nihai kabulü yerine geçmez. Nihai kabul için üretim kaynak kopyası kararı ve o veri üzerinde bağımsız mutabakat gerekir ([ADV.md §5](../../../docs/donusum/ADV.md#5-ders-tamamlama-verisi-ve-aktarımı)).

## Ortam
- **Kaynak:** izole Moodle 5.3.1 kopyası (`advtam-mdl-db` ve `advtam-mdl-web`, `http://localhost:8193`, kaynak kod `cfe123f26fc7071981fe949cb16cd5a08a8234f1` salt okunur, PostgreSQL 17.12).
  - Veri, önceki ADV karşılaştırmasının izole kopyasının (`advcmp-mdl-db`, o da `moodle-docker-db-1`'in salt okunur dökümü) `pg_dump` ile alınmış dökümüdür (`b_*` hariç).
  - Koşu öncesi durum: 17 kullanıcı, 5 ders, `m_course_completions` 0 satır.
  - Paylaşılan `moodle-docker-*`, `docker-*` ve K11 (`moodle-k11-*`) ortamları başlatılmadı ve değiştirilmedi.
- **Hedef:** boş PostgreSQL 17.12 (`advtam-hedef-db`). Şema, main `7bc541f` Api'si ile `Database__Initialize=true` ve `SEED_SAMPLE_DATA=false` olarak kuruldu: 35 tablo, 16 migration (son ADV migration'ı `20261207073154_AdvCourseDeletionCleanup`). Aktarımdan önce bütün iş tabloları boştu.
- **Araç:** main `7bc541f`, `dotnet run --project src/Moodle.Migration -- --source <moodle> --target <hedef> [--dry-run] --report-dir <klasör>`, kayıtlı bütün adımlar. Kod değiştirilmedi.

## Tamamlama kayıtlarının oluşturulması (Moodle web arayüzü, öğretmen hesabı)
`ogretmen1` (SENG101 ve SENG201'de `editingteacher`) ile Playwright üzerinden gerçek web formları kullanıldı ([arayuz/](arayuz/)):
1. `course/edit.php`: SENG101 (2) ve SENG201 (3) için "Enable completion tracking" = Yes.
2. `course/completion.php`: "Manual completion by others" ölçütünde Teacher rolü (`criteria_role[3]`). Her derste bir ölçüt oluştu (`criteriatype` 7, `role` 3).
3. `report/completion/index.php`: Teacher sütunundaki bağlantıyla SENG101'de `ogrenci1`, `ogrenci2`; SENG201'de `ogrenci3` tamamlandı işaretlendi ([tıklama zamanları](arayuz-isaretleme.jsonl)). Diğer öğrencilere dokunulmadı.
4. Moodle'ın kendi zamanlanmış görevi `\core\task\completion_regular_task` CLI ile çalıştırıldı ([çıktı](moodle-cron-completion.txt)). Görev üç kaydı "Marking complete" ile tamamladı ve `timecompleted` alanını yazdı.

## Bağımsız doğrulama
- **Kaynak:** [`kaynak-tamamlama.sql`](kaynak-tamamlama.sql) salt okunur oturumda koşuldu. 3 tamamlama, 3'ünde `timecompleted` dolu, 3 ölçüt tamamlaması; içerik özeti `786ab53c6db8ec7e35181549843a2398`. Aktarım öncesi ve sonrası çıktılar birebir aynı ([önce](kaynak-tamamlama-once.txt), [sonra](kaynak-tamamlama-sonra.txt)): aktarım kaynağı değiştirmedi.
- **Aktarım:** deneme / ilk / tekrar koşularının üçü de çıkış kodu 0.
  - `adv.completed_courses`: deneme 3 kaynak / 3 eklenecek, ilk koşu 3 kaynak / 3 eklenen, tekrar 3 kaynak / 0 eklenen / 3 atlanan; hata 0 ([deneme](dry-report.md), [ilk](ilk-report.md), [tekrar](tekrar-report.md)).
  - Bağımlı adımlar aynı koşuda: `auth.users` 16 (misafir atlandı), `crs.courses` 4 (site dersi atlandı), `crs.enrolments` 25.
- **Hedef:** [`hedef-tamamlama.sql`](hedef-tamamlama.sql) salt okunur oturumda koşuldu ([çıktı](hedef-tamamlama.txt)). 3 kayıt, 3'ü `MoodleImport` (2), kullanıcı veya ders eşlemesi olmayan 0 kayıt; içerik özeti kaynakla aynı (`786ab53c…`).
- **Karşılaştırma:** [`karsilastir.py`](karsilastir.py) iki SQL çıktısını kullanıcı adı ve ders kısa adıyla eşler ([sonuç](karsilastirma.json)). Sonuç **AYNI**:

| Moodle id | Öğrenci | Ders | Moodle `timecompleted` | Hedef `CompletedAt` (UTC) | Hedef Id |
| --- | --- | --- | --- | --- | --- |
| 1 | ogrenci1 (8) | SENG101 (2) | 1796934820 | 2026-12-10T20:33:40Z | 1 |
| 2 | ogrenci2 (9) | SENG101 (2) | 1796934821 | 2026-12-10T20:33:41Z | 2 |
| 3 | ogrenci3 (10) | SENG201 (3) | 1796934822 | 2026-12-10T20:33:42Z | 3 |

Sayılar (3/3), öğrenci-ders çiftleri, saniye düzeyinde tamamlama zamanları ve Moodle kimlikleri aynı. Hata veya uyumsuzluk bulunmadı.

## Sınırlar
- Kontrollü yerel veridir: 3 kayıt, tek ölçüt türü (öğretmenin elle işaretlemesi), tek zaman dilimi. Etkinlik tamamlamaya ya da notlara dayalı ölçütler ve büyük veri hacmi denenmedi.
- Kaynakta tamamlanmamış (`timecompleted` boş) satır oluşmadı; bu yol yalnız birim/entegrasyon testleriyle doğrulanmıştır.
- `timeenrolled`, `timestarted` ve `reaggregate` hedefte tutulmaz (aktarım raporu, kaybolan bilgi).
- SQL çıktı dosyalarında yalnız psql tablo biçiminin satır sonu boşlukları kırpıldı; değerler değişmedi.
- Kimlik bilgileri dosyalara yazılmadı. Arayüz betikleri kullanıcı adını ve parolayı ortam değişkeninden okur. Veritabanı parolaları depo dışındaki yerel env dosyalarındadır.
