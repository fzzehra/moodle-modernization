| Senaryo ve başlangıç | Beklenen sonuç | Moodle gerçekleşen ve kanıt | Yeni sistem gerçekleşen ve kanıt | Fark / durum |
| --- | --- | --- | --- | --- |
| **T-FILE-14** (FILE-FR-11, K). Gerçek clamd, temiz kontrol ve standart EICAR | Temiz kontrol kabul; virüse özgü ret; kalıntı yok | **Yeni koşu (2026-12-05):** ogrenci1: HTTP 200, av_clean_control:True; virus_specific:True; no_entry_change:True [kayıt](kayit.json) | **Yeni koşu (2026-12-05):** ogrenci1: HTTP 422, virus_specific:True; no_entry_change:True [kayıt](kayit.json) | **Aynı.** Observed acceptance checks; HTTP contracts may differ |
