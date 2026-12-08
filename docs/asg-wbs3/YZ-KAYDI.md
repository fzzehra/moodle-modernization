# ASG WBS-3 — Yapay zekâ ve efor kaydı


## 22.11.2026 — güncel süre ve teslim kapanış kaydı

**Gerçek aktif YZ çalışma süresi: Kullanıcı doğrulaması bekleniyor.** Kullanıcı ek doğrulanmış kaydı olmadığını bildirdi; aktif süreye rastgele saat atanmadı.

Yerel ASG/FILE sohbetindeki 26 tamamlanmış turun **kayıtlı işlem süresi 5 saat 19 dakika 16 saniyedir** (19.156.067 ms). Bu değer araç/test/onay beklemesi içerebilir ve **aktif YZ eforu değildir**. Tamamlanmış kayıtlar 17.11.2026 13:22:52–22.11.2026 00:20:12 (Europe/Istanbul) aralığındadır; aradaki tüm takvim süresi toplanmadı.

Araç aralıklarını yaklaşık çıkarma sonucu **yaklaşık 3 saat 42 dakika** kalır. Bu artık da aktif model ölçümü veya güvenilir bir sınır değildir; süre alanını doldurmak için kullanılmadı. Ayrı ortam kurulum sohbeti (7 tur, kayıtlı işlem süresi 1:30:39), yedi Guardian alt oturumu ve açık olan bu araştırma turu ASG toplamına eklenmedi. Eksik/dış oturumlar için tam kapsama iddiası yoktur.

[Yöntem, kaynaklar ve 26 tur dökümü](YZ-SURE-DEGERLENDIRMESI.md) · [Makine kanıtı](YZ-SURE-KANITI.json).

PR #52 main **129235f** içinde; uzak main aynı commit'tir. Teslim commit'i a7eb58e ile main arasında kaynak/test/Docker farkı yoktur. Önceki gerçek doğrulama **1008/1008 .NET, 54/54 JS, 9/9 Playwright** ve PostgreSQL 17/ClamAV/Compose/migration sonuçları korunur. Bu belge çalışmasında testler tekrar çalıştırılmadı.

Güncel yöntemde manuel kodlama/efor karşılaştırması yapılmaz; bu tur Basic COCOMO hesabı yapılmadı. Aşağıdaki eski tarihler o günün bağlamıdır; süre ve teslim için bu üst kayıt geçerlidir. Bağımsız ASG/FILE teknik görev kalmadı; kesin aktif efor alanı doğrulanamıyor.


17 Kasım 2026, Europe/Istanbul. Kullanıcı: Aslı Ceren Can. Başlangıç: `db2948e4aa542b227a83a41b71b97b90d36d0863`; dal: `codex/asg-wbs3-implementation`.

**Model ve sürüm:** OpenAI Codex masaüstü ajanı, GPT-6 tabanlı. Kesin alt model/sürüm ve düşünme seviyesi bu oturumda doğrulanabilir metadata olarak sunulmadı; tahmin edilmedi.

**Kullanılan adım(lar):** Gereksinim/tasarım incelemesi, kod ve test üretimi, yerel doğrulama, dokümantasyon. İnsan kod incelemesi yapılmış sayılmıyor.

**Verilen bağlam:** Kullanıcının “WBS-3 – ASG Modülünün Eksiksiz Geliştirilmesi” başlıklı 23 bölümlü görev metni; WBS-1 §4.4; WBS-2 §2.3, §3.4, §4.3; izlenebilirlik; ortam rehberi ve ortak feature; eski ASG karakterizasyonu ve kanıtları; mevcut beş .NET projesi, ortak arayüzler, sahteler, Docker ve test/CI yapılandırması. Eski kanıtlar değiştirilmedi.

**Prompt/görev özeti:** ASG-FR-01/02/03, ASG-BR-01/02 ve ASG-NFR-01'i alan/uygulama/API/EF/Blazor katmanlarında geliştir; gerçek IAssignmentQuery bağla; her M gereksinimine birim ve PostgreSQL entegrasyon testi ekle; Playwright, diğer modüllerin geliştirilmesi, commit/push/PR/merge yapma; gerçek test sonuçlarını belgele. Tam özgün görev metni Codex sohbetindeki kullanıcı ekidir; gizli hesap veya oturum verisi kopyalanmadı.

**Kullanıcı kararları:**
- “Yeni bölüm sorgusu sözleşmesini ekle”: mevcut ICourseDirectory değiştirilmeden ICourseSectionQuery ve geçici FakeCourseSectionQuery eklendi.
- “WBS-1 kimliklerini koru”: BR-01 gönderme onayı; BR-02 işlem anında yetki ve teslim penceresi. Sürüm çakışması WBS-2 ek davranışı olarak test edildi; gereksinim kimliği yeniden tanımlanmadı.

**Yapılan iş:** Teslim raporundaki yeni ASG kaynakları, migration/model snapshot, 19 yeni birim testi ve 20 yeni entegrasyon testi; sadece ASG izlenebilirlik satırları; kullanım ve kanıt kayıtları. Teslim listesi dahil tüm yeni kod YZ tarafından üretildi. EF migration dosyaları EF CLI ile oluşturuldu.

**Yapılan düzeltmeler:**
1. Windows Git, WSL sahipliği nedeniyle repository'yi güvenilir bulmadı; global safe.directory değiştirilmedi, Git WSL içinde kullanıldı.
2. WSL sandbox erişimi reddedildi; izinli WSL çağrılarıyla devam edildi. WSL'de dotnet bulunmadığından .NET 10 SDK konteyneri kullanıldı.
3. apply_patch UNC yoluna yazamadı; PowerShell dosya yazımı kullanıldı.
4. İlk ASG derlemesinde SQL check constraint metinlerindeki üç raw-string sınırı hatalıydı (9 derleyici tanısı); ifadeler parantezle sınırlandırıldı.
5. İkinci derlemede EF Design 10.0.13 ile transitif EF 10.0.0 sürüm çakıştı (CS1705). Infrastructure'a EF Relational 10.0.13 doğrudan referansı eklenerek sürümler hizalandı. Web'de FrameworkReference ile gereksiz hale gelen Components.Web paket referansı kaldırıldı.
6. Kapsam/işlev incelemesinde gerçek IAssignmentQuery'nin birim testi, Blazor GET ve gerçek SSR form POST testleri, seed idempotans testi, bozuk JSON için standart 400 eklendi. Bunlar insan düzeltmesi değil ajan öz incelemesidir.
7. İlk diff kontrolünde PowerShell kaynaklı EOF boş satırları saptandı ve düzeltildi. .NET File API'ye provider nitelemeli PowerShell yolu verilmesi normalizasyon denemesinde hata verdi; Get-Content/Set-Content kullanıldı. Docker'ın root sahipli migration/coverage dosyaları kullanıcının sahipliğine geçirildi.
8. TRX ek dosya adındaki [1] karakterinin PowerShell wildcard olarak yorumlanması, kanıt özeti çıkarımında hata verdi. LiteralPath kullanılarak JSON gerçek iki TRX dosyasından yeniden oluşturuldu.
9. Sandbox yerel HTTP bağlantısını engelledi; izinli çağrıyla Compose uygulamasına erişilip gerçek sonuçlar alındı.

