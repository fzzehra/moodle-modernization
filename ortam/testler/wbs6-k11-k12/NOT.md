# WBS-6 K12 erişilebilirlik ölçümü (İrem, 08.12.2026)

- **Ölçüt (WBS-1 §6):** K12 erişilebilirlik. Yöntem: "Otomatik denetimde WCAG 2.1 AA ihlali; axe/Lighthouse". Eşik: kritik ihlal 0 **ve** toplam ihlal ≤ eski.
- **K11 ile ilişki:** WBS-1 §6'da K11 (kullanım kolaylığı) "en az 5 katılımcı ile kullanıcı testi + SUS anketi" gerektirir; bu, gerçek insan katılımcı gerektirdiğinden bu ölçümün kapsamı dışıdır. K11 için görev listesi ve SUS anket şablonu ayrıca hazırlanacak (bkz. ekip mesajı, 07.12.2026). Bu belge yalnızca K12'yi (otomatik denetim) kapsar.
- **Önceki örnek ([T-GRD-06](../../../docs/WBS-1-analiz.md)):** "Eski Moodle kontrolü izole kopyada headless Chrome ile DOM, erişilebilirlik ağacı ve ekran görüntüsü üzerinden yapıldı; insan tarafından yapılan manuel kontrol değildir." Bu ölçüm de aynı ilkeyle, canlı/izole kopya yerine mevcut Docker ortamlarına (`moodle-docker-*`, `docker-modern-*`) karşı, salt okunur sayfa gezintisiyle yapıldı; hiçbir yazma işlemi yok.

## Yöntem

