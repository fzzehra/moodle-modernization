# ASG ve FILE yükleme • 26.12.2026

## Genişletilmiş Integration ölçümü

[Parametrik Linux çalıştırıcısı](module-measure.md) ile gerçek PostgreSQL ve ClamAV servisli işlerde Coverlet ve Stryker aynı filtreyi kullandı. #260 ve #265 regresyonları ilk altı koşuda yer aldı. Son FILE API koşusu #271, son ASG Infrastructure koşusu #273 kaynaklarını içerir. [Kaynak örnekleri ve GitHub arşiv özetleri](asg-upload-resources.json) her işin commit, filtre, SHA-256 ve test sayılarını ayrı verir. Host CPU, ardışık /proc/stat örnekleri arasındaki en yüksek meşguliyet oranıdır. GNU time maksimum RSS bütün konteynerlerin toplamı değildir.

| Kapsam | Geçti | Satır % | Dal % | Öldürülen | Timeout | Yaşayan | Kapsanmayan | Skor % | CI |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---|
| [ASG/Infrastructure](measurements/ASG/Infrastructure/Integration/20261226T162249004300Z/summary.json) | 81 | 60.0 | 52.33 | 62 | 0 | 28 | 50 | 44.29 | [İş](https://github.com/fzzehra/moodle-modernization/actions/runs/51974607900) |
| [ASG/Application](measurements/ASG/Application/Integration/20261226T162251807078Z/summary.json) | 62 | 91.98 | 87.38 | 179 | 0 | 51 | 27 | 69.65 | [İş](https://github.com/fzzehra/moodle-modernization/actions/runs/51974614404) |
| [FILE/Infrastructure](measurements/FILE/Infrastructure/Integration/20261226T162251052889Z/summary.json) | 43 | 96.3 | 77.42 | 100 | 2 | 45 | 14 | 63.35 | [İş](https://github.com/fzzehra/moodle-modernization/actions/runs/51974620880) |
| [FILE/Application](measurements/FILE/Application/Integration/20261226T162249099629Z/summary.json) | 43 | 100.0 | 97.62 | 47 | 1 | 9 | 0 | 84.21 | [İş](https://github.com/fzzehra/moodle-modernization/actions/runs/51974627617) |
| [FILE/Api](measurements/FILE/Api/Integration/20261226T162241801039Z/summary.json) | 43 | 90.0 | 50.0 | 22 | 0 | 11 | 11 | 50.0 | [İş](https://github.com/fzzehra/moodle-modernization/actions/runs/51974634778) |
| [ASG/Api](measurements/ASG/Api/Integration/20261226T162258927100Z/summary.json) | 53 | 100.0 | 100.0 | 26 | 0 | 0 | 0 | 100.0 | [İş](https://github.com/fzzehra/moodle-modernization/actions/runs/51974641370) |
| [FILE/Api](measurements/FILE/Api/Integration/20261226T164201446624Z/summary.json) | 44 | 93.33 | 50.0 | 26 | 0 | 8 | 10 | 59.09 | [İş](https://github.com/fzzehra/moodle-modernization/actions/runs/51976919178) |
| [ASG/Infrastructure](measurements/ASG/Infrastructure/Integration/20261226T164341287974Z/summary.json) | 84 | 94.78 | 81.4 | 99 | 0 | 31 | 10 | 70.71 | [İş](https://github.com/fzzehra/moodle-modernization/actions/runs/51977121315) |

Filtreli test sayıları farklı katmanlarda tekrar eder ve toplanmaz. Tam paket mutation skoru değildir. Timeout tespit sayısında yer alır. İlk işlerde Allure etiketinde filtre yanında full yazıyordu. #270 bu etiketi filtered olarak düzeltti. Ham filtreler ve sayılar değişmedi.

## Tarihsel Integration ölçümü (#259)

[Altı ölçüm](https://github.com/fzzehra/moodle-modernization/actions/runs/51963904689) PR #259 için GitHub tarafından oluşturulan 5fdab788 birleştirme adayında çalıştı. Ortak scripts/measure.py ile ASG için AssignmentApiTests, FILE için FileUploadV2Tests kullanıldı. Her özet kaynak dosyalarını ve filtreyi içerir. Sınıf filtresi dışındaki testler skora katılmaz. Uyarlama örneği: `python3 -B scripts/measure_asg_upload.py FILE Application`. Arşivleme tests/mutation_metrics.py --archive ile yapıldı. Ham raporlar Actions içinde 14 gün. Kalıcı özetler aşağıda.

| Modül | Katman | Satır % | Dal % | Öldürülen | Timeout | Yaşayan | Kapsanmayan | Skor % |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| ASG | [Api](measurements/ASG/Api/Integration/20261226T145205290746Z/summary.json) | 100.0 | 100.0 | 24 | 0 | 2 | 0 | 92.31 |
| ASG | [Application](measurements/ASG/Application/Integration/20261226T145222137358Z/summary.json) | 90.37 | 78.16 | 148 | 0 | 70 | 39 | 57.59 |
| ASG | [Infrastructure](measurements/ASG/Infrastructure/Integration/20261226T145204112316Z/summary.json) | 6.96 | 1.16 | 2 | 0 | 2 | 136 | 1.43 |
| FILE | [Api](measurements/FILE/Api/Integration/20261226T145201600651Z/summary.json) | 90.0 | 50.0 | 18 | 0 | 15 | 11 | 40.91 |
| FILE | [Application](measurements/FILE/Application/Integration/20261226T145202649986Z/summary.json) | 93.75 | 85.71 | 37 | 1 | 15 | 4 | 66.67 |
| FILE | [Infrastructure](measurements/FILE/Infrastructure/Integration/20261226T145203199948Z/summary.json) | 90.12 | 67.74 | 95 | 2 | 37 | 27 | 60.25 |

Stryker tespit sayısına timeout dahil eder. CompileError ve Ignored geçerli mutant sayısına dahil değildir. ASG Infrastructure için 136 kapsanmayan mutant özellikle dosya politikası, silme ve örnek veri yollarının seçilen API testleriyle sınırlı kaldığını gösterir. Bu sonuç tüm Integration paketinin skoru olarak kullanılamaz.

[Ön ölçüm](measurements/FILE/Application/Integration/20261226T104021670589Z/summary.json) 2394487 üzerinde SDK 10.0.404 ile yapıldı. 36 öldürülen, 1 timeout, 16 yaşayan, 4 kapsanmayan, %64,91. MZ başlangıcı, gömülü NUL ve yasak karakter vakaları eklendi. SDK ve revizyon farklı olduğundan değişim tek etkene bağlanamaz. ASG'de boş teslim Location yanıtı ve yanlış dersin silinme kaydını sorgulama için [#260](https://github.com/fzzehra/moodle-modernization/pull/260) ayrı regresyonlar ve tarih sıralaması ile karma teslim türü kontrollerini içerir. Bunlar bu skorlara dahil değildir. FILE API için form sınırı, path, overwrite ve yanıt başlığı mutantları kaldı.

## Unit

Önceki [ASG](measurements/ASG) Application %49,80, Domain, Api ve Infrastructure %0 (93d6fc2), Web %46,88 (f1f0caf). [FILE](measurements/FILE) Application %83,33 (adfb21e), Infrastructure %16,64 (dbfbdd9). Bu tarihsel Unit kapsamları Integration filtresinden ayrıdır. İrem'in sonuçları değiştirilmedi.

## Kontrol sınırları

#259 standart CI koşusunda 1050 Unit geçti, Integration 950 geçti ve 2 atlandı. Filtreli ölçümler ayrı işlemlerdir. ASG Application içinde 23 metin, 17 mantık ve 13 eşitlik mutantı yaşadı. FILE Infrastructure içinde dış transaction ve savepoint yollarında yaşayan mutantlar var. Bunlar doğrudan ürün hatası sayılmadı. Geçerli skorlar tüm test sınıflarıyla çalışılmış gibi sunulmamalı.

### Regresyonların etkisi

ASG Infrastructure ilk genişletmede 81 testle 115 satırın 69’una ulaştı. Kapsanmayan 50 mutantın 46’sı AsgSampleSeedContributor içindeydi. #273 kimlik uyuşmazlığı, tekrar yükleme ve taslak/teslim ayrımı testlerini ekledi. Son filtre ayrıca FileUploadV2Tests içindeki #271 vakasını da kapsıyor. 84 testle 109 satıra ulaşıldı. Kapsanmayan mutant sayısı 10’a indi. Yaşayan sayısı 28’den 31’e çıktı. Farkın tamamını tek bir teste bağlamak mümkün değildir.

FILE API aynı filtreyle 43 testten 44 teste çıktı. #271 sonrası Location, yabancı kullanıcıyla silme, sahibinin silmesi ve eş içerikli diğer kaydın okunması denetlendi. Yaşayan mutant sayısı 11’den 8’e indi. Ortak Unit sonuçları önceki revizyonlara aittir.