**Test ve doğrulama sonuçları:** Başlangıç 8 birim/mimari + 7 entegrasyon geçti. İlk ASG turu 26 + 22; ek testlerle 27 + 25; üç odaklı Blazor testi geçti. Son kod turu 27 + 27 = 54 geçti, 0 başarısız, 0 atlandı. İki başarısız derleme turu yukarıda kayıtlıdır. Son derleme/testlerde uyarı veya hata yok. GitHub CI ve CodeQL uzakta çalıştırılmadı. Playwright yazılmadı/çalıştırılmadı.

**Harcanan süre:** İnsan: ölçülmedi. YZ çalışma süresi: ayrı bir kronometre tutulmadığı için toplam süre beyan edilmiyor. Test yürütücüsü son birim koşusunu yaklaşık 55 ms, entegrasyonu yaklaşık 12 sn olarak raporladı; bunlar toplam geliştirme eforu değildir. TRX dosyaları kesin koşu zamanlarını içerir.

**Kanıt:** `coverage/delivery/*.trx` ve iki benzersiz `coverage.cobertura.xml` yerel, gitignore kapsamındadır. Paylaşılabilir özet: `DOGRULAMA.json`; ayrıntılı sonuç ve komutlar: `TESLIM-RAPORU.md`. Commit veya PR oluşturulmadı.

## Tarihsel manuel/YZ planı (güncel yöntem değildir)

17.11.2026 planında teslim kaydetme YZ, teslim listesi manuel olarak düşünülmüştü; gerçekte ikisi de YZ ile üretildi. Bu tarihsel bilgi korunur. 18.11.2026 yöntem değişikliğiyle manuel üretim zorunluluğu kaldırıldığından bugün karşılanmamış bir manuel görev yoktur; ayrı manuel üretim veya karşılaştırma yürütülmez.

İki başarısız derleme turu, yapılan teknik düzeltmeler, eklenen test sayıları ve yerel TRX/kapsam çıktıları sonradan değerlendirilebilir gerçek verilerdir. İnsan inceleme turu, insan eforu, üretim hata yoğunluğu veya PR sonrası re-work oranı henüz ölçülmedi; bunlar için sıfır değeri de varsayılmadı. Ajanın derleme düzeltmeleri insan yeniden çalışması olarak sayılmamalıdır.

## 18 Kasım 2026 — İnceleme sonrası düzeltme turu

Kullanıcının Y1/Y2/Y3/O1..O5/D1/D2 isteği esas alındı. Y2/Y3/O2..O5/D1/D2 kod ve testleri YZ ajanıyla geliştirildi. Y1/O1 için iki ortak sözleşme önerisi kullanıcı onayına sunuldu; yanıt beklenirken uygulanmadı. Gerçek AUTH/CRS/GRD geliştirilmedi. Manuel geliştirme karşılaştırmasının karşılanmadığı bilgisi aynen geçerlidir.

İlk yeni turda 41 birim geçti, entegrasyonda 52 geçti/2 ortam testi başarısız oldu. Host son yapılandırmasını doğrulama düzeltmesiyle sonraki tur 41+54 geçti. Son SSR sayfalama testi dahil Release/Coverlet turu 41+56=97 geçti; önceki 54 test tarihsel sonuçtur. Docker ilk port publish hatası yeniden denemede çözüldü; HTTP yoklaması sandbox soket kısıtı nedeniyle izinli ortamda tekrarlandı. Playwright/uzak CI/CodeQL çalıştırılmadı; commit/push/PR/merge yok. Kesin insan/YZ efor süresi ölçülmedi. Güncel sınırlar TESLIM-RAPORU.md'nin en üst bölümündedir.

## 18 Kasım 2026 — Sözleşme onayı sonrası son tur

Kullanıcı IAssignmentLearnerQuery.ListRequiredLearnerIdsAsync ve ISubmissionAccessPolicy.CanAssessLearnerAsync sözleşmelerini açıkça onayladı. Önceki bölümdeki onay bekleme durumu sona erdi. Mevcut ortak imzalar bozulmadan iki sözleşme, sınırlı dev/test sahteleri, güvenli boş/false fallback ve ortak List/Read hedef öğrenci denetimi eklendi. Mine/Save/Submit ve sunucu UI uygunluğu da yükümlü öğrenciyi doğrular. Gerçek AUTH/CRS/GRD yazılmadı.

20 yeni vaka eklendi; önceki 97 testin adları son TRX ile karşılaştırıldı, eksik 0. İlk kapsam turu 110, son Release/Coverlet turu 117 (52 birim/mimari + 65 PostgreSQL entegrasyon) başarılı; bu onay sonrası turlarda test başarısızlığı yok. Yeni DI ile Docker build/Compose ve dört HTTP yoklaması başarılı. Kanıt coverage/scope-delivery; önceki 54 ve 97 tarihsel sonuçları korundu.

Kod, test ve belgeler YZ ajanıyla üretildi. İnsan incelemesi yapılmış sayılmadı; ayrı manuel karşılaştırma yapılmadı (güncel teslim şartı değildir), süre tahmin edilmedi. Playwright kapsam dışı; uzak CI/CodeQL yok. Commit/push/PR/merge yapılmadı. İrem/Sinem geçiş belgesi ORTAK-SOZLESMELER.md olarak eklendi.

