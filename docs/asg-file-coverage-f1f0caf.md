# ASG ve FILE yükleme kapsamı

Ölçülen commit `f1f0caf9a06270b4d299def938d0a3eb60197e97`. SDK 10.0.405, Coverlet 10.1.1.

## Integration

[CI build-test](https://github.com/fzzehra/moodle-modernization/actions/runs/51862391103) Release koşusunda 937 başarılı, 0 başarısız, 2 atlanan test var. Atlananlar gerçek ClamAV gerektiren ASG aktarımı ve T-FILE-14. İkisi de yerel tam pakette geçti. Yerel sonuçlar CI kapsamına eklenmedi.

GitHub tarafından bildirilen SHA-256 ile doğrulanan coverage (17877988039) ve results-dotnet (17877264767) arşivleri kullanıldı. Integration Cobertura XML SHA-256 değeri `2bafe7a6b403697c2a2bf944aa375917c4e5bdfdbedf930d3a3bbc51cc5a0d74`. Dört Integration özeti aynı XML'den türetildi. runUtc alanı build-test başlangıcıdır. Her özetin files listesini ve uzantısız kaynak proje adını [measure.py](../scripts/measure.py) içindeki coverage fonksiyonuna XML ile vererek yeniden hesaplayın. Dosyalar [ortak kurallarla](mutation-coverage.md) seçildi. ASG Api için AssignmentEndpoints.cs dahil edildi. Domain ve Web doğrudan Integration projesi başvurusu taşımıyor.

| Kapsam | Satır | Dal |
|---|---:|---:|
| ASG Application | 165/170 | 195/206 |
| ASG Infrastructure | 65/107 | 46/88 |
| ASG Api | 30/30 | 2/2 |
| FILE Infrastructure | 630/694 | 242/310 |
| FILE Application / UploadValidation.cs | 26/26 | 36/42 |
| FILE Api / DraftEndpoints.cs | 26/29 | 4/6 |
| FILE Infrastructure / DraftUploadService.cs | 70/77 | 44/62 |

Son üç satır sınıf bazında ayrıntıdır. Modül toplamlarına tekrar eklenmez.

Yerel tam paket denemelerinde 939 testten sırasıyla 10, 20 ve 10 test PostgreSQL bağlantı veya akış hatası verdi. Son denemede AUTH ve ADV sınıflarındaki 10 test ayrıca çalıştırıldığında geçti. Tek bir temiz yerel tam koşu elde edilemedi. Bu nedenle Integration için güvenilir bir Stryker başlangıç koşusu yok ve mutation skoru bildirilmiyor.

## Web Unit

`python3 scripts/measure.py ASG --mode both --layer Web --suite Unit` ile 1041 başarılı, 0 başarısız, 0 atlanan test. AsgClient.cs için satır 26/41, dal 25/36. Stryker 5.1.0 skoru %46,88 (15 killed, 7 survived, 0 timeout, 10 no coverage). 5 compile error ve 1 ignored paydada yok. Razor işaretlemesi ölçülmedi. Diğer katmanların ve FILE Unit ölçümlerinin eski kayıtları kendi commitleriyle korundu.

Beş özet `python3 tests/mutation_metrics.py --archive` ile yayımlandı. Allure girdisi `python3 tests/mutation_metrics.py docs/measurements` ile denetlendi.
