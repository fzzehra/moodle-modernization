# Dönüşüm kaydı şablonu

> Bu dosyayı `docs/donusum/<MODÜL>.md` adıyla kopyalayın, köşeli parantezli yönergeleri silip doldurun. Yapı, şablondan önce yazılan [CRS kaydı](CRS.md) ve [ASG kaydı](https://github.com/fzzehra/moodle-modernization/blob/199b871f5da0701fe7d96ff77dc7c544927f3047/docs/donusum/ASG.md) ile uyumludur; bu iki kayıt örnek olarak okunabilir ve şablona göre yeniden yazılmaları gerekmez.
>
> Kayıt, hocanın "Siteyi nasıl yeniledik?" sorusunu her özellik için şu zincirle yanıtlar: **Eskide** (Moodle'da nasıldı) → **Yolu** (nasıl dönüştürdük) → **Yenide** (yeni sistemde nasıl) → **Kanıt** (hangi test gösteriyor). Kaynak: WBS-4–7 iş bölümü (01.12.2026).

---

# <MODÜL> dönüşüm kaydı

**Tarih:** GG.AA.YYYY · **Sorumlu:** Ad Soyad  
**İnceleme tabanı:** Moodle 5.3.1, `cfe123f26fc7071981fe949cb16cd5a08a8234f1` · Yeni sistem main, `<40 karakterlik commit>` (#PR).

[Kaydın dayandığı belgeler: WBS-1 modül analizi, WBS-2 tasarım bölümü, WBS-3 geliştirme bölümü, izlenebilirlik, YZ kayıtları. Moodle tablo adlarının öneksiz yazıldığını belirtin.]

## Dönüşümün kapsamı

[İşlevsel dönüşüm: hangi Moodle davranışları alındı, hangi kurallar korundu, hangileri bilinçli olarak değiştirildi veya dışarıda bırakıldı.]

[Teknolojik dönüşüm: Moodle'daki karşılık (PHP 8.3, Moodle DML, `accesslib`, PHP/Mustache, cron, File API) → yeni sistemdeki karşılık (C# / .NET 10, EF Core, ASP.NET Core Identity ve politika tabanlı yetki, Blazor, arka plan görevi, içerik adresli depo). Katmanların (Domain, Application, Infrastructure, Api, Web) bu modülde neyi taşıdığı.]

### Kanıtların okunması

Kanıt türleri her bölümde aynı adla yazılır:

- **Tarihsel:** Daha önce kaydedilmiş koşu (eski sistem karakterizasyonu veya geçmiş yeni sistem koşusu). Tarih ve kaynakla yazılır; bu kayıt için yeniden koşulmuş sayılmaz.
- **Yeni koşu:** Bu kayıt hazırlanırken çalıştırılan koşu. Tarih, revizyon ve sonuç (ör. 35/35 başarılı, 0 atlanan) yazılır.
- **Kaynak testi:** Testin depoda bulunması. Başarılı koşu kanıtı sayılmaz.
- **WBS-5:** Eski ve yeni sistemde aynı senaryoyla yapılan karşılaştırma. Yapılmadıysa "WBS-5 bekliyor" yazılır.

[ASG kaydında bu türler K1, K2, K3 diye etiketlenmiştir. Bunlar yerel etiketlerdir, WBS-1 §6'daki K1–K18 ölçütleri değildir; yeni kayıtlarda yukarıdaki adlar kullanılır.]

## 1. <Özellik adı>

### Eskide

[Moodle'da nasıldı: kaynak dosya ve fonksiyon, satır numarasıyla ([`course/lib.php:1774`][m-ornek]); ilgili tablolar (`course`, `user_enrolments`); davranış, iş kuralları ve sınır durumları. Satır numarası `cfe123f2` revizyonunda doğrulanmadan yazılmaz.]

### Yolu

[Nasıl dönüştürdük: YZ'ye verilen bağlam (WBS-1/2 bölümleri, eski kod, sözleşmeler), alınan kararlar ve kimin onayladığı, insan düzeltmeleri, tasarımdan sapmalar ve gerekçeleri, ilgili PR'lar. Doğrulanamayan insan katkısı veya süre "doğrulanamadı" diye yazılır.]

### Yenide

[Yeni sistemde nasıl: C# sınıfları ve metotları, API uçları (`GET /api/v1/...`), tablolar ve önemli alanlar, kısıtlar, yetki kuralları, hata kodları. Kaynak bağlantılarıyla ([servis][n-ornek]).]

### Kanıt

[Gereksinim ve test kimlikleri (GRD-FR-01 / T-GRD-01), test sınıfı ve metot adları ([test][t-ornek]), kanıt türü (Tarihsel / Yeni koşu / Kaynak testi) ve WBS-5 durumu. Eksik kanıt açıkça yazılır.]

[Her özellik için `## N. <Özellik adı>` bölümünü tekrarlayın. Alt başlıklar yerine ASG kaydındaki gibi kalın satır içi biçim (`**Eskide:** …`) de kabul edilir; bir kayıt içinde tek biçim kullanılır.]

## Kapsam sınırları ve açık değerlendirmeler

| Moodle davranışı | Yeni sistem karşılığı / sınır |
| --- | --- |
| [Taşınmayan veya farklı taşınan davranış] | [Yeni sistemdeki karşılık, bilinçli sadeleştirme gerekçesi ya da açık nokta] |

## YZ kullanımı ve doğrulanabilir insan katkısı

[Kullanılan araçlar ve hangi işte kullanıldıkları; doğrulanabilir insan kararları, onaylar ve düzeltmeler (PR, YZ kaydı bağlantısıyla). Süre yalnızca YZ ile harcanan gerçek süre olarak ve kaynağıyla yazılır; ölçülmediyse "ölçülmedi" yazılır.]

## WBS-5 karşılaştırma durumu

- **Eski sistem gözlemleri:** [Test kimlikleri ve kaynakları]
- **Yeni sistem kanıtı:** [Koşular ve eksikler]
- **WBS-5:** [Tamamlanan karşılaştırmalar ve bağlantıları, ya da "bekliyor" ve karşılaştırmada işaretlenecek farklar]

## Gereksinim, kaynak, uygulama ve test eşleme tablosu

| Gereksinim / konu | Eski kaynak ve veri | Yeni uygulama ve veri | Test eşlemesi | Doğrulanmış sonuç / açık nokta |
| --- | --- | --- | --- | --- |
| [GRD-FR-01; §1] | [[m-ornek]], `tablo` | [[n-ornek]], `tablo` | [[t-ornek]]; T-GRD-01 | [Tarihsel / Yeni koşu sonucu; WBS-5 durumu] |

**YZ çalışma kaydı (GG.AA.YYYY):** [Bu belgeyi hazırlarken kullanılan araç ve yapılan iş; build veya test çalıştırıldıysa sonucu, çalıştırılmadıysa "çalıştırılmadı".]

[Bağlantılar sayfanın sonunda referans biçiminde toplanır. Moodle bağlantıları 40 karakterlik revizyonla yazılır. Önerilen adlar: Moodle için `m-…`, yeni kod için `n-…`, testler için `t-…` (CRS kaydı `m-` ve açıklayıcı adlar, ASG kaydı `M#`/`N#`/`T#` kullanır; ikisi de kabul edilir, bir kayıt içinde tek biçim kullanılır).]

[m-ornek]: https://github.com/moodle/moodle/blob/cfe123f26fc7071981fe949cb16cd5a08a8234f1/public/course/lib.php#L1774
[n-ornek]: ../../src/Moodle.Infrastructure/Courses/CrsService.cs
[t-ornek]: ../../tests/Moodle.IntegrationTests/CrsEndpointTests.cs