## PR #21 merge çözümü — 18 Kasım 2026

Kullanıcı temiz ASG dalında origin/main merge'ini --no-commit/--no-ff ile yetkilendirdi; CRS learner sorgusu ve UnavailableIdentity tanıma uyarlamalarına ayrıca açık onay verdi. Dört metinsel çakışma ve gerçek/sentetik provider anlamsal çakışmaları çözüldü. Gerçek AUTH veya bölüm modeli geliştirilmedi.

İlk birleşik koşum 263, son koşum üç yeni PostgreSQL birleşme vakasıyla 266 .NET testi geçti; ayrıca 7 Node testi geçti. Önceki 117 ASG testi testName karşılaştırmasında korunuyor. Release build 0 uyarı/hata; Docker/Compose ve HTTP kontrolleri başarılı. psql meta-komutu escape hatası salt okunur SQL tekrarında çözüldü; önceki otomatik onay kotası engeli sonraki kullanıcı talimatıyla yapılan tekrar denemede kalktı.

Kod ve belgeler YZ ajanıyla düzenlendi; ayrı manuel/YZ karşılaştırması yapılmadı (güncel teslim şartı değildir), efor uydurulmadı. Playwright kapsam dışı, uzak CI/CodeQL yok. Bu turda merge commit/push/force push/PR merge yapılmadı. Önceki ASG commit/push kullanıcı tarafından tur öncesinde yapılmıştı.

## 19.11.2026 — güncel kapsam ve v2 geliştirmesi

Kullanıcı manuel kod yazma zorunluluğunun kaldırıldığını bildirdi. Yukarıdaki kayıtlar geçmiş çalışmayı anlatır; yeni manuel üretim veya karşılaştırma iddiası yoktur. COCOMO, SLOC/KLOC, karşılaştırma raporu ve kod incelemesi kapsam dışında bırakıldı. Gerçek AUTH ASG uyarlaması, IVirusScanner ve yapılandırılabilir başlangıç sınırları kullanıcı onayıyla geliştirildi. Kod/test/dokümantasyon YZ desteğiyle üretildi. Son gerçek test sonuçları docs/asg-file-wbs3/DOGRULAMA.json içindedir; başarısız test ve bölüm nedeniyle engelli tam E2E gizlenmedi. Commit, push veya PR yapılmadı. İnsan eforu/çalışma süresi ölçülmedi, uydurulmadı.

## 20.11.2026 — son kabul doğrulaması

Mevcut dal ve güncel main izole kopyalarıyla fiziksel depo testi tekrarlandı; kod/test değiştirilmedi. Linux/.NET File.Move davranışı Moodle bağımsız tanı programıyla ayrıştırıldı. ASG yükleme sırasında Kaydet'in kilitlenmesi ve 409 sonrası dosya taslağı listesinin korunması düzeltildi; kabul testleri genişletildi. Güncel ayrıntılar docs/asg-file-wbs3/SON-KONTROL.md ve DOGRULAMA.json sonKontrol alanındadır. COCOMO/karşılaştırma, manuel geliştirme ve ekip kod incelemesi yapılmadı; commit/push/PR/merge yapılmadı.

## 20.11.2026 — Seray düzeltmesini alma

Kullanıcı isteğiyle main'deki e2b50d0 / PR #39 doğrulandı. Tüm commit edilmemiş çalışmalar hash doğrulamalı yedeklendi; dal yeni commit oluşturmadan 1424b04'e fast-forward edildi. Ortak iki belge mevcut ekip kayıtlarıyla birleştirildi. Seray'ın kodu/testi değiştirilmeden 10 tekrar ve tam regresyon yeniden çalıştırıldı; güncel sonuçlar asg-file-wbs3/DOGRULAMA.json serayFixIntegration alanındadır. COCOMO, karşılaştırma, manuel geliştirme ve ekip kod incelemesi yapılmadı. Commit/push/PR/main'e birleştirme yapılmadı.

## 21.11.2026 — PR #42 sonrası son FILE entegrasyonu

Başlangıç main a254d4a, temiz çalışma ağacı. Yeni dal codex/asg-file-final-integration. Kullanıcı ortak FILE yöneticisi, süreçler arası PostgreSQL güvenliği, MIME ve bağımsız Playwright akışlarını tamamlamayı istedi. Main'de önceki CSRF, sizeBytes, MIME ve içerik kilidi düzeltmelerinin zaten bulunduğu doğrulandı; gereksiz uygulama değişikliği yapılmadı.

YZ ile test-only süreç yürütücüsü, altı gerçek ayrı süreç/PostgreSQL yarış testi, 13 MIME vakası, beş model snapshot kontrolü, gerçek AUTH SiteAdmin pozitif/öğretmen negatif testi ve iki yeni Playwright senaryosu üretildi. Diğer üyelerin AUTH seed/CRS/FILE üretim kodu değiştirilmedi. Önceki kaynak ve testler korundu.

İlk toplu koşu 935/935 geçti. Geçerli PDF test verisi üreticisi eklenirken metin kaçışı kaynaklı derleme hatası oluştu; test yardımcısı düzeltildi. Son Release ve tam regresyon 939/939 .NET, 54/54 JS; gerçek tarayıcı 6 geçti / 2 gerçek CRS bölüm bağımlılığı nedeniyle atlandı. Gerçek ClamAV, Compose/HTTP ve migration/snapshot doğrulandı. Otomatik onay incelemesi kullanım limiti nedeniyle bir test başlatma girişimi çalışmadı; kullanıcının devam talimatı sonrası izinli tekrar çalıştı. Bu olay test başarısızlığı olarak sayılmadı.

Toplam YZ/insan eforunu doğrulayan kesintisiz zaman kaydı yoktur. Tahmin yapılmadı. **Kullanıcının doğrulanmış YZ ile çalışma süresi: doldurulacak.** TRX süreleri yalnız test koşularına aittir. Bütün geliştirme YZ desteğiyle yürütülür; ayrı manuel görev beklenmez. COCOMO, karşılaştırma ve ekip kod incelemesi kapsam dışındadır. Bu turda commit/push/PR/merge yapılmadı. Kanıt: asg-file-wbs3/SON-FILE-ENTEGRASYONU.md, DOGRULAMA.json/finalFileIntegration; ham yerel çıktılar coverage/final-integration-pass.

