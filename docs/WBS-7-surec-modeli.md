# WBS-7 Modernizasyon Süreç Modeli

Bu iş paketi projede uygulanan modernizasyon sürecini başka sistemlerde tekrar kullanılabilecek bir modele dönüştürür: süreç adımları (girdi, faaliyet, sorumlu, çıktı, geçiş kriteri), kontrol listeleri, şablonlar, yapay zekâ kontrol noktaları ve aktarılabilirlik değerlendirmesi. Temel, [WBS-2 §6](WBS-2-tasarim.md) modernizasyon süreç taslağıdır. Kapsam ve sahipler WBS-4–7 iş bölümüne (01.12.2026) göredir.

Herkes yalnızca kendi bölümünü düzenler. Adım adları ve kalıp, §1 ve §2'nin sahipleri tarafından birlikte belirlenir.

Her süreç adımı aynı tabloyla tanımlanır:

| Adım | Girdi | Faaliyet | Sorumlu | Çıktı | Geçiş kriteri |
| --- | --- | --- | --- | --- | --- |

## 1. Süreç modeli: ilk dört adım (Seray)

İlk dört adım, eski sistemi anlamaktan yeni kodun yazılmasına kadar olan kısmı kapsar. Adımlar [WBS-2 §6.2](WBS-2-tasarim.md)'deki aşamalara dayanır. Bir farkla: kapsam seçimi ayrı bir adım olarak öne alındı ve WBS-2'deki "geliştirme planlaması" aşaması bu adımla hedef mimari adımının içine dağıtıldı. Adımlar sıralıdır; ama bir adımda bulunan hata önceki adıma geri dönülerek düzeltilir (ör. WBS-3'te bulunan bir tasarım sapması WBS-2'ye ve izlenebilirliğe işlenir).

| Adım | Girdi | Faaliyet | Sorumlu | Çıktı | Geçiş kriteri |
| --- | --- | --- | --- | --- | --- |
| 1. Kapsam seçimi | Eski sistemin kaynak kodu ve çalışan kurulumu; kullanıcı ihtiyaçları (anket); hocanın iş paketi tanımı | Modernize edilecek alt fonksiyonları seçmek, modüller arası bağımlılık haritasını çıkarmak, sürümleri ana akışa göre sıralamak (önce en küçük çalışan akış), kapsam dışı bırakılanları gerekçesiyle yazmak | Proje yöneticisi; kararı tüm ekip verir | Seçilen modüller listesi, bağımlılık haritası, sürüm planı, karar kaydı | Her seçilen modülün bir sahibi var; bağımlılık haritasında döngü yok; ilk sürüm tek başına çalışan bir akış oluşturuyor; kararlar ekipçe onaylandı |
| 2. Mevcut sistem analizi | Adım 1'in kapsamı; eski sistemin kaynak kodu (sabit bir revizyon), veritabanı şeması ve test ortamı | Her modül için davranışı kaynak koddan çıkarmak; gereksinimleri yazmak ve sınıflandırmak (K korunacak / D düzeltilecek / Y yeni; M/S/C öncelik); her gereksinim için eski sistemde test senaryosu çalıştırmak; bulunan hataları kanıtla kaydetmek; başlangıç ölçümlerini almak (performans, güvenlik) | Modül sahibi (analiz); başka bir ekip üyesi (doğrulama) | Gereksinim listesi (SRS), eski sistem test sonuçları, doğrulanmış hata listesi (BUG), başlangıç ölçümleri | Her gereksinimin eski kod referansı (dosya:satır) ve bir test senaryosu var; her BUG eski sistemde yeniden üretildi; YZ'nin ürettiği her teknik iddia kaynak kodla veya testle doğrulandı |
| 3. Hedef mimari | Adım 2'nin gereksinimleri ve ölçümleri; ekibin teknoloji bilgisi | Hedef dil ve teknolojiyi aday karşılaştırmasıyla seçmek; mimari biçimi seçmek; katmanları, modül sınırlarını ve modüller arası arayüzleri tanımlamak; her modülün veri modelini ve API sözleşmesini yazmak; eski veriden yeniye aktarım ilkelerini belirlemek; gereksinimleri tasarım bileşenleriyle eşlemek; görevleri ve kabul kriterlerini dağıtmak | Mimari: teknoloji sorumlusu; modül tasarımları: modül sahipleri | Teknoloji seçimi ve gerekçesi, mimari ve dağıtım diyagramı, modül arayüzleri, veri modeli, API sözleşmeleri, izlenebilirlik matrisinin ilk sütunları, görev dağılımı | Her M gereksinimi en az bir tasarım bileşenine eşlendi; modüller birbirine yalnızca arayüzle bağlanıyor; açık noktalar listelendi ve sahibi belli; ekip incelemesinden geçti |
| 4. YZ destekli geliştirme | Adım 3'ün tasarımı ve görevleri; ilgili gereksinimler ve eski kod referansları | Önce ortak iskeleti (proje yapısı, CI, hata biçimi, mimari testi, tohum verisi) kurmak; her görevi ayrı branch'te YZ ile geliştirmek: YZ'ye gereksinimi, tasarımı ve eski kod parçasını bağlam olarak vermek; çıktıyı okuyup düzeltmek; birim ve entegrasyon testlerini yazmak; YZ kaydını tutmak; PR açıp başka bir ekip üyesine inceletmek | Görev sahibi (geliştirme); döngüsel sıradaki ekip üyesi (inceleme) | İncelenmiş ve birleştirilmiş kod, testler, izlenebilirlik matrisinde "Yeni kod" ve "Test" sütunları, YZ kaydı (model, bağlam, düzeltmeler, süre) | CI'daki tüm testler ve güvenlik taraması geçti; en az bir inceleme onayı var; izlenebilirlik ve YZ kaydı güncellendi; tasarımdan sapma varsa gerekçesiyle yazıldı |

