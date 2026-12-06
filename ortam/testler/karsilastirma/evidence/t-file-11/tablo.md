| Senaryo ve başlangıç | Beklenen sonuç | Moodle gerçekleşen ve kanıt | Yeni sistem gerçekleşen ve kanıt | Fark / durum |
| --- | --- | --- | --- | --- |
| **T-FILE-11** (FILE-FR-08, K). 50 KiB sınır; 100 KiB dosya | Ret ve DB/disk değişmezliği | **Yeni koşu (2026-12-05):** ogrenci1: HTTP 200, reject:True; no_entry_change:True [kayıt](kayit.json) | **Yeni koşu (2026-12-05):** ogrenci1: HTTP 413, reject:True; no_entry_change:True [kayıt](kayit.json) | **Aynı.** Observed acceptance checks; HTTP contracts may differ |