## 21.11.2026 — güncel main ve silinen ders entegrasyonu
02017af fast-forward alındı; 17 önceki çalışma dosyası SHA256 yedek/stash ile korundu. Mevcut CRS olay altyapısına ASG temizleme ve kullanıcı onaylı GRD uzantısı eklendi; PostgreSQL retry/rollback/yarış testleri yazıldı. Migration araç başlangıç projesi düzeltildi; yeni testte eksik namespace düzeltildi. Test sonucu belgelerde gerçek koşulardan kaydedilir.
Kullanıcı doğrulanmış toplam süre bulunmadığını bildirdi: **Ölçülmedi / kullanıcı tarafından doldurulacak**. Süre tahmin edilmedi. Önceki kayıtlar tarihsel olarak korundu. COCOMO ve karşılaştırma yapılmadı.

## 21.11.2026 — main a21e18a güncel görev doğrulaması
Kullanıcı güncel GitHub koduna göre ekip görevlerini ve kendi entegrasyonlarını doğrulamayı istedi. Temiz main, fetch sonrası 0/0 fark; PR #42/#51 merged, PR #50 açık doğrulandı. codex/asg-file-final-verification dalı oluşturuldu. Üretim kodu değiştirilmeden gerçek Identity test-only rastgele SiteAdmin yürütücüsü, pozitif tarayıcı kabulü ve çalıştırma/temizleme belgesi eklendi.
İlk iki fixture koşusunda Identity claim üretimi hata verdi. E-posta eklenmesi tek başına çözmedi; kesin neden AUTH ValueGeneratedNever modelinde Id=0 bırakılmasıydı. Pozitif benzersiz kimlik ve sentetik e-posta ile test verisi düzeltildi. Başarısız koşu gizlenmedi. Sonuçlar DOGRULAMA.json/currentGithubVerification alanındadır. YZ süresi: **Ölçülmedi / kullanıcı tarafından doldurulacak**. COCOMO, karşılaştırma ve ekip kod incelemesi yapılmadı.

## 21.11.2026 — ASG bölüm/CRUD gereksinim kontrolü
Kullanıcının yeni CRS modeli eklememe talimatıyla WBS-1 ASG-FR-01/T-ASG-02 ve WBS-2 §3.4.1/2 karşılaştırıldı. Bölüm ilişkisi açıkça gerekli, arayüz adı tamamlayıcı uygulama kararıdır. Üretim kontrolü ve atlamalar gevşetilmedi; genel ödev update/delete zorunlu olmadığı için eklenmedi. PR #50'nin yeni main'e birleştiği doğrulandı; dal merge edilmedi. Önceki test/fixture değişiklikleri korundu; tam regresyon yeniden çalıştırıldı. Süre: Ölçülmedi / kullanıcı tarafından doldurulacak. COCOMO/karşılaştırma yapılmadı.

## 22.11.2026 — son geliştirme / gerçek kalıcı bölüm
Araç/model: Codex (gpt-6.1-sol). Kullanıcı, minimum gerçek CRS bölüm ilişkisini ve gereken AUTH/FILE uyarlamalarını açıkça onayladı. Bağlam: WBS-1 ASG-FR-01/T-ASG-02, WBS-2 §3.4/3.6, mevcut CRS servis/DbContext, FILE içerik kilitleri ve önceki 995/54/7+2 kanıtları.
17 yerel dosya hash manifestiyle yedeklendi; 4d53353 fast-forward alınıp stash geri uygulandı. CourseSection, gerçek query, yetkili GET/POST, migration/snapshot, ASG seed ID eşlemesi ve bölüm görünümü üretildi. course.managefiles açık kuralı ve dış yapılandırmalı Development/Testing SiteAdmin seed'i eklendi. FILE ders commit/silme yarışı satır kilidiyle, PR #50 uzantısının paylaşılan blob güncellemeleri içerik kilidi/transaction ile tamamlandı.
Test üretimi: gerçek bölüm aidiyeti/CSRF/yetki, ders commit/silme beklemesi, FILE rollback/retry/paylaşılan referans, güvenli seed; mevcut testler korundu. İlk koşu FILE-only fixture'ları yeni gerçek ders satırı kilidine hazırlanmamış olduğundan başarısız oldu; fixture'lar aynı PostgreSQL'de CRS migrate edecek şekilde düzeltildi. İkinci koşuda rollback testinin PostgresException yerine EF DbUpdateException sarmalayıcısını beklemesi gerektiği düzeltildi; iç SQLSTATE P0001 ayrıca doğrulandı. Bu başarısızlıklar gizlenmedi.
Playwright gerçek Identity kullanıcıları ve gerçek CRS API kayıtlarıyla A/B'yi tamamladı; 9/9 geçti, skip kaldırıldı. Kategori/ders ve kullanıcı temizliği doğrulandı. Tüm son sayılar DOGRULAMA.json/finalSectionDelivery alanında kaydedilir.
Toplam YZ süresi: **Ölçülmedi / kullanıcı tarafından doldurulacak**. Test koşu süreleri geliştirme eforu sayılmadı. Geçmiş kayıtlar değiştirilmedi; COCOMO ve karşılaştırma yapılmadı.

## 02–03.12.2026 — WBS-6 K8/K9/K10 performans ölçümleri

Araç: Codex; bu oturumun kesin model sürümü bağımsız araç kaydıyla doğrulanmadığından yazılmadı. Kullanıcı yalnız WBS-6 performans görevini, üretim kodunu değiştirmeden ve commit/push/PR/merge yapmadan yetkilendirdi. Bağlam: WBS-1 §6/§8 ve orijinal k6/ham başlangıç kanıtları; WBS-2 yığın/mimari kararları; güncel main `9b99f11`; mevcut CRS/ASG/GRD/FILE seed, AUTH oturumları ve Blazor yaşam döngüsü. Yeni dal `ceren/wbs6-k8-k9-k10`; önceki açık PR #59/#60 değişiklikleri taşınmadı.

