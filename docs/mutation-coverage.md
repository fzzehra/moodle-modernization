# Modül bazında mutation ve coverage ölçümü

Depo kökünde PowerShell, .NET 10 SDK ve Python 3.10+ kullanın. Entegrasyon testlerinin Testcontainers senaryoları için Docker gerekir. [Stryker.NET 5.1.0](https://www.nuget.org/packages/dotnet-stryker/5.1.0) yerel araç manifestinde, Coverlet Collector 10.1.1 iki test projesinde sabittir.

```powershell
dotnet tool restore
python scripts/measure.py CRS --mode both --smoke
python scripts/measure.py ADV --mode mutation --layer Application --suite Unit
python scripts/measure.py FILE --mode coverage --layer Infrastructure --suite Integration
```

İlk ölçüm komutu yalnızca `Courses/CourseValidation.cs` ve `CrsValidationTests` sınıfını kullanır. `smoke: true` sonuçlarını modül skoru olarak yayımlamayın. Normal koşu seçilen test projesinin tamamını kullanır. `--mode` için `mutation`, `coverage` veya `both` seçin. Varsayılanlar `Application` ve `Unit`. Aynı test projesinde eşzamanlı Stryker koşuları başlatmayın.

## Kapsam

Bir kayıt bir modül, kaynak projesi ve test projesine aittir. [Ortak ayarlar](../scripts/measurement.json) altındaki eşlemelerden yalnızca seçili klasörün C# dosyaları alınır.

| Modül | Application, Domain, Infrastructure ve Api | Web |
|---|---|---|
| CRS | Courses | Crs |
| ADV | Advising | Adv |
| AUTH | Auth | Auth |
| PLAN | Planning | Plan |
| ASG | Assignments | Assignments |
| GRD | Grading | Grd |
| FILE | Files | Files |

ASG Api ayrıca `AssignmentEndpoints.cs` dosyasını içerir. Ortak kod, Razor işaretlemesi, Migrations, Comparisons, bin ve obj kapsam dışıdır. Kaynak dosyası olmayan veya test projesinin doğrudan başvurmadığı katmanlar reddedilir. Tüm modüller için başlangıç kapsamı Application ve Unit’tir. Diğer katmanları ayrı çalıştırın.

## Sonuçlar

`coverage/measurements/<modül>/<katman>/<test türü>/<UTC>/` her çalıştırma için ayrıdır. `summary.json` içinde SHA, çalışma ağacının değişiklik durumu, SDK ve araç sürümleri, kaynak dosyaları, test projesi, filtre ve ham rapor yolları bulunur. `stryker-config.json` üretilen ayarları, `stryker/` HTML ve JSON raporlarını, `coverlet/` özgün Cobertura XML dosyasını içerir. Cobertura tüm koşuyu kapsayabilir. Modül için özetteki filtrelenmiş sayıları kullanın.

- [Mutation skoru](https://stryker-mutator.io/docs/mutation-testing-elements/mutant-states-and-metrics/) = 100 × (Killed + Timeout) / (Killed + Timeout + Survived + NoCoverage). CompileError, RuntimeError ve Ignored ayrı sayılır. Pending veya tanınmayan durum varsa skor verilmez.
- Line ve branch yüzdeleri ayrı hesaplanır. Her biri için kapsanan ve toplam sayı saklanır. Eksik ölçüm veya boş payda `null` olur. Araç hatasında `incomplete` işaretli koşu yayımlanmaz.
- Yüzdeleri ortalamayın. Aynı SHA, araç sürümleri ve test koşullarında ayrık kapsamlar için pay ve paydaları ayrı toplayın. Örtüşen Unit ve Integration sonuçlarını ayrı tutun. Betik genel skor hesaplamaz.

### CRS ve ADV Infrastructure Integration kanıtları (27.12.2026)

`2f29a1cd3857452aab49a3c69e29f8f7b40ceff4` üzerinde yalnızca aşağıdaki filtrelerle seçilen testler çalıştırıldı.
Coverage ve mutation ayrı koşulardır. Sonuçlar tam Integration paketini temsil etmez.

| Modül | Test filtresi | Coverage (geçen) | Mutation (Stryker tarafından bulunan) |
| --- | --- | --- | --- |
| CRS | `FullyQualifiedName~Crs` | [#11](https://github.com/fzzehra/moodle-modernization/actions/runs/52082354482) (275) | [#13](https://github.com/fzzehra/moodle-modernization/actions/runs/52082957377) (275) |
| ADV | `FullyQualifiedName~Adv` | [#12](https://github.com/fzzehra/moodle-modernization/actions/runs/52082419071) (228) | [#14](https://github.com/fzzehra/moodle-modernization/actions/runs/52082994000) (228) |

## Allure Environment

CI checkout ile gelen `docs/measurements` özetlerini `historical` olarak gösterir.
PR sırasında ölçüm başlatılmaz. Yeni bir yerel koşuyu paylaşmak için aşağıdaki
komuta yalnız ilgili koşu dizinini veya modül kökünü verin. Çıktıyı gözden geçirip
yalnız üretilen `summary.json` dosyalarını PR'a ekleyin. Ham raporlar yerelde kalır.
Aynı özet tekrar aktarılabilir, farklı içerik mevcut dosyanın üzerine yazılmaz.

```powershell
python tests/mutation_metrics.py --archive coverage/measurements/CRS
python tests/mutation_metrics.py docs/measurements
```

Yerelde hazırlık varsayılan olarak `coverage/measurements` okur.
Hazır JUnit ve Playwright sonuçlarıyla PowerShell örneği:

```powershell
python tests/mutation_metrics.py coverage/measurements
python --% tests/prepare_allure.py allure-results coverage "" docs/measurements
tests/e2e/node_modules/.bin/allure generate allure-results --single-file -o allure-report
python tests/allure_features.py allure-report/index.html
```

Üçüncü argüman isteğe bağlı k6 özet dizinidir. Dördüncü argümandan başlayarak birden fazla ölçüm kökü verilebilir.
`Mutation.*` satırları her koşuyu ayrı gösterir. SHA karşılaştırması CI'da
`GITHUB_SHA`, yerelde HEAD ile yapılır. `DIFFERENT` geçmiş ölçümü belirtir.
`Not run` ölçüm yok, `empty` ilgili kapsam boş, `incomplete` sonuçlar geçersiz
anlamına gelir. Eski özetlerde süre `N/A` kalır. Yeni özetlerde `durationSeconds`
ölçüm adımlarının toplam süresini saniye olarak verir.
