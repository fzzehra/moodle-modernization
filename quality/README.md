# Statik analiz ve kod büyüklüğü ölçümü (K6, K13–K15)

İki sistem aynı kapsam kurallarıyla ölçülür. Kapsam dosyaları SonarCloud analizini, beklenen dosya listesini ve cloc ölçümünü birlikte belirler.

| Dosya | Görev |
| --- | --- |
| [scope/modern.scope](scope/modern.scope) | Yeni sistem üretim kodu (C#, Razor, JavaScript) |
| [scope/legacy.scope](scope/legacy.scope) | Eski Moodle 5.3.1, `cfe123f`, Kapsam A (PHP, JavaScript) |
| [scripts/scope.py](scripts/scope.py) | Dosya listesi, Sonar kapsam özellikleri, cloc, SonarCloud dışa aktarma ve rapor |
| [../.github/workflows/sonarcloud.yml](../.github/workflows/sonarcloud.yml) | Yeni sistem: `main` push, PR ve elle tetikleme |
| [../.github/workflows/sonarcloud-legacy.yml](../.github/workflows/sonarcloud-legacy.yml) | Eski Moodle: yalnız elle tetikleme, sabit revizyon |

Kapsam değişikliği ekip onayı gerektirir. İki kapsam birlikte değerlendirilir.

## GitHub ayarları

Repo sahibi tarafından **Settings → Secrets and variables → Actions** altında tanımlanır. Değişkenler tanımlanmadan analiz işleri atlanır; kapsam ve cloc işleri yine çalışır.

| Tür | Ad | Değer |
| --- | --- | --- |
| Secret | `SONAR_TOKEN` | SonarCloud token'ı. Token sahibi iki projede **Execute Analysis** yetkisine sahip olmalı. |
| Variable | `SONAR_ORGANIZATION` | SonarCloud organizasyon anahtarı |
| Variable | `SONAR_PROJECT_KEY_MODERN` | Yeni sistem proje anahtarı |
| Variable | `SONAR_PROJECT_KEY_LEGACY` | Eski Moodle proje anahtarı |

Yeni sistem projesinde **Administration → Analysis Method → Automatic Analysis** kapalı olmalıdır.

**Token güvenliği.** Token yalnız `SONAR_TOKEN` secret'ında tutulur. Koda, sohbete, PR'a, rapora veya günlüğe yazılmaz. İş akışları token'ı yalnız ortam değişkeni olarak geçirir. `scope.py` token'ı yalnız API isteğinin `Authorization` başlığında kullanır ve hiçbir çıktıya yazmaz.

## Çıktılar

Kapsam işi `sonar-scope-modern` ya da `sonar-scope-legacy` artifact'ını yükler. Yeni sistemde SonarCloud ölçüleri, kapsam karşılaştırması ve `sonar-report-modern-<olay>-<run_id>-<deneme>` artifact'ı yalnızca `main` dalına push veya `main` dalında elle tetiklenen koşular için üretilir. Bu koşularda ve eski Moodle iş akışında analiz işi başarısız olsa da tanı çıktıları yüklenir. Eski Moodle analiz artifact'ının adı `sonar-report-legacy-<run_id>-<deneme>` biçimindedir.

| Dosya | İçerik |
| --- | --- |
| `expected-files.txt` | Kapsamdaki dosyalar |
| `cloc-by-file.json`, `cloc-summary.json`, `cloc-ignored.txt` | K15 kod satırı: dosya ve dil bazında |
| `sonar-files.json` | SonarCloud'un taradığı dosyalar ve dosya ölçüleri |
| `sonar-measures.json` | Proje ölçüleri: `ncloc`, `sqale_rating`, `duplicated_lines_density` ve diğerleri |
| `sonar-vulnerabilities.json`, `sonar-hotspots.json` | K6 |
| `sonar-cognitive-issues.json`, `sonar-cognitive-thresholds.json` | K13 bilişsel karmaşıklık (S3776) ve etkin eşik |
| `sonar-convention.json`, `sonar-quality-profiles.json` | K14 ve kullanılan kalite profilleri |
| `report.md`, `report.json` | Karşılaştırma ve özet |

**Resmî ölçüm.** Bir analiz yalnız şu koşulların hepsi sağlanırsa resmî ölçüm sayılır:

- Analiz, projenin ana dalına aittir.
- `sonar.scm.revision` ile verilen commit, SonarCloud'daki analiz kaydıyla eşleşir.
- Dışa aktarılan ölçüler bu koşunun analiz kimliğine aittir; dışa aktarma sırasında araya yeni bir analiz girmemiştir.
- Taranan dosyalar beklenen listeyle birebir aynıdır.

Bu koşullardan biri sağlanmazsa analiz işi başarısız olur. PR analizleri yalnız PR'ın getirdiği bulguları gösterir. SonarCloud kalite kapısı sonucunu GitHub'a bildirir. PR koşularında ölçüler dışa aktarılmaz ve dosya karşılaştırması yapılmaz. cloc'un tanımadığı dosyalar uyarı olarak raporlanır.

**K6 sınıflandırması.** Birincil sınıflandırma, SonarCloud'un software quality etkisidir: `SECURITY`. Kritik/yüksek sayılan önem dereceleri `BLOCKER` ve `HIGH`'tır. SonarCloud belgelerine göre tipler kullanımdan kalkmıştır. Kullanımdan kalkan `VULNERABILITY` tipi ve `BLOCKER`/`CRITICAL` önemi yalnız çapraz kontrol için raporlanır. İki sınıflama farklı sonuç verirse rapor bunu işaretler. Security hotspot'lar bulgu sayısına girmez, ayrı raporlanır.

## Yeni sistemde test kapsamı

SonarCloud analizi, tarayıcının başlangıç ve bitiş adımları arasında çözümdeki birim ve entegrasyon testlerini çalıştırır. Entegrasyon testleri, CI'daki gibi Docker üzerinden Testcontainers ile PostgreSQL 17 başlatır. Mevcut ClamAV kabul testi, `CLAMAV_TEST_HOST` tanımlı olmadığında atlandığını test sonucunda bildirir. Coverlet, OpenCover raporlarını `coverage/**/coverage.opencover.xml` yoluna yazar ve tarayıcı bu dosyaları `sonar.cs.opencover.reportsPaths` ile PR ve main analizlerine alır. Ayrı CI iş akışı kendi Cobertura raporunu üretmeye devam eder.

## Yerel kullanım (K13–K15)

```bash
python quality/scripts/scope.py list --scope quality/scope/modern.scope --root . --out out/modern-files.txt
python quality/scripts/scope.py cloc --list out/modern-files.txt --root . --out-dir out/modern

# Eski Moodle: moodle/moodle deposu cfe123f26fc7071981fe949cb16cd5a08a8234f1 revizyonunda olmalı.
python quality/scripts/scope.py list --scope quality/scope/legacy.scope --root <moodle-dizini> --out out/legacy-files.txt
python quality/scripts/scope.py cloc --list out/legacy-files.txt --root <moodle-dizini> --out-dir out/legacy
```

`cloc` komutu `--by-file --skip-uniqueness` ile çalışır. Aynı içerikli dosyalar da sayılır.
