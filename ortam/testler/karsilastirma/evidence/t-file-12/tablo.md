| Senaryo ve başlangıç | Beklenen sonuç | Moodle gerçekleşen ve kanıt | Yeni sistem gerçekleşen ve kanıt | Fark / durum |
| --- | --- | --- | --- | --- |
| **T-FILE-12** (FILE-FR-10, K). 256 karakterden uzun ad ve geçersiz karakterli ad | 5xx yok; temizleme/ret farkı görünür | **Yeni koşu (2026-12-05):** ogrenci1: HTTP 200, no_5xx_1:True; no_5xx_2:True [kayıt](kayit.json) | **Yeni koşu (2026-12-05):** ogrenci1: HTTP 201, no_5xx_1:True; no_5xx_2:True [kayıt](kayit.json) | **Fark.** Filename sanitation/rejection differs |
