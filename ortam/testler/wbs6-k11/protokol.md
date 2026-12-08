# WBS-6 K11 kullanım kolaylığı — görev listesi ve test protokolü (İrem, 08.12.2026)

- **Ölçüt (WBS-1 §6):** K11 kullanım kolaylığı. Yöntem: "Kullanıcı testi (en az 5 katılımcı, iki sistemde aynı görevler), SUS anketi". Eşik: tamamlama ≥ %90; süre ve tıklama ≤ eski; SUS ≥ 68.
- **Neden otomatik yapılamıyor:** Bu ölçüt gerçek insan katılımcı ister; K12'den (axe-core, otomatik) farklı olarak YZ tarafından üretilemez. Bu belge, ekibin gerçek katılımcılarla uygulayacağı protokolü ve veri toplama şablonunu verir.
- **Kapsam:** Hem eski Moodle (localhost:8000) hem yeni sistem (localhost:8080), aynı 5 görev, aynı hesap (`ogretmen1` / `ogretmen1`, öğretmen rolü). Sayfa kümesi, K12'de ([ortam/testler/wbs6-k11-k12](../wbs6-k11-k12/NOT.md)) kullanılanla aynıdır; böylece iki ölçüt aynı arayüz yüzeyini kapsar.

## Katılımcılar

- **En az 5 katılımcı** (WBS-1 §6 eşiği). Ekip üyeleri dışından biri bulunabilirse tercih edilir (önyargısız sonuç için), ama ekip üyeleri de katılımcı olabilir.
- **Sıralama (sırayı dengelemek için):** Katılımcıların yarısı önce **eski**, sonra **yeni** sistemde görevleri yapar (A grubu); diğer yarısı önce **yeni**, sonra **eski** yapar (B grubu). Bu, "ikinci denediği sistemde daha hızlı olma" etkisini iki sisteme eşit dağıtır. 5 katılımcıda 3/2 veya 2/3 bölünebilir.
- Her katılımcı iki sistemde de **aynı 5 görevi** yapar ve her sistem için **ayrı bir SUS anketi** doldurur (toplamda katılımcı başına 2 SUS formu).

## Görevler (iki sistemde de aynı)

Kolaylaştırıcı (facilitator) her görevi sözlü/yazılı olarak verir, katılımcıya nasıl yapacağını söylemez. Katılımcı "bitirdim" dediği an veya **2 dakika** dolduğunda görev sona erer (2 dakikada bitmeyen görev "tamamlanamadı" sayılır).

| # | Görev metni (katılımcıya okunur) | Başarı ölçütü (facilitator için) |
| --- | --- | --- |
| T1 | "Sisteme `ogretmen1` kullanıcı adı ve `ogretmen1` parolasıyla giriş yapın." | Oturum açılır, pano/ana sayfa görüntülenir. |
| T2 | "Programlamaya Giriş (SENG101) dersini bulup açın." | SENG101 ders sayfası görüntülenir. |
| T3 | "Bu derste 'Ödev 1' isimli ödevi bulup açın." | Ödev detay/görünüm sayfası açılır. |
| T4 | "Bu dersin not defterini (notların listelendiği sayfayı) açın." | Not defteri / notlar tablosu görüntülenir. |
| T5 | "Sistemden güvenli bir şekilde çıkış yapın." | Oturum kapanır, giriş sayfasına dönülür. |

- Görevler kasıtlı olarak **sayfa adlarıyla değil, kullanıcı amacıyla** yazıldı ("ödevi bulun", "not defterini açın") — katılımcı menüyü kendi keşfeder; bu, kullanılabilirliği gerçekten ölçer.
- İki sistemde SENG101'in sayısal kimliği farklıdır (eski `id=2`, yeni `id=1`); katılımcıya kimlik verilmez, sadece ders adı söylenir.

## Ölçülecek veriler (her görev × her katılımcı × her sistem için)

1. **Tamamlandı mı?** (evet / hayır — 2 dakikada bitmezse veya katılımcı "bulamıyorum, bırakıyorum" derse hayır)
2. **Süre (saniye):** Görev metni okunduğu andan "bitirdim" dediği ana kadar (veya 2 dakika sınırına kadar).
3. **Tıklama sayısı:** Görev sırasında yapılan fare tıklaması / dokunma sayısı (klavyeye yazma hariç; metin kutusuna yazı girme tek bir "alana girme" olarak sayılır, karakter sayılmaz).
4. **Not (opsiyonel):** Katılımcının tereddüt ettiği, yanlış yere tıkladığı veya şikayet ettiği yer.

Kolaylaştırıcı bu dört alanı [sonuc-sablonu.csv](sonuc-sablonu.csv)'a doldurur. Bir kişi kronometre/tıklama sayımı yaparken ekranı kaydetmek (ekran kaydı) sayımı kolaylaştırır ama zorunlu değildir.

## SUS anketi

Her katılımcı, **her sistem için ayrı ayrı**, görevleri o sistemde bitirdikten hemen sonra [sus-anketi.md](sus-anketi.md)'deki 10 soruyu doldurur. Puanlama ve eşik (≥ 68) o dosyada açıklanmıştır.

## Analiz (tüm katılımcılar toplandıktan sonra)

1. **Tamamlama oranı** (sistem başına): tamamlanan görev sayısı / toplam görev sayısı (katılımcı × görev). Eşik: ≥ %90.
2. **Süre ve tıklama:** Görev başına ortalama (veya medyan) süre ve tıklama, eski ve yeni sistem için ayrı ayrı hesaplanır. Eşik: yeni ≤ eski (görev bazında veya genel ortalama olarak raporlanabilir).
3. **SUS puanı:** [sus-sonuc-sablonu.csv](sus-sonuc-sablonu.csv)'a girilen puanlardan katılımcı başına her sistem için tek bir SUS puanı (0-100) hesaplanır; sistem başına katılımcılar arası ortalama alınır. Eşik: yeni ≥ 68.
4. Sonuçlar bu klasöre `NOT.md` olarak (diğer K-ölçütleriyle aynı formatta) yazılır ve `docs/WBS-6-kalite-olcumu.md` §3'teki K11 satırı doldurulur.

## Pratik notlar

- Docker ortamları (`moodle-docker-*` ve `docker-modern-*`) ayakta ve `ogretmen1` hesabı iki sistemde de aktif olmalı (K12 ölçümünde doğrulandı, bkz. [wbs6-k11-k12/NOT.md](../wbs6-k11-k12/NOT.md)).
- Katılımcıya sistemlerden hangisinin "eski" hangisinin "yeni" (yani hangisinin bizim yazdığımız sistem) olduğu söylenmemeli; önyargıyı azaltır. Ekranlarda "moodlelab" ve "Moodle (yeni)" yazıyor, bu nedenle tam kör test değildir — ama en azından "bu bizim projemiz, diğeri eski" diye vurgulanmamalı.
- Katılımcı testinden önce kısa bir "bu bir kullanılabilirlik testidir, siz test edilmiyorsunuz, sistem test ediliyor" açıklaması yapılması önerilir (katılımcı kaygısını azaltır, SUS puanını etkileyebilir).
