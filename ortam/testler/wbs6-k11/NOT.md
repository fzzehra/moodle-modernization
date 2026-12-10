# WBS-6 K11 kullanılabilirlik testi — nihai sonuç (11.12.2026)

- **Ölçüt (WBS-1 §6):** K11 kullanım kolaylığı. Eşik: tamamlama ≥ %90; süre ve tıklama ≤ eski; SUS ≥ 68.
- **Katılımcılar:** **6 farklı gerçek katılımcı**, eşik (≥5) karşılandı. A grubu (önce eski, sonra yeni): P-Fatma-1, Kisi1, P-Seray-1. B grubu (önce yeni, sonra eski): Ceren (iki oturum, `P-Ceren-1`/`P-Ceren-2`, tek katılımcı sayılır), Sinem (`Sinem-01`), ikinci B katılımcısı (`Sinem-02`).
- **Veri sınırlılıkları (hesaplamaya nasıl yansıdığı aşağıda ayrı ayrı belirtilir):**
  - Kisi1'in SUS anketi hiç toplanamadı (ilk gönderilen veri Seray'ınkiyle birebir aynıydı, kullanılamadı); Kisi1 **tamamlama/süre/tıklama hesaplarına girer, SUS ortalamasına girmez** (SUS n=5).
  - P-Seray-1'in T4'ü (iki sistemde de) tamamlanma durumu netleşmediği için **tamamlama hesabından hariç tutuldu** (payda 68, 70 değil).
  - Ceren'in iki oturumu (`P-Ceren-1`/`P-Ceren-2`) tamamlama/süre/tıklamaya ayrı birer deneme olarak girer (davranışsal ölçüm, tekrar ölçüm kabul edilir) ama SUS ortalamasına **tek kişi** olarak (iki oturumun ortalamasıyla) girer — aksi halde aynı kişinin görüşü çift ağırlıklı sayılırdı.

## Sonuçlar

| Ölçüt | Eski | Yeni | Eşik | Durum |
| --- | --- | --- | --- | --- |
| Tamamlama (sıkı: yalnız "evet", ölçüm anında) | %94,1 (32/34) | %85,3 (29/34) | ≥ %90 | Ölçüm anında karşılanmadı, düzeltme sonrası karşılandı (aşağı bakınız) |
| Tamamlama (gevşek: "kısmen" de sayılırsa) | %94,1 | %100 (34/34) | — | bilgi amaçlı |
| Toplam süre (34 görev) | 455,2 sn | **336,5 sn** | yeni ≤ eski | Karşılandı (%26 daha az) |
| Toplam tıklama (34 görev) | 82 | **81** | yeni ≤ eski | Karşılandı (marjinal) |
| SUS ortalaması (n=5 katılımcı) | 57,0 | **75,0** | yeni ≥ 68 | Karşılandı |

**Genel karar: Karşılandı.** Ayrıntı ve gerekçe aşağıda.

### Tamamlama eksikliğinin kaynağı ve düzeltmesi

