# Moodle 5.3.1'in Yapay Zekâ Destekli Modernizasyonu: Nihai Proje Raporu

> Sürüm: 26.12.2026. Ana metin Bölüm 1–7'dir; ekler ayrıdır. Eski sistem referansı Moodle 5.3.1, revizyon `cfe123f2`'dir; `public/...:satır` biçimindeki atıflar bu revizyona göredir. Rapor, süreç modelinin ([WBS-7](WBS-7-surec-modeli.md)) §5'inde atıf yapılan nihai proje raporudur.

## İçindekiler

1. [Özet, giriş, kapsam](#1-özet-giriş-kapsam)
2. [Eski sistem ve hedef mimari](#2-eski-sistem-ve-hedef-mimari)
3. [Modül modül dönüşüm](#3-modül-modül-dönüşüm)
4. [Yeni işlevler ve veri aktarımı](#4-yeni-işlevler-ve-veri-aktarımı)
5. [Karşılaştırmalı test ve kalite](#5-karşılaştırmalı-test-ve-kalite)
6. [YZ ile geliştirme süreci ve COCOMO karşılaştırması](#6-yz-ile-geliştirme-süreci-ve-cocomo-karşılaştırması)
7. [Sınırlılıklar, sonuç, öğrenilenler](#7-sınırlılıklar-sonuç-öğrenilenler)
- [Ekler](#ekler)

---

## 1. Özet, giriş, kapsam

### 1.1 Yönetici özeti

Bu projenin sorusu şudur: **Büyük ve olgun bir PHP uygulamasının seçilen modülleri, yapay zekâ (YZ) desteğiyle başka bir dilde ve mimaride, davranışı korunarak ve kalitesi ölçülerek yeniden yazılabilir mi?**

Beş kişilik ekip, Moodle 5.3.1'in kimlik ve yetki (AUTH), ders ve kayıt (CRS), ödev ve teslim (ASG), değerlendirme (GRD) ve dosya yönetimi (FILE) alt işlevlerini C# / .NET 10 üzerinde modüler bir monolit olarak yeniden yazdı. Moodle'da hazır karşılığı olmayan iki modül ekledi: danışman onaylı ders kaydı (ADV) ve otomatik eğitim planı (PLAN). Moodle verisini yeni sisteme taşıyan bir aktarım aracı geliştirdi. 24–26.12.2026'da bunlara ortak bir bildirim bileşeni (NTF) eklendi (§3.6). Kodun tamamı YZ ile üretildi; insan katkısı bağlam verme, karar alma, inceleme ve düzeltmedir.

Kısa cevap: **Evet, seçilen kapsamda yapılabildi; ancak her kalite hedefi tutmadı.** Baştan belirlenen 18 ölçütün (K1–K18) sonucu:

| Sonuç | Sayı | Ölçütler |
| --- | --- | --- |
| Karşılandı | 11 | K3 hatalı girdi, K4 yetki, K5 test kapsamı, K6 statik güvenlik, K7 dinamik güvenlik, K9 yük altında hata, K11 kullanım kolaylığı, K12 erişilebilirlik, K14 standartlar, K15 kod büyüklüğü, K18 dağıtım |
| Karşılanmadı | 3 | K1 davranışın korunması (%87,8; eşik %100), K10 kaynak kullanımı (bellek), K13 sürdürülebilirlik (kod tekrarı %3,3; eşik %3) |
| Kısmi | 3 | K2 hata düzeltme (ölçülen iki senaryoda 2/2), K8 yanıt süresi (50 VU tarayıcı üreticisi kapasite sınırı), K17 efor karşılaştırması (eşiği yok) |
| Ölçülemedi | 1 | K16 toplam efor (yalnız kısmi gösterge) |

Öne çıkan sayılar:

- **Davranış:** İki sistemde de koşulan 41 "korunacak" senaryonun 36'sı aynı sonucu verdi. AUTH, ASG, CRS ve GRD'nin 24 senaryosunun tamamı aynıdır. Kalan beş fark FILE (2) ve ADV (3) modüllerindedir ve tasarım kararlarından gelir.
- **Güvenlik:** Statik analizde yüksek/kritik bulgu 0'dır (Moodle'ın aynı kapsamında 32).
- **Hız:** 50 eşzamanlı kullanıcıda HTML yanıtının p95 değeri 2.065–2.706 ms'den 8–71 ms'ye indi.
- **Kullanılabilirlik:** Altı katılımcılı testte yeni sistemin SUS puanı 75,0, Moodle'ın 57,0'dır; görevler %26 daha kısa sürede tamamlandı.
- **Efor:** Kod üretimi için kaydedilen YZ süresi, aynı kodun elle yazılmasının COCOMO tahmininin binde dördü düzeyindedir (0,0040). Bu oran analiz, inceleme ve belge eforunu içermez; ekibin toplam eforu yaklaşık 165 saattir.

### 1.2 Giriş: neden yeniden yazım?

Moodle yirmi yılı aşkın geçmişi olan, çok geniş işlevli bir öğrenme yönetim sistemidir. Bu genişlik modernizasyon için iki zorluk getirir. Birincisi, davranışın büyük kısmı belgelerde değil kodda yaşar: bir ödevin taslak mı gönderilmiş mi sayılacağı teslimin kendisine değil ödevin `submissiondrafts` ayarına bağlıdır; not defterindeki satırlar rol ayarlarına göre süzülür. İkincisi, yetki, dosya ve not altyapıları modüller arasında iç içedir.

Proje bu nedenle "kodu satır satır çevirmek" yerine "davranışı çıkarıp yeni mimaride yeniden kurmak" yolunu izledi. Her özellik için aynı dört soru soruldu ve raporun üçüncü bölümü bu düzendedir:

| Başlık | Soru |
| --- | --- |
| **Eskide** | Moodle'da nasıldı? Hangi PHP dosyası, hangi tablo, hangi davranış? |
| **Yolu** | Nasıl dönüştürdük? YZ'ye ne verdik, hangi kararı aldık, neyi düzelttik? |
| **Yenide** | Şimdi nasıl? Hangi C# sınıfı, hangi API ucu, hangi tablo? |
| **Kanıt** | Aynı davrandığını (ya da bilinçli olarak farklı davrandığını) ne gösteriyor? |

Her gereksinim bir kimlik (`<MODÜL>-<FR|NFR|BR|BUG>-NN`), bir sınıf ve bir öncelik taşır. Sınıf, dönüşümün niyetini baştan sabitler:

- **K (korunacak):** Moodle'daki davranış aynen sürer; karşılaştırmalı testte "Aynı" beklenir.
- **D (düzeltilecek):** Moodle'daki davranış hatalıdır; yeni sistemde "Düzeldi" beklenir.
- **Y (yeni):** Moodle'da karşılığı yoktur; kabul testiyle doğrulanır.

### 1.3 Kapsam

**Kapsam dahilinde:**

| Modül | İçerik | Sürüm |
| --- | --- | --- |
| AUTH | Giriş, hesap durumu, rol ve yetki | WBS-3, 1. sürüm (kalan gereksinimler 2. sürüm) |
| CRS | Kategori, ders, kayıt, ders silme | WBS-3, 1. sürüm (kalan gereksinimler 2. sürüm) |
| ASG | Ödev, teslim, tarihler; dosyalı teslim | 1. sürüm; dosyalı teslim 2. sürüm |
| GRD | Ödev notu, öğrenci raporu, not defteri | 1. sürüm |
| FILE | Depolama, yükleme, indirme, silme, kota, ders dosyaları | 2. sürüm |
| ADV | Ön şart, kontenjan, kayıt talebi, danışman onayı | WBS-4 |
| PLAN | Otomatik ders önerisi | WBS-4 |
| Veri aktarımı | Moodle'dan yeni sisteme tek yönlü aktarım | WBS-4 |
| Bildirim (NTF) | Modüller arası olaylar, bildirim listesi, zil | Yedi modülün dışında ortak bileşen; 24–26.12.2026 |

**Kapsam dışında:** Moodle'ın bütünü ve seçilmeyen etkinlik türleri (sınav, forum, çalıştay, SCORM, H5P vb.), üçüncü taraf eklentiler, mobil uygulama, arayüzün görsel olarak birebir kopyalanması, gerçek kurum verisinin taşınması (yalnız test verisi kullanıldı) ve eski sistemde değişiklik.

**Kapsam dışı bırakılan öneriler.** Geliştirmeden önce 16 kişiyle (14 öğrenci, 2 öğretmen) anket yapıldı. Öğrencilerin en çok seçtiği ihtiyaç **son teslim tarihi yaklaşınca uyarı almaktır** (%64,3). Bu ASG gecikme hatırlatması mevcut gereksinimlerde yoktu ve ekip kararıyla kapsama alınmadı; sonraki sürüm için ilk adaydır (sonradan eklenen bildirim altyapısı, §3.6, hatırlatma göndermez). "Tüm derslerin notlarını tek ekranda görme" isteği yalnız kısmen karşılanır. Mobil uygulama isteği kapsam dışıdır. Anketteki diğer temalar gereksinimlere bağlandı: teslim durumunun net görünmesi (ASG-FR-02, ASG-BR-01), zorunlu ön şart kontrolü (ADV-FR-01, 02) ve alınabilecek dersleri tek ekranda görme (PLAN-FR-01, 04).

### 1.4 İş paketleri ve ekip

| İş paketi | İçerik | Ana belge |
| --- | --- | --- |
| WBS-1 | Analiz, gereksinimler, K1–K18, eski sistem ölçümleri | [WBS-1](WBS-1-analiz.md) |
| WBS-2 | Teknoloji seçimi, mimari, veri ve API tasarımı | [WBS-2](WBS-2-tasarim.md) |
| WBS-3 | Var olan işlevlerin geliştirilmesi, YZ kayıtları | [WBS-3](WBS-3-gelistirme.md) |
| WBS-4 | Yeni işlevler ve veri aktarımı | [WBS-4](WBS-4-yeni-islevler-aktarim.md) |
| WBS-5 | Eski–yeni karşılaştırmalı testler | [WBS-5](WBS-5-karsilastirmali-test.md) |
| WBS-6 | Kalite ölçümü ve değerlendirme | [WBS-6](WBS-6-kalite-olcumu.md) |
| WBS-7 | Yeniden kullanılabilir süreç modeli ve bu rapor | [WBS-7](WBS-7-surec-modeli.md) |

Her ekip üyesi kendi modül klasöründe ve belge bölümünde çalıştı; her iş ayrı dalda yapıldı ve ana dala yalnız çekme isteğiyle (PR) birleştirildi. Kod incelemesi döngüsel olarak planlandı (Seray → İrem → Sinem → Aslı Ceren → Fatma Zehra → Seray).

---

## 2. Eski sistem ve hedef mimari

### 2.1 Eski sistem

Ekibin hepsi Moodle'ı aynı sürüm, aynı kaynak ve aynı örnek veriyle çalıştırdı: Moodle 5.3.1 (LTS), PHP 8.3, PostgreSQL 17, Apache; `moodle-docker` ile Windows üzerinde WSL 2 içinde. Örnek veri 3 kategori, 3 ders, 15 kullanıcı (yönetici, 2 öğretmen, asistan, danışman, 10 öğrenci), 4 ödev, 1 ders dosyası, 10 teslim ve 5 nottan oluşur; teslim edilip notlandırılmış, notlandırılmamış, taslakta kalmış ve hiç teslim edilmemiş durumların hepsini içerir. Ortam yaklaşık 5 dakikada sıfırdan kurulabildiği için karşılaştırmalı testler her seferinde aynı başlangıç verisiyle koşuldu.

Kurulumdan çıkan bir ders ölçümleri de etkiledi: kaynak kod Windows dosya sisteminden Docker'a bağlandığında veritabanı kurulumu yaklaşık 2 saat sürdü; Linux dosya sistemine taşınınca 3 dakikaya indi. Bu yüzden eski sistemin bütün performans ölçümleri Linux dosya sisteminde yapıldı. Aksi hâlde Moodle değil dosya erişimi ölçülmüş olurdu.

Moodle'ın seçilen alt işlevlerinin dayandığı temel parçalar şunlardır:

- **PHP sayfaları:** Her ekran bir PHP betiğidir (`login/index.php`, `course/edit.php`, `mod/assign/view.php`); sunucu HTML üretir, şablonlar Mustache ile yazılır.
- **DML:** Veritabanına erişim `$DB` nesnesi üzerinden yapılır; tablolar `m_` önekiyle tutulur.
- **`accesslib`:** Yetki, bağlam (sistem, kategori, ders, etkinlik, kullanıcı) + rol + yetenek (`moodle/course:update` gibi) modeline dayanır.
- **`gradelib`:** Etkinlikler notlarını `grade_items` ve `grade_grades` tablolarına bu kütüphaneyle yazar.
- **`filelib` ve `moodledata`:** Dosya içeriği SHA-1 özetine göre `filedir` altında, üst verisi `files` tablosunda tutulur.
- **cron:** Taslak temizliği, çöp boşaltma gibi işler zamanlanmış görevlerle yürür.

### 2.2 Teknoloji düzeyinde dönüşüm

Üç aday karşılaştırıldı: C#/.NET + Blazor, Python/FastAPI + React ve TypeScript/NestJS + React. PHP aday alınmadı; çünkü proje farklı dilde yeniden yazımı sınar. C# seçildi: ekip aynı yığını pilot projede kullanmıştı, YZ'nin ürettiği hatayı tanıma ve düzeltme gücü daha yüksekti, derleyici tür hatalarını erken yakalıyordu ve test/analiz araçları hazırdı. Bilinen risk, YZ araçlarının Blazor'daki başarısının React'ten düşük olabilmesiydi; önlem olarak arayüz bileşenleri küçük tutuldu.

| Konu | Eskide (Moodle) | Yenide | Neden |
| --- | --- | --- | --- |
| Dil ve çalışma zamanı | PHP 8.3 | C# 14, .NET 10 | Tür güvenliği, ekip bilgisi, performans |
| Web katmanı | Sayfa başına PHP betiği | ASP.NET Core Minimal API (`/api/v1/...`, REST + JSON) | Tek sözleşme; arayüz, yük testi ve API testi aynı uçları kullanır |
| Arayüz | PHP + Mustache | Blazor Server (Razor sınıf kitaplığı), yalnız HTTP ile konuşur | Arayüz iş mantığına doğrudan erişemez |
| Kimlik | `login/lib.php`, PHP oturumu | ASP.NET Core Identity + `HttpOnly` çerez | Parola, kilitlenme ve oturum çerçeveden gelir |
| Yetki | `accesslib` bağlam–rol–yetenek | `IAccessPolicy` + `ContextRef`, yetenek adı `course.update` | Aynı model, tek arayüz arkasında |
| Veri erişimi | DML (`$DB`) | EF Core + Npgsql; modül başına `DbContext` | Parametreli sorgu, sürümlü şema geçişi |
| Veritabanı | PostgreSQL 17 | PostgreSQL 17 (ayrı örnek) | Aktarım ve karşılaştırma kolaylaşır |
| Dosya deposu | `moodledata/filedir`, SHA-1 | `IFileStore` → `LocalDiskFileStore`, SHA-256 | Güçlü özet, değiştirilebilir depo |
| Virüs taraması | İsteğe bağlı eklenti | Yükleme yolunda ClamAV | Taranmayan dosya kabul edilmez |
| Zamanlanmış işler | cron | Uygulama içi arka plan görevleri | Ayrı zamanlayıcı kurulumu gerekmez |
| Bildirim | Mesajlaşma API'si; cron görevleri ve açılır bildirim (popup) | Olay tablosu, arka plan dağıtımı, SignalR ile zil | Kullanıcı sayfayı yenilemeden haber alır |
| Arayüz bileşenleri ve tema | Mustache şablonları, Boost teması | Razor bileşenleri ve kendi tema katmanı (MudBlazor 9 altyapısı) | Tutarlı görünüm, açık ve koyu tema |
| Kurulum | Birden çok elle adım | `docker compose up` | K18 |
| Test | PHPUnit, Behat | xUnit, bUnit, Testcontainers, Playwright, k6, Node testleri | Gerçek PostgreSQL ile entegrasyon testi |
| Kalite denetimi | Bu projede yalnız ölçüm için aynı araçlarla tarandı | GitHub Actions, CodeQL, SonarCloud, OWASP ZAP | Her PR'de otomatik denetim |

### 2.3 Hedef mimari

Sistem **modüler monolit**tir: tek dağıtım birimi, içinde açık modül sınırları. Beş kişilik ekip ve aşamalı sürüm planı için mikro hizmet işletmek gereksiz maliyet olurdu; buna karşılık modüller birbirine yalnız arayüzlerle bağlandığı için sürüm sürüm eklenebildi.

```mermaid
flowchart TB
    WEB["Web: Blazor sayfaları<br/>ApiClient → tarayıcıdan fetch"] -->|REST + JSON| API
    EXT["k6, Playwright, API testleri"] -->|REST + JSON| API
    subgraph APP["Tek uygulama"]
        API["Api: uçlar, filtreler, yetki girişi,<br/>tek tip hata gövdesi"] --> APPL["Application: saf kurallar,<br/>modüller arası sözleşmeler"]
        INF["Infrastructure: modül servisleri,<br/>EF Core, dosya deposu, arka plan görevleri"] --> APPL
        APPL --> DOM["Domain: varlıklar ve değişmezler"]
        API -. "DI kaydı" .-> INF
    end
    INF --> DB[("PostgreSQL 17")]
    INF --> FS[("Dosya deposu")]
    INF --> AV["ClamAV"]
```

| Katman | Sorumluluk | Bağımlılık kuralı |
| --- | --- | --- |
| Domain | Varlıklar, değişmez kurallar | Hiçbir katmana bağlı değil |
| Application | Saf iş kuralları ve modüller arası arayüzler | Yalnız Domain; EF Core ve Npgsql yasak |
| Infrastructure | Modül servisleri, veri erişimi, dosya deposu | Api ve Web'e bağlanamaz |
| Api | Uçlar, kimlik doğrulama, yetki, hata gövdesi | Uygulamayı barındırır |
| Web | Ekranlar | Hiçbir Moodle projesine bağlı değil; yalnız HTTP |

Bu kurallar yazılı kalmadı: `ArchitectureTests` her derlemede katman bağımlılıklarını denetler.

**Modül sınırları.** Kural, modüllerin birbirinin tablolarına doğrudan dokunmamasıdır; bilinen istisnalar §7.1'dedir. Bağlantı `Application/Abstractions` altındaki arayüzlerle kurulur (`ICurrentUser`, `IAccessPolicy`, `ICourseDirectory`, `IEnrolmentQuery`, `ICourseSectionQuery`, `ISubmissionAccessPolicy` ve diğerleri). Her modülün kendi `DbContext`'i ve migration klasörü vardır; modüller arası yabancı anahtar kurulmaz. Bu karar, bağlı olunan modül bitmeden sahte (fake) gerçeklemeyle geliştirmeyi mümkün kıldı. Sahte gerçeklemeler yalnız geliştirme ve test ortamında, açık bir ayarla devreye girer; üretim ayarında uygulama bu durumda başlamaz.

```mermaid
flowchart LR
    AUTH --> CRS
    AUTH --> FILE
    CRS --> ASG
    ASG --> GRD
    FILE -. "dosyalı teslim" .-> ASG
    CRS --> ADV
    ADV --> PLAN
    CRS --> PLAN
    ASG -. olay .-> NTF["NTF (bildirim)"]
    GRD -. olay .-> NTF
    ADV -. olay .-> NTF
```

**Modüller arası olaylar.** Moodle'da bir ders silinince modüllerin geri çağrıları aynı PHP isteğinde çalışır. Yeni sistemde CRS değişiklikleri veritabanı tetikleyicisiyle `crs_events` tablosuna yazılır; `CrsEventDispatchWorker` olayları işlem onaylandıktan sonra modüllere iletir. ASG, GRD, FILE, ADV ve NTF kendi verisini kendi sınıfıyla temizler. Böylece CRS, diğer modüllerin tablolarını bilmez.

**Bildirimler.** Aynı fikir bildirim için genelleştirildi: ASG, GRD ve ADV yaptıkları işi (ödev, teslim, not, danışman onayı) ortak `domain_events` tablosuna iş verisiyle aynı işlemde yazar. Arka plan görevi olayları bildirim modülüne (NTF) iletir; bildirimi üretmek NTF'nin işidir. Bildirim, üst menüdeki zilde görünür ve SignalR ile anında yenilenir; e-posta gönderilmez (§3.6).

**API sözleşmesi.** Hata gövdesi her uçta aynıdır: `{"error":{"code","message"}}`; yığın izi dönmez. Oturum yoksa 401, yetki yoksa 403; dosyada yetkisiz erişim varlığı gizlemek için 404 döner. Kullanıcı kimliği istekten değil oturumdan alınır. Bütün yazma istekleri antiforgery belirteci ister.

**Arayüz–API bağlantısı.** Blazor Server'da isteği sunucudan göndermek, oturum çerezini kopyalamayı gerektirirdi. Bunun yerine istek zinciri `*ApiClient` → tarayıcı işleyicisi → modülün JavaScript dosyası şeklindedir: istek tarayıcıdan çıkar ve API gerçek aynı-köken oturum çerezini alır.

**Arayüz modernizasyonu.** Arayüz ve kullanıcıya dönen API mesajları İngilizceye çevrildi (#201). Terimler Moodle'ın İngilizce karşılıklarıyla uyumludur (ör. *Gradebook*, *My grades*); hata kodları değişmedi, dolayısıyla API sözleşmesi aynıdır. Ardından açık (lila) ve koyu (lacivert) iki tema ile bir tema düğmesi eklendi (#202); o sürümde normal metinde kontrast iki temada da en az 4,5:1'di.

Sonraki adımda arayüz projenin kendi tema katmanıyla (`theme.css`, `mud-layer.css`) yenilendi ve **MudBlazor** eklendi; şimdilik onun yalnız tema sağlayıcısı kullanılıyor, ekran bileşenleri projenindir. Renkler `theme.css` değişkenlerindedir ve MudBlazor paleti aynı değişkenlere bağlanır; tema `data-theme` özniteliğiyle seçilir, tarayıcıda saklanır, ilk açılışta koyudur. Üst menüdeki **Effects** menüsünden tema değiştirilir; imleç izi, mevsim efektleri ve maskot kapatılabilir. İşletim sisteminde "hareketi azalt" seçiliyse sayfa geçişi ve animasyon kuralları da devreye girmez.

Moodle'da sayfalar sunucuda Mustache şablonlarıyla üretilir ve görünümü Bootstrap tabanlı Boost teması belirler; görünümü değiştirmenin yolu tema eklentisidir. Yeni arayüzde her ekran bir Razor bileşenidir ve renkler tek dosyadan yönetilir. Bu bir görsel kopya değildir (§1.3) ve Moodle'ın tema eklentisi esnekliği yoktur.

**Dağıtım.** Docker Compose uygulamayı, PostgreSQL 17'yi ve ClamAV'ı birlikte başlatır; boş veritabanında migration'lar kendiliğinden uygulanır. Tasarımda eski ve yeni sistemin geçişte bir ters vekil arkasında modül modül yer değiştirmesi (strangler fig) öngörüldü: veritabanları ayrıdır, yeni sistem Moodle veritabanına yazmaz, bir modül aynı anda yalnız bir sistemde yazılır. Bu tasarımın yönlendirme altyapısı Caddy ile kuruldu (`docker/docker-compose.proxy.yml`, [`docker/proxy/`](../docker/proxy/README.md)): tek adresten (`localhost:8088`) girildiğinde yeni sistemin yolları yeni sisteme, diğerleri eski Moodle'a gider. Moodle'da yalnız `config.php`'ye, vekil adresi için koşullu bir `wwwroot` satırı eklendi; doğrudan erişim (8000 ve 8080) değişmedi. Karşılaştırmalı testler ise iki sistem yan yana çalıştırılıp doğrudan erişimle yapıldı.

Yönlendirme altyapısına ek olarak **geçiş kipi** de kuruldu: 8081'de ayrı bir yeni sistem örneği, Moodle'dan salt okunarak aktarılan veriyle çalışır. Vekil, Moodle'daki ödev (görüntüleme, teslim, notlama), not defteri, öğrenci notları ve ders listesi bağlantılarını yeni sistemin karşılık gelen sayfalarına yönlendirir; ders sayfası, katılımcılar ve ders kaynakları Moodle'da kalır. Kimlik eşleme, Moodle'dan salt okunarak üretilen bir tabloyla yapılır (`course_modules.id` → ödev kimliği). Aktarımda 17 kullanıcının 16'sı (misafir hariç), 4 dersin 3'ü (site dersi hariç), 24 ders kaydı, 4 ödev, 11 teslimin 10'u ve 24 öğrenci notu taşındı; boş bir "new" teslim ile 9 dosya/dizin kaydı yalnız özel arşive alındı, ders kaynakları taşınmadı. `test-routes.sh` yönlendirme kipinde 99/99, varsayılan kipte 45/45 geçti. Akış tarayıcıda `ogrenci1` ve `ogretmen1` ile uçtan uca denendi: Moodle'da ödeve tıklanınca yeni sistemin ödev sayfası, "Grades" ile öğrencide kendi notları, öğretmende not defteri açıldı.

Geçiş kipinin sınırlılıkları: ortak oturum (SSO) yoktur; kullanıcı iki sisteme ayrı giriş yapar ve iki sistemde farklı kullanıcılarla oturum açık olabilir. Taşınan işlevler yalnız vekil üzerinden yönlendirilir; Moodle'a 8000'den doğrudan erişimde hâlâ açıktır. Aktarım aracı yalnız boş veritabanına yazdığı için kullanımdaki sisteme sonradan tek bir modül aktarılamaz. 8080 ve 8081 aynı çerez adını kullanır.

### 2.4 Başarı ölçütleri ve başlangıç ölçümleri

Geliştirme başlamadan önce 18 ölçüt ve eşikleri sabitlendi. Böylece sonuçlara bakıp ölçüt seçmek engellendi.

| Grup | Ölçütler |
| --- | --- |
| Güvenli dönüşüm | K1 davranış (%100), K2 hata düzeltme (%100), K3 hatalı girdide 5xx (0), K4 yetkisiz erişim (%100 ret), K5 test kapsamı (satır ≥ %80, dal ≥ %60), K6 statik güvenlik (yüksek/kritik 0), K7 dinamik güvenlik (yüksek 0) |
| Kaliteli kod ve ürün | K8 p95 (≤ eski; 50 kullanıcıda ≤ 1.000 ms), K9 hata oranı (< %1), K10 kaynak (≤ eski), K11 kullanılabilirlik (tamamlama ≥ %90, SUS ≥ 68), K12 erişilebilirlik, K13 sürdürülebilirlik (A; tekrar ≤ %3), K14 standartlar (0), K15 kod büyüklüğü |
| Hızlı dönüşüm | K16 toplam efor (< baştan yazma tahmini), K17 YZ eforu / COCOMO (raporlanır), K18 tek komutla çalışma |

Eski sistemin başlangıç ölçümünde dört sayfa (ders kataloğu, ders, ödev, not raporu) k6 ile 5 ve 50 sanal kullanıcıyla beşer kez ölçüldü:

| Sayfa | 5 kullanıcı p95 | 50 kullanıcı p95 | Hata |
| --- | ---: | ---: | ---: |
| Ders kataloğu | 143 ms | 1.249 ms | %0 |
| Ders sayfası | 238 ms | 1.523 ms | %0 |
| Ödev | 341 ms | 1.615 ms | %0 |
| Öğrenci not raporu | 253 ms | 1.470 ms | %0 |

Moodle 50 kullanıcıda hata vermedi ama dört sayfanın da p95'i 1 saniyeyi aştı. Web konteyneri bu yükte ortalama %551–589 CPU (yaklaşık 5,5–6 çekirdek) ve 726–757 MiB bellek kullandı. Pasif güvenlik taramasında (OWASP ZAP) 47 adreste 1 yüksek (sürüm eşleştirmesi, düşük güven) ve 2 orta riskli uyarı türü görüldü.

---

## 3. Modül modül dönüşüm

Bu bölüm raporun ağırlık merkezidir. Her modülde en öğretici özellikler "Eskide → Yolu → Yenide → Kanıt" sırasıyla anlatılır; özelliklerin tamamı ilgili dönüşüm kaydındadır (Ek A).

| Modül | Moodle'daki ana parçalar | Yeni sistemdeki karşılığı | Karşılaştırma (Aynı / koşulan K senaryosu) |
| --- | --- | --- | ---: |
| AUTH | `moodlelib.php`, `accesslib.php` | ASP.NET Core Identity, `CapabilityRules`, `AuthAccessPolicy` | 9/9 |
| CRS | `course/lib.php`, `enrollib.php` | `CrsService`, `crs_*` tabloları, olay dağıtımı | 4/4 |
| ASG | `mod/assign/locallib.php` | `AssignmentService`, `AssignmentStore` | 5/5 |
| GRD | `gradelib.php`, `grade/report/*` | `GrdService`, `grd_*` tabloları | 6/6 |
| FILE | `filelib.php`, `filestorage/*` | `FileService`, `LocalDiskFileStore`, `FileMaintenanceService` | 10/12 |

### 3.1 AUTH: kimlik ve yetki

Moodle'da kimlik tek bir modül değildir: doğrulama eklentileri, oturum yönetimi ve `accesslib` rol–yetenek sistemi birlikte çalışır. Yeni sistemde bunlar iki parçaya indi: hazır bir çerçeve (ASP.NET Core Identity) ve çerçeveden bağımsız saf bir yetki motoru.

#### 3.1.1 Giriş ve hesap durumu

**Eskide.** `authenticate_user_login()` (`public/lib/moodlelib.php:3795`) kullanıcı adı ve parolayı denetler, doğrulama eklentisini çağırır, hesabın silinmiş, askıda veya kilitli olup olmadığına bakar ve başarısız denemeyi kaydeder. `complete_user_login()` (`public/lib/moodlelib.php:4074`) oturumu açar; çıkış `public/lib/moodlelib.php:2259`'daki akışla yapılır.

**Yolu.** Giriş, oturum, çıkış, başarısız giriş kaydı ve hesap kilitleme "korunacak" sınıfına alındı. YZ'ye bu davranışların analizi ve hedef API tasarımı verildi. En önemli korunan ayrıntı bilgi sızdırmamaktır: yanlış parola, bilinmeyen kullanıcı ve askıdaki hesap **aynı genel hata mesajını** döner. YZ'nin ilk üretiminde kilitlenme eşiği yanlış varsayılmıştı; testler bunu yakaladı ve düzeltildi.

**Yenide.** `AuthService.LoginAsync` kullanıcıyı bulur, askıdaysa veya silinmişse reddeder ve `SignInManager.PasswordSignInAsync(lockoutOnFailure: true)` ile doğrular. Eşik 5 deneme ve 5 dakikadır. Uçlar `/api/v1/auth/login`, `logout` ve `session`; başarısız girişler `SecurityEvent` olarak kaydedilir.

**Kanıt.** T-AUTH-01, 04, 05, 06, 08 iki sistemde aynı sonucu verdi. T-AUTH-06'da (kilitlenme) Moodle'ın eşiği test için geçici olarak 3'e ayarlandı, yeni sistemde 5'tir; davranış aynıdır. Yeni sistem testleri gerçek PostgreSQL ve gerçek HTTP çereziyle koşar.

#### 3.1.2 Rol ve bağlam tabanlı yetki

**Eskide.** `has_capability()` (`public/lib/accesslib.php:432`) kullanıcının bağlam hiyerarşisindeki rollerini ve bu rollerin yetenek izinlerini değerlendirir; `CAP_PROHIBIT` gibi engelleyici izinler hesaba katılır. `require_capability()` (`public/lib/accesslib.php:872`) yetki yoksa istisna fırlatır; site yöneticiliği ayrıca denetlenir (`public/lib/accesslib.php:702`). Yetki her zaman "kullanıcı + bağlam" ikilisine bakar, yalnız role değil.

**Yolu.** Bu model aynen korundu, ama tasarımdan bir sapma yapıldı. WBS-2 ders bağlamlı roller için ayrı bir `CourseRoleAssignments` tablosu öneriyordu. CRS zaten kayıt satırında rolü tuttuğu için ikinci bir tablo açılmadı; AUTH, CRS'nin arayüzüne tek bir salt okunur sorgu (`FindActiveRoleAsync`) ile bağlandı. Moodle'daki "düzenleyen öğretmen" ve "düzenleme yetkisiz öğretmen" ayrımı korundu.

**Yenide.** `CapabilityRules.Evaluate(capability, systemRoles, courseRole)` veritabanı ve HTTP bilmeyen saf bir işlevdir. `AuthAccessPolicy` askıdaki, silinmiş veya parola değiştirmesi gereken kullanıcıyı eler, sonra bu motora sorar. Diğer modüller yalnız `IAccessPolicy.HasCapabilityAsync("grade.edit", ContextRef)` gibi bir soru sorar.

**Kanıt.** T-AUTH-02, 03, 07 Aynı; saf kural için 17 birim testi. Güvenlik ölçümünde (K4) yetkisiz isteklerin 13'ünün 13'ü reddedildi.

#### 3.1.3 Aktarılan kullanıcıların parolası

**Eskide.** Moodle parolayı SHA-512 crypt biçiminde saklar (`$6$rounds=N$tuz$özet`). Bu biçim ASP.NET Core Identity'ninkiyle uyumsuzdur; hiçbir şey yapılmazsa aktarılan hiçbir kullanıcı giriş yapamazdı.

**Yolu.** Bu özellik, YZ'nin akla yatkın ama yanlış bir varsayımının nasıl yakalandığını gösterir. İlk taslakta "Moodle PHP'nin `password_hash` işlevini kullanır, o hâlde özet bcrypt'tir" diye düşünüldü ve kod buna göre yazıldı; varsayım kodda "doğrulanmadı" diye işaretlendi. Geliştirici doğrulamanın nasıl yapılacağını sorunca yerel Moodle veritabanı salt okunur sorgulandı ve bütün özetlerin `$6$` ile başladığı görüldü. Kod düzeltildi.

**Yenide.** `MoodleLegacyPasswordHasher` özet `$6$` ile başlıyorsa eski algoritmayla doğrular ve `SuccessRehashNeeded` döndürür. Identity parolayı kendi biçimiyle yeniden kaydeder. Kullanıcı hiçbir şey fark etmez; eski özet ilk girişte kaybolur.

**Kanıt.** Gerçek Moodle'dan alınan bir test kullanıcısının özeti doğru parolayla kabul, yanlış parolayla ret verdi. Entegrasyon testi, başarılı girişten sonra özetin artık `$6$` olmadığını, yanlış parolada ise değişmediğini doğrular.

#### 3.1.4 Zorunlu parola değişikliği

**Eskide.** `complete_user_login()` (`public/lib/moodlelib.php:4074`) zorunlu parola değişikliği koşulu varsa kullanıcıyı normal akışa bırakmadan parola değiştirme sürecine yönlendirir (AUTH-BR-06).

**Yolu.** İlk akla gelen çözüm, bekleyen kullanıcıyı yetki politikasında reddetmekti. Bu yetmedi: bazı uçlar, örneğin kullanıcının kendi dosyaları, yetki politikasına sormaz, yalnız oturum kimliğine bakar. Bu yüzden kural, bütün isteklerin geçtiği ayrı bir ara katmana taşındı.

**Yenide.** `PasswordChangeRequiredMiddleware`, değişikliği tamamlamamış kullanıcının kimlik uçları, `/health` ve `/openapi.json` dışındaki **bütün** API isteklerini `403 password_change_required` ile reddeder. Değişiklik `POST /api/v1/auth/change-password` ile yapılır; giriş sayfası kullanıcıyı parola değiştirme ekranına yönlendirir.

**Kanıt.** T-AUTH-09 Aynı. Birim testleri ve zorunlu değişiklik akışının entegrasyon testleri (`AuthFr09ForcedPasswordTests`), mevcut parolanın doğru girilmesi şartını da sınar.

#### 3.1.5 Oturum kalıcılığı

**Eskide.** Moodle'ın oturum çerezi kalıcıdır. Ankette üç öğrenci birbirinden bağımsız olarak "sürekli tekrar giriş yapmak"tan şikâyet etti. Bu, mevcut Moodle deneyimine ait bir şikâyettir.

**Yolu.** Yeni uygulama aynı belirtiyi doğurabilecek mi diye incelendi ve iki yapılandırma eksiği bulundu: oturum çerezini şifreleyen anahtarlar konteyner yeniden oluşturulunca kayboluyordu ve parola değişikliği diğer oturumları sonlandırmıyordu. Bulgular aday bir gereksinime (AUTH-NFR-03) dönüştürüldü ve ekip onayıyla uygulandı.

**Yenide.** Şifreleme anahtarları kalıcı bir Docker biriminde saklanır; yeniden başlatma oturumu düşürmez. Oturum çerezi 14 gün kayan sürelidir. Güvenlik damgası 30 dakikada bir doğrulanır: parolayı değiştiren oturum hemen yenilenir, diğerleri en geç bir sonraki doğrulamada reddedilir.

**Kanıt.** Entegrasyon testleri aynı anahtar dizinini kullanan iki sunucu arasında oturumun korunduğunu, farklı dizinde reddedildiğini ve parola değişikliğinden sonra eski çerezin kabul edilmediğini gösterir.

### 3.2 CRS: ders ve kayıt

#### 3.2.1 Ders oluşturma ve güncelleme

**Eskide.** `create_course()` (`public/course/lib.php:1774`) kategoriyi bulur, kısa adın ve kimlik numarasının benzersizliğini ve tarihleri denetler, `course` satırını yazar (`public/lib/db/install.xml:70`). `update_course()` (`public/course/lib.php:1925`) ana sayfa dersini korur. Her iki işlevde de yetki denetimi çağıran koda bırakılmıştır.

**Yolu.** Kurallar hem servise hem veritabanı kısıtlarına taşındı: benzersizlik yalnız uygulama kontrolüne bırakılmadı, eşsiz indeks tanımlandı. Yetki denetimi çağırana bırakılmak yerine API'nin girişinde zorunlu hâle geldi. Sonraki adımlarda ders ve erişim sorguları için önbellek ve veri değişikliğiyle aynı işlemde olay kaydı eklendi.

**Yenide.** `CrsService.SaveCourseAsync`, `CourseValidation` ve `CrsAuthorization`; `GET/POST /api/v1/courses`, `GET/PATCH /api/v1/courses/{courseId}`; tablo `crs_courses`. Gizli ders için ayrıca `course.viewhidden` gerekir.

**Kanıt.** T-CRS-01–03 Aynı; PostgreSQL testleri benzersizlik kısıtlarını, arayüz testleri form davranışını kapsar.

#### 3.2.2 Kategori yönetimi

**Eskide.** `core_course_category` kategori oluşturur, günceller ve taşır (`public/course/classes/category.php:455`, `:567`). `course_categories` tablosu üst kategori, yol, derinlik, sıralama ve görünürlüğü tutar (`public/lib/db/install.xml:123`). Gizleme ve gösterme alt kategorilere ve derslere yayılır (`category.php:2463`, `:2521`). Kategori içeriğiyle birlikte silinebilir (`:2020`) ya da içeriği başka yere taşınarak silinebilir (`:2186`).

**Yolu.** Kapsam, derslerin geçerli bir hiyerarşide düzenlenmesi ve kategori bazında yetkilendirilmesiyle sınırlandı. Görünürlük yayılımı ve içerik taşıyarak silme bilinçli olarak alınmadı; silmede referansların korunması öncelik oldu.

**Yenide.** `CourseCategory` yalnız ad ve üst kategori tutar (`crs_categories`). `/api/v1/categories` altında listeleme, oluşturma, güncelleme ve silme vardır. Alt kategori ya da ders içeren kategorinin silinmesi `409 category_not_empty` ile reddedilir. Oluşturma ve taşıma, ilgili bağlamda `category.manage` yetkisi ister.

**Kanıt.** API testi oluşturma, okuma, güncelleme, silme, üst kategori değişikliği ve bütünlük kontrollerini kapsar; model testi kategori ilişkilerinin silmeye karşı korunduğunu denetler.

#### 3.2.3 Ders silme

Bu, mimari farkın en görünür olduğu özelliktir.

**Eskide.** `delete_course()` (`public/lib/moodlelib.php:4470`) ana sayfa dersini ve yedeklemesi süren dersi silmez; ayara göre işi arka plan görevine verir. Senkron yolda `remove_course_contents()` (`public/lib/moodlelib.php:4594`) bütün modüllerin verisini aynı PHP isteği içinde temizler.

**Yolu.** Modüller birbirinin tablolarına dokunamadığı için "hepsini tek yerde sil" yaklaşımı mümkün değildi. Karar: CRS yalnız kendi verisini ve bir `course.deleted` olayını tek işlemde yazar; diğer modüller olayı işlem onaylandıktan sonra alıp kendi verisini temizler. Bunun bedeli, modüller arası temizliğin anlık değil zaman içinde tamamlanmasıdır. İnceleme, silme kararı ile derste süren başka işlemler arasında bir yarış buldu; ders satırı kilidi ve `CrsCourseOperationRegistry` ile kapatıldı. Arka plan silme tasarımı insan onayı ve ek kararlarla (iş durumu ucu, kalıcı hata kaydı) tamamlandı.

**Yenide.** `DELETE /api/v1/courses/{courseId}` senkron silmede 204; arka plan silme açıksa 202 ve iş adresi döner. `CrsEventDispatchWorker` olayı ASG, GRD, FILE ve ADV'nin temizlik sınıflarına iletir.

```mermaid
sequenceDiagram
    participant Y as Yönetici
    participant C as CRS
    participant O as crs_events
    participant W as Dağıtıcı
    participant M as ASG / GRD / FILE / ADV
    Y->>C: DELETE /courses/{id}
    C->>O: ders silme + course.deleted (tek işlem)
    C-->>Y: 204 veya 202
    W->>O: onaylanmış olayı okur
    W->>M: kendi verini temizle
```

Her modülün temizlediği veri bellidir:

| Modül | Ders silinince |
| --- | --- |
| CRS | Kayıtlar ve bölümler ders satırıyla birlikte (aynı işlemde) silinir |
| GRD | Ders notları, not kalemleri ve kategoriler silinir |
| ASG | Ödevler, teslimler ve teslim kuralları silinir; teslim dosyaları çöpe taşınır |
| FILE | Ders dosyaları çöpe taşınır; fiziksel içerik saklama süresi sonunda, kullanım yeniden denetlenerek silinir |
| ADV | Ön şart, kontenjan ve tamamlama kayıtları silinir; talepler karar geçmişi için korunur |

Olay aynı modüle iki kez ulaşsa da sonuç değişmez; modüller işlediklerini kaydeder.

**Kanıt.** Arka plan silme, kilit ve olay iletimi entegrasyon testleri; gerçek CRS silme olayının ASG ve GRD temizliğine ulaştığını gösteren test. Karşılaştırmalı T-CRS-04 iki sistemde de geçti, ancak modül verisinin temizlenip temizlenmediğini ölçmediği için hata düzeltme oranına (K2) sayılmadı.

#### 3.2.4 Derse kayıt

**Eskide.** Moodle'da kayıt üç tabloya yayılır: `enrol` (yöntem örneği; `public/lib/db/install.xml:255`), `user_enrolments` (kullanıcının durumu ve tarihleri; `:302`) ve `role_assignments` (rol; `:1304`). `enrol_user()` (`public/lib/enrollib.php:2113`) kullanıcıyı bir yönteme bağlar; bir kullanıcı aynı derse birden fazla yöntemle kayıtlı olabilir.

**Yolu.** Ekip bilinçli bir sadeleştirme onayladı: **ders başına tek, örtük, elle kayıt yöntemi.** Tasarımdaki `EnrolmentMethods` tablosu sözleşmeye alınmadı. Diğer modüllerin ihtiyacı yalnız "bu kullanıcının bu derste etkin rolü ne?" sorusuydu.

**Yenide.** Tek tablo `crs_enrolments`: ders, kullanıcı, rol, askı durumu, başlangıç, bitiş, kaydı yapan ve kayıt zamanı. `/api/v1/courses/{courseId}/enrolments` altında listeleme, oluşturma, güncelleme, çıkarma. Son iki alan ADV için sonradan eklendi ve yalnız sunucuda, kayıt oluşurken yazılır.

Kurallar da netleştirildi: ders–kullanıcı çifti benzersizdir, ikinci oluşturma isteği çakışma döner. Etkinlik, askı durumu ve tarih penceresinden hesaplanır. Kısmi güncellemede gönderilmeyen tarih korunur, açıkça boş gönderilen tarih silinir. Rol yazmak ayrıca rol atama yetkisi ister. Bir anlam farkı da kayda geçirildi: Moodle `modifierid` alanını her güncellemede üzerine yazar (`public/lib/enrollib.php:2261-2262`), yeni sistemdeki `EnrolledBy` ise yalnız ilk kaydı yapanı tutar.

**Kanıt.** T-CRS-06 Aynı; kayıt tarihleri ve benzersizlik için entegrasyon testleri. Kaybedilen bilgi açıktır: yöntem türü ve ayarları, yöntem başına farklı tarih ve rol atamasının kaynağı yeni modelde temsil edilmez (aktarımda raporlanır, §4.3). Ölçülen senaryolarda bu, kullanıcının gördüğü sonucu değiştirmedi.

### 3.3 ASG: ödev ve teslim

#### 3.3.1 Ödev oluşturma ve bölüm aidiyeti

**Eskide.** `add_instance()` (`public/mod/assign/locallib.php:787`) `assign` satırını oluşturur. Ödevin hangi bölümde olduğu bu tabloda yazmaz; bağlantı Moodle çekirdeğinin `course_modules` tablosu ve bölümün etkinlik dizisi (`course_sections.sequence`) üzerinden kurulur (`public/lib/db/install.xml:324`).

**Yolu.** Yeni modelde ödevin bir bölümü olacaksa bu bölümün gerçekten o derse ait olduğu doğrulanmalıydı. İlk uygulamada bölüm sorgusu sahteydi ve bu, kabulü engelleyen bir eksik olarak kayda geçti. Var olan ders arayüzü bozulmadan ayrı bir bölüm sorgusu eklendi; ardından CRS'ye kalıcı bölüm tablosu, migration ve örnek veri eşlemesi getirildi (#52).

**Yenide.** `AssignmentService.CreateAsync` dersin varlığını, etkinlik ekleme yeteneğini ve `ICourseSectionQuery.BelongsToCourseAsync` sonucunu denetler. `POST /api/v1/courses/{courseId}/assignments` oluşturur; aynı yolun `GET`'i listeler, `GET /api/v1/assignments/{id}` ayrıntı verir. Genel ödev güncelleme ve silme ucu yoktur.

**Kanıt.** T-ASG-02 Aynı; testler gerçek bölüm aidiyetini, geçersiz alan ve tarihleri, yetkisiz oluşturmayı kapsar.

#### 3.3.2 "Submit assignment" butonu: `submissiondrafts`

**Eskide.** Moodle'da bir teslimin taslak mı gönderilmiş mi olduğu, ödevin `submissiondrafts` ayarına bağlıdır (`public/mod/assign/locallib.php:787` ve `:8661`'den itibaren): ayar açıksa kaydetme `draft`, kapalıysa doğrudan `submitted` yazar. Yani dosyayı yüklemiş olmak ile göndermiş olmak farklı şeylerdir.

**Yolu.** Bu davranış analiz aşamasında, ortam kurulurken fark edildi ve korunacak iş kuralı (ASG-BR-01) yapıldı. Anketteki "ödevim gerçekten teslim edildi mi?" kaygısı (öğrencilerin %50'si teslim durumunu net görmeyi istedi) bu kuralın neden önemli olduğunu gösterir.

**Yenide.** Ödevdeki `RequiresConfirmation` alanı; `PUT /api/v1/assignments/{id}/my-submission` kaydeder, `POST .../my-submission/submit` gönderir. Onaylı ödevde gönderilmiş teslim yeniden düzenlenemez.

**Kanıt.** T-ASG-01 Aynı; birim ve API testleri iki ayarı ayrı ayrı sınar.

#### 3.3.3 Teslim tarihleri ve kilit

**Eskide.** `submissions_open()` (`public/mod/assign/locallib.php:6903`) açılış ve kesim tarihine, kullanıcıya özel uzatma ve kilide bakar. Son teslim tarihi (`duedate`) yalnız gecikmeyi, kesim tarihi (`cutoffdate`) ise gönderme penceresini belirler. Kesim anı pencereye dahildir.

**Yolu.** Sınır anları YZ'ye açıkça verildi ve `TimeProvider` ile sınandı. İlk üretimde kaydetme, gönderme ve arayüz aynı koşulları ayrı ayrı denetliyordu; üçünün aynı kuralı kullanması sağlandı.

**Yenide.** Pencere dışında `409 submission_closed`, kilitliyse `409 submission_locked`; denetim kaydetme işleminin içinde yeniden yapılır, böylece form açıkken süresi dolan istek de reddedilir. Gecikme `SubmittedAt > DueAt` ile hesaplanır.

**Kanıt.** T-ASG-04 Aynı: kesim sonrası doğrudan gönderilen istek veritabanını değiştirmedi. Moodle'ın grup bazlı tarih istisnaları kapsama alınmadı.

#### 3.3.4 Dosyalı teslim

**Eskide.** Dosya eklentisi (`public/mod/assign/submission/file/locallib.php:216`) kullanıcının taslak alanındaki dosyaları teslim alanına kaydeder; indirme erişim denetiminden geçer (`public/mod/assign/submission/file/lib.php:38`).

**Yolu.** 1. sürümde teslim yalnız metindi; dosya 2. sürümde FILE hazır olunca eklendi. YZ'ye FILE tasarımı, var olan servis arayüzleri ve doğrulama gereksinimleri verildi. Testler iki sorun ortaya çıkardı ve düzeltildi: yükleme sürerken "Kaydet" (*Save*) butonu açık kalıyordu; sürüm çatışmasında kullanıcının yazdığı metin ve yüklediği dosyalar kayboluyordu.

**Yenide.** Dosya önce taslağa yüklenir (`POST /api/v1/file-drafts/{draftId}/files`): ad, tür, boyut ve ClamAV denetimi, SHA-256 özeti. Teslim kaydedilirken `fileDraftId` gönderilir ve dosyalar teslimle **aynı veritabanı işleminde** bağlanır. İki modül farklı veritabanına ayarlanmışsa işlem yarım kalmasın diye istek 503 ile reddedilir.

**Kanıt.** Gerçek AUTH, CRS ve ClamAV ile dosyalı teslim testleri; eşzamanlı iki kayıttan yalnız birinin kazandığını ve kaybedenin taslağının korunduğunu gösteren test; uçtan uca Playwright senaryosu (giriş → kayıt → teslim → not).

#### 3.3.5 Eşzamanlı düzenleme

**Eskide.** Moodle, istek bir `lastmodified` değeri taşıyorsa bunu son değişiklik zamanıyla karşılaştırır (`public/mod/assign/locallib.php:8661`'deki kaydetme akışında); bu denetim isteğe bağlıdır.

**Yenide.** Her teslim ve ödev bir `Version` taşır; sürüm zorunludur, uyuşmazsa `409 version_conflict` döner ve arayüz kullanıcının metnini korur. Bu, Moodle'da olmayan bir güvencedir ve aynı yaklaşım GRD'de de kullanıldı.

#### 3.3.6 Teslim listesi

**Eskide.** Değerlendirme tablosu (`public/mod/assign/locallib.php:5010`) teslim, kullanıcı, kayıt ve not verilerini birleştirir; tek teslimi görme izni ayrıca denetlenir (`:5572`).

**Yolu.** Temel kural, değerlendiricinin kapsamının filtre ve sayfalamadan **önce** uygulanmasıdır; kapsam bilinmiyorsa "herkesi göster"e düşülmez. Bunun için iki arayüz eklendi: yükümlü öğrenciler (`IAssignmentLearnerQuery`) ve teslim erişim politikası (`ISubmissionAccessPolicy`). Listede teslim metninin gereksiz yere yüklenmediği de testle denetlendi.

**Yenide.** `GET .../submissions?status=&cursor=&limit=` yetkili öğrenci listesini teslimlerle birleştirir; kaydı olmayan öğrenci `notSubmitted` görünür, bunun için veritabanında satır açılmaz.

**Kanıt.** T-ASG-03 Aynı. Testler liste ile ayrıntıdaki kapsamın aynı olduğunu, öğretmen, gözlemci ve etkin olmayan öğrencinin sayfalamadan önce elendiğini gösterir.

#### 3.3.7 Erişim kontrolü

**Eskide.** Teslim etme `mod/assign:submit` yeteneğine (`public/mod/assign/locallib.php:8671`), görme ise sahiplik ya da değerlendirme yeteneğine bağlıdır (`:5572`). Karar altı çekirdek tabloya dayanır.

**Yolu.** Etkinlik kimliği ders kimliği sanılmadı; ödev sorgusuyla ders bağlamına çevrildi. Geliştirmede kullanılan sahte yönetici ve erişim sağlayıcıları üretim varsayılanı yapılmadı.

**Yenide.** `AuthAccessPolicy` ders rolünü CRS'den alıp yetenek kurallarına sorar; ASG ayrıca öğrencinin etkin ve ödevle yükümlü olduğunu doğrular. Oturumsuz istek 401, yetkisiz işlem 403, gizli ya da olmayan kaynak 404 alır; çerezle yapılan yazmalar CSRF doğrulamasından geçer.

**Kanıt.** T-ASG-05 Aynı: başka öğrencinin teslimi dönmedi. Testler sağlayıcı hatasında bütün öğrencilere erişim açılmadığını ve başka dersin öğretmeninin reddedildiğini gösterir.

#### 3.3.8 Veri bütünlüğü ve ders silme

**Eskide.** Teslim satırı oluşturma bir veritabanı işlemi içindedir (`public/mod/assign/locallib.php:4271`), ancak içerik eklentilere ve dosya sistemine dağılır. Ödev silme (`:940`) eklenti verisini ve bağlam dosyalarını temizler.

**Yolu.** Testler üç ince sorunu ortaya çıkardı: ortak veritabanı bağlamındaki ilgisiz değişiklikler yanlışlıkla kaydedilebiliyordu, çağıranın işlemi korunmalıydı ve içteki hata dıştaki işi geri almamalıydı. Dosya bağlama da teslimle aynı işleme alındı.

**Yenide.** `AssignmentStore.InTransactionAsync` kendi açtığı işlemi onaylar ya da geri alır; var olan bir işlemin içindeyse kayıt noktası (savepoint) kullanır. Ders silinince `AsgCourseDeletedExtension` kuralları, teslimleri ve ödevleri siler; silinen dersin izini tutarak gecikmiş yazmaları reddeder. Birden çok yerde kullanılan dosya içeriği son kullanım kalkmadan silinmez.

**Kanıt.** Testler veritabanı hatasında bütün temizliğin geri alınıp yeniden denendiğini, olayın iki kez ulaşmasının zararsız olduğunu ve süren bir teslimin beklendiğini gösterir.

**ASG'nin sınırları.** Grup teslimi, çoklu deneme, rubrik ve intihal denetimi kapsam dışında kaldı.

**Yetki ve bildirimler.** Create assignment bağlantısı ve formu ders bazında yetki denetimine bağlıdır. API de yetkisiz yazmayı reddeder. Varsayılan olarak boş gelen Notify students seçilirse oluşturma olayı uygun öğrencilere iletilir. Taslak kaydı teslim olayı üretmez. Teslim olayı öğretmene bağlantı ve öğrenciye alındı bildirimi sağlar. [ASG dönüşümü](donusum/ASG.md) ve [tarayıcı senaryosu](../tests/e2e/specs/asg-notifications.spec.mjs) bu davranışları belgeler.

### 3.4 GRD: değerlendirme

#### 3.4.1 Not girişi ve korunan notlar

**Eskide.** Öğretmen ödev formunda puanı kaydeder (`public/mod/assign/locallib.php:10245`). Not defterindeki not **kilitli** ya da **elle değiştirilmiş** ise değerlendirme kapatılır (`public/mod/assign/locallib.php:8846-8848`) ve puan değiştirilmez (`:10025-10032`). Not, `gradelib` üzerinden (`public/lib/gradelib.php:64`) `grade_items` ve `grade_grades` tablolarına aktarılır (`public/lib/db/install.xml:2020`, `:2069`).

**Yolu.** YZ'ye analiz, tasarım, desen örneği olarak CRS kodu ve ortak arayüzler verildi; modül beş adımda üretildi (veri modeli, puan okuma/yazma, raporlar, sayfalar). Her adım belgeyle karşılaştırıldı. Alınan kararlar:

- Korunan nota yazma isteği **409 ile reddedilir**. Moodle formu sessizce değiştirmez; yeni API durumu açıkça söyler.
- Yeni denemesi olan öğrencide eski denemenin puanı defteri ezmez (Moodle'daki gibi).
- Değerlendiren kişi istek gövdesinden değil oturumdan alınır.
- Eşzamanlı yazmaya karşı `Version` eklendi.

Puanın yeni sistemde izlediği yol sabittir: deneme ve puan doğrulanır, sürüm karşılaştırılır, kalem ya da öğrenci notu kilitli mi (kilit zamanı sunucu saatine göre) ve elle değiştirilmiş mi diye bakılır; ancak ondan sonra yazılır. Deneme en son denemeyse not defterindeki ham ve nihai puan güncellenir.

**Yenide.** `PUT /api/v1/assignments/{assignmentId}/learners/{learnerId}/attempts/{attempt}/grade`; `GrdService.SaveAssignmentGradeAsync` sırayla denemeyi, puanı, sürümü ve korumayı denetler. Tablolar `grd_items`, `grd_assignment_grades` ve not defteri değerleri.

**Kanıt.** T-GRD-01 Aynı. Moodle'da kilitli 85 ve elle değiştirilmiş 72 puan korunmuş, korumasız 90 puan 88'e güncellenmişti; yeni sistem aynı davranır.

#### 3.4.2 Öğrencinin kendi not raporu ve puan sınırı

**Eskide.** Rapor ders bağlamında görüntüleme yetkisi ister; öğrenci yalnız kendi notunu görür (`public/grade/report/user/index.php:52-73`). Gizlilik `is_hidden()` ile belirlenir (`public/lib/grade/grade_grade.php:626`) ve "şu tarihe kadar gizli" olabilir. Puan sınırı formda denetlenir (`public/mod/assign/gradeform.php:76-102`).

**Yenide.** `GET /api/v1/courses/{courseId}/my-grades`. Öğrenci kimliği hiçbir parametreden alınmaz; "başka öğrenciyi göster" denemesi veri döndürmeden 400 alır. Gizli kalem listelenmez, gizli notun puanı boş döner. Puan 0–100 sınırları dahil kabul edilir, dışı 422 ile reddedilir ve önceki değer korunur; veritabanında da alt sınırın üst sınırı geçemeyeceği kısıtı vardır.

**Kanıt.** T-GRD-02, 04 ve 05 Aynı: 0 ve 100 kaydedildi, −1 ve 101 reddedildi.

#### 3.4.3 Not defteri: karşılaştırmalı testin bulduğu iki hata

**Eskide.** Notlandırıcı raporu yalnız notlandırılan roldeki (varsayılan öğrenci) kullanıcıları satır olarak gösterir (`public/grade/report/grader/lib.php:416-417`). Ödev oluşturulunca not kalemi sütunu hemen görünür (`public/mod/assign/lib.php:1011`).

**Yolu ve bulgular.** Bu özellik, projede "testler geçiyor" ile "eskisi gibi davranıyor" arasındaki farkın en somut örneğidir.

1. **Öğretmen öğrenci gibi listelendi.** İlk uygulama kayıtlı herkesi rol filtresi olmadan alıyordu. Birim ve entegrasyon testleri bunu yakalayamadı, çünkü test ikizi zaten yalnız öğrenci kimlikleri döndürüyordu. İki sistemde yan yana koşulan T-GRD-03, yeni not defterinin 12 satır döndürdüğünü gösterdi. Sorgu yalnız öğrenci rolünü döndüren arayüze çevrildi (#67).
2. **Puan girilmemiş ödevin sütunu yoktu.** İkinci koşu, Moodle'ın ödev oluşturulur oluşturulmaz gösterdiği kalemi yeni sistemin ancak ilk puanda oluşturduğunu gösterdi. Neden iki karardı: modül sınırı gereği ödev oluşturma GRD'ye bildirilmiyordu ve veri tasarımı kalemin ne zaman oluşacağını söylemiyordu. #149 ile kalem `IGradeItemProvisioner` arayüzü üzerinden **ödevle aynı işlemde** açılır; var olan ödevler için bir geriye doldurma (backfill) adımı eklendi.

**Yenide.** `GET /api/v1/courses/{courseId}/gradebook?cursor=&limit=`; imleçle sayfalama (varsayılan 50, en çok 200); her hücrede puan, gizli, kilitli ve elle değiştirilmiş bayrakları.

**Kanıt.** 08.12.2026 yeni koşusunda T-GRD-03 **Aynı**. Koşuda örnek veri ödevleri, aktarım yolunu taklit etmek için geriye doldurma adımından geçirildi (0 → 4 kalem); örnek veri yükleyicisi kalemi kendisi açmaz.

#### 3.4.4 Kilitli ve elle değiştirilmiş notların ayırt edilmesi

Ankete katılan iki öğretmenin ikisi de bunu "çok önemli" işaretlemişti (GRD-FR-04). Moodle hücrede kilit ve kalem simgesi gösterir (`public/lib/grade/grade_grade.php:331`, `:345`), ancak tarayıcının erişilebilirlik ağacında birleşik hücrenin adı yalnız "Overridden" okunur. Yeni arayüz (`GrdFlags.razor`) renge bağlı olmayan simge, başlık ve ekran okuyucu metni üretir; hücre iki durumu birlikte söyler. Görsel özellik ilk sürümde zaten vardı; sonradan kabul ölçütleri yazıldı ve T-GRD-06 ile iki sistemde karşılaştırıldı (Aynı).

#### 3.4.5 Ders silinince not verisi

**Eskide.** `remove_course_contents()` ders silinirken not defteri verisini de temizler (`public/lib/moodlelib.php:4594`).

**Yolu.** Modüller arasında yabancı anahtar kurulmadığı için not verisi dersle birlikte kendiliğinden silinemez; temizlik olaya bağlandı.

**Yenide.** `GrdCourseDeletedExtension`, `course.deleted` olayını alınca dersin ödev notlarını, not kalemlerini ve kategorilerini siler.

**Kanıt.** `AsgCourseDeletionTests` gerçek ders silme olayının GRD ve ASG temizliğine ulaştığını sınar.

**GRD'nin sınırları.** Ders ve kategori toplamları hesaplanmaz; yalnız sayısal puan vardır (ölçek ve rubrik yok). Not defteri, puan ekranı ve danışman onay listesi öğrenci adlarını gösterir; ad yoksa kimlik numarasını gösterir (#210).

#### 3.4.6 Öğrenciye haber verme ve geri bildirim

**Eskide.** Not ya da yalnız geri bildirim kaydedilince öğrenciye, öğretmen kapatmadıysa, cron ile bildirim gider (`public/mod/assign/locallib.php`). Öğretmenin yazdığı geri bildirim kullanıcı raporunda biçimlendirilmiş metin olarak görünür.

**Yolu.** Geri bildirim yeni sistemde kaydediliyor ama öğrenciye gösterilmiyordu; *My grades* raporuna eklendi. Bildirim için GRD bildirimi kendisi göndermez, yalnız "ne değişti" bilgisini olaya yazar: ilk not, not güncellemesi ya da yalnız geri bildirim. Ekip kararıyla gizli not ve eski denemenin düzeltilmesi duyurulmaz.

**Yenide.** `GrdService.SaveAssignmentGradeAsync` notu kaydeder ve aynı işlemde `AssignmentGraded` olayını yazar; karar kuralı `GradeChangeRule` içindedir. Olayda puan ve geri bildirim metni yoktur. `GET .../my-grades` son notlandırılan denemenin geri bildirimini düz metin döndürür; gizli notun geri bildirimi yanıta hiç konmaz.

**Kanıt.** `GrdGradeChangeRuleTests`, `GrdGradedEventTests`, `GrdReportEndpointTests.GRD_FR_02_feedback_of_hidden_grades_and_items_never_reaches_the_response` ve `GrdBlazorTests.GRD_FR_02_my_grades_shows_feedback_as_text_and_marks_missing_feedback`. Moodle'ın bildirim davranışı kaynaktan okundu; iki sistem karşılaştırılmadı.

### 3.5 FILE: dosya yönetimi

#### 3.5.1 İçerik adresli depolama

**Eskide.** Dosya kaydı `files` tablosunda, içerik SHA-1 özetine göre `filedir` altında tek kopya tutulur (`public/lib/db/install.xml:2656`, `public/lib/filestorage/file_system_filedir.php:185-190`). Başka kayıt kullanmıyorsa içerik silinebilir (`public/lib/filestorage/file_system.php:226-243`).

**Yolu.** İçerik adresleme fikri korundu, özet SHA-256'ya yükseltildi. Önemli tasarım kararı yazma sırasıdır: **önce depo, sonra veritabanı.** Böylece çökmede en kötü sonuç sahipsiz bir dosyadır; kaydı olup içeriği olmayan dosya oluşmaz. İnceleme sonradan bir eşzamanlılık hatası buldu: aynı içerik aynı anda yazılınca birden çok çağrı "yeni dosya" sonucu alabiliyordu; düzeltildi ve teste bağlandı.

**Yenide.** `LocalDiskFileStore` geçici dosyaya yazarken özeti hesaplar ve `ab/cd/<özet>` yoluna tek adımda taşır. Tablolar `file_blob` (içerik) ve `file_entry` (kayıt); kullanılan içerik yabancı anahtar kısıtıyla silinemez.

**Kanıt.** T-FILE-07 ve T-FILE-16 Aynı (yarıda kesilen yüklemede veritabanında ve diskte kalıntı yok).

#### 3.5.2 Yükleme, taslak ve kalıcı kayıt

**Eskide.** Yükleme kullanıcının taslak alanına alınır (`public/repository/upload/lib.php:81`), ad temizlenir (`:148-152`), virüs taranır (`:202`). Form kaydedilince taslak kalıcı alana **kopyalanır** (`public/lib/filelib.php:1066`); taslak birkaç gün sonra cron ile silinir.

**Yenide.** `DraftUploadService`: doğrulama → ClamAV (virüs varsa 422; tarayıcıya ulaşılamıyorsa yükleme reddedilir) → depo. `POST /api/v1/file-areas/.../commit` taslak kayıtlarını kalıcı alana **taşır**. İndirme akışla yapılır; okuma izni dosyanın sahibi olan bileşenin politikasına sorulur ve yetkisizse 404 döner, dosyanın varlığı sızdırılmaz.

**İki bilinçli fark.**

| Senaryo | Moodle | Yeni sistem | Gerekçe ve bedel |
| --- | --- | --- | --- |
| T-FILE-02: kalıcı kayıt | Taslağı da tutar | Taslağı tüketir | Tek dosya kaydı sahiplik modeliyle uyumlu; aynı taslaktan tekrar kopyalanamaz |
| T-FILE-12: `a<b>:c*\|d.txt` gibi ad | Karakterleri temizleyip kabul eder | `400 invalid_name` ile reddeder | Kullanıcının verdiği ad sessizce değiştirilmez; kullanıcı adı elle düzeltmek zorundadır |

İki fark da 08.12.2026'da **bilinçli tasarım farkı** olarak kabul edildi. Yine de karşılaştırma sonucu "Fark" olarak kaldı ve davranış koruma oranında "Aynı" sayılmadı. Diğer yükleme ve erişim senaryoları (T-FILE-01, 03, 04, 09, 11, 13, 14) Aynıdır.

#### 3.5.3 İndirme ve erişim yetkisi

**Eskide.** `file_pluginfile()` (`public/lib/filelib.php:4443`) dosyayı sunmadan önce sahibi olan bileşenin geri çağrısına yetki sorar. Taslak dosyayı yalnız sahibi görebilir (`public/draftfile.php:33-36`, `69-72`).

**Yolu.** "Yetkiyi dosyanın sahibi bilir" ilkesi korundu. Tasarım kararı, yetkisiz erişimde 403 yerine 404 dönmekti; böylece dosyanın var olup olmadığı anlaşılmaz. İndirme dosyayı belleğe almadan akışla yapılır ve parçalı indirmeyi destekler.

**Yenide.** `IFilePolicyRegistry` bileşen adına göre (kullanıcı, ders, ödev) politikayı seçer; kayıtlı politikası olmayan bileşende erişim reddedilir. `GET /api/v1/files/{id}` üst veriyi, `.../content` içeriği döndürür.

**Kanıt.** T-FILE-03 ve 04 Aynı. T-FILE-15'te 50 bağımsız oturumla 1 MiB indirmede p95 medyanı Moodle'da 90,57 ms, yeni sistemde 42,57 ms, hata %0.

#### 3.5.4 Silme, çöp ve temizlik: üç hatanın düzeltilmesi

**Eskide.** `stored_file::delete()` kaydı kalıcı siler (`public/lib/filestorage/stored_file.php:364-404`); geri alma yoktur. Cron taslakları **oluşturulma** zamanına göre siler (`public/lib/filestorage/file_storage.php:2261-2278`): kullanıcının bir saat önce üzerinde çalıştığı ama beş gün önce açtığı taslak silinir (FILE-BUG-02).

**Yolu.** Silme "yumuşak silme" olarak yeniden tasarlandı. Taslak süresi son etkinlikten sayılır. Yükleme ile temizlik arasındaki yarış (temizliğin az önce yeniden kullanılan içeriği silmesi) satır ve içerik özeti kilitleriyle kapatıldı.

**Yenide.** `DELETE /api/v1/files/{id}` kaydı çöpe taşır; kullanıcı süresi dolmadan geri alabilir (yeni işlev). `FileCleanupWorker` → `FileMaintenanceService` sırayla taslak, çöp ve sahipsiz içeriği temizler; aynı anda tek kopya çalışır. Ders silinince dersin dosyaları da çöpe gider.

**Kanıt.** T-FILE-08 **Düzeldi**: Moodle beş gün önce açılmış ama yeni kullanılmış taslağı sildi; yeni sistem korudu ve gerçekten eski olanı temizledi.

#### 3.5.5 Kota ve ders dosyaları

**Eskide.** Kullanılan alan, `(içerik özeti, dosya adı)` çiftine göre tekilleştirilerek toplanır (`public/lib/filelib.php:639-651`). Aynı dosyayı iki klasöre koyan kullanıcının kotası bir kez düşer (FILE-BUG-01).

**Yenide.** Her kayıt sayılır (`GET /api/v1/users/me/quota`; varsayılan 100 MiB). Ders dosyalarında düzenleyen öğretmen yazar; öğretmen ve görünür derste öğrenci okur. Yönetici en büyük dosya boyutunu, kotayı ve saklama sürelerini ayarlar.

**Kanıt.** T-FILE-10 **Düzeldi**: iki klasördeki aynı 600 KiB dosyayı Moodle 614.400, yeni sistem 1.228.800 bayt saydı. T-FILE-05 Aynı.

Geri alma yolu Moodle'da kullanıcıya açık değildi. Yeni sistemde **Trash** sayfası bekleme süresi dolmamış dosyaları listeler; aynı adda etkin dosya varsa yeni ad önerir. Geri alma kotayı da denetler.

**FILE'ın sınırları.** Yalnız bilgisayardan yükleme vardır; Moodle'ın bulut ve URL depo eklentileri, dosya takma adları ve önizlemeler taşınmadı.

### 3.6 Bildirimler (NTF)

WBS-1 ve WBS-2'de danışman onayı bildirimi ilk sürümün dışında bırakılmıştı; bildirim 24–26.12.2026'da ayrı bir bileşen olarak eklendi ([olay sözleşmesi](NTF-Ortak-Olay-Sozlesmesi.md)).

**Eskide.** Moodle'da bildirim mesajlaşma API'sinden geçer: ödev teslimi, not ve teslim onayı bildirimleri `public/mod/assign/locallib.php` içinden, yeni içerik duyurusu `public/course/classes/task/content_notification_task.php` ile gönderilir; bir kısmı cron çalışınca gider. Kullanıcı bunları açılır bildirim listesinde (`public/message/output/popup/`) görür. Danışman onayı olmadığı için onunla ilgili bildirim de yoktur.

**Yolu.** Kural şuydu: modül yalnız **olay** yayınlar; alıcıyı, metni ve bağlantıyı NTF belirler. Olay, iş verisiyle aynı veritabanı işleminde yazılır (işlem geri alınırsa olay da yok olur) ve yalnız kimlik ve birkaç bayrak taşır; puan, geri bildirim, ret gerekçesi ya da ad yazılmaz. Sözleşme yazıldıktan sonra her modül sahibi kendi olayını bağladı.

**Yenide.** Olaylar `domain_events` tablosuna yazılır. Arka plan görevi saniyede bir bakar, hatalı bir olayı artan aralıklarla en çok 10 kez dener ve arkadakileri bekletmez. NTF bildirimi `ntf_notifications` tablosuna yazar; aynı olay yeniden gelse de benzersiz indeks ikinci bildirimi önler. SignalR (`/hubs/notifications`) yalnız "yeni var" sinyali gönderir, içerik API'den okunur (`/api/v1/notifications`). Zili açmak okundu yapmaz; bildirime tıklamak ya da *Mark all as read* yapar. Okunanlar 7 gün, tümü 30 gün sonra silinir.

```mermaid
sequenceDiagram
    participant M as ASG / GRD / ADV
    participant E as domain_events
    participant W as Dağıtıcı
    participant N as NTF
    participant B as Tarayıcıdaki zil
    M->>E: iş verisi + olay (tek işlem)
    W->>E: onaylanmış olayı okur
    W->>N: alıcı, metin, bağlantı
    N-->>B: SignalR: yeni var
    B->>N: GET /api/v1/notifications
```

| Olay | Kime | Ne zaman |
| --- | --- | --- |
| Yeni ödev | Dersin etkin öğrencileri | Formda *Notify students* seçiliyse ve ders görünürse |
| Teslim | Öğretmenlere; teslim eden öğrenciye "alındı" | Teslim gönderildiğinde; taslakta yok |
| Not ve geri bildirim | Öğrenci | Görünür bir not ya da geri bildirim değiştiğinde (§3.4.6) |
| Kayıt talebi | Etkin danışman | Talep danışman onayı istiyorsa |
| Talep kararı | Öğrenci | Onay ya da ret; otomatik onayda yok |

| Moodle'a göre | Davranış |
| --- | --- |
| Korunan | Not ve geri bildirim bildirimi, teslim onayı, zil ve okundu bilgisi, 7 ve 30 günlük temizlik |
| İyileştirilen | Sayfa yenilemeden güncellenme; not defterinden girilen notta da bildirim |
| Bilinçli değiştirilen | Gizliyken kaydedilen not sonradan duyurulmaz; yalnız son deneme; öğretmene teslim bildirimi her zaman gider; yeni ödev duyurusu yalnız öğrencilere; yalnız geri bildirim silinirse bildirim yok |
| Yeni | Danışmana kayıt talebi, öğrenciye karar bildirimi |

**Kanıt.** `NotificationComposerTests` (alıcı ve metin), `NotificationTests` (tekrar teslimde tek bildirim, başkasının bildirimine 404, temizlik), `AdvNotificationTests`, `GrdGradedEventTests` ve tarayıcı senaryoları [notifications](../tests/e2e/specs/notifications.spec.mjs) ile [asg-notifications](../tests/e2e/specs/asg-notifications.spec.mjs). Eski davranış sütunu Moodle kaynağından okunarak yazıldı; iki sistemin bildirimleri yan yana koşulup karşılaştırılmadı, bu yüzden K1 oranına girmez. Eski–yeni satırları `docs/ozellik-eslestirme-{adv,asg,grd}.csv` dosyalarındadır; zil, okundu bilgisi ve temizlik satırları [sözleşmenin §7'sindedir](NTF-Ortak-Olay-Sozlesmesi.md#7-eşleştirme-matrisi-için-satırlar).

### 3.7 Modüllerden çıkan ortak desen

Beş modülde aynı dönüşüm kalıbı tekrarlandı:

1. **Dağınık denetim tek kapıya indi.** Moodle'da yetki ve doğrulama çoğu kez çağıran sayfanın sorumluluğundadır; yeni sistemde uç, filtre ve yetki sınıfı zorunlu yoldur.
2. **Sessiz davranış açık yanıta dönüştü.** Korunan nota yazma, kapanmış teslim, boş olmayan kategori ve geçersiz dosya adı artık ayrı hata kodu döndürür.
3. **Doğrudan tablo erişimi arayüze dönüştü.** Bir modül diğerinin verisini yalnız sözleşmeyle okur.
4. **Test ikizi yetmedi.** Not defteri hataları ancak iki gerçek sistem yan yana koşulunca görüldü.

---

## 4. Yeni işlevler ve veri aktarımı

### 4.1 ADV: danışman onaylı ders kaydı

**Eskide.** Moodle'da danışman rolü, kayıt talebi ya da onay kavramı yoktur. `enrol_user()` kaydı doğrudan oluşturur (`public/lib/enrollib.php:2113`); kayıt satırında onay durumu, gerekçe veya onaylayan tutulmaz. Dersler arası ön şart da yoktur: en yakın özellik olan erişim kısıtı yalnız aynı dersin içindeki etkinliklere bakar. Onay süreci sistemin dışında, e-postayla yürür. Moodle'daki tek yakın kural, kendi kendine kayıt yönteminin kontenjan sınırıdır; o da yalnız o yöntemi kapsar.

**Yolu.** ADV birden çok kişinin ve modülün kesiştiği yer olduğu için kod yazılmadan önce **ortak sözleşmeler** (arayüzler, veri nesneleri, kilit sırası, hata kodları) ekipçe kararlaştırıldı. PLAN aynı ön şart arayüzünü kullandığı için paralel geliştirme mümkün oldu: ADV hazır değilken PLAN sahte gerçeklemeyle yazıldı, ADV gelince yalnız bağlantı değişti. Başlıca kararlar:

| Konu | Karar | Neden |
| --- | --- | --- |
| Ön şart | Zorunlu ön şart sağlanmazsa 422; yumuşak kısıt yalnız uyarır. Ölçüt "tamamlanan dersler" kaydıdır, not değil | GRD'ye bağımlılık oluşmaz |
| Kontenjan | Ders başına tek sınır, **bütün** öğrenci kayıt yollarını kapsar; ileri tarihli kayıtlar da sayılır | İlk kararda ileri tarihliler sayılmıyordu; tarihi gelince fark edilmeyen aşım oluşacağı görülünce değiştirildi |
| Yarış | Ders başına veritabanı danışma kilidi; onayda kontenjan kilit altında yeniden sayılır | Son boş yere iki onay verilemesin |
| Onay ayarı | Ders bazlı, varsayılan kapalı; kapalıysa talep otomatik onaylanır | Onay istemeyen derslerde ek adım olmasın |
| Yetki | Kararı öğrencinin etkin danışmanı ya da site yöneticisi verir; CRS yetkiyi tekrar sormaz | Yetki tek yerde |
| Gizlilik | Talebi görme yetkisi olmayana 404 | Varlık sızdırılmaz |

**Yenide.** Öğrenci uygun dersleri görür ve talep oluşturur; danışman **Advisor approvals** sayfasında (`/advising/requests`) yalnız kendi öğrencilerinin bekleyen taleplerini görür, onaylar ya da gerekçeyle reddeder. Reddedilen talepte öğrenciye alternatif dersler önerilir. Karar veren, karar zamanı ve gerekçe talep satırında saklanır. Onaylanan talep öğrenciyi `ICourseEnrolmentCommand` ile CRS'ye kaydeder. Onay isteyen derste talep danışmana, karar öğrenciye bildirilir (§3.6).

```mermaid
sequenceDiagram
    participant Ö as Öğrenci
    participant A as ADV
    participant D as Danışman
    participant C as CRS
    Ö->>A: kayıt talebi
    A->>A: ön şart ve kontenjan
    alt onay gerekmiyor
        A->>C: kaydet
        A-->>Ö: otomatik onaylandı
    else onay gerekiyor
        A-->>Ö: beklemede
        D->>A: onayla / reddet
        A->>A: kilit al, kontenjan, ön şart ve dersi yeniden denetle
        A->>C: onaylandıysa kaydet
    end
```

Onayda kilit sırası sabittir: talep satırı → kontenjan kilidi → ders yaşam döngüsü kilidi → CRS ders kilidi. İnceleme, farklı bir sıranın otomatik onay yoluyla karşılıklı kilitlenmeye (deadlock) yol açacağını gösterdi. Kontenjan doluysa, ön şart artık sağlanmıyorsa ya da ders o sırada silinmişse 409 döner ve talep beklemede kalır.

**Ders silme (U-8).** ADV tabloları ayrı bir veritabanı bağlamında olduğu için silinen dersin talepleri kendiliğinden temizlenmez. Çözümde karar geçmişi silinmez, bekleyen talepler "ders silindi" durumuna geçer; başka bir dersin ön şartı olan dersin silinmesi `409 course_required_as_prerequisite` ile reddedilir. Moodle bu bağlı ölçütleri sessizce kaldırırdı; bu bilinçli bir farktır.

**Kanıt.** Yeni işlevler karşılaştırılamayacağı için kabul testiyle doğrulandı: ön şart yönetimi, talep oluşturma ve kontenjan reddi, otomatik onay ve alternatif öneri (T-ADV-01, 02, 03, 06, 07) çalışan sistemde geçti. Danışman onayı, karar kaydı ve yetkisiz karar denemesi (T-ADV-04, 05, 08) PostgreSQL entegrasyon, API ve arayüz testleriyle doğrulandı; ders silme ile onay arasındaki yarış da testle sınandı. Bu üçü için ayrı bir bağımsız uçtan uca kabul koşusu yapılmadı.

ADV'nin Moodle'dan korunan kuralları (kontenjan, tek kayıt, kaydı yapanın tutulması, yetki) ayrıca beş senaryoda karşılaştırıldı: ikisi Aynı, biri Fark, ikisi Kısmen. Farkların nedeni tasarımdır: kontenjan artık yöntem başına değil ders başınadır, ders başına tek kayıt vardır ve kontenjanı düzenleme yetkisi farklıdır. Davranış koruma oranını 34/36'dan 36/41'e indiren bu üç sonuçtur.

### 4.2 PLAN: otomatik eğitim planı

**Eskide.** Moodle öğrenciye "hangi dersleri alabilirsin?" sorusunun cevabını vermez. Öğrenci kataloğa bakar, dener; ret ancak kayıt anında görülür. Ankette iki öğrenci, alması gereken dersleri tek ekranda görmek istediğini yazmıştı.

**Yolu.** PLAN'ın kalıcı verisi yoktur: her istekte "şu an hesapla ve göster" yaklaşımı seçildi, böylece eskiyen bir plan tablosu oluşmaz. İlk taslakta ADV arayüzleri basitleştirilmiş biçimde varsayılmıştı; resmî sözleşme yayımlanınca kod ona uyarlandı. İnceleme sonradan bir bilgi sızıntısı ailesi buldu: gizli dersler öneri listesinde, sonra da yalnız adet olarak görünüyordu. Üç turda düzeltildi; görünürlükte çağıranın yetkisi esas alınır.

**Yenide.** `PlanRecommendationService` bütün dersleri, tamamlananları, ön şartları ve kontenjanı okuyup her dersi sınıflandırır: alınabilir, uyarılı (yumuşak kısıt), dolu ya da engelli (gerekçesiyle). `GET /api/v1/students/me/plan`; danışman ve yönetici için salt okunur `GET /api/v1/students/{studentId}/plan`. Reddedilen derse alternatif öneri aynı servistedir.

**Kanıt.** T-PLAN-01–06: tamamlanan ön şartla sonraki dersin önerilmesi, tamamlanmayanda engellenmesi, yumuşak uyarı, dolu ders etiketi; öğrencinin kendisi, atanmış danışman ve yönetici dışındaki kullanıcıya 403. Birim testleri ve çalışan sistemde doğrulama ile.

### 4.3 Veri aktarımı

Yeni sistem Moodle'ın veritabanını paylaşmaz. Veri tek yönlü bir aktarım aracıyla taşınır; araç Moodle'a **yalnız okumak için** bağlanır.

**Aracın tasarımı.** Her veri türü bir adımdır (`IMigrationStep`); adımlar bağımlılık sırasıyla çalışır. Deneme modu (`--dry-run`) hiçbir şey yazmaz; tek adım seçilebilir; hedef boş değilse araç durur; her koşu sayı karşılaştırması ve **kaybolan bilgi** raporu üretir; ikinci koşu yeni satır eklemez.

**Dönüşüm kuralları:**

| Veri | Kural |
| --- | --- |
| Kimlikler | Moodle id'leri aynen korunur; eşleme tablosu tutulur |
| Parolalar | `$6$` özeti taşınır, ilk girişte yeni biçime çevrilir |
| Roller | Aynı derste birden çok rol varsa en yetkilisi |
| Kayıt yöntemleri | Tek kayda indirgenir |
| Kaydı yapan ve zaman | `modifierid` → `EnrolledBy`, `timecreated` → `EnrolledAt` |
| Dosyalar | Her dosya okunur, SHA-1 doğrulanır, SHA-256 ile yeniden özetlenir, virüs taranır |
| Notlar | Ham ve son puanlar ile kalem sınırları aynen; eksik not kalemleri geriye doldurma adımıyla açılır |
| Ders tamamlama | `course_completions` → ADV "tamamlanan dersler" |

#### Kullanıcı, ders ve kayıt aktarımı: gerçek Moodle koşusu

Araç, ekip örnek verisi yüklü gerçek bir Moodle 5.3.1 kurulumuna karşı üç kez koşuldu (deneme, ilk, tekrar; her biri yaklaşık 2,5 saniye). Sayılar araçtan bağımsız SQL sorgularıyla doğrulandı.

| Veri | Moodle | Yeni sistem | Açıklama |
| --- | ---: | ---: | --- |
| Kullanıcı | 17 | 16 | Misafir hesabı alınmaz |
| Sistem rolü | 2 | 2 | Site yöneticisi, yönetici |
| Kategori | 4 | 4 | Tamamı |
| Ders | 4 | 3 | Site dersi alınmaz |
| Bölüm | 15 | 15 | Tamamı |
| Kayıt | 24 | 24 | 20 öğrenci, 1 öğretmen, 3 düzenleyen öğretmen |

Alan alan karşılaştırmada kullanıcı, kategori, ders, bölüm ve kayıtların tamamı aynı çıktı; tekrar koşusu 0 ekleme ve 0 güncelleme yaptı; Moodle tablolarının içerik özeti koşudan önce ve sonra aynıydı. Bu küçük bir test verisidir; birden çok kayıt yöntemi ya da `$6$` dışı parola gibi durumlar veride bulunmadığından yalnız entegrasyon testleriyle sınandı.

#### Ödev, not ve dosya aktarımı

İkinci aktarım adımı gerçek Moodle'ın izole bir kopyasında koşuldu; 71 çekirdek kaynak satırının hesabı kapandı:

| Veri | Kaynak | Canlı sisteme | Arşive |
| --- | ---: | ---: | ---: |
| Ödev | 4 | 4 | 0 |
| Teslim | 14 | 10 | 4 (içeriksiz `new`) |
| Teslim kuralı ve ödev notu | 10 | 10 | 0 |
| Not kategorisi, kalemi, öğrenci notu | 34 | 34 | 0 |
| Dosya ve dizin kaydı | 9 | 0 | 9 |
| **Toplam** | **71** | **58** | **13** |

Yeni sistemde karşılığı olmayan veri **atılmadı, arşivlendi**: boş teslimler, 4 öğrenci bildirim ayarı dahil 199 metadata ve yapılandırma kaydı ve teslim dışı alanlardaki 6 fiziksel dosya, özet doğrulamalı ve erişimi kısıtlı bir arşive yazıldı. Bu kapsamda arşivlenmeden kaybolan kayıt sayısı 0'dır. Araç tanımadığı veriyle karşılaşınca (ör. dolu geri bildirim, gizli etkinlik) sessizce atlamak yerine durur. İki gerçek deneme bu nedenle ilk seferde durdu ve nedenleri kayda geçirildi. Süreç kasıtlı olarak yarıda öldürülüp yeniden başlatıldığında sonuç aynı oldu.

#### Ders tamamlama aktarımı

Örnek veride tamamlama kaydı yoktu; boş veriyle başarılı bir koşu hiçbir şey kanıtlamazdı. Bu yüzden izole Moodle kopyasında öğretmen arayüzünden üç gerçek tamamlama oluşturuldu (#198) ve boş hedefe aktarıldı: öğrenci–ders çiftleri, tamamlama zamanları ve kimlikler bağımsız SQL ile aynı çıktı.

Aktarım kodu ders silme kilidine katılmaz. Bunun yerine ekipçe onaylanan bir **işletim prosedürü** (U-8) uygulanır: (1) aktarım canlıya geçmeden, ders silme kapalıyken yapılır; (2) ardından salt okunur bir sorguyla "dersi olmayan tamamlama" aranır; (3) beklenen sonuç sıfırdır, değilse geçiş durdurulur.

#### Kaybolan bilgi

| Bilgi | Sonuç |
| --- | --- |
| Misafir hesabı, site dersi | Bilinçli olarak alınmaz |
| `$6$` dışı parola özeti | Taşınamaz; kullanıcı parola belirlemek zorunda kalır (örnek veride 0) |
| Profil alanları (telefon, adres, dil, saat dilimi, resim) | Tutulmaz (örnek veride yalnız dil dolu, 16 kullanıcı) |
| Özel roller ve yetenek ayarları | Alınmaz; yetkiler yeni sistemin kurallarından gelir |
| Ders özeti, biçimi, ayarları; kategori ayrıntıları; bölüm görünürlüğü ve sırası | Tutulmaz |
| Kayıt yöntemleri ve ayarları | Tek yönteme iner |
| Gruplar | Aktarılmaz |
| `EnrolledBy` anlamı | Moodle son değiştireni tutar; sonradan güncellenmiş kayıtta aktarılan değer ilk kaydı yapan olmayabilir |

### 4.4 Dosya geri alma ve regresyon paketi

WBS-4'te iki iş daha tamamlandı. **Çöp kutusu (*Trash*) ve geri alma** Moodle'da olmayan bir işlevdir: silinen dosya saklama süresi boyunca listelenir ve geri alınır; aynı adda dosya varsa 409, süre dolmuşsa 410 döner. **Regresyon paketi** ile JavaScript testleri ve yalıtılmış bir ortamda (PostgreSQL 17, ClamAV, örnek veri) çalışan Playwright uçtan uca testleri sürekli entegrasyona eklendi.

---

## 5. Karşılaştırmalı test ve kalite

### 5.1 Karşılaştırma yöntemi

Yeni sistemin kendi testlerinin geçmesi "eskisi gibi davranıyor" demek değildir. Bunu göstermek için ortak bir karşılaştırma çatısı kuruldu: **aynı senaryo, aynı örnek veriyle Moodle'da ve yeni sistemde koşulur**, iki sonuç yan yana kaydedilir. Kurallar:

- Her koşuda iki sistemin revizyonu kaydedilir.
- Sonuç etiketleri sabittir: **Aynı** (K senaryosunda davranış korundu), **Düzeldi** (D senaryosunda Moodle'daki hata yok), **Fark** ya da **Kısmen**.
- Sonuç beklenenden farklı çıkarsa beklenti gevşetilmez, fark olduğu gibi yazılır. Bilinçli tasarım farkı sayılan sonuç da "Aynı" yapılmaz.
- Moodle'da bir test ayarı geçici değiştirilirse eski değer kaydedilir, koşudan sonra geri yüklenip okunarak doğrulanır.

| Modül | Aynı / K senaryosu | Aynı olmayanlar |
| --- | ---: | --- |
| AUTH | 9/9 | Yok |
| CRS | 4/4 | Yok |
| ASG | 5/5 | Yok |
| GRD | 6/6 | Yok (T-GRD-03 ilk koşularda Fark'tı, §3.4.3) |
| FILE | 10/12 | T-FILE-02, T-FILE-12 (bilinçli tasarım farkı) |
| ADV | 2/5 | T-ADV-06-TF Fark; T-ADV-BR02, BR04 Kısmen |
| **Toplam** | **36/41 (%87,8)** | ADV eklenmeden önce 34/36 (%94,4) |

### 5.2 K1–K18 sonuçları

| Ölçüt | Eşik | Eski (Moodle) | Yeni | Karar |
| --- | --- | --- | --- | --- |
| K1 Davranışın korunması | %100 | Referans | 36/41 (%87,8) | Karşılanmadı |
| K2 Hataların düzeltilmesi | %100 | İki dosya hatası gözlendi | [T-FILE-08 ve 10](WBS-5-karsilastirmali-test.md) için 2/2 düzeldi | Kısmi: ölçülen iki senaryoda 2/2 |
| K3 Hatalı girdide 5xx | 0 | Geliştirici ayarında 500 ve yığın izi; üretim ayarında yok | 112 yanıtta 0 | Karşılandı |
| K4 Yetkisiz erişim reddi | %100 | 13/13 | 13/13 | Karşılandı |
| K5 Test kapsamı | satır ≥ %80, dal ≥ %60 | Eşik mutlak | satır %96,1, dal %87,9 | Karşılandı |
| K6 Statik güvenlik | yüksek/kritik 0; yoğunluk ≤ eski | 32 yüksek/kritik; 0,5045 / 1.000 satır | 0 yüksek/kritik; 0,1276 / 1.000 satır | Karşılandı |
| K7 Dinamik güvenlik | yüksek 0; orta ≤ eski | yüksek 1, orta 2 | yüksek 0, orta 1 | Karşılandı |
| K8 Yanıt süresi | ≤ eski; 50 kullanıcıda p95 ≤ 1.000 ms | HTML 2.065–2.706 ms | HTML 8–71 ms; tarayıcı 5 kullanıcı 154–293 ms | Kısmi |
| K9 Yük altında hata | < %1 | HTML %0 | HTML %0 | Ölçülen HTML kapsamında karşılandı |
| K10 Kaynak kullanımı | ≤ eski | Karşılaştırma tabanı | CPU düşük, bellek yüksek | Karşılanmadı |
| K11 Kullanım kolaylığı | tamamlama ≥ %90; süre, tıklama ≤ eski; SUS ≥ 68 | %94,1; 455 sn; 82; SUS 57,0 | %97,1 (düzeltme sonrası, hesaplanan); 337 sn; 81; SUS 75,0 | Karşılandı |
| K12 Erişilebilirlik | kritik 0; toplam ≤ eski | 0 ihlal | 0 ihlal | Karşılandı |
| K13 Sürdürülebilirlik | A; tekrar ≤ %3; karmaşıklık ≤ 15 | A; %3,6 | A; %3,3 | Karşılanmadı |
| K14 Standartlara uyum | 0 ihlal | 30 | 0 | Karşılandı |
| K15 Kod büyüklüğü | ≤ eski | 87.526 satır | 10.202 satır (06.12.2026; 26.12.2026'da 16.999, §5.6) | Karşılandı |
| K16 Toplam efor | gerçek < baştan yazma tahmini | Uygulanmaz | yaklaşık 165 saat / 4.878 saat (COCOMO II) | Ölçülemedi (kısmi gösterge) |
| K17 YZ eforu / COCOMO | raporlanır | Uygulanmaz | 8 satırda 0,0040 (3 satırın yaklaşık süresi eklenince 0,0045) | Kısmi |
| K18 Dağıtılabilirlik | `docker compose up` | Birden çok elle adım | Tek komut; 25 sn'de hazır | Karşılandı |

Ölçümler farklı tarihlerde ve farklı revizyonlarda yapıldı; revizyonlar [WBS-6 §6.1](WBS-6-kalite-olcumu.md#61-k1k18-özet-tablosu)'dedir. Hiçbir değer son sürüme topluca atfedilmemelidir. Bildirim bileşeni ve GRD geri bildirimi bu ölçümlerin çoğundan sonra eklendi.

### 5.3 Güvenlik: K3, K4, K6, K7

**Yetki (K4).** Yedi satırlık ortak rol–yetki matrisinde (ders ayarı, ders kapsamı, kayıt ve rol, silme, teslim, notlar, dosya indirme) iki sistem de geçerli yetkisiz denemelerin tamamını reddetti; ret sonrası veri değişmedi. Fark yanıtın biçimindedir: Moodle ayara göre 500 ya da 404 sayfası, yeni sistem ayırt edilebilir bir JSON hata kodu döndürür.

**Hatalı girdi (K3).** Geçersiz kimlik bilgisi, kilitli hesap, sınır değer, hatalı dosya adı, boş dosya, kota aşımı ve virüslü dosya içeren 112 yanıtın hiçbiri 5xx olmadı. Moodle'ın yerel geliştirici ayarında bazı sayfalar sunucu dosya yollarını açığa çıkaran yığın izi gösterdi; üretim ayarında göstermedi. Yeni sistemde bu davranış ayara bağlı değildir.

**Statik analiz (K6).** Eşdeğer işlev kapsamında SonarCloud yeni kodda 1 güvenlik bulgusu (yüksek/kritik 0), Moodle'da 44 bulgu (32'si yüksek/kritik) buldu. Aktarım aracını da içeren geniş kapsamda yoğunluk 0,1893'tür. CodeQL C# bulgusu 0'dır; geliştirme sırasında bulunan günlük sahteciliği açığı (CWE-117) ve kodda kalmış yedek parolalar kapatıldı. İki dilin kural kümeleri farklı olduğundan karşılaştırma yaklaşık okunmalıdır.

**Dinamik tarama (K7).** Moodle'ın yüksek riskli uyarısı ve CSRF belirteci uyarısı yeni sistemde oluşmadı. Kalan orta uyarı, içerik güvenlik politikasının (CSP) eksik yapılandırılmasıdır; uygulamaya özel güvenlik başlığı katmanı yoktur. Tarama oturumsuz ve pasiftir.

**ASG ve FILE ek kanıtları.** [Katman ve test filtresine göre ölçümler](asg-upload-integration.md) genel K5 oranından ayrıdır. [Oturumlu pasif tarama ve paket incelemesi](asg-upload-scan/README.md) aktif güvenlik taraması değildir. [ASG ve yükleme bellek profilleri](../ortam/testler/profile-2394487/README.md) tanı amacıyla toplandı ve K10 kararını değiştirmedi. [ASG uzun profili](../ortam/testler/sustained-asg/README.md) ve [FILE hata serisi](../ortam/testler/sustained-file/README.md) ek tanı çalışmalarıdır. Taslak yükünde 875 ret kaydedildi. [Ayrı taslaklarla 180 saniyelik tekrar](../ortam/testler/file-fresh-drafts/README.md) her iki sistemde 180/180 başarılı oldu. Uygulama RAM ortalama/tepe tahmini Moodle 134,23/174,50 MiB, yeni 178,60/187,80 MiB. K10 açık kaldı.

### 5.4 Performans: K8, K9, K10

Ölçümler aynı bilgisayarda, uygulama ve veritabanına eşit işlemci ve bellek kotası verilerek, karşı sistem kapalıyken yapıldı. İki ayrı şey ölçüldü: sunucunun HTML yanıtı (k6) ve tarayıcıda içeriğin gerçekten görünür olması. Bu ayrım önemlidir; Blazor Server önce boş bir kabuk gönderir, veri sonra gelir, bu yüzden yalnız HTML süresine bakmak yeni sistemi olduğundan hızlı gösterir.

| Ölçüm | Moodle p95 | Yeni p95 | Yorum |
| --- | ---: | ---: | --- |
| HTML, 50 kullanıcı | 2.065–2.706 ms | 8–71 ms | Hata iki sistemde %0 |
| Tarayıcı, 5 kullanıcı | 4.390–4.778 ms | 154–293 ms | Dört hedefin dördünde geçti |
| Tarayıcı, 50 VU | Geçerli p95 yok | Geçerli p95 yok | Üretici kapasite kontrolünü geçmedi |

Tarayıcıda 50 eşzamanlı kullanıcıyı üretmek, ölçülen sistemle aynı 8 çekirdekli bilgisayarın kapasitesini zorladı. Önceki 1.750 ms gözlemi geçerli kabul ölçümü değildir. [Kapasite kontrolü](../ortam/testler/wbs6-profile/evidence/calibration6cpu/capacity.json) yeni sistemin dört hedefinde de başarısız oldu. K8 kısmi kaldı. [Yükleme senaryosundaki](../ortam/testler/upload-comparison/2026-12-26/README.md) 50 oturum tek hesaba aittir ve bu tabloya katılmadı.

**Bellek (K10)** projenin açık bir gerilemesidir. İşlemci kullanımı yeni sistemde hiç aşılmadı ve HTML yükünde Moodle'ın çok altında kaldı (ör. katalog, 50 kullanıcı: %395'e karşı %4). Ancak bellek, özellikle veritabanı tarafında, bazı senaryolarda daha yüksek çıktı. Ayrı bir profil, yeni sistemin yükten sonraki ilk dakikada 50 boşta veritabanı bağlantısı ve yaklaşık 130 MiB tuttuğunu, altı dakika sonra 1 bağlantı ve 31 MiB'ye indiğini gösterdi. Bu, modül başına ayrı veritabanı bağlamı ve bağlantı havuzuyla ilişkiyi destekler; tek neden olduğu kanıtlanmadı.

### 5.5 Kullanıcı deneyimi: K11, K12

Altı gerçek katılımcı, iki sistemde aynı beş görevi yaptı (giriş (*Log in*), dersi bulma (*Courses*), ödevi açma (*Assignments*), not defterine ulaşma (*Gradebook*), çıkış (*Log out*)); yarısı önce eski, yarısı önce yeni sistemle başladı. Parantezdekiler ekranların bugünkü İngilizce adlarıdır; ölçüm Türkçe arayüzde yapıldı (§7.1).

| Ölçü | Moodle | Yeni |
| --- | ---: | ---: |
| Toplam süre (34 görev) | 455,2 sn | 336,5 sn (%26 az) |
| Toplam tıklama | 82 | 81 |
| SUS puanı (5 kişi) | 57,0 | 75,0 |
| Görev tamamlama | %94,1 | %85,3 → %97,1 |

SUS puanı yaygın kabul eşiği olan 68'in Moodle için altında, yeni sistem için üstündedir. İlk sonuçta tamamlama eşiğin altındaydı: tam sayılmayan beş görevin dördü aynı nedenden kaynaklanıyordu; çıkıştan sonra kullanıcı giriş sayfası yerine ana sayfaya yönlendiriliyordu. Yönlendirme düzeltildi; tamamlama bu dört oturum başarılı sayılarak %97,1 olarak hesaplandı (oturumlar yeniden koşulmadı). Moodle'da iki katılımcı not defterini bulamadı. Küçük bir kullanılabilirlik testinin tek satırlık bir sorunu nasıl görünür kıldığı bu projenin güzel bir örneğidir.

Erişilebilirlikte (K12) beş eşleştirilmiş sayfada axe-core iki sistemde de WCAG 2.1 AA ihlali bulmadı. Otomatik denetim klavye ve ekran okuyucu kullanımını kapsamaz.

### 5.6 Kod kalitesi ve dağıtım: K5, K13–K15, K18

- **Test kapsamı:** İş mantığı katmanında satır %96,1, dal %87,9. Katmanlı yapı servislerin arayüzlerle test edilmesini, Testcontainers ise gerçek PostgreSQL ile sınanmasını sağladı.
- **Sürdürülebilirlik:** İki sistem de A derecesinde. Fonksiyon başına ortalama bilişsel karmaşıklık 5,54'ten 1,44'e indi, stil ihlali 30'dan 0'a. Ancak tekrar oranı %3,3 ile %3 eşiğini az farkla aştı; her modülün kendi uç, filtre ve yetki sınıfını yazması benzer kod üretmiş olabilir.
- **Kod büyüklüğü:** K15 ölçümünde (06.12.2026) 87.526 satıra karşı 10.202 satır. Arayüz yenilemesi, bildirim modülü ve diğer eklemelerden sonra, aynı kapsam ve araçla 26.12.2026'da 16.999 satır ölçüldü (`b54788c`, [metrik tablosu](mimari-karsilastirma-metrikler.md)); eşik yine karşılanıyor. Bu "aynı işi dokuzda bir satırla yaptık" demek **değildir**: Moodle tarafında modüllerin bütün dosyaları sayılır, yeni sistem yalnız seçilen gereksinimleri uygular.
- **Dağıtım:** Boş veritabanından tek komutla 25 saniyede hazır; imajlar 431 MB'a karşı 569 MB. Buna karşılık yeniden başlatma Moodle'dan yavaştır (11,6 sn'ye karşı 2 sn).

### 5.7 Sonradan eklenen test çalışmaları

**GRD için mutation ve kapsam ölçümü.** Mutation testi koda küçük hatalar ekler ve testlerin kaçını yakaladığına bakar. Mutation puanı yalnız **birim testleriyle** ölçüldü (26.12.2026, [ham özetler](measurements/GRD)); boşluk görülen yerlere test eklenip aynı ölçüm yinelendi. Infrastructure ve Api katmanlarında ise yalnız kapsam, entegrasyon testleriyle bir kez ölçüldü (26.12.2026, GitHub Actions, `c330e1e`):

| Katman | Ölçü | Önce | Sonra |
| --- | --- | ---: | ---: |
| Application (GRD dosyaları) | Mutation | 66/76 (%86,8) | 67/76 (%88,2) |
| Application | Satır · dal | 61/86 · 52/52 | 61/86 · 52/52 |
| Web (`Grd` istemcisi) | Mutation | 94/134 (%70,1) | 107/134 (%79,9) |
| Web | Satır · dal | 177/191 · 87/96 | 180/191 · 90/96 |
| Domain (GRD varlıkları) | Mutation · satır | 0/2 · 0/38 | yinelenmedi |
| Infrastructure (GRD dosyaları, entegrasyon) | Satır · dal | 465/492 (%94,5) · 159/180 (%88,3) | yinelenmedi |
| Api (GRD dosyaları, entegrasyon) | Satır · dal | 80/90 (%88,9) · 17/22 (%77,3) | yinelenmedi |

Domain sonucunun 0 olması bu sınıfların birim testlerinde hiç çalışmamasındandır. Infrastructure ve Api kapsamı **yalnız GRD testleriyle filtrelenerek** (`FullyQualifiedName~Grd`) ölçüldü; tam test paketinin sonucu değildir. Bu iki katmanda **mutation ölçülmedi**; bu tablo K5'in yerini tutmaz.

**AUTH, PLAN ve FILE için mutation ve kapsam ölçümü.** Aşağıdaki sonuçlar arşivdeki ham özetlerden alındı ([AUTH](measurements/AUTH), [PLAN](measurements/PLAN), [FILE](measurements/FILE)). Koşular farklı sürümlerde yapıldı; kapsamları farklı olduğu için satırlar birbiriyle karşılaştırılmamalıdır. 25.12.2026 tarihli birim testi koşularında çalışma kopyasında henüz commit edilmemiş değişiklikler vardı (özetlerde `dirty: true`):

| Modül ve katman | Testler | Sürüm · tarih | Mutation | Satır · dal |
| --- | --- | --- | ---: | ---: |
| AUTH Application (`CapabilityRules.cs`) | Birim | `adfb21e` · 25.12.2026 | 43/77 (%55,8) | 85/85 · 96/96 |
| AUTH Infrastructure | Entegrasyon, tüm paket | `4b989ca` · 28.12.2026 | 97/146 (%66,4) | 186/204 (%91,2) · 78/104 (%75,0) |
| AUTH Web | Birim | `d502e63` · 28.12.2026 | geçerli sonuç yok | 61/101 (%60,4) · 35/48 (%72,9) |
| PLAN Application (`PlanRecommendationService.cs`) | Birim | `adfb21e` · 25.12.2026 | 26/32 (%81,3) | 63/63 · 23/24 |
| PLAN Web | Birim | `d502e63` · 28.12.2026 | geçerli sonuç yok | 77/123 (%62,6) · 29/47 (%61,7) |
| FILE Application | Birim | `adfb21e` · 25.12.2026 | 100/120 (%83,3) | 72/91 (%79,1) · 71/72 (%98,6) |
| FILE Infrastructure | Birim | `dbfbdd9` · 25.12.2026 | 117/703 (%16,6) | 276/819 (%33,7) · 79/312 (%25,3) |
| FILE Infrastructure | Entegrasyon, tüm paket | `f1f0caf` · 25.12.2026 | bu koşuda ölçülmedi | 630/694 (%90,8) · 242/310 (%78,1) |
| FILE Infrastructure | Entegrasyon, yalnız FILE testleri | `db9a5a0` · 27.12.2026 | 460/710 (%64,8) | bu koşuda ölçülmedi |

AUTH Web ve PLAN Web koşularında Stryker bütün geçerli mutantları "kapsanmıyor" saydı ve %0 verdi. Aynı koşularda satır kapsamı %60'ın üzerinde olduğu için bu değer test kalitesinin göstergesi sayılmadı; nedeni henüz bulunmadı. AUTH Infrastructure ölçümü GitHub Actions'ta değil, ayrı bir bulut ortamında aynı betikle (`scripts/measure.py`) yapıldı; 962 entegrasyon testinin tamamı geçti. PLAN'ın Infrastructure katmanı yoktur. FILE yükleme akışının dar kapsamlı ölçümleri ayrı belgededir ([asg-upload-integration.md](asg-upload-integration.md)).

**Yan yana demo.** [`tests/e2e/demo`](../tests/e2e/demo/README.md) Playwright ile eski Moodle'ı solda, yeni sistemi sağda açıp aynı adımları birlikte yürütür (okuma, teslim, notlandırma). Sunumda gösterim aracıdır; kabul testi değildir ve sürekli entegrasyonda çalışmaz.

**Görsel regresyon.** Uçtan uca pakete, on ekranı açık ve koyu temada kayıtlı referans görüntüyle karşılaştıran bir Playwright testi eklendi (`tests/e2e/specs/visual.spec.mjs`). Görünümdeki istenmeyen değişiklikleri yakalar; eski sistemle karşılaştırma yapmaz.

**Raporlama.** Sürekli entegrasyon test sonuçlarını tek bir Allure raporunda toplar ve özellik eşleştirme CSV'lerinden bir [matris paneli](ozellik-eslestirme-paneli.html) üretir (`scripts/feature_matrix.py`).

---

## 6. YZ ile geliştirme süreci ve COCOMO karşılaştırması

### 6.1 YZ nasıl kullanıldı

Kodun tamamı YZ ile yazıldı (Claude Code ve OpenAI Codex); elle geliştirme yapılmadı. YZ beş işte kullanıldı: Moodle kodunu okuyup davranışı özetlemek, gereksinim taslağı çıkarmak, C# kodu üretmek, test senaryosu ve test kodu yazmak, belge taslaklamak. Her adımın bir insan kontrol noktası vardı:

| Çıktı | Kim, neye bakarak onayladı |
| --- | --- |
| Eski kod özeti | Modül sahibi, kaynak dosyayı açıp karşılaştırarak |
| Gereksinim | Modül sahibi, eski sistemde gözlenen davranışla |
| Kod | Modül sahibi (PR) ve sürekli entegrasyon: derleme, test, CodeQL, uçtan uca test |
| Test sonucu | Senaryo eski sistemde gerçekten çalıştırılmadan "geçti" yazılamaz |
| Belge | Modül sahibi; çapraz okuma |

Pratikte işe yarayan çalışma biçimi şuydu: YZ'ye tek seferde "modülü yaz" demek yerine **analiz, tasarım tablosu, örnek bir modülün kodu ve uyulacak arayüzler** verildi ve iş küçük adımlara bölündü. Sabit Moodle revizyonu ve satır atfı zorunluluğu, YZ'nin davranışı tahmin etmesini engelledi.

YZ'nin tipik hataları ve nasıl yakalandıkları:

| Hata | Nasıl yakalandı |
| --- | --- |
| Parola özetinin bcrypt olduğu varsayımı | İnsan sorusu üzerine gerçek veritabanı sorgusu |
| Not defterinde öğretmenin öğrenci gibi listelenmesi | İki sistemin karşılaştırmalı testi |
| Puanlanmamış ödevin not sütununun olmaması | Karşılaştırmalı test |
| Eşzamanlı dosya yazımında yanlış sonuç; silme ve onay yarışları | Eşzamanlılık testi ve plan incelemesi |
| Gizli derslerin öneri listesinde görünmesi | Başka modül sahibinin incelemesi |
| Paket sürümünün önizlemeye çözümlenmesi, eksik `using`, yanlış test verisi | Derleme ve test döngüsü |

Ortak nokta: derleme hataları kendiliğinden düzeldi; **davranış hataları ancak gerçek veriyle, ikinci bir sistemle ya da ikinci bir gözle** bulundu.

### 6.2 Efor: YZ süresi ve COCOMO elle tahmini (K17)

Her modül için YZ ile harcanan süre, aynı kodun elle yazılsaydı gerektireceği eforun Basic COCOMO (organik) tahminiyle karşılaştırıldı: saat = 2,4 × KLOC^1,05 × 152. Boş ve yorum satırları sayılmadı.

| Modül ve kapsam | Satır | YZ süresi (saat) | COCOMO elle (saat) | Oran |
| --- | ---: | ---: | ---: | ---: |
| Ortak altyapı | 729 | ~1 | 261,8 | 0,0038 |
| AUTH | 646 | ~1 | 230,6 | 0,0043 |
| CRS | 1.467 | 2,2 | 545,5 | 0,0041 |
| GRD | 1.262 | ~1,1 | 465,8 | 0,0024 |
| FILE altyapı | 469 | ~1 | 164,7 | 0,0061 |
| FILE kaydetme, indirme, kota | 277 | ~0,5 | 94,8 | 0,0053 |
| FILE temizlik ve ders dosyaları | 1.086 | ~1,0 | 397,8 | 0,0025 |
| AUTH ve CRS kalan gereksinimler | 787 | 3,1 | 283,7 | 0,0109 |
| ASG ödev ve teslim ¹ | 703 | 1,9 | 252,0 | 0,0075 |
| FILE yükleme ve antivirüs ¹ | 286 | 0,8 | 98,0 | 0,0082 |
| ASG dosya teslimi ¹ | 409 | 1,1 | 142,7 | 0,0077 |
| **İlk 8 satır** | **6.723** | **~10,9** | **2.697,7** | **0,0040** |
| **Tüm kod (11 satır, NTF öncesi) ¹** | **8.121** | **14,7** | **3.289,6** | **0,0045** |

¹ Bu üç satırın YZ süresi kayıttan değil, sonradan yapılan yaklaşık hesaptan gelir (ölçülen 8 satırın hızı ile Aslı Ceren'in üç kapsam için kayıtlı, beklemeler dahil toplam süresinin ortası); son satırdaki toplam ve oran bunu içerir. Ana oran, kaydı olan ilk 8 satırın 0,0040'ıdır.

(Toplam satırlarda COCOMO toplam satır sayısına uygulanır; formül doğrusal olmadığı için satırların toplamından farklıdır.)

Oran çarpıcıdır ama dikkatle okunmalıdır. Pay yalnız YZ'nin kod üretme süresidir; analiz, karar, inceleme, test ortamı ve belge eforu içinde değildir. Payda ise bir yazılım projesinin bütün geliştirme eforunu tahmin eden ve bu kadar küçük kodda yüksek sonuç veren bir modeldir. Dürüst ifade "250 kat hızlandık" değil, **"kod yazmak darboğaz olmaktan çıktı"** olur.

### 6.3 Toplam efor (K16)

K16 daha geniş soruyu sorar: ekibin **toplam** eforu, aynı sistemin baştan yazılma tahmininden küçük mü? Proje geneli COCOMO II (bütün faktörler nominal) tahmini, 8.789 satır için 32,09 kişi-ay, yani **4.878 saattir**. Ekibin toplam eforu **165 saattir**; bu, baştan yazma tahmininin %3'üne karşılık gelir. 165 saat tutulan bir efor kaydı değil, commit zamanlarından sonradan yapılan yaklaşık hesaptır; commit'e yansımayan toplantı, okuma ve test süresi görünmez. K16 bu nedenle **Ölçülemedi** kalır; kısmi gösterge, YZ kodlama süresinin aynı kodun COCOMO II tahminine oranıdır (0,0030).

Uygulamada zamanın büyük kısmı kod yazmaya değil şunlara gitti: eski davranışı anlamak, modüller arası sözleşmeleri kararlaştırmak, iki sistemi aynı koşulda çalıştırmak, ölçüm yapmak ve belgelemek.

### 6.4 Yeniden kullanılabilir süreç modeli

Projede izlenen yol, başka dönüşümlere uygulanabilecek sekiz adımlı bir süreç modeli olarak yazıldı ([WBS-7](WBS-7-surec-modeli.md)). Her adımın girdisi, faaliyeti, sorumlusu, çıktısı ve bir sonrakine geçiş koşulu tanımlıdır.

```mermaid
flowchart LR
    A["1. Kapsam seçimi"] --> B["2. Mevcut sistem analizi"] --> C["3. Hedef mimari"] --> D["4. YZ destekli geliştirme"]
    D --> E["5. Veri aktarımı"] --> F["6. Doğrulama"] --> G["7. Kalite değerlendirmesi"] --> H["8. Yeni sisteme geçiş"]
    F -. "fark bulundu" .-> D
```

Modelle birlikte karar ve kontrol listeleri, YZ kayıt şablonu, dönüşüm kaydı şablonu ve aktarılabilirlik notları verilir. Bu projeye özgü olan (Moodle, PHP, .NET) ile her dönüşümde geçerli olan (davranışı sınıflandır, iki sistemi aynı veriyle koş, farkı gizleme) ayrılmıştır.

---

## 7. Sınırlılıklar, sonuç, öğrenilenler

### 7.1 Sınırlılıklar

**Ölçüm sınırları**

- Örnek veri küçüktür (3 ders, 15 kullanıcı); üretim büyüklüğünde veriyle ne performans ne aktarım denendi.
- Performans tek bilgisayarda ölçüldü; tarayıcıda 50 kullanıcılık yük bu donanımın kapasitesini zorladı.
- Davranış koruma 41 senaryoya dayanır. Hata düzeltme oranı, 16 "düzeltilecek" gereksinimin yalnız 2'sini ölçer. [Saklama ve yeniden kullanım deneyleri](../ortam/testler/karsilastirma/evidence/file-retention-reuse/README.md) ayrı protokolle yapıldı. CRS kapsamındaki 12 gereksinim için hata odaklı karşılaştırma eksik.
- Ölçümler farklı revizyonlarda yapıldı ve son sürümde topluca yinelenmedi. Kullanılabilirlik (K11) ve erişilebilirlik (K12) ölçümleri, arayüzün İngilizceye çevrilmesinden (#201) ve renk temasından (#202) önce, Türkçe arayüzde yapıldı. Hocanın kararıyla K11 yeniden koşulmadı. K12'nin otomatik taraması arayüz yenilemesinden sonra 25.12.2026'da yinelendi ve yine 0 ihlal verdi ([kayıt](../ortam/testler/wbs6-k11-k12/NOT.md)).
- Kullanılabilirlik testi 6 katılımcılıdır ve katılımcıların bir kısmı ekip üyesidir.
- K7 güvenlik taraması oturumsuz ve pasiftir (yükleme için ayrıca oturumlu pasif tarama yapıldı, §5.3); ADV ve PLAN yetki ve dinamik tarama kapsamında değildir.
- Bildirim: mobil bildirim ve kişisel tercih yok; anlık sinyal tek sunucu örneği için çalışır (birden çok örnekte ortak bir arka uç gerekir). Moodle ile yan yana karşılaştırılmadı.
- Aktarım aracı eski geri bildirimleri taşımaz; not tablosunda dolu geri bildirim görürse durur. Geri bildirim düz metin gösterilir, Moodle'daki biçimlendirme yoktur.
- COCOMO oranları kesin ölçüm değil göstergedir.
- Karmaşıklık eşiğinin (K13) analiz profilinde etkin olduğu doğrulanamadı.

**Mimari sınırlar**

- Modüller birbirine arayüzlerle bağlanmalıdır, ama 18 sınıf başka modülün `DbContext`'ini doğrudan kullanır (19 kullanım): ADV → CRS ve AUTH, ASG → FILE ve CRS, FILE → CRS, GRD → AUTH ve ASG. Bu modüller, kullandıkları modülün tablo yapısı değişirse etkilenir. Kullanımlar arayüze taşınmadı.
- `ArchitectureTests` bu kullanımları adlandırılmış bir listede tutar; listede olmayan yeni bir kullanım testi düşürür. Test alanlara, özelliklere, kurucu ve metot imzalarına bakar; yalnız metot gövdesinde geçen bir kullanımı yakalamayabilir. Paylaşılan `Persistence` (`AssignmentStore` dışında) ve `Migration` klasörleri kapsam dışıdır.

**Bilinçli sadeleştirmeler**

- Ders başına tek kayıt yöntemi; misafir hesabı yok; gruplar yok.
- Çoklu deneme, grup teslimi, rubrik, ölçek, ders toplam notu yok. Bildirimlerin kapsamı §3.6’da açıklanmıştır.
- Bildirimler yalnız uygulama içindedir (navbar zili); e-posta gönderilmez.
- Dosyada yalnız bilgisayardan yükleme; taslak taşınır, geçersiz ad reddedilir.
- "Tamamlanan dersler" kaydında eşzamanlılık belirteci yok: aynı kayıt aynı anda düzenlenirse son yazım uyarısız kazanır (ekip kararı).
- Geçmiş bir tamamlama girilirken öğrencinin o derste etkin kaydı aranmaz; aksi hâlde dersi bitirip kaydı sona ermiş öğrencinin tamamlaması girilemezdi.

**Üretime geçmeden yapılması gerekenler**

- Ters vekilde eski adres yönlendirmesi ve ID eşlemesi yapıldı (§2.3). Kalanlar: taşınan işlevlerin Moodle'da kapatılması, modül bazlı (artımlı) aktarım, ortak oturum (SSO) ve TLS.
- Güvenlik başlığı katmanı ve oturumlu güvenlik taraması.
- Gerçek veriyle aktarım provası, U-8 prosedürü ve yedekleme planı.
- Danışman atamasını yönetecek ekran (şu an atama yazan bir arayüz yok) ve danışman onayı akışının bağımsız uçtan uca kabulü.

### 7.2 Sonuç

Başta sorulan sorunun cevabı: **Seçilen modüller YZ desteğiyle başka bir dil ve mimaride yeniden yazılabildi.** Giriş, ders, ödev ve not akışı Moodle ile aynı davranıyor; güvenlik bulguları, yanıt süresi, kullanılabilirlik ve kurulum belirgin biçimde iyileşti; iki yeni modül eklendi; veri kayıpları sayılarak ve gerekçesiyle taşındı.

Aynı açıklıkla: davranış koruma hedefi %100'dü, %87,8'de kaldı; bellek kullanımı bazı senaryolarda kötüleşti; kod tekrarı eşiği az farkla aşıldı. Yeni sistem Moodle'ın yerine geçmez; Moodle'ın küçük bir bölümünün modern bir karşılığıdır.

### 7.3 Öğrenilenler

1. **Karşılaştırmalı test, birim testinin göremediğini görür.** Bütün testleri geçen not defteri, Moodle'ın yanına konunca iki hata verdi. Test ikizi, YZ'nin varsayımını doğrulayan bir ayna olabiliyor.
2. **Davranışı önce sınıflandırmak tartışmayı bitirir.** "Korunacak mı, düzeltilecek mi, yeni mi?" sorusu baştan cevaplanınca bir fark çıktığında hata mı karar mı olduğu belliydi.
3. **Sözleşme önce, kod sonra.** Modüller arası arayüzler kararlaştırılınca beş kişi birbirini beklemeden çalıştı; sahte gerçeklemeler gerçekleriyle sorunsuz değişti.
4. **YZ akla yatkın yanlışlar üretir.** Parola biçimi örneğindeki gibi, doğrulanabilecek her varsayım gerçek sistemden doğrulanmalı.
5. **Efor kaydını ilk gün başlatmak gerekir.** Süreç boyunca tutulan kayıt, karşılaştırmayı güçlendirir.
6. **Ölçütleri baştan yazmak dürüstlüğü kolaylaştırır.** Üç ölçüt karşılanmadı ve raporda öyle duruyor.
7. **Küçük kullanıcı testi bile değerlidir.** Altı kişi, hiçbir otomatik testin yakalamayacağı bir çıkış yönlendirmesi sorununu buldu.

Sonraki sürüm için önerilen sıra: son teslim tarihi hatırlatması (ankette en çok istenen), tüm derslerin notlarını tek ekranda gösterme, bellek kullanımının iyileştirilmesi, danışman atama ekranı.

---

## Ekler

Ekler ana metnin sayfa hedefine girmez.

### Ek A. İzlenebilirlik özeti

Her gereksinim; eski sistem kaynağı, yeni kod, test, sonuç ve PR ile [izlenebilirlik matrisinde](izlenebilirlik.md) tutulur.

| Modül | Matristeki gereksinim | Dağılım | Dönüşüm kaydı |
| --- | ---: | --- | --- |
| AUTH | 22 | 9 FR, 11 BR, 2 NFR | [AUTH](donusum/AUTH.md) |
| CRS | 19 | 11 FR, 8 NFR | [CRS](donusum/CRS.md) |
| ASG | 6 | 3 FR, 2 BR, 1 NFR | [ASG](donusum/ASG.md) |
| GRD | 7 | 4 FR, 2 BR, 1 NFR | [GRD](donusum/GRD.md) |
| FILE | 33 | 13 FR, 14 BR, 4 BUG, 2 NFR | [FILE](donusum/FILE.md) |
| ADV | 12 | 7 FR, 4 BR, 1 NFR | [ADV](donusum/ADV.md) |
| PLAN | 6 | 5 FR, 1 NFR | [PLAN](donusum/PLAN.md) |
| **Toplam** | **105** | Yedi modül | [İzlenebilirlik](izlenebilirlik.md) |

NTF yedi modülün dışındadır ve ayrı gereksinim kimliği yoktur; tasarımı [olay sözleşmesindedir](NTF-Ortak-Olay-Sozlesmesi.md).

### Ek B. Karşılaştırmalı test listesi

Ayrıntı ve ham kayıtlar: [WBS-5](WBS-5-karsilastirmali-test.md), `ortam/testler/karsilastirma/evidence/`.

| Test | Senaryo | Sonuç |
| --- | --- | --- |
| T-AUTH-01 | Doğru parolayla giriş | Aynı |
| T-AUTH-02 | Öğrencinin ders ayarlarına erişimi reddedilir | Aynı |
| T-AUTH-03 | Düzenleyen öğretmen ders ayarlarına erişir | Aynı |
| T-AUTH-04 | Askıdaki hesap, askıyı açığa vurmadan reddedilir | Aynı |
| T-AUTH-05 | Yanlış parola reddedilir ve kaydedilir | Aynı |
| T-AUTH-06 | Eşikten sonra hesap kilitlenir | Aynı |
| T-AUTH-07 | Yetki ders bağlamına göre uygulanır | Aynı |
| T-AUTH-08 | Çıkıştan sonra ders açılmaz | Aynı |
| T-AUTH-09 | Zorunlu parola değişikliği | Aynı |
| T-AUTH-10 | Ret yanıtında hata ayıklama bilgisi yok (Y; K1 paydasında değil) | Aynı |
| T-CRS-01 | Ders oluşturma | Aynı |
| T-CRS-02 | Ders adını güncelleme | Aynı |
| T-CRS-03 | Tekrarlanan kısa ad reddedilir | Aynı |
| T-CRS-04 | Ders silme (D) | İki sistemde geçti; hatayı ölçmediği için K2'ye sayılmadı |
| T-CRS-05 | Öğrenciyi derse kaydetme (D) | İki sistemde geçti; K2'ye sayılmadı |
| T-CRS-06 | Kaydı askıya alma | Aynı |
| T-CRS-07 | Dersten çıkarma (D) | İki sistemde geçti; K2'ye sayılmadı |
| T-ASG-01 | Kaydetme, yeniden açma ve gönderme onayı | Aynı |
| T-ASG-02 | Ödev doğru ders ve bölümde görünür | Aynı |
| T-ASG-03 | Teslim eden ve etmeyen listesi | Aynı |
| T-ASG-04 | Kesim tarihinden sonra teslim reddedilir | Aynı |
| T-ASG-05 | Başka öğrencinin teslimi görünmez | Aynı |
| T-GRD-01 | Not girişi ve korunan notlar | Aynı |
| T-GRD-02 | Öğrenci raporu ve gizli not | Aynı |
| T-GRD-03 | Öğretmen not defteri | Aynı (08.12.2026 koşusu) |
| T-GRD-04 | Puan sınırları | Aynı |
| T-GRD-05 | Başka öğrencinin notu görünmez | Aynı |
| T-GRD-06 | Kilitli ve elle değiştirilmiş not ayrımı | Aynı |
| T-FILE-01 | Yükleme ve erişim sınırı | Aynı |
| T-FILE-02 | Taslağın kalıcı kaydı | Fark (bilinçli) |
| T-FILE-03 | Kalıcı dosyayı indirme | Aynı |
| T-FILE-04 | Anonim erişim reddi | Aynı |
| T-FILE-05 | Ders dosyası yönetim yetkisi | Aynı |
| T-FILE-06 | Silinen dosya okunamaz | Aynı |
| T-FILE-07 | Tek içerik, çok kayıt | Aynı |
| T-FILE-08 | Beş günlük etkin taslağın ve genç taslağın korunması, süresi dolanın temizlenmesi (D) | Düzeldi |
| T-FILE-09 | Aynı adlı dosya | Aynı |
| T-FILE-10 | Kota hesabı (D) | Düzeldi |
| T-FILE-11 | Boyut sınırı | Aynı |
| T-FILE-12 | Geçersiz dosya adı | Fark (bilinçli) |
| T-FILE-13 | Boş dosya | Aynı |
| T-FILE-14 | Virüslü dosya | Aynı |
| T-FILE-15 | 50 oturumla indirme (K1 paydasında değil) | Aynı |
| T-FILE-16 | Kesilen yükleme kalıntı bırakmaz (K1 paydasında değil) | Aynı |
| T-ADV-06 | Dolu kontenjanda kayıt reddi | Aynı |
| T-ADV-06-TF | Elle kayıtlı öğrencinin kontenjana sayılması | Fark (bilinçli) |
| T-ADV-BR01 | Kaydı yapan ve zamanın tutulması | Aynı |
| T-ADV-BR02 | Aynı derse ikinci kayıt | Kısmen |
| T-ADV-BR04 | Kayıt ve kontenjan ayarı yetkisi | Kısmen |

### Ek C. ADV ve PLAN kabul testleri

| Test | Konu | Doğrulama | Sonuç |
| --- | --- | --- | --- |
| T-ADV-01 | Ön şart tanımlama | Çalışan sistemde arayüz ve API | Geçti |
| T-ADV-02, 03 | Ön şart kontrolü ve yumuşak uyarı | Çalışan sistemde | Geçti |
| T-ADV-04 | Onay gerektiren derste onaysız kayıt oluşmaz | Entegrasyon ve API testi | Geçti |
| T-ADV-05 | Karar geçmişi | Entegrasyon testi ve hedef veritabanı doğrulaması | Geçti |
| T-ADV-06 | Kontenjan | Çalışan sistemde | Geçti |
| T-ADV-07 | Reddedilen talepte alternatif öneri | Çalışan sistemde | Geçti |
| T-ADV-08 | Yetkisiz onay reddedilir | Entegrasyon ve API testi | Geçti |
| T-PLAN-01–04 | Öneri, engel, uyarı ve dolu ders sınıflandırması | Birim testi ve çalışan sistemde | Geçti |
| T-PLAN-05, 06 | Danışman erişimi ve yetkisiz erişim | Birim testi ve çalışan sistemde | Geçti |

Kayıtlar: [WBS-5 §7–8](WBS-5-karsilastirmali-test.md#7-adv-kabul-testleri-sinem-adv-1--fatma-zehra-adv-2), `ortam/testler/adv-kabul/`.

### Ek D. Kanıt klasörleri

| Konu | Konum (`ortam/testler/` altında) |
| --- | --- |
| Karşılaştırmalı testler | `karsilastirma/`, `asg-grd/`, `legacy-comparison/` |
| ADV kabul testleri | `adv-kabul/` |
| Veri aktarımı | `aktarim/`, `wbs4-auth-crs-gercek/`, `adv-tamamlama-aktarim/`, `asg-grd/aktarim-gercek/` |
| K5 test kapsamı | `wbs6-k5/` |
| K6, K7 güvenlik | `wbs6-k6/`, `wbs6-k7/` |
| K8–K10 performans | `wbs6/`, `wbs6-current5/`, `wbs6-current5-browser6/`, `wbs6-profile/`, `file-nfr01/` |
| K11, K12 | `wbs6-k11/`, `wbs6-k11-k12/` |
| K13–K15 | `wbs6-k13-k14/`, `wbs6-k15/` |
| K16, K18 | `wbs6-k16/`, `wbs6-k18/` |

GRD, AUTH, PLAN ve FILE mutation ve kapsam özetleri `docs/measurements/` altında, modül klasörlerindedir (§5.7).

### Ek E. YZ kayıtları ve hesap yöntemi

- YZ kayıtları: [WBS-3](WBS-3-gelistirme.md) modül bölümleri, [yz-kaydi-seray](yz-kaydi-seray.md), [WBS-4](WBS-4-yeni-islevler-aktarim.md) bölümlerindeki YZ kayıtları, dönüşüm kayıtlarının "YZ kullanımı" bölümleri.
- **Basic COCOMO (K17):** saat = 2,4 × (satır / 1.000)^1,05 × 152. Satırlar `47a4105` revizyonunda sayıldı; `src/` altı, boş ve yorum satırları ile EF Core migration'ları hariç ([WBS-3 §3](WBS-3-gelistirme.md#3-yapay-zekâ-destekli-geliştirme-ve-cocomo-elle-tahmini-karşılaştırması)).
- **COCOMO II (K16):** PM = 2,94 × KSLOC^1,0997, bütün efor çarpanları 1,0; 1 kişi-ay = 152 saat; `558a2ff` revizyonunda 8.789 satır ([WBS-6 §5.2](WBS-6-kalite-olcumu.md#52-bulgular-ve-değerlendirme-k16-k18)).

### Ek F. Süreç modeli kontrol listeleri ve şablonlar

| İçerik | Konum |
| --- | --- |
| Sekiz adımlı süreç modeli | [WBS-7](WBS-7-surec-modeli.md) |
| Şablonlar ve YZ kontrol noktaları | [WBS-7 §3](WBS-7-surec-modeli.md#3-yeniden-kullanılabilir-şablonlar-ve-yz-kontrol-noktaları-i̇rem) |
| Aktarılabilirlik | [WBS-7 §4.3](WBS-7-surec-modeli.md#43-aktarılabilirlik) |
| Dönüşüm kaydı şablonu | [donusum/_sablon.md](donusum/_sablon.md) |
