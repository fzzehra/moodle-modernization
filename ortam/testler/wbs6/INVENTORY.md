# WBS-6 paket envanteri ve koruma

05.12.2026: özgün 950 dosya, 88.361.466 bayt; tümü SHA-256 ile yedek arşiv içinden yeniden doğrulandı. `inventory.json` özgün yolları, boyutları, sınıfları ve özetleri içerir. Dosya sayısı azaltmak için hiçbir kanıt silinmedi.

| Sınıf | Dosya |
| --- | ---: |
| reproduction_script_or_guide | 11 |
| metadata_or_summary | 10 |
| warmup_or_pilot | 187 |
| measured_run | 640 |
| invalid_or_failed_archive | 102 |

160 nihai ölçümün her biri summary, execution, points ve stats olmak üzere dört dosyayla tutulur (640 dosya). Isınma/pilot ve geçersiz/başarısız arşivleri nihai sonuçlara katılmaz; yöntem hatalarını ve tekrar nedenlerini açıklar. Metaveri ve türetilmiş tablolar ham kayıtların yerine geçmez. Cache/pyc dosyası yoktur.

## Yerel güvence

Repo dışı arşiv: `/home/asl_ceren_can/moodle-lab/wbs6-delivery-backup/pre-main-20261205.tar.gz` (4.309.720 bayt). SHA-256: `45f75b183529ba852c00e47c546cbb1c7f8518be089dca1b5dce83b50db97f8d`. Üç çalışma belgesi de bu arşivdedir. Yerel güvence commit'i: `ba033a3`. Eski stash kayıtları korunur.

## Paylaşım ve arşivleme

Ham points/stats yeniden üretilebilirlik için PR'da tutulur. Isınma/pilot/hata kanıtları açıklamalarıyla korunur. Özel coverage dizini, özgün oturumlu özetler, veritabanı/dataroot kopyaları ve ayrıntılı özel günlükler dahil edilmez. Sentetik örnek hesaplar gerçek kişi verisi değildir. Betiklerdeki izole test parolaları üretim sırrı değildir; gerçek kimlik bilgileri ortamdan okunur.

İleride ayrı kanıt arşivi gerekirse SHA-256 manifestiyle sürümlenmiş tar.gz, kalıcı erişim bağlantısı ve açma/doğrulama yönergesi birlikte teslim edilmelidir. Şu teslimde dosyalar taşınmadı veya silinmedi.

## Son teslim kontrolleri

160 ham koşu sayımı ve karşılaştırma/TABLES yeniden hesabı birebir eşleşti; özgün 939 evidence dosyasının SHA-256 değeri değişmedi. Python AST, mevcut Playwright imajıyla Node kontrolü ve k6 inspect geçti; yeni yük gönderilmedi. 52 yerel Markdown yolu kontrolünde yeni eksik yok. Ortak raporun Sinem bölümündeki iki TestResults TRX yolu mevcut main'de de yok; sahiplik nedeniyle değiştirilmedi ve delivery-validation.json içinde kaydedildi.

## Push öncesi paket kararı

954 dosyalık paket yaklaşık 88,6 MB; en büyük tekil dosya 2.236.593 bayt. GitHub 50 MiB uyarı/100 MiB tekil dosya ve 2 GiB push sınırlarının altındadır (GitHub Docs, 05.12.2026). Repository'de `ortam/testler/asg-grd/evidence/k6/*.points.json` ham kanıt örneği bulunur. Karşılaştırma çatısının yalnız redakte kayıt paylaşma kuralı o çatının kapsamındadır; bu performans paketinde hash doğrulaması için points/stats gereklidir. `.gitignore` içindeki coverage, TestResults, log, cache ve node_modules dışarıda kalır. 187 pilot/ısınma ve 102 arşiv dosyası yöntem izlenebilirliği için tutuldu; geçici cache bulunmadığından dosya çıkarılmadı.

Ara commit ve merge geçmişindeki 947 benzersiz WBS-6 blobu ile güncel paket tarandı: özel anahtar, GitHub/AWS token, JWT ve dolu oturum/Authorization alanı deseni bulunmadı. JSON parola/token/cookie/email anahtarı taramasında eşleşme yok. Kaynak betiklerdeki sentetik fixture parolaları ve izole DB parolası gerçek hesap/üretim sırrı değildir; kişisel kullanıcı dizini ve host adı yalnız yeniden üretim/provenans metaverisidir. Oturumlu özgün özetler ve özel günlükler yedeğin/özel coverage alanının dışında paylaşılmaz. Bu taramalar desen tabanlıdır; bilinmeyen sır biçimleri için mutlak garanti ileri sürülmez.