### 1.1 Projedeki uygulama

| Adım | Bu projede | Kanıt |
| --- | --- | --- |
| 1. Kapsam seçimi | Moodle 5.3.1'den AUTH, CRS, ASG, GRD ve FILE seçildi; ADV ve PLAN yeni modül olarak eklendi. Sıralama "giriş → derse kayıt → ödev teslimi → not". 1. sürüm yalnızca M gereksinimleri ve metin teslimi; FILE 2. sürümde (K-03, K-04) | [WBS-1 §9.1–9.3](WBS-1-analiz.md) |
| 2. Mevcut sistem analizi | Revizyon `cfe123f2` sabitlendi; moodle-docker ile yerel kurulum ve ortak örnek veri. Örnek: FILE analizinde 4 hata adayı bulundu, T-FILE-01–16 eski sistemde çalıştırıldı, FILE-BUG-01/02/03 doğrulandı, T-FILE-15'te p95 = 20,4 sn ölçüldü | [WBS-1 §4](WBS-1-analiz.md), [§8](WBS-1-analiz.md), [WBS-1 §4.6](WBS-1-analiz.md) |
| 3. Hedef mimari | C# / .NET 10, Blazor, EF Core, PostgreSQL 17 seçildi (K-01); modüler monolit ve ayrı veritabanı (K-02); modüller `IAccessPolicy`, `IEnrolmentQuery`, `IFileService` gibi arayüzlerle bağlandı; her modülün API'si ve veri modeli yazıldı | [WBS-2 §1–3](WBS-2-tasarim.md), [izlenebilirlik](izlenebilirlik.md) |
| 4. YZ destekli geliştirme | Önce iskelet, CI, CodeQL ve mimari testi; sonra modüller iki sürümde. Her iş ayrı branch ve PR ile geldi, korumalı main'e inceleme sonrası birleşti. Örnek: FILE altyapısı PR #27, #35, #39; birden çok süreçte aynı içeriğin yazılmasındaki eşzamanlılık sorunu #39'da teşhis edilip testle düzeltildi | [WBS-3](WBS-3-gelistirme.md), [YZ kaydı](yz-kaydi-seray.md) |

### 1.2 Başka bir projede uygularken dikkat

- **Kapsam seçimi:** Bağımlılık haritası çıkarılmadan sürüm planı yapılmamalı. Bu projede ASG'nin dosya teslimi FILE'a bağlı olduğu için ya ikisi aynı sürüme alınmalı ya da teslim metinle sınırlanmalıydı; ikinci yol seçildi.
- **Analiz:** YZ eski kodu hızlı açıklar ama satır numaralarında ve kenar durumlarda yanılabilir. Her iddia eski sistemde bir testle doğrulanmadan gereksinime dönüşmemeli.
- **Hedef mimari:** Modüller arası sözleşmeler (arayüzler) kodlamadan önce yazılırsa herkes sahte gerçeklemeyle paralel çalışabilir. Bu projede ASG, FILE hazır olmadan `FakeFileService` ile geliştirilebildi.
- **Geliştirme:** Tek süreçte doğru çalışan kod, çok süreçli ortamda bozulabilir (#39). Eşzamanlılık ve veri bütünlüğü için gerçek veritabanıyla entegrasyon testi şart.

## 2. Süreç modeli: son dört adım ve geçiş planı (Sinem)

| Adım | Girdi | Faaliyet | Sorumlu | Çıktı | Geçiş kriteri |
| --- | --- | --- | --- | --- | --- |

### 2.1 Geçiş planı

_Doldurulacak._

## 3. Yeniden kullanılabilir şablonlar ve YZ kontrol noktaları (İrem)

Projede kullanılan şablonlar (ör. [dönüşüm kaydı şablonu](donusum/_sablon.md), [WBS-2 §4.3](WBS-2-tasarim.md) YZ kayıt şablonu, [izlenebilirlik matrisi](izlenebilirlik.md)) ve YZ çıktısının hangi adımda nasıl denetlendiği.

### 3.1 Şablonlar

_Doldurulacak._

### 3.2 YZ kontrol noktaları

_Doldurulacak._

## 4. Karar ve kontrol listeleri, aktarılabilirlik (Aslı Ceren)

### 4.1 Karar listeleri

_Doldurulacak._

### 4.2 Kontrol listeleri

_Doldurulacak._

### 4.3 Aktarılabilirlik

_Doldurulacak._

## 5. Nihai proje raporu (Fatma Zehra)

Nihai rapor ayrı bir dosyada hazırlanır; diğer parçalar bitince tamamlanır. Bu bölüm o zaman bağlantıyla güncellenir.
