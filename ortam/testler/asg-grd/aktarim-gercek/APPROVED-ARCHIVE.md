# Onaylı özel arşiv ve gerçek aktarım kabulü — 08.12.2026

Uygulama kaynak commit’i `dd2f380e3aae37f7212b9380ae76913c9d8399c4`; [kaynak hashli test kohortları](evidence/approved-archive-test-results.json) ve [çalışan ikili hashleriyle gerçek rapor](evidence/approved-archive-live-final.json) birlikte okunur. Daha sonraki 73 d 582 c main birleşmesi yalnız ekip doküman/kanıtlarını getirir; ölçülen üretim kodu aynı kalmıştır. Eski 55/78/92 kohortlar ve önceki başarısız gerçek denemeler korunur. Bu sonuçlar eski performans ölçümlerine eklenmez.

## Kabul kapsamı ve gerçek sayılar

| Kaynak / karar | Canlı hedef / özel arşiv | Sonuç |
| --- | --- | --- |
|4 ödev, 14 teslim, 5 kural, 5 ödev notu, 3 kategori, 7 kalem, 24 öğrenci notu, 9 dosya metadata satırı: 71 satır |58 ürün satırı: 4/10/5/5/3/7/24; D03’te 4 teslim ve D13’te 9 dosya/dizin satırı özel arşivde |71=58+4+9; sessiz atlama veya new→draft dönüşümü yok |
| D03 |4 özgün boş new satır; tam kaynak alanları ve durum korunur |d 03.json kaynakla birebir; canlı Submissions 10 |
| D09 |4 ödevin etkin öğrenci bildirim ayarı; toplam 199 metadata/config kaydı |assign 4, modules 23, course_sections 15, course_modules 5, context 81, assign_plugin_config 28, grade_categories 3, grade_items 7, grade_grades 24, files 9. Bu 4 ayar 199’a dahildir; sayılar örtüşen karar/metadata kümeleri olarak ayrıca toplanmaz |
| D13 |6 fiziksel dosya+3 dizin metadata satırı; 5 benzersiz içerik blobu |Özgün alan/context/kimlik/ad/yol/sahip/diğer metadata ve MoodleSHA1 korunur; 6 dosyada SHA1/SHA256/boyut mutabakatı geçti |
| Gerçek FILE canlı alanı |Kaynak ASG submission_files 0; hedef file_entry/file_blob 0 |stamps/resource/draft dosyaları teslim diye yeniden etiketlenmedi; doğru sonuç 0 |
| Not sınırları |6 kalem 0–100, 1 kalem 0–200 |7 kaynak min/max, raw/final notlar ve teslim metin/durum/gerçek olay zamanı aynı |
| Backfill |asg.grd_file başarılı olduktan sonra 4 ödev zaten mevcut kalemle eşleşti; 0 yeni |7 kalem değişmedi; bağımsız backfill tekrarı ve yeniden import 0 insert/0 update, mükerrer 0 |

D09 metadata/config arşivi öğrenci bildirimi, geri bildirim eklentisi veya kaynak ağırlık/diğer ayar davranışını yeni uygulamada etkinleştirmez. Kaynak değerleri arşivlenmiştir; desteklenmeyen davranışın aynı olduğu iddia edilmez. Bilinmeyen yeni alanlar, dolu desteklenmeyen feedback payload’ı, etkin yorum eklentisi, gizli/koşullu etkinlik veya temsil edilemeyen gizlilik/aggregation/grade dönüşümleri güvenle engellenir. Bu kaynaktaki devre dışıcomments/wordlimit ayarları açık allowlist ile korunmuştur.

## Arşivin yeri, biçimi ve erişimi

Ana kabul arşivi: `coverage/wbs4-approved-archive-accepted-private/archive/1c5d10f3def77f498590208703ef32d7bb7feeb7eb11a41bd9a6a73bd85140b4`. İki kesinti/devam hedefinin bağımsız arşivleri [bütünlük makbuzunda](evidence/approved-archive-private-integrity.json) kayıtlıdır; önceki hedefler/volümler ve kaynak yedekleri silinmedi.

Biçim `ceren-asg-archive-v1`: UTF-8 JSON `source.json`, `d03.json`, `d09.json`, `d13.json`;`blobs/<SHA256>`;`manifest.json`; son yazılan `archive-complete.json`.11 dosya/171.614 byte; manifest 9 payload girdisini (4 JSON+5 blob) içerir, kendisini ve tamamlanma makbuzunu içermez. `source.json` aktarımda okunan 16 tablonun özgün snapshot’ıdır; tüm 499 Moodle tablosunun yedeği yerine geçirilmez. D03/D09/D13 kaynak kayıtları ve kaynak yedekleri ayrıca korunur.

