# T-GRD-03 yeniden koşusu (08.12.2026, backfill sonrası)

**Sonuç: Aynı.** [Tablo](tablo.md) · [Kayıt](kayit.json)

**Yeni sistem verisi Moodle'dan aktarım yolunu taklit etmek için `grd.item_backfill` adımından geçirildi; API ile oluşturulan ödevde kalemin açıldığı Sinem'in entegrasyon testleriyle gösteriliyor** (`AssignmentApiTests.T_GRD_03_*`, `AsgGrdCreateTransactionTests`; bkz. [wbs5-grd-karsilastirma.md](../../../../../../docs/wbs5-grd-karsilastirma.md#uygulanan-teknik-düzeltme-07122026)).

## Ortam

- Moodle: `localhost:8000`, yalnız GET (`ogretmen1`, notlandırıcı raporu). Ayar değiştirilmedi.
- Yeni sistem: depo `61618ec` (main), imaj bu koşuda `--build` ile derlendi. Ayrı Compose projesi `tgrd03`, temiz veri birimleri, `SEED_SAMPLE_DATA=true` ve depo dışı ek dosyayla `ASG_SEED_SAMPLE=true`.
- Örnek veri ödevleri `MoodleDbContext` ile doğrudan yazılır, kalem açan yoldan geçmez ve uygulamada başlangıç backfill'i yoktur. Backfill'siz koşu Fark (kalem) verdi: [2026-12-08](../2026-12-08/tablo.md).

## Backfill

Aktarım aracı (`src/Moodle.Migration`) adımı tek başına çalıştıramadığı için (`--only` bağımlılık olarak `asg.grd_file`'ı ekler; örnek verili hedefte boş veritabanı koruması durur), adımın çağırdığı `GrdItemBackfill.RunAsync` aynı DI kaydıyla (`AddGrdItemBackfillMigration`, bağımlılıksız) depo dışı küçük bir konsol programıyla çağrıldı. Hedef yalnız `tgrd03` veritabanıydı (127.0.0.1:55432, yayınlayan konteyner `tgrd03-modern-db-1` doğrulandı). Kullanıcı onayı yalnız bu koşu için verildi.

| Ölçüm | Değer |
| --- | --- |
| `grd_items` backfill öncesi | 0 (4 ödev) |
| Dry-run | Scanned=4, Created=4, AlreadyPresent=0, CreatedConcurrently=0, Failures=0 |
| Gerçek çalıştırma | Scanned=4, Created=4, AlreadyPresent=0, CreatedConcurrently=0, Failures=0 |
| `grd_items` backfill sonrası | 4 (SENG101 Ödev 1, SENG101 Ödev 2, SENG201 Ödev 1, CENG301 Ödev 1) |