YZ desteğiyle izole ortam kurulum/fixture denetimi, k6 ve ayrı Playwright betikleri, Docker kaynak örnekleme, özet/istatistik/ham kanıt denetimi ve Türkçe performans bölümü hazırlandı. Moodle kaynak DB/dataroot salt okunur kaynaktan kopyalandı; test hesapları ve beş eksik yeni GRD fixture notu yalnız kopyalarda düzenlendi. Mevcut proje verileri silinmedi; diğer üyelerin üretim kodu veya belgelerindeki satırlar değiştirilmedi. Ortak WBS-6 iskeleti bulunmadığından kendi bağımsız bölümüm oluşturuldu.

Hazırlık sorunları: Moodle CLI kök yolu/dataroot izinleri yalnız kopyada düzeltildi; FILE seed gerçek ClamAV ile tamamlandı ve test runtime'ında yeniden seed kapatıldı. Görünür olmayan Moodle katalog/ders seçicileri, ödev HTML entity farkı, not hücresinin Actions menüsü ve yeni ders detayındaki iki SENG101 alanı test betiklerinde düzeltildi. Geçersiz koşular arşivlendi, etkilenen seriler yeniden alındı; ürün hatası veya başarı diye gösterilmedi. 02.12'de bir pilot başlatma girişimi otomatik onay incelemesi kullanım sınırı nedeniyle hiç çalışmadı. 03.12 kullanıcı devam talimatından sonra kalan yeni tarayıcı koşuları tamamlandı; gün farkı raporun sınırlılığına eklendi.

Gerçek sonuç: 80 k6 HTML + 80 tarayıcı ölçümü = 160 koşu; pilot/ısınma/arşiv hariç. HTML eski 6.826/yeni 16.500 istekte sıfır hata; browser eski 1.507 denemede 996, yeni 3.972 denemede 11 zaman aşımı. Yeni katalog 50 VU 11/441 (%2,49) ile ek browser K9 eşiğini geçmedi. HTML K8/K9 8/8; K10 5/8 geçti, genel K10 kabulü verilmedi. Browser 50 VU ders/ödev/not içerik p95'i 1 saniyeyi aştı; katalog sansürlü. 160/160 koşunun ham hedef sayıları/hata oranları summary ile doğrulandı; Python sözdizimi ve U fonksiyonunun iki referans kontrolü geçti. Bu veri toplama sayıları 160 başarılı ürün testi değildir. Üretim kodu değişmediği için .NET regresyonu/WBS-5 bu görevde çalıştırılmadı.

Mann–Whitney yalnız beş koşu p95'iyle n=5+5 kullanır; 12 sansürsüz eşleşmede exact p=0,0079365, 16 planlı karşılaştırma için Holm p=0,126984. Dört sansürlü browser 50 VU çifti dışarıda bırakıldı; istek sayıları bağımsız n diye kullanılmadı. Aynı host/yük üreticisi, sabit sıra, cache, küçük veri ve gün farkı nedensel çıkarımı sınırlar. Kanıt: [WBS-6 raporu](../WBS-6-performans-asli-ceren.md), [betikler ve yeniden üretim](../../ortam/testler/wbs6/README.md), [ham veri denetimi](../../ortam/testler/wbs6/evidence/verification.json).

**Aktif YZ ve insan eforu: Ölçülmedi / doğrulanabilir kayıtla doldurulacak.** Koşu başlangıç/bitiş saatleri yalnız araç işlem süreleridir; aktif geliştirme eforu sayılmadı. Önceki 5 saat 19 dakika 16 saniye bu göreve veya aktif YZ eforuna aktarılmadı; süre tahmin edilmedi ve satırlar arasında çoğaltılmadı. İnsan incelemesi/ekip kabulü yapılmış sayılmadı. Önceki tarihsel YZ kayıtları korundu.

Son teslim denetiminde k6 özetlerinin otomatik setup_data oturum çerezleri içerdiği görüldü. Paylaşılan 105 özetten yalnız bu ölçüm dışı alan çıkarıldı; her dosyanın performans metrikleri öncesi/sonrası SHA-256 ile aynı doğrulandı. Özgün kopyalar Git dışında tutuldu, handleSummary gelecekte bu alanı yazmayacak şekilde düzeltildi.

## 05.12.2026 — WBS-6 teslim hazırlığı ve main uyumu

Araç/model: Codex, gpt-6.1-sol. Bağlam: mevcut 160 koşu, WBS-1 §6/§8, ortak WBS-6 §2, 9b99f11..10d1b19 gerçek kod farkları ve ölçüm çalıştırıcıları. Kullanıcı yerel güvence commitini ve WBS-6 dalına main birleşmesini onayladı; push/PR yetkilendirmedi.

YZ ile yapılan iş: 950 dosyanın SHA-256 envanteri, repo dışı arşivin içerik doğrulaması, yerel ara commit, main birleşmesi; izlenebilirlikteki tek çakışmada main PLAN kayıtlarının korunması ve yalnız WBS-6 ekinin taşınması; ortak performans tablosu, ayrıntılı güncellik/tekrar planı ve teslim denetimi. Mevcut ham veri korunur. Kaynak dosyalarda üretim değişikliği yok. Başlangıçta 640 nihai ölçüm dosyası, 187 ısınma/pilot, 102 hata/arşiv, 10 metaveri/özet ve 11 betik/rehber vardı.

İnsan kararı: kapsam yalnız WBS-6; başarısız kriterler korunur, eski sonuçlar güncel sürüme atfedilmez. Bağımsız insan incelemesi bu teslim sonrasında kullanıcı tarafından yapılacak. Aktif YZ/insan eforu ölçülmedi; araç ve test süreleri efora dönüştürülmedi. Yeni yük koşusu yapılmadı; mevcut kayıt denetimleri teslim kontrolünde ayrı gösterilir. Güncel sürüm için fixture/imaj ve 50 VU üretici kalibrasyonu doğrulanmadan karşılaştırma kabulü verilmedi.

Kanıt: ortak WBS-6 §2, ayrıntılı raporun güncellik bölümü, ortam/testler/wbs6/INVENTORY.md, inventory.json ve delivery-validation.json. PR #59/#60 değişiklikleri bu işe alınmadı; eski stash kayıtları korundu.
## 02.12.2026 — ASG dönüşüm kaydı (incelemeye hazır taslak)