İzole Linux’ta offline operatör(uid 1000) sahipliği, dizin 0700/dosya 0600 bağımsız denetlendi; CLI/probe aynı operatörle çalıştı. Uygulama API’sinden arşiv erişimi verilmedi. Raw kaynak satırlar, adlar, kullanıcı/dosya metadata’sı, içerik, parola/.env/oturum/log/TRX/DB arşivleri **Git’e dahil değildir**. Public kanıtlar yalnız sayılar, alan adları, özetler ve doğrulama protokolüdür. Başka işletim sistemindeki ACL sağlanmış sayılmaz.

Mevcut farklı arşiv girdisi üstüne yazılmaz; manifest/token tek başına güven kabulü değildir, tümpayload hashleri ve kaynak MoodleSHA1/size yeniden doğrulanır. Kaynak/hedef/arşiv dizinleri ayrı olmalıdır. Hedef offline/seed kapalı, kaynakreadonly soğuk kopya ve filedir readonlymount’tur.

## Gerçek koşular ve kesinti

[Gerçek dry/ilk/tekrar/backfill-tekrar](evidence/approved-archive-live-final.json): dördü exit 0, her tekrarda hedef satırları ve arşiv bytes aynı.499 kaynak tablosunun hashleri ilk 06.12 denemesiyle ve yeni önce/sonra ile aynı. Hedef ilişki/ID/sayıları, teslim zaman olayları, raw/final puanlar ve arşivlenmişID alanının sequence’da ayrılması bağımsız kontrol edildi. AUTH/CRS öncülleri 62 IDeşlemesini ve 2 sistemrolünü korur; öncüllerin lost-info kayıtları görünürdür ve başka sahibin kapsamı yeniden yazılmadı.

[İki gerçek kaynak process-kill/devam](evidence/approved-archive-live-interruptions.json): ayrı iki boş hedefte gerçek AUTH/CRS öncülleri ve gerçek ClamAV ile after-archive-blobs / after-commit-before-map noktalarında exit 137. Birincide ürün 0/arşivtamamlanma tokenı yok; ikincide 58 ürün satırı var fakat kendiIDmap 0. Her iki durumda devam+tekrar başarılı, sonhedef ve arşiv manifesti ana kabul ile aynı, mükerrer 0, kaynak 499 tablo aynı. Sentetik fixture süreç kesintileri de ayrı kohortlarda tutulur; gerçek koşu yerine geçirilmez.

İlk gerçek arşivli dry denemesi devre dışıassignsubmission.comments ayarında; ikinci numeric(10, 5) sıfır penalty’nin int 64 okunmasında durdu. [İlk](evidence/approved-archive-live-attempt1.json)/[ikinci](evidence/approved-archive-live-attempt2.json)başarısız kayıtlar 0 ürün satırıyla korunur. İlki açık devre dışı config allowlist’iyle, ikincisi decimalScore okuyup sıfırı doğrulayarak düzeltildi; puan veya penalty değeri dönüştürülmedi. Son kaynakta 13 hedefli+20 birim geçti; önceki 159 entegrasyon+20 birim geniş regresyon farklı kaynak hashleriyle saklandı. Kümeler örtüşür, toplanmaz. GerçekClamAV/EICAR testleri ve özgün 19 fixture beklentileri korunur.

## Yeniden üretim

Özel.env dosyaları/kaynak filedir ve boş hedefEFşemalarıyla:

```sh
dotnet Moodle.Migration.dll --source '<readonly-source>' --target '<isolated-target>' --only asg.grd_file --source-filedir /legacy --target-filedir /results/store --approved-archive-directory /results/archive --offline-target --clamav-host clamav --report-dir /results/report
```

`--dry-run` yazmaz; verilen `--only asg.grd_file` gerçek sonrası `grd.item_backfill`i de seçer; backfill bu adıma bağımlıdır. `--only grd.item_backfill` öncülleriyle çalışır. Yeni boş hedef/çıktı adı kullanın, eski kanıtlar üstüne yazmayın.

- [live_archive_validate.py](live_archive_validate.py) gerçek sayı/FK/hash/arşiv/backfill denetimi.
- [live_archive_interruption.py](live_archive_interruption.py) iki ayrı gerçek kaynak process-kill/devam; hedefleri silmeden korur.
- [verify_delivery.py](verify_delivery.py) yalnız statik/public kanıt doğrulaması; yük veya aktarım yapmaz.

İzole özgün kaynak ve onaylı arşiv için kabul sağlandı. Kurum üretim ortamına kesme-geçiş/dağıtım yapılmadı; arşivlenen davranışlar yeni özellik diye sunulmaz. K8 tarayıcı 50 VU ölçülemedi/donanım sınırlılığı olarak kapatıldı; geçerli 5 VU sonuçları korunur, geçersiz ölçüm tekrarlanmadı. K10 DBRAM başarısızlığı ve eski ölçüm revizyonları korundu. T-FILE-02/12 Zehra’nın kullanıcı tarafından iletilen yazılı kesin kabulüyle bilinçli tasarım farkıdır; WBS-5 Fark sonuçları korunur. K17 Ölçülmedi kayıtları kabul edildi; değerleri değişmedi. Aktif YZ/insan eforu Ölçülmedi.
