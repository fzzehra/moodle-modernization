# Kayıpsız uyumluluk tekrarı — 06.12.2026

Bu kayıt önceki 55/78 test ve ilk gerçek Moodle denemesini değiştirmez. Uygulama tabanı main `532ef662f0ed29e9b8004125749177f7902a75ed`; test edilen dosyaların SHA-256 değerleri [ayrı 92+8 test kaydındadır](evidence/compatible-retry-test-results.json). Uygulama kodu Draft #105 kapsamındadır; main üzerinde yük testi yapıldığı veya tam aktarım kabulü sağlandığı iddia edilmez.

| Alan | Gerçek sonuç / politika | Kalan zorunluluk |
| --- | --- | --- |
| D04 | Kaynaktaki format=1 olan 10 teslimin tamamı işaretsiz, düz metindir. Metin aynen kopyalanır; özgün biçim/ham değerler mevcut source_snapshot günlüğünde korunur. HTML, entity, biçime duyarlı boşluk ve gömülü dosya kabul edilmez. | Bu kaynakta renderer/şema gerekmez; genel rich text desteği eklenmedi. |
| D09 sıra | 7 not kaleminin 3 ders içindeki kaynak sırası mevcut GrdService ID sırasıyla aynı. Yeniden numaralandırma yok; özgün sortorder günlükte korunur. Farklı/çelişkili sıra engellenir. | Bu kaynağın sırası için yeni şema gerekmez. |
| D09 pasif ayarlar | Açıkça listelenen devre dışı/eşdeğer değerler özgün günlükte korunur. maxattempts=1 altında reopening ikinci deneme açmaz; yalnız bu koşul kabul edilir. Bilinmeyen sıfır alanlar genel olarak serbest bırakılmaz. | Aktif eksik davranışlar engellenmeye devam eder. |
| D03 | 4 boş `new` satır hedefin içerikli draft/submitted sözleşmesinde temsil edilemiyor. | Kayıpsız arşiv temsili kabulü veya ayrı ürün/şema değişikliği kararı. Draft'a sessiz dönüştürme/silme yok. |
| D09 aktif | 4 ödevde sendstudentnotifications=1. Gerçek dry/ilk/tekrar tam bu alanda durdu. Başka eşlenmeyen metadata da korumalıdır. | Bildirim davranışının açıkça arşivde saklanması kabulü veya ayrı kapsamlı uygulama kararı. Tek hata çözülünce tüm alanlar kabul edilmiş sayılmaz. |
| D13 | 6 fiziksel dosya stamps/resource/draft alanlarında; gerçek ASG submission_files 0. Kaynak SHA-1/boyut/SHA-256 kontrolü önceki kanıtta başarılı. | Alan/context/yetki eşlemesi veya açık kayıpsız arşiv kapsamı kararı. Teslim diye yeniden etiketleme yok. |

Yeni şema, API, yetkilendirme, ürün özelliği veya üretim havuz ayarı değiştirilmedi. Moodle kaynak `mod/assign/locallib.php` içindeki maxattempts kontrolü ve hedef GrdService.OrderBy(Id) incelendi. Bildirimler için ASG kapsamını açıkça arşive indirgeyen mevcut bir ekip kararı bulunmadı; ADV bildirimlerinin kapsam dışılığı ASG'ye uygulanmadı.

**Gerçek doğrulama:** 92 entegrasyon +8 runner birim geçti; 0 fail/skip. Yeni 14 vaka metnin birebir korunduğunu, sıralamayı ve aktif ayarların reddini kapsar. 19 özgün fixture değiştirilmedi:10 destekli/9 beklenen engel. Gerçek AUTH/CRS, ortak CLI, ClamAV/EICAR, ilişkisel/sayı/hash mutabakatı, idempotent tekrar ve iki gerçek process-kill/recovery bu yeni kohortta tekrar geçti. [70 ayrı vaka kaydı](evidence/compatible-retry/shared-cli.json).

**Tam kaynak denemesi:** Yeni boş hedef/ayrı dosya deposu, gerçek ClamAV ve readonly özgün Moodle soğuk kopyasında dry/ilk/tekrar çalıştırıldı. [Yeni gerçek rapor](evidence/live-moodle-compatible-retry.json):üçü exit1/D09; ASG/GRD/FILE dokuz hedef tablosu0satır. 499 kaynak tablosunun tüm hashleri ilk deneme ve yeni önce/sonra kayıtlarıyla aynı. AUTH/CRS gerçek ilk aktarım başarılı, tekrar0insert/update; upstream lost-info sayıları raporda korunur. Tam kaynağın başarılı ASG sayı/hash/FK veya kesinti kabulü verilemez; fixture kanıtları bunun yerine geçirilmez. Eski hedef hacmi/konteyneri adlandırılarak korundu; yerel kaynak/kanıtlar silinmedi.

[Karar ve kaynak uyumluluk sayıları](evidence/compatible-retry-decisions.json). `verify_delivery.py` yeni test kaynak hashlerini, ham vaka/tekrar/kesinti kayıtlarını ve kendi bölüm sınırlarını denetler. Önceki README protokolüyle yeni isimli boş hedefte tekrar üretilebilir; önceki çıktılar üzerine yazılmaz. Kaynak satırlar, kişisel veri, bağlantı sırları ve ham TRX/loglar ignored coverage içinde kalır.

**WBS-6:** Host hâlâ8CPU/8.222.576.640byte; daha önce6CPU üretici50VU kapasitesini sağlayamadı. Yeni bağımsız kalibre üretici yok; geçersiz yük tekrarlanmadı. Son geçerli5VU K8/K9 geçti, K10 dört browser hedefinde DB RAM nedeniyle başarısız; önceki profil/kanıtlar korunur. Performans kabulü açık.

**YZ:** Codex GPT-6 tabanlı; kesin alt sürüm görünür değil. Kaynak semantiği ve mevcut mimari incelendi; kod, gerçek test ve güvenli durma sonucu kaydedildi. Aktif YZ/insan eforu ölçülmedi; koşu/CI süreleri efora çevrilmedi. İnsan incelemesi yapılmış sayılmadı; teknik kapsam kararları kullanıcı özerklik yetkisiyle uydurulmadı. Diğer ekip görevlerine müdahale edilmedi. #105 Draft ve tam kabul açık.

## Sonar takip doğrulaması

Main belge PR134 `6834921` normal merge ile korundu; yalnız kendi ek kayıtlarındaki çakışmalarda iki tam blok birlikte saklandı. ec204a8 CI SonarCloud reliability C bulgusunun kendi alanındaki döngü tanısı, nullable tarih dönüş tipi ve test dizi ayırması düzeltildi; suppress/eşik değişmedi. İlk yeniden derlemede test sabiti yanlış fixture sınıfına konduğu için CS0103 oluştu; başarısız log korundu, doğru test sınıfına taşındı. Sonra **92 entegrasyon+8 birim tekrar geçti,0fail/skip**. [Ayrı kaynak hashli kayıt](evidence/sonar-fix-test-results.json), ayrı70vaka evidence/sonar-fix altında. Eski92/78/55 kanıtları değişmedi. Bu davranış eşdeğer statik analiz düzeltmesi için tam Moodle tekrar çalıştırılmadı; gerçek tam kaynak raporu ec204a8 ikililerine aittir. D03/D09/D13 kabulü değişmedi; #105 Draft. Aktif YZ/insan eforu ölçülmedi. Son uzak CI sonucu ayrıca denetlenir.
