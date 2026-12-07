# WBS-6 K13 ve K14 SonarCloud ölçümü (Seray, 07.12.2026)

- **Kaynak:** GitHub Actions'ta koşan resmî SonarCloud analizlerinin rapor artifact'ları. Analizler yeniden koşulmadı, değerler artifact'lardan okundu.
  - Yeni sistem: [SonarCloud #98](https://github.com/fzzehra/moodle-modernization/actions/runs/47810928064) (`main` push), commit `08d1743872ae6144a1e626107b31635bbf6f7a35`, analiz `4acbf132-e31e-4918-9238-17f83316581d`, 07.12.2026 11:37 UTC. Artifact `sonar-report-modern-push-47810928064-1`.
  - Eski Moodle: [SonarCloud (eski Moodle) #3](https://github.com/fzzehra/moodle-modernization/actions/runs/47568898196) (elle tetikleme, Sinem), Moodle `cfe123f26fc7071981fe949cb16cd5a08a8234f1`, analiz `cc38ea97-6d5f-4e66-b241-1b0821dd0f0e`, 05.12.2026 21:04 UTC. Artifact `sonar-report-legacy-47568898196-1`.
- **Resmî ölçüm:** İki analizde de `sonar-analysis.json` `official: true`, `problems: []`; taranan dosyalar beklenen listeyle birebir aynı (yeni 229, eski 514). Koşullar: [quality/README](../../../quality/README.md#çıktılar).
- **Kalite profili:** dört dilde (C#, JS, PHP, web) SonarCloud yerleşik "Sonar way core".
- **Çıktılar:** [yeni](evidence/yeni/report.md) ve [eski](evidence/eski/report.md) raporları; her birinde `report.json`, `sonar-analysis.json`, `sonar-measures.json`, `sonar-convention.json`, `sonar-cognitive-issues.json`, `sonar-cognitive-thresholds.json`. Dosya listesi, cloc ve K6 dosyaları artifact'ta kaldı.

| Ölçü | Yeni (`08d1743`) | Eski (`cfe123f`) |
| --- | ---: | ---: |
| Bakım derecesi (`sqale_rating`) | A (1.0) | A (1.0) |
| Teknik borç (`sqale_index`, dk) | 65 | 140 |
| Kod kokusu | 63 | 44 |
| Kod kokusu / 1.000 satır (ncloc) | 6,13 | 0,50 |
| Tekrar oranı | %3,3 (450 satır) | %3,6 (5.537 satır) |
| S3776 bilişsel karmaşıklık eşiği aşımı | 0 | 0 |
| Bilişsel karmaşıklık toplamı / fonksiyon sayısı | 2.128 / 1.481 (ort. 1,44) | 24.537 / 4.433 (ort. 5,54) |
| `convention` etiketli bulgu (K14) | 0 | 30 (`javascript:S7773`) |
| ncloc | 10.272 | 87.212 |

**Sınırlılık (karmaşıklık).** `sonar-cognitive-thresholds.json` üç dilde de boş liste döndü: S3776 kuralının "Sonar way core" profilinde etkin olduğu ve eşiğinin 15 olduğu bu kayıttan doğrulanamıyor. Bu yüzden "0 aşım" K13'ün karmaşıklık ≤ 15 koşulunun kanıtı sayılmadı. Ortalama değer fonksiyon başına üst sınırın yerine geçmez; yalnız bilgi olarak verildi. Doğrulamak için SonarCloud'da projenin kalite profilinde S3776'nın etkin olup olmadığına ve eşiğine bakılmalı (giriş gerekir).

**Sınırlılık (K14).** K14 sayısı, profilde etkin kurallardan `convention` etiketi taşıyanların bulgusudur. Ayrı bir linter (ör. `dotnet format`, ESLint) koşulmadı.
