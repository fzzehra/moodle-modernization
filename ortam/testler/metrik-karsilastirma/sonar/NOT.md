# Güncel SonarCloud değerleri (Seray, 27.12.2026)

- **Yeni sistem:** [SonarCloud #419](https://github.com/fzzehra/moodle-modernization/actions/runs/52008411209), `main` push, commit `10ae253c121fc6a19a04ffa64fbaecfbf3f734b4`, 26.12.2026 21:16 UTC. `official: true`, `problems: []`; beklenen ve taranan 319 dosya aynı. Değerler Seray'ın indirdiği `sonar-report-modern-push-52008411209-1` dosyasından okundu: [rapor](report.md), [analiz](sonar-analysis.json), [ölçüler](sonar-measures.json).
- **Eski Moodle:** değişmedi; 05.12.2026 tarihli [resmî analiz](../../wbs6-k13-k14/NOT.md), 514 dosya.

| Ölçü | Eski (`cfe123f`) | Yeni (`10ae253`) |
| --- | ---: | ---: |
| Bakım derecesi | A | A |
| Güvenilirlik derecesi / hata | D / 58 | C / 3 |
| Güvenlik derecesi | D | C |
| Kod tekrarı | %3,6 (5.537 satır) | %3,1 (672 satır) |
| Açık güvenlik bulgusu (yüksek/kritik) | 44 (32) | 2 (0) |
| Güvenlik bulgusu / 1.000 satır, taramanın tamamı | 0,5045 | 0,1257 |
| Güvenlik bulgusu / 1.000 satır, eşdeğer kapsam | 0,5045 | 0,0897 (1 bulgu, 11.152 satır) |
| Kod kokusu | 44 | 84 |
| ncloc | 87.212 | 15.913 |

- **Bulgular:** `S2077` (`MigrationHelpers.cs:26`, aktarım aracı) ve `S5693` (`FileManager.razor:119`), ikisi de MEDIUM. 07.12.2026'daki iki bulguyla aynı; yoğunluk bulgu azaldığı için değil, kod büyüdüğü için düştü.
- **Eşdeğer kapsam:** WBS-6 K6'daki yol sınıflandırması ([modul_dagilimi.py](../../wbs6-k15/modul_dagilimi.py)); ADV, PLAN ve aktarım hariç. Aynı kural `d734aee` dosya listesinde WBS-6'daki 7.839 satırı aynen verdi. Bildirim (NTF) ve ortak olay kodu (27 dosya, 857 satır) bu kuralda ortak altyapı sayılır; çıkarılırsa değer 0,0971 olur.
- **Karar değişmedi:** WBS-6 K6, K13 ve K14 kararları kendi revizyonlarına aittir. Tekrar oranı %3,1 ile K13'ün %3 eşiğinin hâlâ üstündedir. PHP ve C# kural kümeleri farklıdır.
