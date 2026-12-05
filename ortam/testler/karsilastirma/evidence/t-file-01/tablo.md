| Senaryo ve başlangıç | Beklenen sonuç | Moodle gerçekleşen ve kanıt | Yeni sistem gerçekleşen ve kanıt | Fark / durum |
| --- | --- | --- | --- | --- |
| **T-FILE-01** (FILE-FR-01;FILE-BR-12, K). Kendi ve diğer kullanıcı oturumları; aynı temiz dosya | Yükleme ve kendi okuması başarılı; diğer kullanıcı içerik alamaz | **Yeni koşu (2026-12-05):** ogrenci1: HTTP 200, own_content:True; other_denied:True [kayıt](kayit.json) | **Yeni koşu (2026-12-05):** ogrenci1: HTTP 201, own_content:True; other_denied:True [kayıt](kayit.json) | **Aynı.** Observed acceptance checks; HTTP contracts may differ |
