| Senaryo ve başlangıç | Beklenen sonuç | Moodle gerçekleşen ve kanıt | Yeni sistem gerçekleşen ve kanıt | Fark / durum |
| --- | --- | --- | --- | --- |
| **T-FILE-13** (FILE-FR-10, K). Gerçek boş multipart dosyası | Ret; DB/depo kalıntısı yok | **Yeni koşu (2026-12-05):** ogrenci1: HTTP 200, reject:True; no_entry_change:True [kayıt](kayit.json) | **Yeni koşu (2026-12-05):** ogrenci1: HTTP 400, reject:True; no_entry_change:True [kayıt](kayit.json) | **Aynı.** Observed acceptance checks; HTTP contracts may differ |
