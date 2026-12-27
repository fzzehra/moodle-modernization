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
| 5. Veri aktarımı | **Tamamlanan:** Bağımsız PostgreSQL şeması ve EF Core şema yönetimi uygulandı. Moodle parola biçimi örnek kurulumda doğrulandı ve ilk başarılı girişte Identity biçimine geçiş test edildi. **Bekleyen:** Kaynak Moodle verisinin hedefe deneme aktarımı, alan/kimlik eşleştirmesi ve uzlaştırma raporları, kapsamdaki dosyaların aktarım ve geri alma kanıtı. **ADV kanıtı:** `course_completions` ortak CLI üzerinden AUTH kullanıcı ve CRS ders aktarımından sonra geçici PostgreSQL veritabanlarında örnek veriyle uçtan uca doğrulandı. Deneme hedef verisini değiştirmedi. İlk koşuda 1 kayıt eklendi ve tekrar koşuda ekleme olmadı. | [WBS-2 §6.3](WBS-2-tasarim.md#63-veri-uyumluluğu-ve-geçiş-stratejisi), [WBS-4 §1, §3–6](WBS-4-yeni-islevler-aktarim.md), [AUTH dönüşüm kaydı](donusum/AUTH.md), [ADV CLI aktarım raporu](../ortam/testler/aktarim/evidence/adv-course-completions/first/report.md) |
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

**Güncellik notu (06.12.2026, main `f790d60`):** §2 süreç adımları ve İrem’in §3 şablon/kontrol eşlemeleri yayımlandı. İlk incelemenin sabit kanıt revizyonları ve sayıları korunur; bu not yeni karşılaştırma, kalite kabulü veya aktarım koşusu değildir. Seray’ın ortak migration iskeleti ve Sinem’in course_completions adımı main’de bulunuyor; ASG/GRD/FILE gerçek import/mutabakatı yapılmadı. WBS-4 Draft #105, V01 için hazırlık sağlar; V01 kısmi, V02–V08 gerçek aktarım/kabul kanıtı bekler. Bu çalışma bu maddeleri tamamlandı işaretlemez.

### 4.1 Karar listeleri

**İnceleme tarihi:** 05.12.2026. **Main tabanı:** `122643fd4220bfe6c04d8c6b944709df61e75f1c`. Bu bölüm WBS-2 §6 süreç taslağına karar ve kontrol kapıları ekler; diğer sahiplerin süreç adımlarını veya şablonlarını yeniden tanımlamaz.

**Süreç uyumu:** WBS-2 §6.2 altı aşama tanımlar: mevcut sistem analizi, hedef tasarım, planlama, geliştirme, test/doğrulama, aktarım/geçiş/değerlendirme [K2]. Seray'ın #98 ile doldurduğu §1'de ilk dört adım artık Kapsam seçimi → Mevcut sistem analizi → Hedef mimari → YZ destekli geliştirmedir. §1'e göre kapsam ayrı öne alınmış, WBS-2 geliştirme planlaması kapsam ve hedef mimariye dağıtılmıştır. D02 kapsam adımını, A kontrolleri analizi, G kontrolleri mimari/geliştirmeyi destekler; yeni bir süreç sırası dayatmaz. Sinem’in §2 bölümünde son dört adım artık yayımlandı: 5. Veri aktarımı → 6. Doğrulama → 7. Kalite değerlendirmesi → 8. Yeni sisteme geçiş. V kontrolleri aktarımı, T doğrulamayı, Q kalite değerlendirmesini ve S teslim/geçiş kanıtlarını destekler; tanımlanmış adımların veya proje kabulünün tamamlandığı anlamına gelmez. §3 şablonları İrem'in, §5 nihai raporu Fatma Zehra'nın sorumluluğundadır.

**Kanıt ve karar ayrımı:** Kaynak testinin bulunması, çalıştırılmış test, insan incelemesi ve ekip kabulü ayrı kanıtlardır. Aşağıdaki seçenekler başka projelerde sorulacak karar sorularıdır; hepsinin bu projede geçmişte ekipçe tartışıldığı iddia edilmez. Genellemeler başka sistemlerde deneysel doğrulama değildir.

**Açık PR kaynakları:** 05.12.2026 kontrolünde [#59], [P59], [#60], [P60], [#90], [P90] ve [#94], [P94] açık ve merge edilmemiştir. Sabit commit bağlantıları bu dalların içeriğini kaynak gösterir; main'e alınmış veya insan tarafından kabul edilmiş sonuç sayılmaz. Görünen CI kontrolleri başarılı, insan review/değişiklik talebi ve satır içi insan yorumu yoktur; #59/#60'ta yalnız SonarCloud bot yorumu vardır. Dört PR için GitHub `mergeable=true/clean` döndürdü; main ile salt okunur üçlü karşılaştırma da sıfır çatışma işareti verdi. Önceki `false` bildirimi şu anki gerçek dosya çakışması olarak doğrulanmadı; geçmiş sorgunun nedeni kanıtsız biçimde atanmaz.

| Gerçek proje bulgusu | Sonuç | Kullanım sınırı |
| --- | --- | --- |
| WBS-5 FILE, #94, uygulama `558a2ff` [K7], [K8] | 16 karşılaştırma: 12 Aynı, 2 Düzeldi, 2 Fark, 0 Bekliyor. Ayrı 205 geliştirme testi: 61 entegrasyon + 78 birim + 66 Python. | T-FILE-02 taslağın kalması/tüketilmesi ve T-FILE-12 ad temizleme/ret açık kararlardır. Birim testleri karşılaştırma paydasına eklenmez. |
| T-FILE-08/10/14/16 [K8] | Etkin taslak ve kota hatalarının düzelmesi; gerçek ClamAV temiz kontrol/EICAR; kontrollü yükleme kesintisi sonrası DB/depo gözlemi. | Kesinti: 5 MiB bildirilen yüklemenin 1 MiB'ından sonra TCP kapatma, beş saniye son gözlem. Süreç çökmesi veya belirsiz commit garantisi değildir. |
| T-FILE-15 [K9] | Aynı 1 MiB içerikte p95 medyanı eski 90,57 / yeni 42,57 ms; 4.399/4.500 doğrulanan indirme, hata %0. | Tek sentetik hesaba ait 50 ayrı oturum; 50 farklı kişi/hesap değil. Aynı host, sabit sıra, sıcak cache ve örneklenmiş kaynak tepeleri sınırlıdır. Eski tek oturumlu ölçümle doğrudan yüzde karşılaştırılmaz. |
| WBS-6, #90, uygulama `9b99f11`, 02–03.12 [K10], [K11] | 160 koşu. HTML K8/K9 8/8; browser katalog/50 VU hata %2,49; ders/ödev/not 50 VU p95 >1 sn, katalog sansürlü. HTML K10 5/8, browser 1/8; genel kabul yok. | HTML kabuğu içerik-hazır süresi değildir. Güncel main performans kabulü açıktır; tarihsel değerler yeni revizyona aktarılmaz. |
| ASG dönüşümü ve kilit takibi [K5], [K6] | Özellik başına Eskide/Yolu/Yenide/Kanıt; süreçler arası kilit doğrulaması ve #74'te silme yolunun protokole katılması. | ASG ve FILE yükleme protokolünü Aslı Ceren ve İrem kabul etti. Yüklemede `pg_advisory_xact_lock` yeterli, ek `FOR UPDATE` gerekmiyor. [Karar kaydı](asg-file-wbs3/WBS3-FINAL-FOLLOWUP.md#file-kilit-kararı). |

Her karar için aşağıdaki iki tablo birlikte okunur. Aynı D kimliği seçenek/kriter/yaklaşım ile gerekçe, ön koşul, sahip, doğrulama, gerçek kanıt, sınırlılık ve kabul durumunu birleştirir.

| Kimlik / karar konusu | Değerlendirilen seçenekler | Karar kriterleri | Seçilen yaklaşım | Gerekçe |
| --- | --- | --- | --- | --- |
| D01 Gereksinim sınıfı | Koru (K), düzelt (D), yeni geliştir (Y). | Eski gözlem, hata kanıtı, kullanıcı ihtiyacı ve kimlik. | WBS-1 sınıf/öncelik ve gereksinim kimliklerini kullan. | Davranış koruma ile iyileştirme başarısını karıştırmamak. |
| D02 Kapsam | Tüm eklentiler, sınırlı çekirdek veya kademeli sürümler. | İhtiyaç, M/S/C önceliği, bağımlılık ve risk. | Kapsamı ve dışlamaları gerekçesiyle yaz. | Dar örneği tam Moodle eşdeğerliği saymamak. |
| D03 Davranış değişikliği | Aynen koru, bilinçli sadeleştir, hatayı düzelt, kararı ertele. | Kullanıcı çıktısı, veri kaybı, iş kuralı ve karşılaştırma. | Farkı kaydet; yalnız açık sahip/onay kaydıyla kabul edilmiş sapma yap. | Teknik farkın sessizce gereksinim değişikliğine dönüşmesini önlemek. |
| D04 PHP/Moodle → C#/.NET | Yerinde iyileştirme, aşamalı değiştirme, bağımsız yeniden geliştirme. | İş kuralı, teknoloji yetkinliği, bakım ve kapsam. | Davranışı referans alarak .NET 10/ASP.NET Core/EF Core/Identity/Blazor ile yeniden uygula. | Sözcüğü sözcüğüne kod çevirisi yerine özellik/kural eşlemesi. |
| D05 Modüler monolit | Tek katman, modüler monolit, dağıtık servisler. | Modül sahipliği, transaction sınırı, operasyon ve dağıtım maliyeti. | Katmanları ve modül arayüzlerini açık tutan modüler monolit. | Bağımlılıkları görünür ve test edilebilir yapmak. |
| D06 Rol/yetki | Yalnız oturum, global rol veya kaynak bağlamlı yetenek. | Aktif kayıt, sahiplik, ders bağlamı, en az yetki. | Kimlik doğrulamayı kaynak yetkisinden; okumayı yönetimden ayır. | Giriş yapmak her dersin içeriğini yönetme hakkı değildir. |
| D07 Transaction/tutarlılık | DB transaction, telafi/temizlik, dağıtık transaction. | Rollback, hata anı, commit belirsizliği, sahipsiz içerik. | İlişkili DB yazımlarını transaction'a al; fiziksel yazı/silmeyi ayrıca gözle. | DB transaction'ı dosya sistemiyle dağıtık ACID sağlamaz. |
| D08 SHA-1 → SHA-256 | Eski anahtarı taşı, baytı yeniden özetle, iki hash için eşleme tut. | Bayt özdeşliği, depo sözleşmesi, deduplikasyon. | Ekip kararı: dosyayı okuyup SHA-256 üret; eski SHA-1'i hedef hash diye kullanma. | Farklı algoritmaların özetleri doğrudan eşitlenemez. |
| D09 Dosya yarışlarının kapsamı | Süreç içi kilit, ortak DB protokolü, tekrar/telafi. | Çok süreç, referans ömrü, fiziksel silme zamanı. | Bütün yükleme/silme/bakım yazıcılarını ortak protokole ve sıra testlerine kat. | Yalnız yükleme–temizlik çiftini incelemek silme yolunu kaçırabilir. |
| D10 Advisory / FOR UPDATE | Yalnız satır; transaction advisory; session advisory + satır. | Satırın henüz bulunmaması, commit sonrası disk aralığı, bağlantı/kilit ömrü. | Yükleme/silmede transaction advisory; temizlikte session advisory + blob FOR UPDATE. | Session kilidi DB commit'i sonrası fiziksel silmeyi de kapsar. |
| D11 Karşılaştırma | Tarihsel kıyas, eşlenmiş yeni koşu, yardımcı kaynak/birim testi. | Aynı girdi/rol/ayar/kaynak/katman ve yan etkiler. | Ortak çatıyla gerçek iki sistem gözlemini ve kararını kaydet. | Sahte sağlayıcı/geçmiş testi yeni karşılaştırma saymamak. |
| D12 Performans | HTML, içerik-hazır browser, API/dosya indirme. | Kullanıcı işi, veri eşdeğerliği, oturum ve üretici kapasitesi. | Katmanları ayır; p95/hata/throughput/CPU/RAM ve revizyonu kaydet. | HTML kabuğu ile dolu sayfayı aynı kullanıcı işi saymamak. |
| D13 YZ/insan denetimi | Otomatik kabul, kaynak/test/insan incelemesi, erteleme. | Doğruluk, güvenlik, bağımsız inceleme, ölçülebilir efor. | YZ taslağını denetle; insan incelemesi ve ekip kararını ayrıca kaydet. | CI başarısı insan kabulü veya doğrulanmış efor değildir. |

| Kimlik | Ön koşullar | Sorumlu rol | Doğrulama yöntemi | Gerçek örnek / kanıt | Sınırlılıklar | Açık karar / kabul durumu |
| --- | --- | --- | --- | --- | --- | --- |
| D01 | Sabit eski revizyon ve gözlem. | Analist + modül sahibi. | Her gereksinime senaryo ve beklenen karar türü; eksik gözlem Bekliyor. | FILE-BUG-01/02, T-FILE-10/08 [K1], [K7], [K8]. | Kaynak incelemesi koşu değildir. | K/D/Y çerçevesi mevcut; yeni farkın sınıf değişimi onay ister. |
| D02 | Analiz/anket ve kapsam kaydı. | Gereksinim sahibi + ekip. | Her dışlama için gerekçe ve etkilenen kabul maddesi. | ASG hatırlatması kapsam dışı; çoklu deneme/grup/eklenti sınırları [K4], [K5]. | Anket önerisi otomatik gereksinim olmaz. | Hatırlatma dışlaması ekip belgesinde; yeni kapsam değişimi ayrı karar. |
| D03 | Eşdeğer fixture, davranış sahibi. | Gereksinim ve modül sahipleri. | Çıktı/DB/depo farkı; kabul veya düzeltmeye bağlı PR/karar kaydı. | T-FILE-02/12 [K7], [K8]. | HTTP kodunun aynı olması gerekmez; 5xx yokluğu eşdeğerlik değildir. | İki FILE farkı AÇIK. CRS tek kayıt yöntemi sadeleştirmesi ise WBS-4 §0'da onaylı [K4]. |
| D04 | WBS-1/2 ve kaynak revizyonu. | Mimar + modül sahipleri. | Eski kaynak → yeni uygulama → test zinciri. | ASG dönüşüm kaydı [K2], [K5]. | Dil değişimi tek başına hız/güvenlik nedeni sayılmaz. | Proje yaklaşımı mevcut; başka sistemde teknoloji seçimi yeniden yapılır. |
| D05 | Katman ve arayüz sözleşmeleri. | Mimar + sağlayıcı/tüketici sahipleri. | Mimari testler ve gerçek sağlayıcı entegrasyonu. | ASG ICourseSectionQuery; PLAN'ın sahte ADV sağlayıcı sınırı [K2], [K4], [K5]. | Aynı süreç/DB fiziksel modül izolasyonu değildir. | Gerçek ADV/aktarım bağımlılıkları açık; sahteyle test üretim entegrasyonu sayılmaz. |
| D06 | Rol/yetenek matrisi, gerçek oturum. | AUTH/CRS ve ilgili modül sahibi. | Pozitif izin + anonim/başkası/yanlış rol reddi; veri değişmezliği. | course.content.view, T-FILE-01/04/05, CourseFilePolicy [K7], [K12], [K13]. | 404/403/303 farklılığı içerik ve veriyle birlikte yorumlanır. | Tam Moodle yetenek kümesi doğrulandı denmez. |
| D07 | Açık transaction sınırı, arıza planı. | ASG/FILE + veri sorumlusu. | DB önce/sonra, geçici/kalıcı depo, hash, rollback ve retry. | ASG dosya bağlama; T-FILE-16; disk silme hata yolu [K5], [K6], [K8], [K14]. | Beş saniyede kalıntı görmemek her arızayı kapsamaz. | Ölçülen yol kanıtlı; belirsiz commit/tüm çökme durumları açık. |
| D08 | Kaynak filedir, şema/kimlik eşlemesi, boş test hedefi. | Aktarım altyapısı ve ASG/GRD/FILE aktarım sahipleri. | Kaynak bayt–eski anahtar–yeniden SHA-256–hedef ilişkisi; sayı/boyut/hash mutabakatı. | WBS-4 §0 kararı ve FILE indirme hash'i [K4], [K7]. | İndirme hash testi gerçek aktarımın kanıtı değildir. | Karar mevcut; gerçek aktarım/mutabakat BEKLİYOR. |
| D09 | Tüm yazıcı/bakım yolları envanteri. | FILE sahibi + eşzamanlılık inceleyicisi. | Ayrı süreç/bağlantı; iki sıra × başarı/hata/iptal, son bayt/DB kontrolü. | #74 SoftDeleteAsync; FileCrossProcessTests, FileDeleteBlobLockTests [K6], [K14], [K15]. | SemaphoreSlim çok süreç güvenliği kanıtı değildir. | Teknik kullanım var; açık ekip kabulü ayrı kayıttır. |
| D10 | PostgreSQL ortak içerik anahtarı; tüm yazıcılar aynı protokolde; finally unlock. | FILE sahibi + DB uzmanı + görev kabul sahibi. | Kilit bekleşimi, iptal/hata ve commit sonrası disk kontrolü. | DraftUploadService, FileService, FileMaintenanceService [K6], [K14], [K15]. | Taslak FOR UPDATE blob kilidi değildir; farklı DB semantiği yeniden doğrulanır. | #74 merge teknik benimsenme; Aslı Ceren ve İrem kabul etti. [Karar kaydı](asg-file-wbs3/WBS3-FINAL-FOLLOWUP.md#file-kilit-kararı). |
| D11 | İzole DB/depo; sentetik hesap; doğru debug/AV/limit. | Bağımsız karşılaştırma ve ortam sorumluları. | HTTP/kullanıcı çıktısı, DB/depo önce/sonra; Aynı/Düzeldi/Fark/Bekliyor. | 16 karşılaştırma ve ayrı 205 geliştirme testi [K7], [K8]. | CLI/File API tam tarayıcı form kabulü değildir. | Yöntem uygulanmış; T-FILE-02/12 kararı açık. |
| D12 | Sabit imaj/fixture/kota; setup dışarıda; içerik kontrolü. | Performans ve ortam sorumluları. | Tekrarlar, ham özet/kaynaklar, üretici kapasitesi; sansürlü seriyi koru, gerektiğinde AB/BA. | WBS-6 K8 HTML 8/8, browser %2,49 ve K10 olumsuzluğu; FILE 50 oturum [K9], [K10], [K11]. | Aynı host, sabit sıra, küçük veri ve farklı iş yükü nedenselliği sınırlar. | `9b99f11` ölçümü mevcut; güncel sürüm kabulü AÇIK. |
| D13 | Bağlam/model/değişiklik/test kaydı, bağımsız reviewer. | Geliştirici + insan reviewer + karar sahibi. | WBS-2 §4.3 alanları, review/karar ve doğrulanabilir süre kaynağı. | 5:19:16 işlem toplamı aktif efor değil; açık PR'larda insan review yok [K2], [K6], [K16]. | Takvim/token/araç süresi aktif efora veya kapsam dağılımına çevrilmez. | Bu bölüm de insan incelemesi bekler; aktif efor ölçülmedi. |

### 4.2 Kontrol listeleri

Bu listeler uygulanabilir **geçiş kriterleridir**, proje genelinde tamamlandı işaretleri değildir. Her kullanımda madde kimliği, gerçek sonuç, tarih/revizyon, kanıt ve kontrol eden kişi kaydedilir. Kanıt yoksa Bekliyor; başarısızlık varsa Fark/açık sorun yazılır. İstisna ancak gerekçe ve karar sahibiyle kapatılır. Aşağıdaki alanlar WBS-2 §6 aşamalarına bağlanır; Seray/Sinem'in adım adlarını veya İrem'in şablonlarını yeniden üretmez.

**Mevcut sistem analizi**

| Madde | Geçiş kriteri | Beklenen kanıt | Sorumlu rol / proje örneği |
| --- | --- | --- | --- |
| A01 Kaynak/şema | Kapsamdaki her özellik için eski dosya/fonksiyon ve tablo/anahtar revizyonla eşlenmiş. | Sabit kaynak bağlantısı, şema ve veri sözlüğü. | Analist + veri sorumlusu; ASG dönüşüm eşlemesi [K1], [K5]. |
| A02 Sınıf/kapsam | Her gereksinimde kimlik, K/D/Y, M/S/C ve kapsam dışı gerekçesi var. | WBS-1 ve izlenebilirlik satırı. | Gereksinim sahibi; FILE-BUG ve ASG dışlamaları [K1], [K4]. |
| A03 Roller | Her korunan işlemde kaynak bağlamı, izinli ve reddedilen roller belirli. | Rol/yetenek matrisi ve pozitif/negatif test. | AUTH/CRS + modül sahibi [K12], [K13]. |
| A04 Hata/sınırlar | D olarak işaretlenen her hata için tekrarlanabilir eski gözlem veya açık kaynak-inceleme sınırı var. | Girdi, beklenen/gerçek sonuç, ayar ve revizyon. | Analist/testçi; T-FILE-08/10 [K8]. |
| A05 Bağımlılık | Her tüketicinin arayüzü, sağlayıcısı, hazır/sahte/açık durumu listeli. | Sözleşme ve bağımlılık kaydı. | Mimar + sağlayıcı sahipleri; PLAN/ADV, aktarım [K2], [K4]. |

**Hedef mimari ve geliştirme**

| Madde | Geçiş kriteri | Beklenen kanıt | Sorumlu rol / proje örneği |
| --- | --- | --- | --- |
| G01 İzlenebilirlik | Her kapsam gereksinimi mimari karar, kod ve testle bağlı; eksik halka açık. | Matris, kod/test kimliği ve PR. | Modül sahibi [K3], [K5]. |
| G02 Sözleşme | İmza, null/hata/yetki ve transaction beklentileri sağlayıcı/tüketicide uyumlu. | Sözleşme kontrolü, gerçek sağlayıcı entegrasyonu. | Arayüz sahipleri; sahte test ayrıca etiketlenir [K2], [K4]. |
| G03 İnsan/YZ | YZ bağlamı ve değişiklikler kaydedilmiş; bağımsız insan incelemesi/eksikliği açık. | WBS-2 §4.3 kaydı ve gerçek review. | Geliştirici + reviewer; CI insan onayı sayılmaz [K2], [K16]. |
| G04 Yetki/bütünlük | İzinli kontrol çalışır; yetkisiz işlem veri/içerik sızdırmaz veya değiştirmez. | HTTP ve DB önce/sonra; gerçek oturum. | Güvenlik/modül sahibi [K7], [K12]. |
| G05 Transaction/yarış | Yazıcı listesi, kilit sırası/ömrü ve fiziksel sınırlar belirli; iki sıra/hata/iptal denenmiş. | Ayrı süreç/bağlantı, rollback/retry ve disk kanıtı. | FILE/DB sahibi; #59/#74 [K6], [K14], [K15]. |
| G06 Hata/sınır testi | Normal/sınır/hatalı/ret girdileri ayrı; test sınıfı, koşu revizyonu, geçen/kalan/atlanan sayıları var. | Birim/entegrasyon TRX ve hata kaydı; çalıştırılmayan açık. | Geliştirici/testçi; kaynak testi koşu sayılmaz [K6], [K8]. |

**Veri aktarımı — tamamı gerçek aktarımda doğrulanacak, bugün başarılı sayılmıyor**

| Madde | Geçiş kriteri | Kapanışta gerekli kanıt | Sorumlu rol |
| --- | --- | --- | --- |
| V01 Araç/şema | IMigrationStep ve bağımlılık sırası uygulanmış; her alan için kaynak/hedef/dönüşüm/null kuralı var. | Araç commit'i, sözleşme ve kaynak–hedef eşleme tablosu. | Seray altyapısı + her modül aktarım sahibi [K4]. |
| V02 Kimlik/ilişki | Boş, seed kapalı hedefte kimlik kararı uygulanmış; yetim kullanıcı/ders/ödev/teslim/not/dosya ilişkisi yok. | ID eşleme/koruma raporu, FK/ilişki sorguları ve sıfır açıklanamayan yetim. | Veri sorumlusu; ASG/GRD/FILE kısmı Aslı Ceren [K4]. |
| V03 Parola | Kaynaktaki her hesap/özet biçimi sınıflandırılmış; desteklenmeyen auth eklentileri ayrılmış. | Özetin kendisini paylaşmadan biçim sayımları, ilk giriş/rehash ve ret testleri. | AUTH + kullanıcı aktarım sahibi; tek `$6$` gözlemi evrensel kabul değil [K17]. |
| V04 Dosya | Her kaynak baytı okunmuş; eski SHA-1 ve hedef SHA-256 kaydı dosyayla ilişkilendirilmiş. | Dosya bazında boyut/hash manifesti; sıfır açıklanamayan eksik/değişen içerik. | FILE aktarım sahibi [K4]. |
| V05 Mutabakat | Tablo/iş nesnesi sayıları, özetler ve referanslar beklenen sadeleştirmelerle açıklanıyor. | Aktarım öncesi/sonrası sayı ve hash raporu; istisnalar onaylı. | Ortak aktarım ve modül sahipleri. |
| V06 Tekrar | Aynı girdide tekrar çalıştırma çoğaltmıyor; kesintiden devam tutarlı. | İki koşu ve kesinti/devam raporu, değişmeyen iş anahtarları. | Aktarım aracı sahibi + testçi. |
| V07 Bilgi kaybı | Taşınmayan/farklı taşınan her alan ve davranış gerekçeli, sahibi/onayı belirli. | Kayıp bilgi/istisna listesi; ör. tek kayıt yöntemi ve modifierid anlam farkı. | Veri/gereksinim sahipleri [K4]. |
| V08 Geri dönüş/geçiş | Yedek gerçekten geri yüklenmiş; kesme ölçütü, geri dönüş sahibi ve kabul kapısı test edilmiş. | İzole geri yükleme provası, eski–yeni iş akışı kabulü ve ekip imzası. | Geçiş sorumlusu + modül sahipleri; Sinem'in geçiş planıyla uyumlu. |

05.12.2026 taramasında yayımlanmış C# dallarında IMigrationStep uygulaması bulunmadı; WBS-4 §4–5 uygulama/rapor alanları iskelettir [K4]. V01–V08 kapanmış değildir. Altyapı sonradan gelirse önce sözleşme/kimlik etkisi incelenir; bu WBS-7 bölümü aktarım uygulamasına geçiş yetkisi vermez.

**Karşılaştırmalı doğrulama**

| Madde | Geçiş kriteri | Beklenen kanıt | Sorumlu rol / proje örneği |
| --- | --- | --- | --- |
| T01 Eşdeğerlik | İki tarafta girdi, rol, veri, limit/debug/AV ve ölçüm katmanı belirtilmiş; dosya fixture sayısı/içeriği doğrulanmış. Sağlık ucunun açılması tek başına fixture kabulü değil. | Ortam/imaj/fixture ve ön koşul kaydı. | Bağımsız testçi + ortam sahibi [K7], [K8]. |
| T02 Senaryo kapsamı | Normal, sınır, hatalı ve yetkisiz yollar kimliklerle eşlenmiş. | Senaryo listesi; eksik ön koşul Bekliyor. | Testçi; T-FILE-01–16 [K8]. |
| T03 Sonuç/yan etki | HTTP/kullanıcı sonucu ile gerekli DB ve fiziksel depo önce/sonrası birlikte kayıtlı. | Ret sonrası değişmezlik; silme/temizlik/kalıntı listesi. | Testçi; kota, AV ve kesinti [K8]. |
| T04 İçerik | İndirilen doğru dosyanın boyutu ve bayt SHA-256'sı doğrulanmış; referanslar açıklanıyor. | Hash/byte sayısı ve yetkili kontrol. | FILE testçisi; T-FILE-03/07/15 [K8], [K9]. |
| T05 Karar | Aynı/Düzeldi/Fark/Bekliyor gözlemden yeniden hesaplanıyor; farklar onaysız kapanmıyor. | Ortak kayit.json/tablo.md, karar fonksiyonu, açık karar sahibi. | Testçi + gereksinim sahibi; T-FILE-02/12 [K7], [K8]. |
| T06 Kanıt türü | Tarihsel, yeni koşu, kaynak testi ve geliştirme testleri ayrı; aynı sonuç iki paydada sayılmıyor. | Tarih/revizyon ve açık kapsam; yeniden üretim komutu. | Test/rapor sahibi; 16 karşılaştırma ≠ 205 geliştirme testi [K8]. |

**Kalite ve performans**

| Madde | Geçiş kriteri | Beklenen kanıt | Sorumlu rol / proje örneği |
| --- | --- | --- | --- |
| Q01 Revizyon | Uygulama commit'i, imaj kimliği, veri ve kaynak kotaları kaydedilmiş. | Manifest; farklı sürümlerin sonuçları ayrı. | Performans/ortam sahibi; `9b99f11` ve `558a2ff` ayrımı [K9], [K10]. |
| Q02 Oturum/üretici | Bağımsız oturum sayısı doğrulanmış; hesap sayısı ayrıca yazılmış; üretici kapasitesi ölçülmüş. | Oturum değerleri paylaşılmadan adet kanıtı; CPU/RAM örnekleri. | Performans sahibi; tek hesap/50 ayrı oturum [K9]. |
| Q03 Metrikler | p95, hata, throughput, CPU/RAM aynı pencere ve bileşen tanımıyla hesaplanmış. | Ham özet, tekrarlar ve hesap betiği; ısınma/setup ayrı. | Performans sahibi; ortalama/tepe ve örnekleme sınırı [K9], [K11]. |
| Q04 Kullanıcı işi | HTML yanıtı, görünür içerik ve dosya/API süresi ayrı; beklenen içerik doğrulanmış. | HTML ve browser ayrı tablolar; doğru hedef/rol/puan kontrolü. | Performans + arayüz sahibi [K10]. |
| Q05 Olumsuz sonuç | Timeout, sansür ve başarısız eşikler kaybolmuyor; genel ortalama başarısız senaryoyu örtmüyor. | Browser katalog %2,49 ve K10 olumsuzlukları; geçersiz araç koşusu gerekçeli arşiv. | Performans/rapor sahibi [K10], [K11]. |
| Q06 Yorum | Bulgular mimari kararla ilişkili; profiling yoksa nedensellik iddiası yok. | WBS-2 bağlantısı, kapsam daralması/aynı host/sıra ve tekrar planı. | Mimar + performans sahibi; güncel sürüm kabulü açık [K2], [K10]. |

**Teslim ve sürdürülebilirlik**

| Madde | Geçiş kriteri | Beklenen kanıt | Sorumlu rol / proje örneği |
| --- | --- | --- | --- |
| S01 İzlenebilirlik/dönüşüm | Gereksinim–eski kaynak–yeni kod–test–sonuç bağlantıları var; açık PR main sayılmıyor. | Matris ve özellik bazlı dönüşüm kaydı. | Modül sahibi; ASG #60 [K3], [K5]. |
| S02 Yeniden üretim | Girdi, ön koşul, araç sürümü, izolasyon, komut ve sınırlılık yazılmış. | README ve temiz izole tekrarda doğrulama; özel veri paylaşılmaz. | Test/ortam sahibi [K7], [K10]. |
| S03 Kanıt/gizlilik | Manifest hash'leri eşleşiyor; sır/oturum/kişisel veri taranmış; gerekli ham kanıt korunmuş. | Redakte çıktılar ve bütünlük raporu; özel yedek yolu, gerçek sır içermez. | Teslim sahibi + reviewer [K8], [K11]. |
| S04 Belge/CI/insan | Yerel yollar/bağlantılar ve diff temiz; gerçek CI sonucu ve review durumu ayrı. | Link/diff denetimi, CI URL'si ve insan review; bekleyen CI başarılı yazılmaz. | PR sahibi + reviewer [P59], [P60], [P90], [P94]. |
| S05 Efor | Aktif eforun tanımı/kaynağı doğrulanabilir; yoksa ölçülmedi, sıfır değil. | WBS-2 §4.3 kaydı; işlem süresi ayrıca etiketli. | Her geliştirici + rapor sahibi [K16]. |
| S06 Açık kararlar | Her fark/bağımlılıkta sahip, kapanış kanıtı ve kabul/erteleme gerekçesi var. | T-FILE-02/12 kararı, kapanan kilit kararı, V01–V08 açık listesi. | Gereksinim/ekip karar sahipleri; teknik test insan onayı değildir. |

### 4.3 Aktarılabilirlik

Bu sınıflandırma kanıta dayalı bir yöntem önerisidir; başka eski sistemlerde denenmiş başarı oranı veya otomatik dönüşüm garantisi değildir. “Doğrudan” süreç ilkesinin taşınmasını ifade eder, proje değerlerinin/teknoloji seçiminin kopyalanmasını değil.

**A — Doğrudan aktarılabilecek genel yöntemler**

| Unsur / düzey | Gerekli uyarlama | Ön koşul | Risk | Ek doğrulama | Gerçek proje örneği |
| --- | --- | --- | --- | --- | --- |
| Gereksinim izlenebilirliği / A | Yeni alanın kimlik ve öncelik sözlüğü. | Analiz sahibi, sürüm kontrolü. | Eksik satırın tamamlandı sanılması. | Her kapsam kimliğinin kaynak/kod/test bağı; eksiklerin açık listesi. | WBS-1 ve matris [K1], [K3]. |
| Özellik bazlı dönüşüm / A | Alan diline göre özellik adları. | Sabit eski/yeni kaynaklar. | Kaynak yorumu gerçek koşu sanılabilir. | Eskide/Yolu/Yenide/Kanıt zinciri ve kanıt türü. | Açık ASG kaydı ve mevcut şablon; şablon yeniden üretilmez [K5], [K18]. |
| İzole karşılaştırma / A | Yeni sistemin fixture/çalıştırma adaptörü. | Ayrı DB/depo, sentetik veri. | Paylaşılan veriye yazma veya eşdeğer olmayan başlangıç. | Pozitif kontrol, önce/sonra ve geri alma/izolasyon denetimi. | FILE laboratuvarı [K7], [K8]. |
| Açık kabul ve fark kaydı / A | Alanın başarı/hata ölçütleri. | Gereksinim/karar sahibi. | HTTP eşitliği veya tek toplamla yanlış kabul. | Aynı/Düzeldi/Fark/Bekliyor ve karar gerekçesi. | T-FILE-02/12 açık farkları [K8]. |
| Revizyonla etiketli ölçüm / A | Yeni araç/imaj/veri manifesti. | Tekrarlanabilir build ve korunmuş ham kayıt. | Eski sonucu yeni sürüme atfetme. | Commit–imaj–koşu bağı, ayrı kampanya çıktısı. | WBS-6 `9b99f11`, FILE `558a2ff` [K9], [K10]. |
| İnsan denetimi / A | Bağımsız reviewer ve karar akışı. | Yetkili insan/alan uzmanı. | CI veya YZ öz denetiminin insan onayı sayılması. | Gerçek review ve karar kaydı. | Dört açık PR'da review eksikliği; efor ayrımı [K16]. |
| Kanıt bütünlüğü / A | Saklama, redaksiyon ve erişim politikası. | Hash manifesti ve güvenli özel alan. | Sır sızıntısı veya silinen başarısız koşular. | Hash yeniden hesabı, gizlilik ve kayıp dosya kontrolü. | FILE manifesti ve WBS-6 ham veri/redaksiyon denetimi [K8], [K11]. |

**B — Hedef sisteme uyarlanarak aktarılabilecek yöntemler**

| Unsur / düzey | Gerekli uyarlama | Ön koşul | Risk | Ek doğrulama | Gerçek proje örneği |
| --- | --- | --- | --- | --- | --- |
| Modüler sınırlar / B | Alan modülleri, arayüzler, dağıtım modeli. | Bağımlılık ve transaction haritası. | Yanlış servis ayrımı veya aynı DB'de gizli bağımlılık. | Mimari test ve gerçek sağlayıcı entegrasyonu. | ASG/CRS arayüzleri, PLAN/ADV sınırı [K2], [K4], [K5]. |
| Transaction + telafi / B | DB/depo/mesajlaşma arıza modeli. | Açık commit ve fiziksel sınır. | Çift yazma, sahipsiz dosya, belirsiz commit. | Kesinti/rollback/retry ve fiziksel tarama; gerekli ek crash testleri. | FILE T-FILE-16'nın sınırlı gözlemi [K8], [K14]. |
| İçerik adresleme / B | Hash algoritması, anahtar eşlemesi, dedup ve kota kuralları. | Kaynak baytlara erişim ve veri sözleşmesi. | Algoritma farkını içerik farkı sanma; referans kaybı. | Bayt/hash/sayı/ilişki mutabakatı. | SHA-1→SHA-256 kararı, gerçek aktarım açık [K4]. |
| Yük/kalite değerlendirme / B | Gerçek kullanıcı işi, eşikler, araç, veri ve üretici kapasitesi. | Temsil gücü olan veri ve eşdeğer ortam. | Üretici darboğazı veya HTML kabuğuyla yanıltıcı hızlanma. | İçerik-hazır ölçüm, ayrı metrikler ve kalibre tekrarlar. | WBS-6 olumsuz browser/K10 sonuçları; FILE oturum ayrımı [K9], [K10]. |

**C — Sistem/teknolojiye özgü, yeniden doğrulanacak unsurlar**

| Unsur / düzey | Gerekli uyarlama | Ön koşul | Risk | Ek doğrulama | Gerçek proje örneği |
| --- | --- | --- | --- | --- | --- |
| Moodle context/filearea / C | Hedef nesne sahipliği, dosya alanı ve erişim bağı. | Kaynak bağlam şeması ve hedef politikalar. | Yanlış nesne/başka kullanıcı erişimi. | İzinli/anonim/başkası/yanlış rol matrisi. | T-FILE-01/04/05, CourseFilePolicy [K8], [K13]. |
| Taslak/cron/trash / C | Zaman, son etkinlik, retention ve kalıcılaştırma semantiği. | Gerçek zaman ve cron davranışı. | Aktif taslağın silinmesi veya beklenmeyen kalıntı. | Genç/eski/aktif taslak, son referans ve süre öncesi/sonrası. | T-FILE-02/07/08 [K8]. |
| Rol/yetenek sistemi / C | Alan rolü ile kaynak yeteneği eşlemesi. | İş sahibi onayı ve aktif kayıt tanımı. | Fazla yetki veya geçerli kullanıcının reddi. | Pozitif/negatif kaynak yetki testleri. | course.content.view ve yönetim/okuma ayrımı [K12], [K13]. |
| Parola/auth biçimleri / C | Algoritma, doğrulama eklentileri ve ilk giriş politikası. | Gerçek kaynak biçim envanteri. | Desteklenmeyen hesap veya yanlış rehash. | Biçim başına kontrollü giriş/ret/rehash; sırlar rapora alınmaz. | `$6$` tanıyan hasher; tüm kurulumlara genellenmez [K17]. |
| SHA-1 filedir düzeni / C | Fiziksel yol, çöp alanı, referans ve dizin sözleşmesi. | Kaynak dataroot kopyası ve erişim. | Hash'i yeniden üretmeden eski dosya yolunu hedefe kopyalama. | Eski yolu baytla eşleştir; hedef SHA-256 ve referansları doğrula. | WBS-4 dosya kararı; gerçek import bekliyor [K4]. |
| Eklenti kapsamı / C | Kuruluma özgü auth/submission/grade eklentileri. | Kullanılan eklentilerin envanteri. | Çekirdek örneğini bütün kurulum sanma. | Eklenti başına kapsam/kural/test veya gerekçeli dışlama. | ASG çoklu deneme/grup ve auth eklenti sınırları [K5], [K12]. |
| PostgreSQL advisory/FOR UPDATE / C | Hedef DB izolasyon, kilit anahtarı, transaction/session ve bağlantı ömrü. | DB uzmanı ve bütün yazıcıların ortak protokolü. | Deadlock, erken bırakma veya commit sonrası disk yarışı. | Ayrı süreç/bağlantı, hata/iptal ve kilit sırası testleri. | Yükleme transaction, temizlik session+satır, silme transaction kilidi [K6], [K14], [K15]. |

**Açık bağımlılıklar ve kapanış kanıtı**

| Açık madde | Bugünkü durum | Kapanışta gereken kanıt | Sahip / geçiş etkisi |
| --- | --- | --- | --- |
| Gerçek aktarım aracı | IMigrationStep/kullanıcı-ders-kayıt import uygulaması yayımlanmış kodda bulunmadı. | Arayüz ve araç commit'i, bağımlılık sırası, gerçek test koşusu. | Seray; V01 kapanmadan bütünleşik import kabulü yok. |
| Kimlik/ilişki mutabakatı | Karar var, gerçek aktarım raporu yok. | Korunan/eşlenen ID listesi ve ilişki sorguları. | Seray + modül aktarım sahipleri; V02. |
| Dosya sayısı/hash mutabakatı | HTTP indirme kanıtı var; gerçek import kanıtı yok. | Dosya bazlı kaynak/yeniden hash/hedef manifesti ve sayım. | Aslı Ceren, ortak araç sonrası; V04/V05. |
| Tekrar çalıştırma | Tasarlanacak/doğrulanacak. | İkinci koşu, kesinti/devam ve çoğalmama kanıtı. | Araç/modül sahipleri; V06. |
| Bilgi kaybı | Bazı sadeleştirme kararları belgeli; gerçek kayıp raporu yok. | Alan/nesne bazlı kayıp ve istisna raporu, iş sahibi kabulü. | Veri/gereksinim sahipleri; V07. |
| Geri dönüş | Başarılı gerçek geçiş/geri yükleme iddiası yok. | Yedekten izole geri yükleme ve tutarlılık provası. | Geçiş sorumlusu; V08. |
| Geçiş kabulü | Seray/Sinem adım eşlemesi ve gerçek geçiş sonucu açık. | Ortak süreç/kapı eşlemesi, import ve uçtan uca kabul/onay. | Seray/Sinem + ekip; bu bölüm onların geçiş planını yazmaz. |
| Yükleme kilidi kabulü | ASG ve FILE yükleme protokolünü Aslı Ceren ve İrem kabul etti. Yüklemede `pg_advisory_xact_lock` yeterli, ek `FOR UPDATE` gerekmiyor. | [Karar kaydı](asg-file-wbs3/WBS3-FINAL-FOLLOWUP.md#file-kilit-kararı). T-FILE-02/12 davranış kararı WBS-5 §6’da ayrı kayıtlıdır. | Kilit kararı Aslı Ceren ve İrem ile sınırlıdır. |
| Güncel performans | Main1209694 üzerinde ayrı5 VU doğrulaması/K10 profili var; genel kabul açık. | 50 VU için yeterli üretici ve K10 DB RAM kabulü; tarihsel başarısızlıklar korunur. | Aslı Ceren; [gerçek takip raporu](WBS-6-performans-takip-asli-ceren.md), [PR #120](https://github.com/fzzehra/moodle-modernization/pull/120). |

**YZ kullanım kaydı — bu bölüm:** Araç/model Codex, gpt-6.1-sol. Adımlar: güncel kod/PR/belge okuma, karar ve kontrol listesi taslağı, kanıt türü/sınırı denetimi, aktarılabilirlik sınıflandırması ve belge kontrolü. Bağlam: WBS-1/2/3/4–7, açık #59/#60/#90/#94 sabit kaynakları, FILE kilit ve parola kodu, izlenebilirlik/YZ kayıtları. İnsan kararı: kullanıcı yalnız §4 uygulamasını onayladı; diğer sahiplerin işleri ve WBS-4/arayüz kapsamı alınmadı. İnsan incelemesi: bu taslak incelemeye sunulacak, bağımsız kabul yapılmış sayılmadı. Aktif YZ/insan eforu ölçülmedi; araç/işlem/test süreleri efora çevrilmedi. Bu belge turunda ürün testi/yük ölçümü yeniden yapılmaz; önceki sonuçlar yalnız kendi revizyonlarıyla kullanılır. Kontrol yöntemi: §4 dışı içerik eşitliği, kaynak dosyası/commit ve bağlantı kontrolü, sayısal iddia–JSON eşlemesi, `git diff --check`.

**Çalışma sırasındaki güncelleme:** #95 ile Seray'ın WBS-3 altyapı efor satırı main'e alındı; belge tabanı `a07209a` olarak güncellendi. Bu kayıt Seray'ın oturum alt sınırıdır; Aslı Ceren'in aktif eforuna veya tamamlanmış veri aktarımına dönüştürülmez. Bu #95 güncellemesi aktarım veya süreç uygulaması değildir.

**Teslim öncesi #96 etkisi:** Main `dff5292` ile gelen [SeedScannerWait](../src/Moodle.Infrastructure/Files/SeedScannerWait.cs), tarayıcı hazır olmadığında örnek dosya yüklemesini sınırlı süre tekrarlar; süre dolunca dosyaları uyarıyla atlayıp uygulamayı açabilir. Bu, gerçek import aracı değildir. Karşılaştırma ve güncel performans kampanyasında AV hazırlığı ile beklenen dosya sayısı/içeriği ayrıca doğrulanmalıdır (T01, Q01). Eski `558a2ff`/`9b99f11` sonuçları bu yeni sürüme atfedilmez. [PR #96](https://github.com/fzzehra/moodle-modernization/pull/96) dışında bu teslimde ürün kodu/testi değiştirilmedi veya yeniden çalıştırılmadı.

**Son süreç entegrasyonu:** [PR #98](https://github.com/fzzehra/moodle-modernization/pull/98) ile main'e gelen Seray §1 metni değiştirilmeden korundu; §4 terminolojisi bu dört adıma uyarlandı. Sinem §2 ve İrem §3 hâlâ iskelet; onların işi tamamlanmış gösterilmez. Bu teslimin tabanı `122643f`; yalnız §4 farkı sunulur.

**Kanıt dizini:** Main'deki göreli kaynaklar bu bölümün `122643f` inceleme tabanına aittir. Açık PR dosyaları aşağıda sabit commit ile bağlanır; çalışma tabanına birleştirilmemiştir. PR durumları değişebileceğinden teslim anında yeniden kontrol edilir.

[K1]: WBS-1-analiz.md
[K2]: WBS-2-tasarim.md
[K3]: izlenebilirlik.md
[K4]: WBS-4-yeni-islevler-aktarim.md
[K5]: https://github.com/fzzehra/moodle-modernization/blob/199b871f5da0701fe7d96ff77dc7c544927f3047/docs/donusum/ASG.md
[K6]: https://github.com/fzzehra/moodle-modernization/blob/768ed440d82606627788fb07cbaa16c5451ead36/docs/asg-file-wbs3/WBS3-FINAL-FOLLOWUP.md
[K7]: https://github.com/fzzehra/moodle-modernization/blob/face188bf6f823de4b1aea24231352ead4a5f79d/docs/WBS-5-karsilastirmali-test.md
[K8]: https://github.com/fzzehra/moodle-modernization/tree/face188bf6f823de4b1aea24231352ead4a5f79d/ortam/testler/karsilastirma/evidence
[K9]: https://github.com/fzzehra/moodle-modernization/blob/face188bf6f823de4b1aea24231352ead4a5f79d/ortam/testler/karsilastirma/evidence/t-file-15/comparison.json
[K10]: https://github.com/fzzehra/moodle-modernization/blob/fb5cec940723fca2b5cb056ca518ed567c5f3a06/docs/WBS-6-performans-asli-ceren.md
[K11]: https://github.com/fzzehra/moodle-modernization/blob/fb5cec940723fca2b5cb056ca518ed567c5f3a06/ortam/testler/wbs6/evidence/verification.json
[K12]: ../src/Moodle.Application/Auth/CapabilityRules.cs
[K13]: ../src/Moodle.Infrastructure/Files/CourseFilePolicy.cs
[K14]: ../src/Moodle.Infrastructure/Files/FileMaintenanceService.cs
[K15]: ../src/Moodle.Infrastructure/Files/FileService.cs
[K16]: asg-wbs3/YZ-SURE-DEGERLENDIRMESI.md
[K17]: ../src/Moodle.Infrastructure/Auth/MoodleLegacyPasswordHasher.cs
[K18]: donusum/_sablon.md
[P59]: https://github.com/fzzehra/moodle-modernization/pull/59
[P60]: https://github.com/fzzehra/moodle-modernization/pull/60
[P90]: https://github.com/fzzehra/moodle-modernization/pull/90
[P94]: https://github.com/fzzehra/moodle-modernization/pull/94


**06.12 YZ güncellik kaydı:** Codex ile yeni main ve yalnız Ceren §4 süreç bağlantıları incelendi; eski kanıt sayıları korundu, iki güncellik paragrafı güncellendi. Diğer ekip bölümlerinin aynılığı, yerel bağlantılar ve diff kontrol edildi. Yeni test/gerçek import veya V kabulü yapılmadı. İnsan incelemesi bekliyor; insan/YZ aktif eforu ölçülmedi.

### 4.6 ASG/GRD/FILE gerçek adaptör kanıtı — 06.12.2026

[Ortak altyapı adaptörü](../ortam/testler/asg-grd/aktarim-gercek/README.md):55 entegrasyon ve8 runner birim geçti.19 özgün fixture'ın10'u destekli import/tekrar/devam,9'u yazılmadan engel yolunda doğrulandı. Gerçek store/ClamAV/EICAR, SHA-1/SHA-256, metadata/sayı mutabakatı ve iki gerçek süreç öldürme/devam kanıtı vardır. İlk fixture beklentileri değiştirilmedi.

Tam AUTH/CRS import ve bölüm sözleşmesi, kaynakta temsil edilemeyen alanlar ve D01–D13 kararları açık. V01 kısmi, V02–V08 bütün veri kümesi/gerçek geçiş için kapatılmadı; yerel rollback genel cutover kabulü değildir. Kullanıcı tekrar insan incelemesi beklenmemesini yetkilendirdi; teknik/veri kaybı engelleri bununla çözülmüş gösterilmedi. Aktif YZ/insan eforu ölçülmedi.

### 4.7 Birleşme ve performans takip durumu — 06.12.2026

#59,#60,#94,#109,#90,#97 ve performans takip [#120](https://github.com/fzzehra/moodle-modernization/pull/120), kendi PR kontrolleri başarılıyken normal yolla main'e birleşti. Ölçülen uygulama12096949a23b07edc14f6a33c6c7f69a28ad816c; rapor merge commit5484363 yeni uygulama ölçümü değildir. Orijinal160 ve iki80 paket korundu. Ayrı80 resmi5 VU koşunun HTML40 kapasite kapısı geçti; ilk browser28/40 koşuda throttle nedeniyle ayrı6 CPU40 eski/yeni tekrar yapıldı,40/40 kapasite ve929/929 ham kontrol geçti. K8 göreli/K9 dört hedefte geçti; K10 browser dört hedefte DB ortalama/tepe RAM nedeniyle geçmedi.6 CPU50 VU kalibrasyonu yeni dört hedefte kapasiteyi doğrulamadı; genel performans kabulü açık. K11/K12 başkasının kapsamıdır.

K10 gerçek GC/cgroup/PostgreSQL profili ayrı tamamlandı; seçili iş tabloları hashleri aynı, idle bağlantı50→1/DB cgroup yaklaşık130→30,54MiB. Tek neden/sızıntı yokluğu kanıtı değildir; sıfır olmayan exception sayaçları ve kaynak başarısızlıkları raporda korunur. Üretim/havuz ayarı değişmedi. Main1209694 Sonar kapısındaki %75,6 kapsam/güvenilirlik C ayrıca açık ekip kalite konusudur; PR/performans kabulüyle eşitlenmedi.

Draft #105 güncel main ile uzlaştırılırken tek gerçek çakışma izlenebilirliğe eklenen iki bağımsız EOF kaydıydı; iki tam blok birlikte korundu. Yerel55 entegrasyon+8 birim kanıtı uygulama/test commit8b1ce64'e aittir; belge/main uyumu bu eski koşu güncel sürümde yeni testmiş gibi gösterilmez. Üretim/test kaynak hashleri ayrıca doğrulanır. AUTH/CRS gerçek import/bölüm eşlemeleri ve D01–D13 kayıpsız temsil engelleri sürer; Draft105 hazır/merge sayılmaz. Aktif YZ/insan eforu ölçülmedi, ek insan incelemesi beklenmiyor. Diğer sahiplerin §1–3 ve §5+ alanları korunur. Son uzlaştırmada statik hazırlık793/793 ve239 yerel bağlantı kontrolü geçti; bunlar yeni import/ürün testi değildir.


### 4.8 Güncel gerçek aktarım kabul kontrolü — 06.12.2026

Seray #122/#127 gerçek adımları ve CLI ile62kaynak ID eşlemesi doğrulandı:16kullanıcı,4kategori,3ders,15bölüm,24kayıt;2sistem rolü. AUTH/CRS ilk koşu başarılı, tekrar0insert/update. Altyapı bekleme engeli kalktı. Yeni kaynakta78entegrasyon+8birim geçti;19gerçek öncül fixture, ortak CLI dry/import/tekrar ve iki gerçek süreç kesinti kanıtı vardır. Önceki55kanıtı ayrı korunur.

Özgün Moodle soğuk kopyasında499tablo hashleri dry/ilk/tekrar aynı; ASG adımı D09 nedeniyle her üçünde başarısız, modülün9hedef tablosu0satır.4new,10HTML teslim,7not sırası ve dolu eşlenmeyen alanlar/onaysız alan kapsamı var.6fiziksel dosya SHA1/size/SHA256 geçti,gerçek submission_files0; diğer alanlar teslim diye taşınmadı.9submitted/9eşleşen gerçek olay var. D01/D02/D07/D08/D10/D11 bu kaynakta oluşmadı; D03/D04/D09 ve ilgiliD13 gerçek engellerdir. Tam kaynak kabulü/cutover kapatılmadı; Draft105 insan incelemesi değil bu veri temsili nedeniyle açık.

[Gerçek kaynak ve test kanıtı](../ortam/testler/asg-grd/aktarim-gercek/README.md). Üretim/test source hashleri kayıtlı; aktif YZ/insan eforu ölçülmedi, hiçbir eski test yeni revizyonde çalışmış sayılmadı.


**06.12.2026 son görev denetimi:** [Güncel sahiplik/gerçek sonuç tablosu](asli-ceren-gorev-denetimi.md). Seray gerçek AUTH/CRS ve62 IDeşleme doğrulandı; altyapı engeli kalktı. #105'te78 entegrasyon+8 birim,gerçekCLI/19 fixture geçti; özgün Moodle499 tablo hashleri dry/ilk/tekrar aynı. Tam ASG aktarımı üçünde exit1 ve kendi9 tabloda0 satır;4new/10 HTML/dolu eşlenmeyen ayarlar/not sırası/alan kapsamı nedeniyle D03/D04/D09/ilgiliD13 kabulü açık. Kaynak değiştirilmedi veya kapsam onaysız daraltılmadı. K8/K9 son geçerli5 VU'da geçti;K10 DB RAM geçmedi,50 VU için yeterli üretici yok; aynı8 CPUhostta geçersiz yük tekrar edilmedi. Ölçüm revizyonu1209694 olarak korunur, yeni main'e atfedilmez. K11/K12 başkasının işi. Aktif YZ/insan eforu ölçülmedi, ek insan incelemesi beklenmiyor. Başka sahiplerin bölümleri korunur.


### Son kayıpsız uyumluluk tekrarı — 06.12.2026

[92 entegrasyon+8 birim ve gerçek tekrar](../ortam/testler/asg-grd/aktarim-gercek/COMPATIBLE-RETRY.md). Önceki10 HTML biçim etiketli teslimin tamamı düz literal metin; birebir metin+özgün biçim günlüğüyle D04 bu kaynakta çözüldü.7not kaleminin mevcut ID sırası kaynakla aynı; sıralama/şema değiştirilmedi. Pasif ayarlar yalnız açık eşdeğer değerler için arşivlenir; aktif/bilinmeyen değerler engellenir. Yeni14test dahil92+8 geçti,0fail/skip;19 özgün fixture/gerçek öncül/CLI/ClamAV/iki process-kill tekrarı korundu.

Yeni boş hedefte gerçek Moodle dry/ilk/tekrar exit1: `assign.sendstudentnotifications=1` mevcut ürün davranışında temsil edilmiyor.499 kaynak tablosu hashleri önceki ve yeni önce/sonra aynı; kendi9hedef tablosu0satır.4boşnew için kayıpsız temsil, aktif bildirim/diğer eşlenmeyen davranış ve stamps/resource/draft alanlarının kapsam/yetki kararı gerekir (D03/D09/D13). Genel rich text desteği eklenmedi; kanıtlar/yerel eski hedef korunur. Tam kaynak sayı/hash/FK/kesinti kabulü verilemedi; fixture başarısı bunun yerine geçirilmedi. #105 Draft. Yeterli bağımsız50VU üreticisi yok; K10 başarısızlıkları ve eski geçerli ölçümler korunur. Aktif YZ/insan eforu ölçülmedi; diğer sahiplerin bölümleri değişmedi.

### Güncel kalan engeller — 06.12.2026

[Son gerçek tekrar ve karar ayrımı](asli-ceren-kalan-engeller.md). Draft #105 ec204a8 kaynaklarında92 entegrasyon+8 birim geçti,0fail/skip.10HTML biçim etiketli teslim aslında literal düz metin; birebir metin ve özgün biçim günlüğüyle bu kaynakta D04 çözüldü.7not kaleminin mevcut ID sırası kaynak sırasıyla aynı; şema/sıra değişmedi. Pasif/eşdeğer ayarlar açık listeyle korunur; aktif/bilinmeyen değerler engellenir.

Yeni boş hedefte gerçek Moodle dry/ilk/tekrar exit1/`assign.sendstudentnotifications`;499kaynak tablo önceki/yeni önce-sonra aynı, kendi9hedef tablo0satır. Kalan ekip kararları D03 dört boşnew kaydın kayıpsız temsili, D09 aktif bildirim/diğer eşlenmeyen davranış, D13 stamps/resource/draft alan-kapsam-yetki eşlemesidir. Genel rich text desteği eklenmedi. Tam kaynak sayı/hash/FK/kesinti kabulü verilemedi; fixture başarısı yerine geçirilmedi. #105 Draft. Eski kanıt/yerel hedef korundu. Bağımsız kalibre50VU üreticisi yok; yeni geçersiz yük yok, K10 başarısızlığı korunur. Aktif YZ/insan eforu ölçülmedi. Önceki denetim kayıtları tarihseldir; güncel engel listesi bu kayıttır.


### 4.9 Onaylı arşiv ve gerçek kaynak kabulü — 08.12.2026

**26.12.2026 takip notu.** Aktarımdaki D09 ayarları arşivlendi. Yeni sistemin [ASG oluşturma ve teslim bildirimleri](donusum/ASG.md) geçmiş ödevler için tekrar üretilmez. [Parametrik Linux ölçümü](module-measure.md) kullanımında suite ve filtre kapsamı birlikte kaydedilir. [K2 ek deneyleri](../ortam/testler/karsilastirma/evidence/file-retention-reuse/README.md) eski WBS-5 sonuçlarını değiştirmez.

[WBS-4 §5 nihai sonuçları](WBS-4-yeni-islevler-aktarim.md#5-veri-aktarımı-2-aslı-ceren) ve [gerçek protokol/kanıt](../ortam/testler/asg-grd/aktarim-gercek/APPROVED-ARCHIVE.md). Önceki 06.12 açık karar/uygulama kayıtları tarihseldir. Kullanıcının ilettiği Zehra/Sinem yazılı onayıyla D03/D09/D13 uygulandı: 4 özgün new, 4 ödev bildirim ayarı(toplam 199 metadata/config), 6 dosya+3 dizin metadata, 5 benzersiz blob özel UTF-8 JSON+SHA256 arşivinde. Konum/0700-0600 erişim ve 6 dosyadaMoodleSHA1/SHA256/size doğrulandı; kişisel arşiv Git’te değildir.

Gerçek özgün Moodle 499 tablo hashleri eski/yeni önce-sonra aynı; canlı 4 ödev/10 teslim/5 kural/5 ödev notu/3 kategori/7 kalem/24 öğrenci notu=58 ürün satırı.58+4 new+9 dosya/dizin=71 kaynak satırı.7 kalemin 6’sı 0–100, 1’i 0–200 kaynak sınırıyla aynı; Sinem#149 backfill 4 mevcut ödev kalemini değiştirmedi, 0 oluşturdu, tekrar 0 insert/update. İki ayrı gerçek hedefte arşivblob sonrası/DB commit-map öncesi exit 137, devam/tekrar aynı hedef+arşiv, mükerrer 0. Geniş 159 entegrasyon+20 birim ve son 13 hedefli+20 birim ayrı hashlerle kayıtlı; örtüşür, toplanmaz. İlk iki başarısız dry denemesi korundu. İzole kaynak+onaylı arşiv kabulü sağlandı; üretim cutover veya arşivlenen davranışın aktifleştirilmesi değildir.

#142 T-FILE-02/12, Zehra’nın kullanıcı tarafından iletilen yazılı kesin kabulüyle bilinçli tasarım farkı olarak kabul edildi. K17 Ölçülmedi kayıtları kabul edildi; COCOMO değişmez. K8 tarayıcı 50 VU ölçülemedi/donanım sınırlılığı olarak kapatıldı; geçerli 5 VU verileri ve K10 DB RAM başarısızlığı korunur. Diğer ekip bölümleri değişmedi. Aktif YZ/insan eforu Ölçülmedi; CI/merge ayrı PR105 üzerinden izlenir.

## 5. Nihai proje raporu (Fatma Zehra)

Nihai rapor ayrı bir dosyada hazırlanır: [final-rapor.md](final-rapor.md). Rapor 11.12.2026'da tamamlandı.
