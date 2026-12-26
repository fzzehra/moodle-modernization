# ASG ve FILE yükleme • 26.12.2026

## Integration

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