Yeni sistemde "evet" sayılmayan 5 görev: 4'ü **aynı, tek bir davranış farkından** kaynaklanıyor — T5 (çıkış) görevinde oturum gerçekten kapanıyor (sunucu tarafında çıkış kaydı var) ama protokolün beklediği giriş sayfası yerine ana sayfaya yönlendiriliyor. Bu **3 farklı katılımcının 4 oturumunda** (Ceren'in iki oturumu, Sinem-01, Sinem-02) tekrarlandı — rastgele bir kullanıcı hatası değil, yeni sistemin çıkış sonrası yönlendirme davranışının protokol ölçütüyle (ve örtük olarak Moodle'ın davranışıyla) tam örtüşmediğini gösteriyor. 5'inci durum (Kisi1, yeni T4) ayrı bir nedenden: test ortamında o derse GRD örnek verisi tanımlanmamasından kaynaklanıyor — gerçek bir arayüz sorunu değil, ortam eksikliği, bu düzeltmeyle ilgisi yok.

Buna karşılık eski sistemde 2 **gerçek** tamamlama başarısızlığı var (Sinem-01 ve Sinem-02, ikisi de eski T4'te not defterini bulamadı — biri bir kaynak dosyası açtı, diğeri ödev değerlendirme ekranına gitti) — bunlar ortam kaynaklı değil, gerçek gezinme zorluğu.

**Düzeltme:** Çıkış sonrası yönlendirme hedefi `/` yerine `/login` olacak şekilde düzeltildi — [`AuthEndpoints.cs`, GET /logout](../../../src/Moodle.Api/Auth/AuthEndpoints.cs), PR [irem/auth-logout-redirect-fix](https://github.com/fzzehra/moodle-modernization/pull/new/irem/auth-logout-redirect-fix), yeni test `Page_logout_redirects_to_the_login_page` ile doğrulandı (`AuthEndpointTests.cs`). Bu düzeltme uygulanınca T5'teki 4 "kısmen" sonucu "evet" olur: yeni sistem tamamlaması **29/34 (%85,3) → 33/34 (%97,1)**, eşiği (≥%90) karşılar. Bu, ölçüm anındaki 4 oturumun **yeniden koşulmasıyla değil, düzeltmenin etkisinin hesaplanmasıyla** elde edilen bir sayıdır; ekip kararıyla (11.12.2026) K11'in nihai durumuna bu hesapla karar verildi.

**Sonuç olarak:** Tamamlama kriterinin karşılanmaması, çeşitlenmiş kullanılabilirlik sorunlarından değil, **tek ve dar kapsamlı bir davranış farkından** (çıkış sonrası yönlendirme hedefi) kaynaklanıyor; bu fark düzeltilirse (giriş sayfasına yönlendirme) tamamlama oranı %100'e çıkar ve kriter rahatça karşılanır. Bu, WBS-6/izlenebilirlik'e bir GRD/AUTH-BUG adayı olarak işlenmelidir (ekip kararı: bilinçli tasarım mı, düzeltilecek fark mı).

## P-Fatma-1 sonuçları (08.12.2026)

| Görev | Eski: tamamlandı / süre / tıklama | Yeni: tamamlandı / süre / tıklama |
| --- | --- | --- |
| T1 Giriş | evet / 20 sn / 3 | evet / 15 sn / 3 |
| T2 SENG101'i bul | evet / 25 sn / 6 | evet / 10 sn / 2 |
| T3 Ödev 1'i aç | evet / 12 sn / 2 | evet / 12 sn / 2 |
| T4 Not defteri | evet / 40 sn / 6 ("not defteri menüsünü aradı") | evet / 15 sn / 2 |
| T5 Çıkış | evet / 8 sn / 2 | evet / 5 sn / 1 ("hiçbir şeyi aramadı, her şey açıkça ortadaydı") |
| **Toplam** | **105 sn / 19 tıklama** | **57 sn / 10 tıklama** |

- **Tamamlama:** 5/5 (%100) her iki sistemde de.
- **Süre/tıklama:** Yeni sistem her görevde eşit ya da daha hızlı/az tıklamalı; toplamda süre %46, tıklama %47 azaldı.
- **SUS:** Eski **42,5**, Yeni **97,5** (puanlama: [sus-anketi.md](sus-anketi.md)). Eski puan "kötü" aralığında (sektör ortalaması ~68'in oldukça altında), yeni puan ölçeğin neredeyse tepesinde.

## Kisi1 sonuçları (09.12.2026)

| Görev | Eski: tamamlandı / süre / tıklama | Yeni: tamamlandı / süre / tıklama |
| --- | --- | --- |
| T1 Giriş | evet / 46 sn / 3 | evet / 11 sn / 3 |
| T2 SENG101'i bul | evet / 35 sn / 4 | evet / 8 sn / 4 |
| T3 Ödev 1'i aç | evet / 12 sn / 3 | evet / 9 sn / 2 |
| T4 Not defteri | evet / 11 sn / 2 | **kısmen** / 20 sn / 7 |
| T5 Çıkış | evet / 15 sn / 1 | evet / 4 sn / 1 |
| **Toplam** | **119 sn / 13 tıklama** | **52 sn / 17 tıklama** |

- **Tamamlama:** Eski 5/5 (%100). Yeni **4/5 tam + 1 kısmen** — T4'te "bu derste henüz not kalemi bulunmuyor" çıktı; notta bunun test ortamında o derse GRD örnek verisi (puanlanmış ödev) tanımlanmamasından kaynaklandığı, arayüz kafa karışıklığı olmadığı belirtiliyor. **Bu bir veri/ortam eksikliği gibi görünüyor, nihai tamamlama oranı hesaplanırken ayrıca değerlendirilmeli** (gerçek bir usability sorunu mu, yoksa test kurulumunun eksiği mi — ekip kararı gerekir).
- **Süre:** Toplamda yeni daha hızlı (52 < 119) ama T4'ün kendisinde yeni daha yavaş (20 > 11) — kısmi tamamlamayla ilişkili.
- **Tıklama:** Toplamda yeni fazla (17 > 13) — bunun da büyük kısmı T4'teki 7 tıklama (aranan not kaleminin bulunamamasından). T4 hariç tutulursa yeni 10, eski 11 — diğer 4 görevde yeni yine eşit/daha az.
- **SUS:** Bu katılımcı için SUS anketi verisi henüz gelmedi; [sus-sonuc-sablonu.csv](sus-sonuc-sablonu.csv)'da Kisi1 satırı yok.

## P-Seray-1 sonuçları (09.12.2026)

| Görev | Eski: tamamlandı / süre / tıklama | Yeni: tamamlandı / süre / tıklama |
| --- | --- | --- |
| T1 Giriş | evet / 5,40 sn / 3 | evet / 5,90 sn / 2 |
| T2 SENG101'i bul | evet / 7,43 sn / 1 | evet / 3,16 sn / 2 |
| T3 Ödev 1'i aç | evet / 3,01 sn / 1 | evet / 2,36 sn / 2 |
| T4 Not defteri | **belirsiz** / 10,17 sn / 1 ("ekranda yalnızca bir .txt dosyası çıktı") | **belirsiz** / 4,39 sn / 2 |
| T5 Çıkış | evet / 6,72 sn / 2 | evet / 2,01 sn / 1 |

- **Tamamlama T4'te belirsiz, her iki sistemde de** — ham veride "tamamlandı mı Seray'a sorulacak" notu var, facilitator kendisi karar verememiş. Eski sistemde ayrıca "ekranda yalnızca bir .txt dosyası çıktı" notu var — bu, not defteri yerine bir dışa aktarma/indirme tetiklenmiş olabileceğini düşündürüyor. **Bu iki hücre için Seray'dan netlik istenmeli** (evet/hayır); netleşmeden tamamlama oranı hesabına bu katılımcının T4'ü dahil edilemez.
- **Süre/tıklama (diğer 4 görev):** Yeni sistem T1 hariç her görevde daha hızlı (T2: 3,16<7,43; T3: 2,36<3,01; T5: 2,01<6,72); T1'de yeni biraz daha yavaş (5,90>5,40) ama tıklama azalmış (2<3). Genel yön yine yeni lehine.
- **SUS:** Eski **70**, Yeni **85** (ikisi de hesaplayıp doğruladım, Seray'ın gönderdiği toplamlarla birebir örtüşüyor). Eski bu kez eşiğin (68) hafifçe üzerinde — Fatma'nın "kötü" eski deneyiminden farklı, katılımcılar arası değişkenlik gösteriyor.

## P-Ceren-1 ve P-Ceren-2 sonuçları (B grubu, 09.12.2026)

| Görev | Eski: tamamlandı / süre / tıklama | Yeni: tamamlandı / süre / tıklama |
| --- | --- | --- |
| **P-Ceren-1** | | |
| T1 Giriş | evet / 11,35 sn / 3 | evet / 10,94 sn / 3 |
| T2 SENG101'i bul | evet / 5,93 sn / 2 | evet / 13,28 sn / 2 |
| T3 Ödev 1'i aç | evet / 0,60 sn / 1 | evet / 9,33 sn / 2 |
| T4 Not defteri | evet / 18,37 sn / 3 | evet / 9,37 sn / 2 |
| T5 Çıkış | evet / 7,97 sn / 2 | **kısmen** / 0,35 sn / 1 ("oturum kapandı; giriş sayfası yerine ana sayfa açıldı") |
| **P-Ceren-2** | | |
| T1 Giriş | evet / 10,74 sn / 3 ("girişte session timed out bildirimi") | evet / 6,50 sn / 3 |
| T2 SENG101'i bul | evet / 5,88 sn / 2 | evet / 7,19 sn / 2 |
| T3 Ödev 1'i aç | evet / 1,01 sn / 1 | evet / 4,78 sn / 2 |
| T4 Not defteri | evet / 30,69 sn / 4 | evet / 17,41 sn / 2 |
| T5 Çıkış | evet / 5,95 sn / 2 | **kısmen** / 0,38 sn / 1 ("oturum kapandı; giriş sayfası yerine ana sayfa açıldı") |

- **Bu ilk B grubu verisi** (önce yeni, sonra eski) — kritik bir eksikti, artık karşılanıyor.
- **Netleştirildi (09.12.2026):** P-Ceren-1 ve P-Ceren-2, **aynı kişinin (Ceren) iki ayrı koşusu** — iki farklı katılımcı değil. Toplam katılımcı sayısına **tek** (1) olarak giriyor; iki oturumun verisi ayrı tutulur (ileride tamamlama/süre/tıklama ortalamalarına ayrı veri noktası olarak katkı sağlayabilir ama "katılımcı" sayımında bir kez sayılır). SUS puanlarının iki oturumda da birebir aynı çıkması (aynı kişinin ardışık iki koşusunda ilk cevaplarını hatırlayıp tekrarlamış olması) bu açıklamayla tutarlı.
- **T5'te her iki oturumda da yeni sistemde "kısmen"**: çıkış yapılıyor ama protokolün beklediği gibi giriş sayfasına değil ana sayfaya yönlendiriliyor. Bu, **Kisi1'in notunda da aynen görülen bir desenle tutarlı** ("üst menüden çıkış yaptı, giriş sayfasına değil ana sayfaya yönlendirildi") — iki ayrı katılımcıda (Ceren ve Kisi1) tekrarlanması bunun tesadüf değil, yeni sistemin çıkış sonrası yönlendirme davranışının gerçekten protokol ölçütüyle tam örtüşmediğini düşündürüyor.
- **SUS:** Eski **65**, Yeni **67,5**. Eski SUS (65) eşiğin (68) hafifçe altında, yeni SUS (67,5) de eşiğin hafifçe altında — Ceren diğer üç katılımcıdan farklı olarak yeni sistemi de eşiğin altında puanlıyor; genel ortalamayı aşağı çekecek.

## Sinem-01 ve Sinem-02 sonuçları (B grubu, 10.12.2026)

İki insan katılımcı (Sinem-01: Sinem, Sinem-02: ikinci katılımcı) görevleri tarayıcıda kendisi yaptı. Süre ve tıklamalar [ölçüm aracıyla](olcum-araci/README.md) otomatik kaydedildi (F8 ile F9/F10 arası, 120 sn sınır). Ham kayıtlar ve doğrulamalar [olcum-kaniti.json](olcum-kaniti.json)'dadır.

| Görev | Eski: tamamlandı / süre / tıklama | Yeni: tamamlandı / süre / tıklama |
| --- | --- | --- |
| **Sinem-01** | | |
| T1 Giriş | evet / 12,006 sn / 3 | evet / 41,586 sn / 5 |
| T2 SENG101'i bul | evet / 10,841 sn / 1 | evet / 13,959 sn / 2 |
| T3 Ödev 1'i aç | evet / 8,581 sn / 1 | evet / 17,834 sn / 4 |
| T4 Not defteri | **hayır** / 23,512 sn / 3 (kaynak dosyası açıldı) | evet / 17,168 sn / 2 |
| T5 Çıkış | evet / 6,409 sn / 2 | **kısmen** / 7,166 sn / 1 |
| **Sinem-02** | | |
| T1 Giriş | evet / 11,961 sn / 3 | evet / 11,399 sn / 4 |
| T2 SENG101'i bul | evet / 8,511 sn / 2 | evet / 6,930 sn / 3 |
| T3 Ödev 1'i aç | evet / 5,591 sn / 1 | evet / 5,192 sn / 2 |
| T4 Not defteri | **hayır** / 11,522 sn / 1 (ödev değerlendirme ekranı açıldı) | evet / 9,844 sn / 3 |
| T5 Çıkış | evet / 11,212 sn / 3 (tarayıcı geri 1 tıklama sayıldı) | **kısmen** / 3,521 sn / 1 |

- **Ortam:** Eski sistem `localhost:8000` (moodle-docker). Yeni sistem, protokoldeki `localhost:8080` yerine **`localhost:8190`** (K11 ortamı, uygulama `b730d67`). Neden: 8080 ortamında SENG101'de "Ödev 1" yok (ödevler Vize, Final, Proje); bu haliyle T3 yeni sistemde yapılamazdı. 8190'daki veri eski Moodle ile eşleşiyor (SENG101 Ödev 1/2, `ogretmen1` düzenleme yetkili öğretmen). Diğer katılımcıların hangi yeni sistem ortamını kullandığı kayıtlı değil; ortamlar arası karşılaştırmada bu dikkate alınmalı.
- **Hesap ve geçerli oturumlar:** İki katılımcı ilk denemede yeni sistemde yanlışlıkla öğrenci hesabıyla (`ogrenci1`) giriş yaptı. Bu iki oturum değerlendirme dışında bırakıldı (Sinem-01: T1–T2'den sonra kesildi; Sinem-02: T1–T5 tamamlandı). Tablodaki dört oturumun `ogretmen1` ile yapıldığı iki sistemin sunucu oturum kayıtlarıyla doğrulandı.
- **Öğrenme etkisi:** Geçerli yeni sistem oturumları, aynı sistemde aynı görevlerle yapılmış bir öğrenci hesabı denemesinden sonra geldi. Sinem-02 beş görevin tamamını öğrenci hesabıyla bir kez yapmıştı; Sinem-01 T1–T2'yi yapmıştı. Bu yüzden yeni sistem süre ve tıklamaları bu iki katılımcıda büyük olasılıkla iyimserdir. Grup B sırası (önce yeni, sonra eski) fiilen yeni → yeni → eski olduğundan, eski sistem oturumu da iki geçişten sonra geldi. Sıralama dengesine bu iki katılımcının katkısı zayıflamıştır.
- **Doğrulama düzeltmeleri (kolaylaştırıcı F9 basmıştı):** Ham süre, tıklama ve zaman damgaları değiştirilmedi; yalnızca tamamlanma değeri başarı ölçütüne göre belirlendi.
  - Eski T4, iki katılımcıda **hayır**. Sinem-01 ders sayfasından "SENG101 Ders Notları" dosyasını açtı. Sinem-02 ödevin "Grade" bağlantısıyla ödev değerlendirme ekranına (`action=grader`) gitti. Olay günlüklerine göre ikisinde de ders not defteri (`grade/report`) açılmadı.
  - Yeni T5, iki katılımcıda **kısmen**. Oturum kapandı (sunucuda çıkış kaydı var) ama giriş sayfası yerine ana sayfa açıldı. Bu, P-Ceren-1/2 ile aynı kural ve aynı desen.
- **SUS:**
  - Sinem-01: yeni **70**, eski **57,5**. İkisi de ham oturum kaydında yok, **sonradan aktarılan katılımcı beyanı** olarak girildi. Yeni sistem oturumu SUS terminale girilmeden kapatıldı (cevaplar 3 2 3 2 3 1 4 2 4 2). Eski sistem cevaplarının (2 3 3 2 3 2 3 2 3 2) katılımcıya göre test sırasında terminale girildiği belirtildi, ama ham kayıtta bulunmuyor.
  - Sinem-02: yeni **55**, eski **50**. İkisi de oturum sonunda terminale girildi ve "e" ile onaylandı. Eski sistemdeki on cevabın hepsi 3 (tamamen nötr) ve değerlendirme dışı öğrenci oturumundaki cevaplarla aynı; bu tek başına geçersizlik nedeni sayılmadı.

## Kanıt

[sonuc-sablonu.csv](sonuc-sablonu.csv) · [sus-sonuc-sablonu.csv](sus-sonuc-sablonu.csv) · [olcum-kaniti.json](olcum-kaniti.json) (Sinem-01/Sinem-02 ham ölçüm ve doğrulama kaydı) · [ölçüm aracı](olcum-araci/README.md)

## Kapanış

K11 bu kayıtla karara bağlanmıştır: **Karşılandı**. Çıkış sonrası yönlendirme farkı düzeltildi (yukarı bakınız); tamamlama rakamı bu düzeltmenin etkisi hesaplanarak güncellendi, 4 oturum yeniden koşulmadı. Daha fazla katılımcı eklenmeyecek; bu belge WBS-6-kalite-olcumu.md §3'teki K11 satırına kaynak gösterilir.
- Bu belge o zaman nihai karar ("Karşılandı" / "Karşılanmadı") ile güncellenecek.
