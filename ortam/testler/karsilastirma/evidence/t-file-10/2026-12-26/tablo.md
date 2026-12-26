| Senaryo ve başlangıç | Beklenen sonuç | Moodle gerçekleşen ve kanıt | Yeni sistem gerçekleşen ve kanıt | Fark / durum |
| --- | --- | --- | --- | --- |
| **T-FILE-10** (FILE-FR-09;FILE-BUG-01, D). 1 MiB kota; iki konumda aynı 600 KiB içerik | Doğru kota sayımı; aşan yükleme reddi ve DB/disk değişmezliği | **Yeni koşu (2026-12-26):** ogrenci1: HTTP 200, counts_both:False; quota_rejected:False; no_entry_or_blob_change:False [kayıt](kayit.json) | **Yeni koşu (2026-12-26):** ogrenci1: HTTP 201, counts_both:True; quota_rejected:True; no_entry_or_blob_change:True [kayıt](kayit.json) | **Düzeldi.** Observed bug comparison; inspect individual checks |

## Kota kontrolü

Moodle `cfe123f`, yeni sistem `2394487`. Sentetik hesapta aynı ad ve içerikte iki ayrı 600 KiB kayıt oluşturuldu. 1 MiB kota altında ek 600 KiB yükleme denendi. Moodle ilk iki kaydı toplam 614.400 bayt saydı ve üçüncü dosyayı kabul etti. Yeni sistem 1.228.800 bayt saydı, HTTP 422 ve `quota_exceeded` döndürdü. Dosya satırları, blob sayısı ve kalıcı depodaki sıralı SHA-256 listesinin özeti değişmedi. Tablodaki ilk HTTP kodları hazırlık yüklemesine aittir.

İzole laboratuvarda ortak `scenario(10)` ve `calistir` kullanıldı. Disk denetimi kopya konteynerlerde Moodle için filedir ve trashdir, yeni sistem için /var/moodle-files altında yapıldı. Geçici dizinler kapsam dışıdır. [Önceki kayıt](../kayit.json) korundu.
