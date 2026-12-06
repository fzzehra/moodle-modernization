| Senaryo ve başlangıç | Beklenen sonuç | Moodle gerçekleşen ve kanıt | Yeni sistem gerçekleşen ve kanıt | Fark / durum |
| --- | --- | --- | --- | --- |
| **T-FILE-16** (FILE-NFR-02, Y). 5 MiB multipart; 1 MiB sonrası 3 sn bekleyip TCP kesme | 5 sn gözlemde DB/kalıcı/geçici upload dosya farkı yok | **Yeni koşu (2026-12-05):** ogrenci1: HTTP 200, no_persisted_file_change:True [kayıt](kayit.json) | **Yeni koşu (2026-12-05):** ogrenci1: HTTP 201, no_persisted_file_change:True [kayıt](kayit.json) | **Aynı.** Observed acceptance checks; HTTP contracts may differ |