- **Araç:** [axe-core](https://github.com/dequelabs/axe-core) `4.10.3` (`@axe-core/playwright` `4.10.1` ile), Playwright `1.65.2`, Chromium `159.0.8154.6` (headless).
- **Betik:** [scan.mjs](scan.mjs). Her sayfa için `AxeBuilder(...).withTags(["wcag2a","wcag2aa","wcag21a","wcag21aa"]).analyze()` çalıştırılır; WCAG 2.1 AA kapsamındaki kurallarla sınırlıdır (WBS-1 §6'daki eşikle uyumlu).
- **Oturum:** Her sistemde `ogretmen1` / `ogretmen1` (öğretmen rolü) ile giriş yapılır; her sistemde aynı kullanıcı adı/parola kombinasyonu geçerlidir (ortak örnek veri seti).
- **Sayfa kümesi (5 sayfa, eşleştirilmiş):**

  | Sayfa | Eski Moodle (localhost:8000) | Yeni sistem (localhost:8080) |
  | --- | --- | --- |
  | Giriş (oturum açmadan) | `/login/index.php` | `/login` |
  | Pano / ders listesi | `/my/` | `/courses` |
  | Ders görünümü (SENG101) | `/course/view.php?id=2` | `/courses/1` |
  | Ödev görünümü (SENG101 Ödev 1) | `/mod/assign/view.php?id=1` | `/assignments/1` |
  | Not defteri | `/grade/report/grader/index.php?id=2` | `/courses/1/gradebook` |

  Not: SENG101'in kimlik numarası iki sistemde farklıdır (eski `id=2`, yeni `id=1`); eşleştirme kısa ada (`SENG101`) göre yapıldı, sayısal kimliğe göre değil.
- **Ortam:** `docker-compose` ile ayağa kalkan yerel Docker konteynerleri; eski Moodle commit `cfe123f26fc7071981fe949cb16cd5a08a8234f1` (K6/K13-K14 ölçümüyle aynı), yeni sistem commit `ecab2330cd119cb7f508f3bc0f55d383fd7d7a63` (bu ölçümün koşulduğu anki `main`).
- **Doğrulama (gerçek sayfa taranıyor mu?):** Her sayfa taramadan önce URL ve başlık (`page.title()`) kontrol edildi; yeni sistemdeki tüm sayfalar giriş sonrası beklenen içerikle (`ogretmen1` kullanıcı adı, ders adı, "Not defteri" vb.) doğrulandı. Eski sistemde HTML boyutu 240-300 KB (gerçek Moodle arayüzü); yeni sistemde 1-2,5 KB (Blazor Server'ın ürettiği minimal, semantik HTML — framework script'leri hariç gövde içeriği az sayıda etiketten oluşur). Boyut farkı render hatasından değil, iki arayüzün tasarım yoğunluğundaki gerçek farktan kaynaklanır; her iki tarafta da `passes` (axe'ın geçti saydığı kontrol) sayısı sıfırdan büyüktür (ayrıntı: `evidence/*/*.json`).

## Sonuç

| Sayfa | Eski — toplam ihlal | Eski — kritik | Yeni — toplam ihlal | Yeni — kritik |
| --- | ---: | ---: | ---: | ---: |
| login | 0 | 0 | 0 | 0 |
| dashboard | 0 | 0 | 0 | 0 |
| course-view | 0 | 0 | 0 | 0 |
| assignment-view | 0 | 0 | 0 | 0 |
| gradebook | 0 | 0 | 0 | 0 |
| **Toplam** | **0** | **0** | **0** | **0** |

- **Kanıt:** `evidence/eski/<sayfa>.json` ve `evidence/yeni/<sayfa>.json` (axe-core ham çıktısı: `violations`, her ihlal için `impact`/`description`/`help`/etkilenen düğüm sayısı); `evidence/eski/_summary.json` ve `evidence/yeni/_summary.json` özet tablo.

## Karar

- **Kritik ihlal 0 koşulu: karşılandı.** İki sistemde de kritik (`critical`) ihlal yok.
- **Toplam ihlal ≤ eski koşulu: karşılandı.** 0 ≤ 0.
- K12 eşiği bu 5 sayfalık örnekte her iki sistem için de sağlanıyor.

## Kapsam sınırlılığı

- **Sayfa sayısı küçük:** Sadece 5 sayfa tarandı (ortak örnek veri setindeki en temsili akışlar: giriş, pano, ders, ödev, not defteri). Taranmayan sayfalarda (örn. dosya yükleme, katılımcı listesi, admin ekranları, ders düzenleme formları) ihlal çıkma olasılığı dışlanmaz.
- **axe-core kapsam sınırı:** axe-core, WCAG ihlallerinin yaklaşık %30-50'sini otomatik tespit edebildiğini kendi belgelerinde belirtir (klavye tuzakları, odak sırası, anlamsal/bağlamsal etiket kalitesi gibi konular otomatik testle tam yakalanamaz). "0 ihlal" sonucu, bu sayfaların axe-core'un **tespit edebildiği** kural kümesinde sorunsuz olduğu anlamına gelir; WCAG 2.1 AA'ya tam uyum garantisi değildir.
- **Etkileşim testi yok:** Klavye ile gezinme, ekran okuyucu ile gerçek kullanım, odak yönetimi (`blazor-focus-on-navigate` dışında) gibi konular bu betikte test edilmedi; bunlar axe-core'un statik DOM taramasının kapsamı dışındadır.
- **Tek rol:** Tüm sayfalar `ogretmen1` (öğretmen) oturumuyla tarandı; öğrenci/danışman/yönetici arayüzleri (farklı menü/yetki durumları) ayrıca taranmadı.
- **Dinamik içerik:** Boş durum (ör. hiç ödev gönderimi olmayan bir not defteri) ile dolu durum arasındaki fark test edilmedi; mevcut örnek veri setindeki durum taranmıştır.

## Tekrar ölçüm ve Lighthouse eklenmesi (İrem, 25.12.2026, depo HEAD `dbfbdd9`)

**Amaç.** UI geçişi (MudBlazor, bento tema, Fraunces fontu, ders illüstrasyonları, hareketli arka plan, mevsim efektleri, maskot) main'e girdikten sonra axe-core sonucunun değişip değişmediğini görmek ve K12 yöntemine (WBS-1 §6: "axe/**Lighthouse**") eksik olan Lighthouse'u eklemek.

- `scan.mjs` değiştirilmedi; aynı yöntemle, aynı 5 sayfa, aynı `ogretmen1` oturumuyla her iki sistem de yeniden tarandı, `evidence/` üzerine yazıldı. Sonuç 08.12.2026 ile birebir aynı çıktığından (bkz. aşağıdaki tablo) ayrı bir "eski koşu" kopyası tutulmadı; git geçmişinde 08.12.2026 tarihli commit zaten orijinal kanıttır.
- Bu makinede Playwright'ın Chromium ikili dosyası (önbellek temizliği sırasında silinmişti) `npx playwright install chromium` ile geri yüklendi.
- **Lighthouse eklendi** ([lighthouse-run.mjs](lighthouse-run.mjs), `lighthouse` npm paketi, `accessibility` + `best-practices` kategorileri, `--chrome-flags=--headless=new`). Giriş sayfası çerezsiz, diğer 4 sayfa Playwright ile girişten alınan oturum çerezi `--extra-headers` ile Lighthouse Chrome'una geçirilerek tarandı. Chrome ikilisi olarak Playwright'ın kurduğu "Chrome for Testing" (`chromium-1255`) kullanıldı — bu makinede ayrı bir Chrome kurulumu yoktu.

### axe-core sonucu (tekrar)

| Sayfa | Eski — toplam ihlal | Yeni — toplam ihlal |
| --- | ---: | ---: |
| login | 0 | 0 |
| dashboard | 0 | 0 |
| course-view | 0 | 0 |
| assignment-view | 0 | 0 |
| gradebook | 0 | 0 |

UI geçişi sonrası da **0 ihlal, 0 kritik** — 08.12.2026 ile aynı. K12 "Karşılandı" durumu değişmedi.

### Lighthouse sonucu (yeni, accessibility / best-practices, 0-100)

| Sayfa | Eski | Yeni |
| --- | ---: | ---: |
| login | 100 / 100 | 100 / 96 |
| dashboard | 100 / 96 | 100 / 96 |
| course-view | 100 / 100 | 100 / 96 |
| assignment-view | 99 / 100 | 100 / 96 |
| gradebook | 100 / 96 | 100 / 96 |

**Değerlendirme.** Lighthouse erişilebilirlik puanı yeni sistemde 5 sayfanın 5'inde **100**; eski sistemde 4'ü 100, biri (assignment-view) 99. Bu, axe-core sonucuyla tutarlı (ikisi de "neredeyse mükemmel" diyor) ama aynı şey değil: Lighthouse kendi erişilebilirlik denetçisini kullanır (axe-core'un bir alt kümesini temel alır ama birebir aynı kural seti değildir), bu yüzden axe-core "0 ihlal" derken Lighthouse'un 99/100 vermesi çelişki değildir — farklı ağırlıklandırma/kural kapsamı. `best-practices` puanı erişilebilirlik ölçütü değildir (HTTPS, konsol hatası, kullanımdan kalkmış API gibi konular); yeni sistemde sabit 96, eski sistemde 96-100 arası — ikisi de iyi, fark anlamlı değil.

**Kanıt:** `evidence/` (axe-core, tekrar koşu) ve `evidence-lighthouse/eski/`, `evidence-lighthouse/yeni/` (Lighthouse ham JSON raporları + `_summary.json`).

**Ek sınırlılık (bu tekrar koşuya özgü):** Lighthouse'a oturum çerezi `--extra-headers` ile geçirildi; bu, tarayıcıda gerçek bir oturum açma akışından farklıdır ve bazı istemci taraflı davranışları (ör. ilk yüklemede çerez olmadan yönlendirme) yakalamaz. Performans kategorisi bilinçli olarak ölçülmedi (K8/K9/K10 kapsamında ayrı ölçülüyor, bkz. Aslı Ceren'in bölümü); yalnızca `accessibility` ve `best-practices` çalıştırıldı.