**Model ve sürüm:** Codex, gpt-6.1-sol (oturumda bildirilen model). Düşünme seviyesi ayrıca doğrulanmadı.
**Kullanılan adımlar:** Gereksinim/kaynak okuma, davranış eşleme, dokümantasyon, satır ve bağlantı doğrulama; üretim veya test kodu yazılmadı.
**Verilen bağlam:** Kullanıcının onaylı ASG dönüşüm görevi ve Eskide/Yolu/Yenide/Kanıt biçimi; WBS-1 §4.4/§8, WBS-2 §3.4/§3.6, WBS-3 §1.4/§2.4, izlenebilirlik, mevcut YZ kayıtları/JSON teslim kanıtı; Moodle cfe123f2 kaynakları; C# 9b99f11 ASG/FILE/AUTH/CRS kaynakları ve testleri; PR #21/#42/#51/#52/#54 ve açık #59.
**Kullanıcı kararları / insan müdahalesi:** Kullanıcı planı onayladı; güncel main'den ceren/asg-donusum-kaydi, PR #59 değişikliklerini taşımama, yalnız belge ve kendi YZ kaydını değiştirme, commit/push/PR yapmama sınırlarını belirledi. Ortak şablon yoksa dört alanın kullanılmasını istedi. Bu taslağın insan incelemesi henüz tamamlanmadı; kullanıcı onayı kodun satır satır incelendiği anlamına gelmez.
**Yapılan iş:** docs/donusum/ASG.md içinde on özellik, altı çekirdek ASG kimliği, FILE bağlantıları, kaynak/uygulama/test matrisi ve kapsam sınırlılıkları yazıldı. Özellikle submissiondrafts, new/notSubmitted, Attempt=0, yönetim API'si olmayan kilit/uzatma kuralları, transaction sınırı ve olay sonrası silme açıklandı. Ortak şablon bulunmadı; görev formatı kullanıldı. PR #59 açık/merge edilmemiş olarak doğrulandı ve branch'e alınmadı.
**Yapılan düzeltmeler / ortam:** İlk WSL branch komutu otomatik onay incelemesinin kullanım sınırı nedeniyle çalışmadı; kullanıcı devam talimatından sonra Windows Git ile main kontrol edilip branch oluşturuldu. Taslaktaki iki C# başlangıç satırı (DraftUploadService.AddAsync, AssignmentSubmissionAccessPolicy.CanAssessLearnerAsync) gerçek tanımlara göre düzeltildi. Moodle get_user_submission içindeki delegated transaction ve new satırı ayrıca okundu. Kaynak referansları sabit commit URL'lerine bağlandı. Windows Git checkout sırasında yalnız satır sonu dönüşümü gösteren WBS-3/izlenebilirlik dosyaları HEAD baytlarına geri getirildi; içerikleri değiştirilmedi. Bunlar ajan doğrulama düzeltmeleridir; insan yeniden çalışması olarak sayılmaz.
**Test ve doğrulama:** Bu belge turunda uygulama testi çalıştırılmadı. Eski Moodle karakterizasyonu, 22.11 finalSectionDelivery ve PR #59'daki 102 test ayrı tarihsel kanıtlar olarak kullanıldı; WBS-5 bütün özelliklerde bekliyor. 43 sabit commit/satır bağlantısı yerel kaynakla ve ilgili Git blobuyla, 17 tam test metodu adı gerçek tanımlarla doğrulandı. Yerel Markdown bağlantıları, on bölümün dört alanı, altı ASG kimliği ve mevcut/yeni dosya diff boşluk kontrolleri geçti. Uygulama test sonucu üretilmedi.
**Harcanan süre:** Aktif YZ ve insan eforu ölçülmedi; süre atanmadı. Önceki 5:19:16 işlem toplamı aktif süreye veya özelliklere dağıtılmadı; bu tur o geçmiş toplama eklenmedi.
**Kanıt:** docs/donusum/ASG.md; taban 9b99f11; ceren/asg-donusum-kaydi. Commit/push/PR/merge yapılmadı. Advisory protokolünün görev tarifinin yerine ekipçe kabulü ve gerçek WBS-5 karşılaştırmaları açık bırakıldı.


## 06.12.2026 — main WBS-6 takip doğrulaması ve K10 profili

**Araç/model:** Codex, GPT-6 tabanlı; kesin alt sürüm görünür değil.
**Bağlam ve talimat:** kullanıcının kalan görevleri ek insan onayı beklemeden tamamlama, CI geçerse normal merge yetkisi; WBS-1 K8/K9/K10, tarihsel160 ve iki80 paket, main1209694, PR109, gerçek fixture/ClamAV ve kaynak koşulları. K11/K12 başkasının kapsamıdır.
**YZ ile yapılan iş:** ayrı resmi5VU80 koşu ve ham aritmetik1817 kontrolü; gerçek cgroup/VM kapasite eşikleri,6CPU50VU sekiz kalibrasyon pilotu, ayrı dotnet-counters/PostgreSQL/cgroup profili ve kaynak hashleri, sayısal rapor/yeniden üretim kayıtları. Eski kanıtlar korunur, yeni veriler ayrı dizindedir. Oturum/.env/ham özel log/DB/heapdump Git'e girmez.
**Gerçek sonuç ve düzeltmeler:** HTML40/40 kapasite, browser12/40;28 browser koşuda throttle. Daha yüksek6CPU50VU kalibrasyonu yeni dört hedefte kapasiteyi doğrulamadı; gereksiz tüm160 tekrar başlatılmadı. K10 profil collector exit0/sampler hata0; kısa gözlemde idle bağlantı50→1/DB bellek düşüşü kaydedildi. Sıfır olmayan exception sayaçları saklandı, kök neden/tek nedensellik varsayılmadı. Profil için özel Unix diagnostic socket kullanıldı, varsayılan uygulama geri yüklendi, üretim/havuz ayarı değiştirilmedi. Yalnız etkilenen5VU browser katmanı için ayrı6CPU protokolü önceden tanımlandı.
**Efor/insan incelemesi:** aktif YZ ve insan süresi ölçülmedi; koşu/CI saatleri efora çevrilmedi. İnsan incelemesi yapılmış sayılmadı; kullanıcı ek onay beklenmemesini yetkilendirdi. Bu yetki performans kabulü veya veri kaybı kararını otomatik kapatmaz.
**Kanıt:** [takip raporu](../WBS-6-performans-takip-asli-ceren.md), [5VU protokolü](../../ortam/testler/wbs6-current5/PROTOKOL.md), [K10/kalibrasyon](../../ortam/testler/wbs6-profile/README.md). Başka üyelerin belge/kod bölümleri değiştirilmedi.

