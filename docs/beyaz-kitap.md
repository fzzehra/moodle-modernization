# Yapay zekâ destekli yeniden yazma: tekrarlanabilir bir modernizasyon yöntemi

**Yazar:** İrem Yavuz · **Tarih:** 27.12.2026 · **Dayanak:** main `fffe79b` ve sonrası (NTF dahil)

## Özet

Bu belge şu soruya cevap arar: **büyük ve olgun bir web uygulaması, yapay zekâ (YZ) desteğiyle başka bir dile ve mimariye, davranışı korunarak ve kalitesi ölçülerek yeniden yazılabilir mi — ve bu yöntem tekrarlanabilir mi?** Beş kişilik bir ekip, Moodle 5.3.1'in (PHP, ~300 bin satır üretim kodu) seçilmiş modüllerini C# / .NET 10 üzerinde, kodun tamamını yapay zekâ ile üreterek yeniden yazdı; insan katkısı bağlam verme, karar alma, inceleme ve düzeltmeydi. Sonuç: 18 kalite ölçütünün 11'i karşılandı, 3'ü karşılanmadı, 3'ü kısmen, 1'i ölçülemedi — yani yöntem **işe yarıyor ama sihirli değil**: ölçülebilir, bazı yerlerde başarısız olabilen, ama tekrarlanabilir bir süreç üretiyor. Bu belge, o sürecin hangi parçalarının teknolojiye özgü, hangilerinin genel olduğunu ayırmayı amaçlar.

## 1. Yöntem: on ilke, tek döngü

