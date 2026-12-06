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

Son dört adım, [WBS-2 §6.2–6.6](WBS-2-tasarim.md#62-modernizasyon-aşamaları) temelinde aktarım, test ve doğrulama, kalite ölçümü ve geçiş kararını ayrı adımlara ayırır. Geliştirme ve örnek veriyle doğrulama, aktarım çalışmalarıyla paralel ilerleyebilir. Üretime geçmeden önce aktarılmış veriyle ilgili kontroller ayrıca yapılır. Bir geçiş kriteri karşılanmazsa bulgu ilgili önceki adıma geri gönderilir.

| Adım | Girdi | Faaliyet | Sorumlu | Çıktı | Geçiş kriteri |
| --- | --- | --- | --- | --- | --- |
| 5. Veri aktarımı | Eski sistemin sabit revizyonu ve veri kopyası, hedef EF Core şeması, aktarım kapsamı | Kaynağı salt okunur tutmak, alan ve kimlik eşleştirmelerini yazmak, bağımlılık sırasıyla ayrı hedef veritabanına deneme aktarımı yapmak, sayıları ve ilişkileri uzlaştırmak, dışarıda kalan kayıtları gerekçesiyle kaydetmek | Aktarım 1 ve regresyon: Seray. Aktarım 2: Aslı Ceren. İlgili modül sahipleri eşleştirmeleri doğrular. | Alan ve kimlik eşleştirmesi, deneme aktarım raporu, istisna listesi, doğrulanmış yedek | Kullanıcı, ders, kayıt ve roller uzlaştırıldı. Kapsamdaki teslim, not ve dosya ilişkileri doğrulandı. Beklenmeyen veri kaybı veya yetki genişlemesi yok. Parola geçişi ve geri yükleme doğrulandı. |
| 6. Doğrulama | WBS-1 gereksinimleri, WBS-2 tasarımı, iki sistemin test ortamları ve ortak veri, varsa deneme aktarımı çıktısı | Birim, API, entegrasyon ve tarayıcı testlerini çalıştırmak, K/D senaryolarında iki sistemin kullanıcı açısından sonucunu karşılaştırmak, Y işlevlerinde kabul ölçütlerini sınamak, sonuçları izlenebilirliğe işlemek | Modül sahipleri (koşu), başka bir ekip üyesi (kanıt ve karar incelemesi) | WBS-5 karşılaştırma tablosu, kabul kayıtları, regresyon sonuçları, açık fark listesi | Sürüme alınan M gereksinimlerinin kabul kanıtı ve K/D/Y kararı izlenebilir. Kritik güvenlik, veri bütünlüğü ve iş akışı hataları giderildi. Açık farklar ve ertelenen kapsam ekipçe değerlendirildi. |
| 7. Kalite değerlendirmesi | WBS-1 kalite eşikleri, WBS-5 sonuçları, WBS-6 ölçüm planı ve eski sistem temel değerleri | Eski ve yeni sistemi karşılaştırılabilir kapsam ve ortamlarda ölçmek, revizyonu ve yöntemi kaydetmek, K1–K18 için sonucu eşiğe göre değerlendirmek, eksik ölçümleri ve iyileştirme işlerini yazmak | WBS-6 ölçüt sahipleri (ölçüm), Fatma Zehra (genel değerlendirme), ekip (geçiş kararı) | Kalite sonuç tablosu, ölçüm kanıtları, açık riskler ve geçiş kararı girdisi | Sürüm için gerekli ölçümler ve eşik kararları kanıtla kaydedildi. Engelleyici sapmalar giderildi ve yeniden ölçüldü. Açık sınırlamaların sahibi ve etkisi belli. |
| 8. Yeni sisteme geçiş | Onaylı sürüm ve veri kapsamı, doğrulama ve kalite sonuçları, yedekler ve geri dönüş planı | Geçişi izole ortamda prova etmek, geçiş penceresini ve yazma kesintisini duyurmak, son aktarımı ve veri uzlaştırmasını yapmak, erişimi kademeli açmak, temel akışları ve izleme göstergelerini kontrol etmek, gerekirse geri dönmek | Geçiş sorumlusu (uygulama), aktarım ve modül sahipleri (kontrol), ekip (devam veya geri dönüş kararı) | Geçiş ve kabul kaydı, dağıtım ve izleme kanıtları, gerekiyorsa geri dönüş ve veri uzlaştırma kaydı | Geçiş öncesi ekip onayı ve başarılı prova var. Geçiş sonrası kritik akışlar, rol sınırları ve veri bütünlüğü doğrulandı. İzleme penceresi sonunda ekip kabulü kaydedildi. |

### 2.1 Geçiş planı

Aşağıdaki sıra planlanmıştır. Canlı veri aktarımı ve üretime geçiş için tamamlanmış uygulama kaydı bulunmuyor.

1. **Hazırlık ve prova.** Sürüm kapsamını ve ertelenen işlevleri onaylayın. Kaynak veritabanının, kapsamdaki dosyaların ve hedef veritabanının yedeklerini alın. Uygulama sürümünü ve yapılandırmayı kaydedin. İzole ortamda yedekten dönmeyi, aktarımı ve aktarılmış veriyle kabulü prova edin.
2. **Devam kararı.** Aktarım uzlaştırması, WBS-5 kabul sonuçları ve WBS-6 kalite kararlarını ekipçe inceleyin. Geçiş penceresini, iletişimi, geri dönüş yetkisini ve hedef süreleri belirleyin. Yetkisiz erişim, veri kaybı veya giriş, ders kaydı, teslim ve not görüntüleme akışlarından birinin bozulması geçişi durdurur.
3. **Geçiş ve ilk kontroller.** Kaynakta yazmayı durdurup son veri kopyasını alın. Hedefte aktarımı ve sayım/ilişki kontrollerini tamamlayın. Öğrenci, öğretmen ve yönetici hesaplarıyla temel akışları ve yetki sınırlarını doğrulayın. Ardından erişimi kademeli açın ve hataları, yanıt süresini ve veri tutarlılığını izleyin.
4. **Geri dönüş.** Kritik sorun çıkarsa hedefte yazmayı durdurun. Geçişten sonra hedefte oluşan kayıtları güvenli biçimde ayırın ve kaynakla nasıl uzlaştırılacağına karar verin. Uyumlu uygulama sürümünü, şemayı ve gerekli yedekleri kullanarak eski hizmeti açın. Temel akışları yeniden doğrulayın ve kararı kaydedin.

### 2.2 Projedeki uygulama

| Adım | Bu projede | Kanıt |
| --- | --- | --- |
| 5. Veri aktarımı | **Tamamlanan:** Bağımsız PostgreSQL şeması ve EF Core şema yönetimi uygulandı. Moodle parola biçimi örnek kurulumda doğrulandı ve ilk başarılı girişte Identity biçimine geçiş test edildi. **Bekleyen:** Kaynak Moodle verisinin hedefe deneme aktarımı, alan/kimlik eşleştirmesi ve uzlaştırma raporları, kapsamdaki dosyaların aktarım ve geri alma kanıtı. `course_completions` aktarım adımı hazır; CLI kaydı AUTH kullanıcı ve CRS ders eşleme adımlarını bekliyor. | [WBS-2 §6.3](WBS-2-tasarim.md#63-veri-uyumluluğu-ve-geçiş-stratejisi), [WBS-4 §1, §3–6](WBS-4-yeni-islevler-aktarim.md), [AUTH dönüşüm kaydı](donusum/AUTH.md) |
| 6. Doğrulama | **Tamamlanan:** AUTH, ASG ve GRD karşılaştırmaları kayda alındı. K1 kapsamındaki 20 senaryonun 19'u Aynı. T-GRD-03'te puanlanmamış ödevin not kalemi farkı açık. PLAN için örnek veri ve sahte ADV gerçeklemeleriyle kabul sonuçları var. **Bekleyen:** CRS ve FILE WBS-5 karşılaştırmaları, ADV kabulü, PLAN'ın gerçek ADV servisleriyle doğrulanması ve aktarılmış veriyle regresyon. | [WBS-5 yöntem ve sonuçlar](WBS-5-karsilastirmali-test.md), [T-GRD-03 kanıtı](../ortam/testler/karsilastirma/evidence/t-grd-03/tablo.md), [izlenebilirlik](izlenebilirlik.md) |
| 7. Kalite değerlendirmesi | **Tamamlanan:** WBS-6'da ölçülen kapsam için K1, CodeQL, oturumsuz pasif ZAP ve K18 dağıtılabilirlik kayıtları var. Modern SonarCloud iş akışına kapsam raporu aktarımı eklendi. **Bekleyen:** K6 ve K13–K15 için geçerli eski/yeni resmî SonarCloud ve aynı kapsamlı ölçüm çıktıları, K5 kapsam kararı, eksik performans, kullanım kolaylığı ve erişilebilirlik ölçümleri ile tam ekip efor kaydı. | [WBS-6 ölçümler ve sınırlılıklar](WBS-6-kalite-olcumu.md), [güvenlik kanıtı](wbs6-guvenlik-hazirlik.md), [resmî SonarCloud ölçüm koşulları](../quality/README.md#çıktılar) |
| 8. Yeni sisteme geçiş | **Tamamlanan:** K18 kapsamında ayrı test ortamında Compose ile kurulum ve açılış ölçüldü. **Planlanan:** Kaynak yedekten geri yükleme ve geçiş provası, son veri aktarımı, kullanıcı trafiğinin yönlendirilmesi, geçiş sonrası izleme ve ekip kabulü. Üretimde geçiş veya geri dönüş gerçekleştirildiğine dair kayıt yok. | [WBS-6 §5.2, K18](WBS-6-kalite-olcumu.md#52-bulgular-ve-değerlendirme-k16-k18), [WBS-2 §6.5.3 geri dönüş planı](WBS-2-tasarim.md#653-geri-dönüş-planı), [§2.1 geçiş planı](#21-geçiş-planı) |

### 2.3 Başka bir projede uygularken dikkat

- **Veri aktarımı.** Şema değişikliğini ve kaynak veri dönüşümünü ayrı doğrulayın. Sayımların yanında kimlik eşlemelerini, ilişki bütünlüğünü ve yetkileri kontrol edin. Kaynak kopyayı sabitleyin ve istisnaları deneme aktarımında görünür kılın.
- **Doğrulama.** Aynı kullanıcı sonucunu karşılaştırın ve beklenen sözleşme farklarını kaydedin. Yeni koşu, tarihsel kanıt ve kaynak testi etiketlerini koruyun. Yazma gerektiren senaryoları izole kopyada çalıştırın ve geri almayı doğrulayın.
- **Kalite değerlendirmesi.** Revizyonu, kapsamı, araç sürümünü ve ortamı birlikte kaydedin. PR kalite kapısını ve eski/yeni resmî ölçümü ayrı izleyin. Eksik veya karşılaştırılamayan ölçümleri açık bırakın.
- **Yeni sisteme geçiş.** Veri yazma sınırını ve geri dönüş kararını önceden belirleyin. Uygulama, şema ve yedeği birlikte prova edin. Yeni sistemde geçişten sonra oluşacak verilerin uzlaştırılmasını plana bağlayın.

## 3. Yeniden kullanılabilir şablonlar ve YZ kontrol noktaları (İrem)

Projede kullanılan şablonlar (ör. [dönüşüm kaydı şablonu](donusum/_sablon.md), [WBS-2 §4.3](WBS-2-tasarim.md) YZ kayıt şablonu, [izlenebilirlik matrisi](izlenebilirlik.md)) ve YZ çıktısının hangi adımda nasıl denetlendiği.

### 3.1 Şablonlar

Projede yedi şablon tutarlı biçimde tekrar kullanıldı. Her biri bir kere tanımlandı, sonra her modül kendi bölümünde aynı şekliyle doldurdu — başka bir modernizasyon projesine taşınırken de bu sıra önerilir: önce şablonu tanımla, sonra modüllere dağıt.

| Şablon | Amaç | Tanımlandığı yer | Kullanıldığı yerler |
| --- | --- | --- | --- |
| Gereksinim yazımı | Her gereksinimi aynı yedi alanla (kimlik, sınıf, açıklama, kaynak, öncelik, kabul kriteri, test) tek ve test edilebilir yazmak | [WBS-1 §2.5](WBS-1-analiz.md) | Her modülün SRS'i ([WBS-1 §4](WBS-1-analiz.md)), [izlenebilirlik.md](izlenebilirlik.md) |
| İzlenebilirlik matrisi sütunları | Gereksinimi eski koda, yeni koda ve teste bağlamak; ileri/geri izlenebilirliği tek tablodan okumak | [WBS-2 §5.1](WBS-2-tasarim.md) | [izlenebilirlik.md](izlenebilirlik.md), her modülün bir satır grubu |
| YZ kullanım/kontrol/kayıt | Hangi adımda hangi modelin kullanıldığını, kimin onayladığını ve harcanan insan/YZ süresini aynı alanlarla kaydetmek | [WBS-2 §4.1–4.3](WBS-2-tasarim.md) | PR açıklamaları; modüllerin "Yapay zekâ ve efor kaydı" alt başlıkları (ör. [WBS-1 §8.5](WBS-1-analiz.md) örnek kayıt, [WBS-1 §5.9](WBS-1-analiz.md)) |
| Dönüşüm kaydı (Eskide/Yolu/Yenide/Kanıt) | Hocanın "Siteyi nasıl yeniledik?" sorusunu özellik bazında zincirle yanıtlamak | [docs/donusum/_sablon.md](donusum/_sablon.md) | [AUTH.md](donusum/AUTH.md), [CRS.md](donusum/CRS.md), ASG kaydı |
| WBS-5 karşılaştırma sonuç tablosu | Eski ve yeni sistemin aynı senaryodaki sonucunu (beklenen, gerçekleşen, kanıt, durum) yan yana yazmak | [WBS-5-karsilastirmali-test.md §1](WBS-5-karsilastirmali-test.md) | Her modülün WBS-5 bölümü (AUTH, GRD, ASG; CRS doldurulacak) |
| Karşılaştırma senaryosu kod kalıbı | Yeni bir T-* senaryosunu (eski()/yeni()/karar() fonksiyonları, Gozlem/Senaryo veri sınıfları) hep aynı yapıda yazmak | [ortam/testler/karsilastirma/README.md "Senaryo ekleme"](../ortam/testler/karsilastirma/README.md) | `senaryolar/t_auth_*.py`, `t_grd_*.py`, `t_asg_*.py` (örnek: `t_auth_02.py` kopyalanarak `t_asg_02.py`, `t_asg_05.py` yazıldı) |
| Süreç adımı tablosu | Her süreç adımını aynı altı sütunla (girdi, faaliyet, sorumlu, çıktı, geçiş kriteri) tanımlamak | Bu belgenin başı | [§1](WBS-7-surec-modeli.md) (ilk dört adım), [§2](WBS-7-surec-modeli.md) (son dört adım) |

Bu belgenin kendisi de aynı ilkeyi uyguluyor: §1'in ilk dört adımı ile §2'nin son dört adımı aynı altı sütunlu tabloyu kullanıyor; adım adları ve kalıp §1 ve §2 sahipleri tarafından ortak belirlendi (bu belgenin girişinde belirtildiği gibi).

### 3.2 YZ kontrol noktaları

Temel model [WBS-2 §4.2](WBS-2-tasarim.md)'deki beş kontrol noktasıdır: kod özeti, gereksinim taslağı, üretilen kod, test senaryosu, dokümantasyon — her biri belirli bir kişi tarafından belirli bir kaynağa bakılarak onaylanır, hiçbiri atlanmadan `main`'e girilmez (ortak kural: PR zorunluluğu). Bu beş kontrol noktası uydurma değildir: her biri §1 ve §2'deki sekiz süreç adımının **geçiş kriteri** sütununda zaten yazılı bir koşula karşılık gelir — WBS-2 §4.2 bu koşulları adım modelinden bağımsız, çıktı türüne göre yeniden gruplar (Seray'ın notu). Aşağıdaki tablo bu eşlemeyi, her kontrol noktasının **neyi yakaladığını** somut örnekle birlikte özetler:

| Kontrol noktası | §1/§2 adımı ve geçiş kriteri | Yakaladığı hata türü | Bu projeden örnek |
| --- | --- | --- | --- |
| Kod özeti / iş akışı | Adım 2, Mevcut sistem analizi: "YZ'nin ürettiği her teknik iddia kaynak kodla veya testle doğrulandı" | YZ'nin okuduğunu iddia ettiği davranış kaynakta yok veya yanlış yorumlanmış | Moodle'ın parola özetini "muhtemelen bcrypt" diye varsaymak (`PASSWORD_DEFAULT` akıl yürütmesiyle); gerçek `moodle-docker` veritabanı sorgulanınca SHA-512 crypt (`$6$`) olduğu görüldü, kayıt ve kod buna göre düzeltildi ([AUTH.md](donusum/AUTH.md) §5) |
| Gereksinim taslağı | Adım 3, Hedef mimari: "açık noktalar listelendi ve sahibi belli; ekip incelemesinden geçti" | Taslak, başka bir modülün yayımlanan sözleşmesiyle uyuşmuyor | PLAN'ın `IPrerequisiteQuery`/`ICapacityQuery` arayüzleri önce taslak olarak yazıldı, ADV'nin resmî sözleşme belgesi (`ADV-Ortak-Sozlesmeler-v3.md`) yayımlanınca imzalar ve dönüş tipleri ona göre yeniden yazıldı |
| Üretilen kod | Adım 4, YZ destekli geliştirme: "CI'daki tüm testler ve güvenlik taraması geçti; en az bir inceleme onayı var" | Davranış tek süreçte doğru ama gerçek veritabanıyla veya eşzamanlı çalışmada bozuluyor | FILE modülünde silme ve yükleme işlemlerinin aynı içerik özetine aynı anda yazması (`FileService.SoftDeleteAsync`); gerçek PostgreSQL ile çalışan `pg_advisory_xact_lock` tabanlı entegrasyon testiyle yakalandı ve düzeltildi |
| Test senaryosu | Adım 2: "her gereksinim için eski sistemde test senaryosu çalıştırmak"; Adım 6, Doğrulama (Sinem, §2 — WBS-5 karşılaştırmalı testleri aynı senaryoyu burada iki sistemde çalıştırır); WBS-5 yöntemi (§1): yeni koşu bir "kaynak testi"nin yerine geçmez | Otomatik koşu, gerçek sistemde çalıştırılmadan "sonuç" sütununa yazılıyor | T-ASG-01/04 önce "Bekliyor" döndü (izole Moodle kopyası kurulana kadar); T-ASG-05'te ise senaryo gerçekten çalıştırılıp çıktısı okunduğunda, Moodle'ın iki farklı izin hatası biçimi kullandığı (tam cümle vs. kısa `error/nopermission` kodu) fark edildi — ilk koşu bu yüzden yanlışlıkla "Düzeldi" verdi, mesaj ayrıştırması düzeltilince "Aynı" çıktı |
| Dokümantasyon | Adım 4: "izlenebilirlik ve YZ kaydı güncellendi; tasarımdan sapma varsa gerekçesiyle yazıldı" | Bir belge güncellenirken bağlı belgeler (izlenebilirlik, WBS-5) tutarsız kalıyor | Her WBS-5 sonucu aynı commit'te hem `WBS-5-karsilastirmali-test.md`'ye hem `izlenebilirlik.md`'nin ilgili satırına işlendi; `git diff` ile başka modülün satırlarının değişmediği her birleştirmeden önce kontrol edildi |

**Aktarılabilirlik notu:** Hiçbir kontrol noktası otomatikleştirilmedi — hepsi bir insanın kaynağı, testi veya gerçek sistemi kendi gözüyle kontrol etmesine dayanıyor. Bu, YZ'nin hızını değil doğruluğunu garanti eden kısımdır; başka bir projede de kontrol noktaları YZ aracından bağımsız (model veya sürüm değişse de) aynı kalmalıdır.

## 4. Karar ve kontrol listeleri, aktarılabilirlik (Aslı Ceren)

### 4.1 Karar listeleri

_Doldurulacak._

### 4.2 Kontrol listeleri

_Doldurulacak._

### 4.3 Aktarılabilirlik

_Doldurulacak._

## 5. Nihai proje raporu (Fatma Zehra)

Nihai rapor ayrı bir dosyada hazırlanır; diğer parçalar bitince tamamlanır. Bu bölüm o zaman bağlantıyla güncellenir.