Hedefli tekrar tamamlandı: yalnız browser için6 CPU üreticiyle taze eski/yeni40 resmi5 VU koşu,40/40 kapasite ve929/929 ham kontrol geçti. K8/K9 dört hedefte geçti;K10 dört hedefte DB RAM nedeniyle geçmedi. Önceki4 CPU kayıtları korundu;50 VU kapasite engeli ve genel kabul açık. İki serinin12 eşleşme duyarlılığı pHolm0,095238; yerelHolm4 ile başarı seçilmedi. Aktif YZ/insan eforu ölçülmedi.

İlk teslim denetiminde henüz üretilmeyen kendi makbuzuna bağlantı kontrolü başarısız oldu; özgün denetim coverage/delivery-initial-bootstrap.json içinde korundu. Denetleyicinin bu üretilen hedefi tanıması düzeltildi; ham ölçüm verisi değiştirilmedi.


## 06.12.2026 — Aslı Ceren son görev/sahiplik denetimi

[Güncel gerçek sonuç ve efor kaydı](../asli-ceren-gorev-denetimi.md). Seray gerçek AUTH/CRS62 IDeşlemesi doğrulandı;78 entegrasyon+8 birim,gerçekCLI/19 fixture tamamlandı. Gerçek tam Moodle499 tablo aynı kaldı fakat ASG exit1/9 tabloda0 satır;D03/D04/D09/ilgiliD13 nedeniyle #105 Draft. Bağımsız kendi Sonar S8949/S3903 düzeltmeleri9gerçekHTTP/FILE testiyle doğrulandı. Yeterli50 VU üreticisi bulunmadığından geçersiz yük tekrarı yok;sonK10başarısızlıkları korunur. Kullanıcı ek insan onayı beklenmemesini yetkilendirdi; veri kaybı/kapsam kararı bununla uydurulmadı. Codex GPT-6 tabanlı,kesin alt sürüm görünür değil;aktifYZ/insan eforu ölçülmedi. Diğer ekip görevleri üstlenilmedi.

## 06.12.2026 — Kayıpsız aktarım uyumluluk tekrarı (Aslı Ceren)

[Kaynak hashleri ve gerçek sonuçlar](../../ortam/testler/asg-grd/aktarim-gercek/COMPATIBLE-RETRY.md). ASG/GRD/FILE 92 entegrasyon+8 birim geçti; D04 literal10metin ve mevcut sırayla aynı7not kalemi çözüldü. Gerçek tam kaynak üç denemede aktif bildirim alanında güvenle engellendi;499kaynak tablo değişmedi,9hedef tablo0satır. D03/D09/D13 ekip kapsam/temsil kararları açık; #105 Draft. Yeni ürün/şema/API yok, eski kanıtlar korundu. 50VU için yeterli üretici yok; K10 başarısızlıkları korunur. Codex GPT-6 tabanlı,kesin alt sürüm görünür değil;aktifYZ/insan eforu ölçülmedi.

## 06.12.2026 — Güncel engel düzeltmesi (Aslı Ceren)

[Son gerçek durum](../asli-ceren-kalan-engeller.md). Önceki10format1metin gerçek HTML içeriği değildi;D04 literal metin ve mevcut sırayla aynı7not kalemi için kayıpsız uyumluluk çözüldü. #105 ec204a8:92entegrasyon+8birim geçti,gerçek tam kaynak dry/ilk/tekrar aktifbildirim nedeniyle exit1,499kaynak tablo aynı,9hedef tablo0satır. D03/D09/D13 zorunlu temsil/kapsam kararları açık; #105 Draft.50VU üreticisi yetersiz,K10 başarısızlıkları korunur. Codex GPT-6 tabanlı,kesin alt sürüm görünür değil;aktifYZ/insan eforu ölçülmedi. Bu belge yeni aktarım/performans kabulü değildir.

## 06.12.2026 — Sonar takip düzeltmesi

Kendi aktarım döngüsü/tarih tipi/test sabiti bulguları düzeltildi; eşik/suppress yok. İlk yanlış sınıftaki sabit CS0103 verdi,log korundu ve düzeltildi. Son92entegrasyon+8birim geçti,0fail/skip;[ayrı kanıt](../../ortam/testler/asg-grd/aktarim-gercek/evidence/sonar-fix-test-results.json). Tam Moodle eski ec204a8 raporu yeniden yapılmış sayılmadı. PR134main belge kaydı iki ek de korunarak uzlaştırıldı. D03/D09/D13 ve50VU/K10 kabulü açık. AktifYZ/insan eforu ölçülmedi.

## 07.12.2026 — FILE tasarım farkı önerileri ve K17 (Aslı Ceren)

