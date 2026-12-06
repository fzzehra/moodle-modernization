| Senaryo ve başlangıç | Beklenen sonuç | Moodle gerçekleşen ve kanıt | Yeni sistem gerçekleşen ve kanıt | Fark / durum |
| --- | --- | --- | --- | --- |
| **T-FILE-15** (FILE-NFR-01, Y). 1 MiB aynı içerik; 50 ayrı oturum; 3x30 sn | İçerik doğrulanır; yeni p95 en çok 1000 ms; üretici kapasitesi kaydedilir | **Yeni koşu (2026-12-05):** ogrenci1: HTTP 200, p95=90.57ms; requests=4399; errors=0 [kayıt](kayit.json) | **Yeni koşu (2026-12-05):** ogrenci1: HTTP 200, p95=42.57ms; requests=4500; errors=0 [kayıt](kayit.json) | **Aynı.** Observed acceptance checks; HTTP contracts may differ |
