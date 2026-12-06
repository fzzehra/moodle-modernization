# WBS-6 K5 test kapsamı ölçümü (Seray, 06.12.2026)

- **Revizyon:** `fd142c75130894e16f28dfcce469616854a6b2aa` (main). Ortam: Ubuntu 24.04 bulut konteyneri, .NET SDK 10.0.115 (Ubuntu paketi), Docker 29.9.3 (Testcontainers, PostgreSQL 17).
- **Komut:**
  ```bash
  dotnet build Moodle.slnx -c Release
  dotnet test Moodle.slnx --no-build -c Release --collect:"XPlat Code Coverage;Format=cobertura,opencover" --results-directory <dizin>
  reportgenerator -reports:"<iki cobertura dosyası>" -targetdir:<çıktı> -reporttypes:TextSummary \
    -assemblyfilters:"+Moodle.Domain;+Moodle.Application;+Moodle.Infrastructure" \
    -filefilters:"-**/Migrations/**;-**/Seeding/**;-**/*SeedContributor.cs;-**/AsgSeed.cs;-**/Fakes/**;-**/obj/**"
  ```
  ReportGenerator 5.6.3, coverlet.collector 10.1.1.
- **Test sonucu:** birim 657/657, entegrasyon 590/591 (1 atlanan: `T_FILE_14_real_ClamAV_clean_and_EICAR`, `CLAMAV_TEST_HOST` tanımlı değil). [test-sonucu.txt](evidence/test-sonucu.txt)
- **Kapsam tanımı:** WBS-1 §6 K5 "iş mantığı katmanı" = Domain, Application, Infrastructure derlemeleri. Dosya hariçleri `quality/scope/modern.scope` ile aynı (EF migrasyonları, örnek veri tohumlama). 
- **Çıktılar:** [iş mantığı](evidence/is-mantigi-Summary.txt), [tüm üretim kodu (Api, Web, Migration dahil)](evidence/tum-uretim-Summary.txt), [filtresiz](evidence/filtresiz-Summary.txt).