Modernizasyon süreci baştan on ilkeye dayandı ([WBS-2 §6.1](WBS-2-tasarim.md#61-modernizasyon-yaklaşımı)): mevcut davranışın referans alınması, kodun dönüştürülmesi değil yeniden yazılması, gereksinim odaklı çalışma, modüler mimari, bağımsız veri modeli, güvenli geliştirme, kademeli (küçük, izlenebilir) görevler, YZ destekli geliştirme, **uzman doğrulaması** (YZ çıktısı doğrudan kabul edilmez) ve uçtan uca izlenebilirlik. Bu ilkelerin hiçbiri C#'a, .NET'e veya Moodle'a özgü değildir; hedef dil ve kaynak sistem değişse de aynı kalır.

Günlük uygulamada bu ilkeler tek bir döngüye indirgendi — [entegre IDE yapısı](mimari/entegre-ide-yapisi.md) belgesinde ayrıntılandırılan **oku → değiştir → aynı ortamda çalıştırıp doğrula → gerekirse düzelt → commit → CI kapısı** döngüsü. Buradaki kritik ayrım şudur: YZ ajanı (bu projede Claude Code) kodu yalnız *önermedi*, aynı dosya sistemine, kabuğa ve git deposuna doğrudan erişerek **kendi ürettiği kodu kendi çalıştırıp test etti**. İnsan, her üretilen kod parçasının çalışıp çalışmadığını elle doğrulamak yerine, zaten çalıştırılmış/test edilmiş bir diff'i inceledi. [WBS-2 §4.1](WBS-2-tasarim.md#41-hangi-adımda-hangi-model) adım adım hangi işte (kod okuma, gereksinim taslağı, kod üretimi, test senaryosu, dokümantasyon) hangi girdinin verildiğini ve hangi çıktının beklendiğini tanımlar; [§4.2](WBS-2-tasarim.md#42-uzman-kontrol-noktaları) her adımın hangi kontrol noktasından (modül sahibinin incelemesi + CI'ın zorunlu kontrolleri) geçmeden `main`'e giremeyeceğini. Hiçbir YZ çıktısı bu kapıdan geçmeden birleştirilmedi — 286 PR'ın tamamı bu kuralla işlendi.

Bu yapının bir diğer somut çıktısı, YZ çalışma süresinin ayrı kaydedilmesidir ([WBS-2 §4.3](WBS-2-tasarim.md#43-kayıt-şablonu)): her modül sahibi, hangi adımda hangi modeli, hangi bağlamla, ne kadar insan ve ne kadar YZ süresiyle kullandığını kaydeder. Bu kayıtların COCOMO II tahminiyle karşılaştırması (K16/K17, [WBS-2 §4.4](WBS-2-tasarim.md#44-yapay-zekâ-destekli-geliştirme-eforunun-cocomo-tahminiyle-karşılaştırma-tasarımı)) kesin bir üretkenlik oranı vermedi — ekibin toplam eforu (analiz, tasarım, test, belge) ayrıca kaydedilmediği için K16 "ölçülemedi" olarak kapandı — ama kayıtlı YZ kodlama süresinin (~11 saat, 8 satırlık örneklemde) aynı kodun elle tahmini COCOMO süresine (~2.698 saat) oranı 0,0040 çıktı. Bu oran kesin bir ölçüm değil bir göstergedir (COCOMO küçük kod tabanlarında yüksek tahmin verir); ama yöntemin "YZ her şeyi otomatik yapıyor" iddiasından çok "YZ, disiplinli bir döngü içinde çalıştırılırsa saatler mertebesinde iş çıkarabiliyor, insan denetimi ölçülebilir kalıyor" bulgusunu destekler.

## 2. Dil ve araçtan bağımsızlık

Yukarıdaki döngüde dile özgü olan tek şey 3. adımdaki komutlardır (`dotnet build/test` yerine `mvn`, `npm test`, `pytest`, `go test` olabilir). Döngünün kendisi — ajanın kodu okuyup değiştirmesi, aynı ortamda derleyip test etmesi, insanın yalnız görev tanımı ve PR incelemesinde devreye girmesi, CI kapısının otomatik ve insan onayından bağımsız olması — hedef dilden bağımsızdır. Bunun kanıtı projenin kendi içinde de var: ekip Claude Code'u hem C#/.NET üretim kodu, hem Python (ölçüm betikleri, `scripts/measure.py`, `quality/scripts/scope.py`), hem JavaScript/TypeScript (Playwright testleri, axe-core ve Lighthouse betikleri), hem Bash/PowerShell (Docker, CI betikleri) için aynı yöntemle kullandı — dört farklı dil ekosisteminde aynı oku-değiştir-doğrula-committe döngüsü işledi, çünkü döngünün kendisi bir dile değil ajanın araç erişimine (dosya sistemi, kabuk, git) bağlıdır.

Modelden bağımsızlık da gözlemlendi: ekip içinde hem Claude Code (Claude Sonnet ailesi) hem OpenAI Codex kullanıldı ([WBS-2 §4.1](WBS-2-tasarim.md#41-hangi-adımda-hangi-model)); yöntem belirli bir modele veya sağlayıcıya bağlı değildir — gereken şey, ajanın gerçek bir geliştirme ortamında (dosya + kabuk + sürüm kontrolü) çalışabilmesidir.

## 3. Büyük sistemlere uygulanabilirlik: ölçek neyi değiştirir, neyi değiştirmez

Bu projede yeniden yazılan kapsam kasıtlı olarak sınırlıydı: yedi modül (AUTH, CRS, ASG, GRD, FILE, ADV, PLAN), K15 ölçümüne göre 06.12.2026'da 10.202 satır, arayüz yenilemesi ve bildirim modülü (NTF) eklendikten sonra 26.12.2026'da 16.999 satır ([final-rapor.md §5.6](final-rapor.md#56-kod-kalitesi-ve-dağıtım-k5-k13k15-k18)). Büyük bir sisteme (örneğin Moodle'ın tamamına, yüz binlerce satırlık bir kurumsal uygulamaya) aynı yöntem uygulansa, döngünün kendisi değişmez — değişen şey ölçektir:

- **CI kapısının kapsamı büyür**, döngüsü değişmez. Daha fazla modül, daha fazla test, daha fazla mimari kural testi demektir; ama "insan onayı + otomatik kontrol olmadan main'e giremez" kuralı aynı kalır.
- **Modüler sınırlar daha kritik hale gelir.** Bu projede modüllerin (AUTH, CRS, ASG, GRD, FILE, ADV, PLAN, NTF) kodu her katmanda ayrı tutuldu; testler ise modül başına değil, ortak birim ve entegrasyon test projelerindeydi; mimari kural testleri (bu belgenin yazarının eklediği NTF izolasyon kuralı dahil) bu sınırların derleme zamanında değil ama CI'da otomatik denetlenmesini sağladı. Büyük bir sistemde modül sayısı artınca, bu tür otomatik sınır denetimi olmadan YZ'nin farklı modüller arasında istenmeyen bağımlılık üretmesi riski artar — küçük projede fark edilmeyen bir ihlal, büyük projede birikip mimariyi bozabilir.
- **Efor ölçümü modül bazında paralelleşir, toplamda doğrusal büyümez tahmin edilir.** K16/K17'deki COCOMO karşılaştırması modül bazında yapıldı (her modül sahibi kendi YZ süresini ayrı kaydetti); bu yöntem modül sayısı arttıkça da çalışır çünkü ölçüm birimi "proje" değil "modül + katman"dır (bkz. `scripts/measure.py`'ın modül+katman+suite granülaritesi).
- **Bağımsız doğrulama kuralı ölçekle daha önemli hale gelir.** Bu projede bir modülü yazmayan birinin WBS-5 karşılaştırmasını koşturması kuraldı (ör. AUTH'un WBS-5 koşusu henüz bağımsız değil, bu açıkça işaretlendi — bkz. [donusum/AUTH.md](donusum/AUTH.md) "WBS-5 bekliyor"). Büyük bir sistemde modül sayısı arttıkça, "yazan kişi kendi kodunu da doğruladı" riskine düşmemek için bu çapraz doğrulama disiplini daha sıkı uygulanmalıdır.

Kısacası: yöntem küçük projede de büyük projede de aynı — fark, otomasyonun (CI, mimari kural testleri, modül bazlı ölçüm) ne kadarının baştan kurulduğudur. Küçük projede eksik bir otomasyon fark edilmeyebilir; büyük projede aynı eksiklik hızla mimari erozyona dönüşür.

## 4. Örnek: olay tabanlı bir modülün sonradan eklenmesi (NTF)

Yöntemin modülerliğini ve ölçeklenebilirliğini somut gösteren bir örnek, bildirim modülünün (NTF) projeye *sonradan* eklenmesidir. Diğer yedi modül zaten yazılmışken, ekip önce ortak bir olay sözleşmesi tanımladı ([NTF-Ortak-Olay-Sözleşmesi.md](NTF-Ortak-Olay-Sozlesmesi.md)): hangi beş olayın (ödev oluşturuldu, ödev teslim edildi, ödev notlandı, kayıt talebi oluşturuldu, kayıt talebi karara bağlandı) hangi alanlarla yayınlanacağı. "Teslimin alındığı" bilgisi ayrı bir olay değildir — NTF aynı "ödev teslim edildi" olayından hem öğretmen bildirimini hem öğrencinin teslim onayını üretir. Ardından NTF modülü bu sözleşmeye göre yazıldı ve son olarak her modül sahibi, NTF'nin kendisini hiç tanımadan **kendi olayını** sözleşmeye göre yayınladı. Bu mimari kuralı (modüller NTF'yi doğrudan tanımaz, yalnız olay yayınlar) otomatik denetleyen bir test eklendi ([ArchitectureTests.cs](../tests/Moodle.UnitTests/ArchitectureTests.cs)). Eklenen şey tek satırlık bir olay yayınından ibaret değildi: örneğin GRD modülü, bir notun ilk kez mi verildiğini, güncellendiğini mi, yoksa yalnız geri bildirimin mi değiştiğini ayırt eden ayrı bir kural ve bu kuralı doğrulayan testler yazdı (bildirim görünürlük denetimine de tabidir — not gizliyken bildirim gitmez). Yani her modül kendi bildirim mantığını yazdı, ama **hiçbiri NTF'nin iç yapısını tanımadı**; bu, "büyük sistemlere uygulanabilirlik" iddiasının küçük ölçekte test edilmiş hâlidir — yeni bir çapraz-kesen işlev (bildirim), mevcut modüllerin birbirini veya NTF'yi tanımasını gerektirmeden, olay tabanlı bir sözleşmeyle eklenebildi.

## 5. Sonuçlar ve sınırlılıklar

Baştan belirlenen 18 kalite ölçütünün (K1–K18) tam sonucu aşağıdadır; ayrıntılı yöntem ve kanıtlar [final-rapor.md §5.2](final-rapor.md#52-k1k18-sonuçları)'dedir. Ölçümler farklı tarihlerde ve revizyonlarda yapıldı; tablo tek bir sürüme ait değildir.

| Ölçüt | Eşik | Karar |
| --- | --- | --- |
| K1 Davranışın korunması | %100 | **Karşılanmadı** (36/41, %87,8) |
| K2 Hataların düzeltilmesi | %100 | Kısmi (ölçülen iki senaryoda 2/2) |
| K3 Hatalı girdide 5xx | 0 | Karşılandı |
| K4 Yetkisiz erişim reddi | %100 | Karşılandı |
| K5 Test kapsamı | satır ≥%80, dal ≥%60 | Karşılandı (satır %96,1, dal %87,9) |
| K6 Statik güvenlik | yüksek/kritik 0 | Karşılandı |
| K7 Dinamik güvenlik | yüksek 0 | Karşılandı |
| K8 Yanıt süresi | ≤ eski | Kısmi (donanım sınırlılığı) |
| K9 Yük altında hata | <%1 | Karşılandı (ölçülen kapsamda) |
| K10 Kaynak kullanımı | ≤ eski | **Karşılanmadı** (bellek yüksek) |
| K11 Kullanım kolaylığı | tamamlama ≥%90, SUS ≥68 | Karşılandı |
| K12 Erişilebilirlik | kritik 0 | Karşılandı |
| K13 Sürdürülebilirlik | tekrar ≤%3 | **Karşılanmadı** (%3,3) |
| K14 Standartlara uyum | 0 ihlal | Karşılandı |
| K15 Kod büyüklüğü | ≤ eski | Karşılandı (87.526 → 10.202–16.999 satır) |
| K16 Toplam efor | gerçek < tahmin | Ölçülemedi (~165 saat / 4.878 saat tahmin, kısmi gösterge) |
| K17 YZ eforu / COCOMO | raporlanır, eşik yok | Kısmi (örneklemde oran 0,0040) |
| K18 Dağıtılabilirlik | tek komut | Karşılandı |

Yöntemle ilgili çıkarımlar:

- **İşe yaradı, ama her yerde değil.** K1 (davranışın birebir korunması) %87,8 ile eşiği (%100) karşılamadı; K13 (kod tekrarı) %3,3 ile eşiği (%3) az farkla aştı. Yani "YZ ile yeniden yazılan kod otomatik olarak orijinaliyle özdeş davranır" iddiası **desteklenmedi** — fark, insan incelemesinin (uzman kontrol noktaları) yakalayabildiği kadarıyla sınırlıdır.
- **Ölçüm disiplini, yöntemin güvenilirliğinin kendisidir.** Bu proje boyunca birden fazla kez bir ölçüm aracının kendisinde hata bulundu ve düzeltildi (ör. bu yazarın `scripts/measure.py`'daki yanlış-pozitif mutation-scope hatasını düzeltmesi) — yöntem yalnız kod üretimini değil, **kod hakkındaki iddiaları doğrulayan araçları da** aynı titizlikle doğrulamayı gerektirir.
- **Sınırlılık:** Bu çalışma tek bir kaynak dil (PHP), tek bir hedef dil (C#) ve orta ölçekli bir kapsamla (26.12.2026 itibarıyla 16.999 satır, §3) sınırlıdır. §3'teki ölçeklenebilirlik iddiaları gözleme değil çıkarıma dayanır; gerçek bir büyük-ölçek denemesi yapılmadı.

**Sonuç:** Yapay zekâ destekli yeniden yazma, disiplinli bir döngüye (oku-değiştir-doğrula-committe-CI kapısı), açık kontrol noktalarına ve ölçülebilir kriterlere oturtulduğunda tekrarlanabilir bir yöntemdir — ama otomatik mükemmellik değil, **ölçülebilir ve düzeltilebilir bir süreç** üretir. Yöntemin taşınabilirliği dile değil bu döngüye bağlıdır; büyük sistemlere uygulanabilirliği ise döngünün etrafına ne kadar otomasyon (CI, mimari kural testleri, modül bazlı ölçüm, bağımsız doğrulama) kurulduğuna bağlıdır.

## Kaynaklar

- [final-rapor.md](final-rapor.md) — tam sonuç raporu, K1–K18 ayrıntıları ve kanıtları
- [WBS-2-tasarim.md §4](WBS-2-tasarim.md#4-yapay-zekâ-kullanım-yaklaşımı-i̇rem), §6.1 — YZ kullanım yaklaşımı ve modernizasyon ilkeleri
- [mimari/entegre-ide-yapisi.md](mimari/entegre-ide-yapisi.md) — YZ ajanının geliştirme ortamına entegrasyonu, diyagram
- [NTF-Ortak-Olay-Sozlesmesi.md](NTF-Ortak-Olay-Sozlesmesi.md) — bildirim modülünün olay sözleşmesi
- [izlenebilirlik.md](izlenebilirlik.md) — gereksinim–kod–test izlenebilirlik matrisi
- [tests/Moodle.UnitTests/ArchitectureTests.cs](../tests/Moodle.UnitTests/ArchitectureTests.cs) — otomatik mimari kural testleri
- [mimari/C4-diyagramlari.md](mimari/C4-diyagramlari.md) — eski ve yeni sistemin C4 mimari diyagramları (NTF dahil)
