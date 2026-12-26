# T-FILE-08 · 26.12.2026

[Ham gözlemler](kayit.json) · [05.12 tarihli tablo](../tablo.md) · [05.12 tarihli kayıt](../kayit.json)

Moodle 5.3.1 `cfe123f26fc7071981fe949cb16cd5a08a8234f1`, yeni uygulama `a511cc7fd9b48f577e54b63452886c5178a8c247`. Her iki sistem için ayrı PostgreSQL ve dosya kopyaları kullanıldı. Zamanlar test verisinde ayarlandı. Beş günlük aktif taslağa ayrıca gerçek HTTP isteğiyle `recent.txt` yüklendi. Aşağıdaki sayılar taslağa bağlı dosya kayıtlarıdır. Moodle kök dizini sayıya dahil değildir.

| Taslak | Başlangıç (her sistem) | Moodle geçici dizin temizliği | Moodle taslak temizliği | Yeni sistem bakımı |
|---|---:|---:|---:|---:|
| 5 günlük, son etkinlik yeni | 2 | 2 | 0, kök silindi | 2, korundu |
| 1 günlük | 1 | 1 | 1, korundu | 1, korundu |
| 5 gündür etkin değil | 1 | 1 | 0, kök silindi | 0, taslak silindi |

05.12 kaydında Moodle aktif taslağı korudu ve süresi dolanı da temizlemedi. Test [geçici dizin görevini](https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/classes/task/file_temp_cleanup_task.php#L49) çağırmıştı. Aynı adımda üç taslağın kayıtları bu kez de değişmedi. Eski karar fonksiyonu Moodle tarafındaki herhangi bir başarısız kontrolü düzeltme sayabildiği için önceki etiket tek başına FILE-BUG-02 kanıtı değildi.

[Gerçek görev](https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/classes/task/file_trash_cleanup_task.php#L47-L48) [file_storage::cron()](https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/lib/filestorage/file_storage.php#L2264-L2278) ile kökün oluşturulma zamanını denetledi. Yeni sistemde `POST /api/v1/admin/file-maintenance/run` HTTP 202 döndürdü. 96 saatlik son etkinlik eşiğiyle 1 taslak temizlendi, hata listesi boştu. Çöp ve fiziksel içerik silme sayaçları sıfırdı. Aynı içerik başka dosya kayıtlarında kullanılıyor. Bu koşu fiziksel silme kabulü vermez.

## Ortak çalıştırıcı sonucu

HTTP 200 ve 201 ilk yüklemenin yanıtlarıdır. Temizlik sonrasındaki taslak ve dosya kayıtları JSON içindeki `after` alanındadır.

| Senaryo ve başlangıç | Beklenen sonuç | Moodle gerçekleşen ve kanıt | Yeni sistem gerçekleşen ve kanıt | Fark / durum |
| --- | --- | --- | --- | --- |
| **T-FILE-08** (FILE-FR-12;FILE-BUG-02, D). 5 günlük fakat son etkinliği yeni taslak | Eski yaş tabanlı hata görünür; yeni sistem etkin taslağı korur | **Yeni koşu (2026-12-26):** ogrenci1: HTTP 200, active_old_draft_preserved:False; young_preserved:True; stale_removed:True [kayıt](kayit.json) | **Yeni koşu (2026-12-26):** ogrenci1: HTTP 201, active_old_draft_preserved:True; young_preserved:True; stale_removed:True [kayıt](kayit.json) | **Düzeldi.** Only Moodle removed the recently used draft |