[T-FILE-02/12 gerekçeleri ve kabul sınırları](../donusum/FILE.md#t-file-02-ve-t-file-12). FILE-FR-02 ve FILE-FR-10/BR-06 için kalıcı kayda taşıma/ad reddi mevcut kod ve 05.12.2026 gerçek kanıtlarıyla incelendi. Ekip kabulü doğrulanmadığından bilinçli tasarım farkı **önerisi**; WBS-5 iki Fark sonucu ve ham kanıtlar korundu, K1 sonucu değiştirilmedi. Güncel main71938ed ekip değişiklikleri korundu; #105 üzerinde işlem yapılmadı. WBS-3 K17 tablosunda yalnız ASG§1.4/§2.4 ve FILE§2.4 eforları Ölçülmedi olarak netleştirildi; COCOMO/SLOC/oran/özgün zaman kanıtları aynı. Codex GPT-6 tabanlı; kesin alt sürüm görünür değil. Kod/gereksinim/ham kayıt incelendi; yeni işlevsel test veya insan incelemesi yapılmış sayılmadı. Aktif YZ/insan eforu ölçülmedi; araç/CI süresinden süre türetilmedi.

## 07.12.2026 — WBS-4 §5.1–5.6 kanıta dayalı tamamlandı

[Uygulama/test/karar/kabul ayrımı](../WBS-4-yeni-islevler-aktarim.md#5-veri-aktarımı-2-aslı-ceren). Main d734aee tabanında #1058844d56 sabit kod/kanıt bağlantılarıyla altı boş başlık dolduruldu. Tarihsel92entegrasyon+8birim ve ec204a8 gerçek tam kaynak exit1/499tablo aynı/9hedef tablo0satır ayrı gösterildi; yeni aktarım testi yapılmadı. Kullanıcının ilettiği Zehra/Sinem ekip içi yazılı mesajlarıyla D03/D09/D13 kayıpsız arşivleme yaklaşımı onaylı, uygulama bekliyor olarak kaydedildi. Arşiv konumu/biçimi, D03:4, D13:6dosya+MoodleSHA1 içerik kontrolü, D09:4etkin ayarlı ödev ve henüz üretilmeyen nihai arşiv toplamı ayrıldı. GitHub onayı veya arşivlendi iddiası uydurulmadı; #105 Draft değişmedi. Codex GPT-6 tabanlı, kesin alt sürüm görünür değil; insan/aktifYZeforu Ölçülmedi. Bağlantı/bölüm sınırı/kanıt tutarlılığı kontrolleri yapılır; test/CI süresi efor değildir.

## 08.12.2026 — Onaylı arşiv ve kalan kendi görevlerinin son denetimi

[Nihai gerçek durum](../WBS-4-yeni-islevler-aktarim.md#5-veri-aktarımı-2-aslı-ceren). Uygulama `dd2f380e3aae37f7212b9380ae76913c9d8399c4`:  D03 new 4, D09 ödev bildirim 4(toplammetadata/config 199), D13 dosya 6+dizin metadata 3/benzersiz blob 5 kayıpsız özel arşivlendi; SHA1/SHA256/size/metadata/izin/manifestmutabakatı geçti. Canlı 58 ürün satırı(4 ödev, 10 teslim, 5 kural, 5 ödev notu, 3 kategori, 7 kalem, 24 öğrenci notu); 71=58+4+9.7 gerçek puan aralığı aynı, Sinem#149 backfill başarılı asg sonrası, mevcutları değiştirmedi/mükerrer 0. Gerçek 4 CLIkoşu exit 0, iki ayrıhedefte gerçek ClamAV ileprocesskill 137 sonrası devam/tekraraynı, kaynak 499 tabloeski/yeniaynı. Geniş 159+20 ve son 13+20 ayrı kaynak hashleriyledir, toplanmaz. İlk gerçek dry engelleri kapalı comments ve numeric 0 penalty idi; gerekçeli düzeltme/testsonrasıgeçti, eski başarısızkanıtlar silinmedi. Yeniözel arşiv/DB/ham log/.env/oturumGitdışı; yalnızsafeözet/hash/protokol. Mevcut WBS3/5/arayüz ve önceki teslimler tekrarlanmadı; K17/COCOMO değişmedi, #142 tasarım farkları Zehra’nın yazılı kesin kabulüyle kabul edildi; K8 tarayıcı 50 VU ölçülemedi/donanım sınırlılığı olarak kapatıldı; geçerli 5 VU sonuçları ve K10 DB RAM başarısızlığı korundu. Diğer ekipkod/belgebölümlerikorundu. CodexGPT-6 tabanlı, kesin alt sürüm görünür değil; insan/aktif YZeforu Ölçülmedi. İzolesnapshot+onaylı arşivkabulüdür, üretim cutoverdeğildir. CI/normalmergePR105 üzerindenizlenir.

## 08.12.2026 — Son dokümantasyon kabulleri

08.12.2026: Kullanıcının ilettiği Zehra’nın yazılı kesin kabulüyle T-FILE-02 ve T-FILE-12 bilinçli tasarım farkı olarak kabul edildi. GitHub review/onay bağlantısı uydurulmaz; bu, yeni bir test koşusu değildir. WBS-5 iki Fark sonucu ve ham kanıtları değişmez. [Kesin kabul kaydı](../donusum/FILE.md#t-file-02-ve-t-file-12). K8 tarayıcı 50 VU, ölçülemedi/donanım sınırlılığı olarak kapatıldı; başarılı ölçüm veya 50 VU kapasite kabulü değildir. Geçerli 5 VU sonuçları ve K10 DB RAM başarısızlığı korunur. K17 Ölçülmedi kayıtları kabul edildi; süre ve COCOMO değişmedi. Önceki 07.12 tarihli öneri/onay bekleme günlükleri tarihseldir; güncel karar bu kayıttır. Yalnız ilgili belgeler ve belge envanteri güncellendi; kod, ham veri ve test sonuçları değiştirilmedi, işlevsel/yük testi tekrarlanmadı. Codex GPT-6 tabanlı; kesin alt sürüm görünür değil. İnsan ve aktif YZ eforu Ölçülmedi.

## 08.12.2026 — WBS-4 §5 referans ve bilgi sayımı düzeltmesi

[Madde bazında aktarım/arşiv/davranış/kayıp tablosu](../WBS-4-yeni-islevler-aktarim.md#56-sınırlılıklar-ve-kaybolan-bilgi). Dosya hedefleri mevcutken önceki biçimlendirmede 15 referans etiketinin 19 kullanımına boşluk girmişti; etiketler düzeltildi. Önceki kontrol yalnız dosya hedeflerine baktığı için eksikti; bu düzeltmede etiket tanımı, kullanımı ve hedefi birlikte denetlendi. #105’in mevcut makbuzları ve onaylı arşivinden sayı/alan adları okundu: 58 canlı satır, 4 boş new teslim ve 9 dosya/dizin arşiv satırı; D09 toplam 199 metadata/config kaydı; D13 6 dosya, 3 dizin ve 5 benzersiz blob. Doğrulanan §5 kapsamındaki arşivlenmemiş veri kaybı 0; arşiv veri kaybı sayılmadı, eksik davranışlar ayrı belirtildi. AUTH/CRS §4 kayıpları bu sıfır iddiasına dahil değildir. Kod, ham veri ve gerçek test sonuçları değişmedi; aktarım, yük veya işlevsel test tekrarlanmadı. Codex GPT-6 tabanlı; kesin alt sürüm görünür değil. İnsan ve aktif YZ eforu Ölçülmedi.
