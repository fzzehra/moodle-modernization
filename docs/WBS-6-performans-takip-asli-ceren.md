# WBS-6 takip doğrulaması — Aslı Ceren

Ölçülen uygulama **12096949a23b07edc14f6a33c6c7f69a28ad816c** main commitinden oluşturuldu. PR #109 bu revizyonda birleşmiştir. Sonraki belge merge commitleri bu çalıştırmanın uygulama revizyonu diye gösterilmez. Kaynak Moodle cfe123f26fc7071981fe949cb16cd5a08a8234f1.

Özgün 9b99f11/160 koşu, c33aadd/80 ve faea297/80 ayrı korunur. Önceki başarısız katalog K9, 50 VU tarayıcı K8 ve kaynak K10 bulguları değiştirilmedi. PR #90 rapor teslimi olarak birleşti; performans kabulü anlamına gelmez.

## Resmi 5 VU koşulları ve sınırlar

06.12.2026 13:03:21–13:40:26 UTC arasında dört hedef × eski/yeni × HTML/tarayıcı × beş tekrar = **80 resmi koşu** tamamlandı. Ayrı 16 adet 3 sn işlevsel pilot ve 16 adet 10 sn ısınma kabul tekrarına dahil değildir. Her tekrar 15 sn, think 1 sn, ara 5 sn; giriş/setup hariç. Beş sentetik öğrenci ve bağımsız oturum kullanılır.

Release imajı / Development, seed ve cleanup kapalı. App 4 CPU/2 GiB; DB 2 CPU/1 GiB; üretici 4 CPU/3 GiB/1 GiB shm. Linux Docker VM 8 mantıksal CPU, yaklaşık 7,66 GiB RAM; aynı fiziksel host ve sabit sıra sınırlılığı sürer. Diğer uygulama, ClamAV, derleme ve testler yük penceresinde durdu. Gerçek ClamAV temiz/EICAR kontrolü önceden yapıldı; scanner yük esnasında açılmadı.

Ortak altküme:15 sentetik kullanıcı,3 ders,4 ödev,10 içerikli teslim,5 sayısal not; yeni iki blob SHA256 doğrulandı. Eski dört new satırı bu altkümede yoktur. Dosya alanları tam eşit değildir; bu dört okuma senaryosu blob indirmez. Bu fixture doğrulaması tam WBS-4 aktarım mutabakatı değildir. [Ön kontrol](../ortam/testler/wbs6-current5/evidence/fixture-current.json), [ortam](../ortam/testler/wbs6-current5/evidence/environment-latest.json), [protokol](../ortam/testler/wbs6-current5/PROTOKOL.md).

p95 beş tekrar p95 medyanıdır; hata istek sayısıyla ağırlıklıdır. K8 göreli p95≤eski, K9 hata<%1; 1.000 ms mutlak sınır yalnız 50 VU için uygulanır. K10 app/DB ortalama ve örnek tepe CPU/RAM boyutlarının tamamını ister. Bu eşik hesapları kapasite geçerliliğinin yerine geçmez. Exact Mann–Whitney n=5+5, Holm sekiz planlı eşleşmede p=0,063492; %5 düzeltilmiş anlamlılık iddia edilmez.

## 5 VU gerçek sonuçlar

| Katman/hedef | Eski/yeni p95 ms | Eski/yeni hata % | K8 göreli gözlem | K9 gözlem | K10 gözlem |
| --- | ---: | ---: | --- | --- | --- |
| html / Katalog | 149.67 / 4.59 | 0.00 / 0.00 | Geçti | Geçti | Geçti |
| html / SENG101 | 175.87 / 4.49 | 0.00 / 0.00 | Geçti | Geçti | Geçti |
| html / Ödev 1 | 347.00 / 27.18 | 0.00 / 0.00 | Geçti | Geçti | Geçti |
| html / Kişisel not | 260.65 / 4.82 | 0.00 / 0.00 | Geçti | Geçti | Geçti |
| browser / Katalog | 4271.87 / 335.17 | 0.00 / 0.00 | Geçti | Geçti | Geçmedi |
| browser / SENG101 | 4559.39 / 326.35 | 0.00 / 0.00 | Geçti | Geçti | Geçmedi |
| browser / Ödev 1 | 4587.77 / 169.04 | 0.00 / 0.00 | Geçti | Geçti | Geçmedi |
| browser / Kişisel not | 4960.11 / 384.94 | 0.00 / 0.00 | Geçti | Geçti | Geçmedi |

**Kabul:** HTML dört eşleşmede K8/K9/K10 eşiklerini sağladı. Tarayıcıda K8/K9 gözlemsel 4/4, K10 0/4; üretici kapasite kapısı da tüm koşularda sağlanmadığından tarayıcı kabulü açık. 5 VU sonuçları 50 VU kapasitesine genellenmez.

| Katman/hedef | Bileşen | CPU ort. eski/yeni % | CPU örnek tepe eski/yeni % | RAM ort. eski/yeni MiB | RAM örnek tepe eski/yeni MiB |
| --- | --- | ---: | ---: | ---: | ---: |
| html / Katalog | app | 49.12 / 3.75 | 54.70 / 21.80 | 211.46 / 146.64 | 214.80 / 152.70 |
| html / Katalog | db | 9.55 / 0.14 | 14.93 / 1.03 | 65.53 / 28.64 | 80.49 / 29.41 |
| html / SENG101 | app | 55.95 / 1.33 | 68.52 / 1.86 | 244.23 / 162.13 | 246.20 / 169.60 |
| html / SENG101 | db | 11.68 / 0.06 | 13.09 / 0.21 | 68.68 / 29.47 | 82.84 / 29.94 |
| html / Ödev 1 | app | 60.28 / 6.57 | 83.46 / 16.66 | 260.45 / 176.58 | 262.30 / 177.20 |
| html / Ödev 1 | db | 20.25 / 2.54 | 34.05 / 3.71 | 72.99 / 39.47 | 90.44 / 40.93 |
| html / Kişisel not | app | 65.34 / 1.39 | 80.77 / 3.64 | 259.51 / 181.47 | 262.10 / 182.70 |
| html / Kişisel not | db | 15.49 / 0.06 | 28.33 / 0.19 | 72.18 / 40.24 | 88.58 / 40.71 |
| browser / Katalog | app | 394.27 / 15.32 | 402.21 / 60.50 | 299.33 / 210.23 | 360.50 / 222.20 |
| browser / Katalog | db | 5.03 / 2.38 | 15.22 / 3.30 | 29.67 / 45.11 | 38.67 / 45.72 |
| browser / SENG101 | app | 396.27 / 10.94 | 423.97 / 13.89 | 304.25 / 229.77 | 322.60 / 234.50 |
| browser / SENG101 | db | 4.88 / 1.49 | 26.14 / 2.76 | 32.09 / 45.99 | 41.38 / 46.32 |
| browser / Ödev 1 | app | 396.37 / 5.69 | 415.91 / 8.22 | 308.47 / 247.22 | 325.70 / 248.80 |
| browser / Ödev 1 | db | 7.97 / 2.82 | 31.37 / 10.37 | 35.21 / 36.12 | 55.48 / 46.21 |
| browser / Kişisel not | app | 399.63 / 12.08 | 466.68 / 17.49 | 303.84 / 272.23 | 323.50 / 278.50 |
| browser / Kişisel not | db | 7.08 / 2.04 | 16.63 / 3.22 | 34.97 / 41.53 | 42.09 / 42.97 |

Tarayıcıdaki başarısız kaynak boyutları:

- browser/list: db.ram_mean, db.ram_peak.
- browser/course: db.ram_mean, db.ram_peak.
- browser/assignment: db.ram_mean.
- browser/grades: db.ram_mean, db.ram_peak.

[Tam gecikme, kaynak, throughput ve istatistik tabloları](../ortam/testler/wbs6-current5/evidence/TABLES.md), [sayısal sonuç](../ortam/testler/wbs6-current5/evidence/comparison.json).

## Yük üreticisi geçerliliği

Önceden belirlenen kapı: en az iki ölçüm içi örnek, örnek CPU tepe kotanın %90 altı, throttle/OOM artışı sıfır, Linux VM CPU<%85 ve kullanılabilir bellek≥512 MiB. 80 koşunun **52** tanesi tüm kapıları geçti: HTML **40/40**, tarayıcı **12/40**. Tarayıcıda 28 koşuda toplam149 throttled period artışı var; tepe CPU %326,35, VM %78,33; OOM yok. Seyrek örnek CPU düşük görünse de burst kısıtlaması silinmez, kapı sonradan gevşetilmedi. HTML üretici CPU tepe %5,14, VM %15,49. Bu Linux VM örnekleridir; Windows fiziksel hostunun tam izolasyonu kanıtlanmadı. [Ham cgroup/kapasite hesabı](../ortam/testler/wbs6-current5/evidence/capacity.json).

## 50 VU / 6 CPU ayrı kalibrasyon sonucu

Sekiz pilotun **4/8** kapasite kapısı geçti: eski dört hedef4/4, yeni0/4. Yeni üretici CPU örnek tepeleri %442,35–581,97; yeni dört pencerede toplam59 throttled period. OOM yok. Daha yüksek kota bu hostta yeterli üretici kapasitesini kanıtlamadı. Bu nedenle önceden belirtilen kapıya uygun olarak yeni resmi50 VU beşli seri başlatılmadı; eski160/80/80 yerine geçecek kabul üretilmedi. Ayrı/kalibre yük üreticisi zorunludur.

| Pilot | p95 ms | Hata % | Üretici CPU tepe % | Throttle period artışı | Kapasite kapısı |
| --- | ---: | ---: | ---: | ---: | --- |
| browser-old-list-50-calibration | Sansürlü | 100.00 | 178.18 | 0 | Geçti |
| browser-old-course-50-calibration | Sansürlü | 100.00 | 165.78 | 0 | Geçti |
| browser-old-assignment-50-calibration | Sansürlü | 100.00 | 184.83 | 0 | Geçti |
| browser-old-grades-50-calibration | Sansürlü | 100.00 | 134.79 | 0 | Geçti |
| browser-new-list-50-calibration | 2795.73 | 0.00 | 566.85 | 12 | Geçmedi |
| browser-new-course-50-calibration | 2385.76 | 0.00 | 548.63 | 19 | Geçmedi |
| browser-new-assignment-50-calibration | 1621.13 | 0.00 | 442.35 | 13 | Geçmedi |
| browser-new-grades-50-calibration | 3353.12 | 0.00 | 581.97 | 15 | Geçmedi |

Eski pilotun kapasite kapısını geçmesi ürünün sağlıklı olduğu anlamına gelmez: eski veri-hazır sonuçları timeout nedeniyle sansürlüdür. Yeni pilot gecikmeleri de kapasite engeli varken sunucu kabulü/hız oranı değildir. Pilotta beş tekrar yoktur; U testi veya resmi K8/K9/K10 sonucu çıkarılmadı. 4 CPU tarihsel serilerle6 CPU pilot hız oranı hesaplanmadı. [Kalibrasyon kapısı ve ham örnekler](../ortam/testler/wbs6-profile/evidence/calibration6cpu/capacity.json), [imaj/kota manifesti](../ortam/testler/wbs6-profile/evidence/calibration6cpu/calibration-manifest.json), [24 ham aritmetik kontrolü](../ortam/testler/wbs6-profile/evidence/calibration6cpu/arithmetic-verification.json).

## K10 ayrı profil — gerçek sayaçlar

dotnet-counters10.0.750501 gerçek System.Runtime CSV kaydetti (collector exit0); sampler hatası0. Kaynak/target seçili ASG/GRD/FILE iş tabloları hashleri profil öncesi/sonrası aynı. Bu kontrol tüm DB/session/log değişmezliği değildir. Heap dump, kullanıcı satırı veya SQL metni yayımlanmadı. Ek1 CPU/512 MiB collector ve özel diagnostic port yalnız profil klonunda kullanıldı; varsayılan main container geri yüklendi. Pooling/üretim ayarı değiştirilmedi.

15 sn başlangıç,50 VU30 sn HTML ödev yükü (setup dahil faz ayrı), iki sistemde ilk60 sn boşta; yeni sistemde ayrıca360 sn boşta gözlem. Sürelerin kaynak karşılaştırması kabul tekrarı değildir. PostgreSQL read-only sorguları durum sayıları/shared_buffers/work_mem/max_connections bilgilerini topladı.

| Sistem/faz | App cgroup MiB ilk→son (tepe) | DB cgroup MiB ilk→son (tepe) | App/DB CPU %* | Boşta bağlantı ilk→son (tepe) |
| --- | ---: | ---: | ---: | ---: |
| old / baseline | 51.23→51.49 (51.49) | 27.51→27.30 (28.16) | 1.00 / 3.96 | 0→0 (0) |
| old / load_with_setup | 65.81→596.25 (596.25) | 32.47→39.54 (138.95) | 248.95 / 76.71 | 0→0 (32) |
| old / quiescent | 595.03→165.99 (595.03) | 38.89→39.42 (39.84) | 2.42 / 4.07 | 0→0 (0) |
| new / baseline | 82.75→95.24 (95.59) | 28.72→28.61 (29.06) | 6.65 / 4.01 | 1→1 (1) |
| new / load_with_setup | 110.62→208.67 (208.67) | 30.54→129.12 (129.25) | 91.57 / 33.62 | 1→50 (50) |
| new / quiescent | 208.02→211.02 (211.02) | 129.66→129.97 (130.76) | 1.74 / 3.63 | 50→50 (50) |
| new / new_only_extended_quiescence | 210.25→212.80 (213.11) | 130.03→30.54 (131.92) | 1.48 / 3.71 | 50→1 (50) |

*CPU: cgroup usage_usec farkı / ilk–son örnek süresi;100%=bir CPU. İlk/son kenarlar ve collector etkisi nedeniyle resmi Docker stats CPU ortalaması/tepesi yerine geçmez. Cgroup bellek cache içerir; managed heap veya Docker working-set ile aynı metrik değildir.

| Yeni .NET fazı | Process working set son MiB | GC committed son MiB | Son GC heap toplamı MiB** |
| --- | ---: | ---: | ---: |
| baseline | 190.32 | 32.73 | 9.60 |
| load_with_setup | 297.27 | 93.88 | 53.13 |
| quiescent | 300.04 | 95.51 | 53.71 |
| new_only_extended_quiescence | 302.15 | 95.51 | 53.71 |

CSV toplayıcısı uygulama açılışında başladığı için ilk baseline grubu hazır olmadan önceki sayaç örneklerini de içerir. JSONL kaynak örneklemesi readiness sonrasındadır; bu iki başlangıç penceresi birebir eşit değildir.

**Gen0/1/2/LOH/POH last-collection sayaçlarının son değerleri toplamı; anlık canlı nesne sayımı değildir. PHP managed heap ölçümü varmış gibi karşılaştırma yapılmaz.

Yeni DB ilk60 sn boşta yaklaşık129,66→129,97 MiB ve50 idle bağlantı tuttu. Uzatılmış gözlemde50→1 bağlantıyla DB bellek130,03→30,54 MiB indi. Bu, bağlantı havuzunda tutmanın kaynak RAM gözlemiyle ilişkisini destekler; aynı pencerede cache/diğer kaynaklar da değişebilir, pooling=false karşı deneyi yapılmadığından tek neden veya sızıntı yokluğu kanıtlanmaz. Son GC heap toplamı53,71 MiB, committed95,51 MiB civarında kaldı; process/cgroup farklı ölçütlerdir. Formal K10 tarayıcı başarısızlıkları bu profil ile silinmez.

System.Runtime exception sayaçlarında NpgsqlException, TypeInitializationException ve IOException olayları sıfır değildir. Bunlar süreç genelindeki işlenmiş/işlenmemiş tüm olayları içerebilir; HTTP hedef hata oranı ile eşitlenmedi, exception kök nedeni/stack izi bu aggregate profille sonuçlandırılmadı. Profil yükünün HTTP hedef kontrolü hata oranı ayrıca ham summarydedir. Kaynak DB/target ayrı kopyadır; üretim ayarı veya ekip kodu değiştirilmedi.

[Profil manifesti/hashler](../ortam/testler/wbs6-profile/evidence/profile-manifest.json), [faz analizi](../ortam/testler/wbs6-profile/evidence/profile-summary.json), [gerçek sayaç CSV](../ortam/testler/wbs6-profile/evidence/runtime-default.csv), [yalnız havuz parametreleri](../ortam/testler/wbs6-profile/evidence/pool-configuration.json), [yeniden üretim ve sınırlar](../ortam/testler/wbs6-profile/README.md). Sayaç yöntemi [Microsoft](https://learn.microsoft.com/en-us/dotnet/core/diagnostics/dotnet-counters); Npgsql parametre semantiği [resmi belge](https://www.npgsql.org/doc/connection-string-parameters.html). Varsayılan connection-string envinde açık pooling override yok; diğer provider katmanlarının yokluğu veya varsayılan ayarların tamamı gözlenmiş diye sunulmadı.

## 5 VU tarayıcı — ayrı 6 CPU resmi tekrar sonucu

İlk serideki throttle nedeniyle yalnız tarayıcı katmanı taze eski/yeni kontrollerle tekrarlandı: **40 resmi koşu**,8 ısınma;06.12.2026 13:59:12–14:18:22 UTC. Ölçülen uygulama yine1209694, varsayılan4 CPU/2 GiB app ve2 CPU/1 GiB DB, üretici6 CPU/3 GiB. Diagnostic port/profiler/ClamAV/test/derleme kapalı.5 VU/15sn/beş tekrar protokolü sonuçlardan önce tanımlandı;4 CPU kontrolü yeniden kullanılmadı.

**40/40 kapasite kapısı geçti**,0throttle/OOM artışı; üretici CPU örnek tepe %242,02, Linux VM tepe %78,55, en düşük kullanılabilir bellek5410,87MiB. Ham aritmetik **929/929** geçti. Bu kapasite geçerliliği yalnız5 VU içindir;6 CPU50 VU pilotunun başarısızlığını kapatmaz.

| Hedef | Eski/yeni p95 ms | Eski/yeni hata % | K8 göreli | K9 | K10 |
| --- | ---: | ---: | --- | --- | --- |
| list | 4389.67 / 268.30 | 0.00 / 0.00 | Geçti | Geçti | Geçmedi |
| course | 4644.30 / 246.71 | 0.00 / 0.00 | Geçti | Geçti | Geçmedi |
| assignment | 4553.26 / 154.08 | 0.00 / 0.00 | Geçti | Geçti | Geçmedi |
| grades | 4778.22 / 292.79 | 0.00 / 0.00 | Geçti | Geçti | Geçmedi |

| Hedef | Bileşen | CPU ort. eski/yeni % | CPU örnek tepe eski/yeni % | RAM ort. eski/yeni MiB | RAM örnek tepe eski/yeni MiB |
| --- | --- | ---: | ---: | ---: | ---: |
| list | app | 393.45 / 15.43 | 406.41 / 47.77 | 288.98 / 208.84 | 350.50 / 219.50 |
| list | db | 4.15 / 2.41 | 15.69 / 3.22 | 28.51 / 45.00 | 37.54 / 45.93 |
| course | app | 394.00 / 12.03 | 408.01 / 18.82 | 294.81 / 230.88 | 314.50 / 233.40 |
| course | db | 5.00 / 1.62 | 15.43 / 2.48 | 30.36 / 45.88 | 37.20 / 46.26 |
| assignment | app | 394.20 / 6.82 | 422.64 / 15.52 | 295.27 / 243.85 | 311.30 / 248.00 |
| assignment | db | 8.22 / 2.64 | 30.46 / 6.77 | 33.93 / 35.65 | 41.01 / 45.91 |
| grades | app | 397.01 / 12.72 | 438.56 / 21.17 | 295.02 / 266.57 | 315.00 / 273.10 |
| grades | db | 3.42 / 2.31 | 13.14 / 3.32 | 31.38 / 41.51 | 36.13 / 41.78 |

K8 göreli ve K9 dört hedefte geçti;5 VU için1sn mutlak kabul sınırı uygulanmaz. **K10 dört hedefte de geçmedi:** DB ortalama ve örnek tepe RAM eskiyi aştı; CPU/app kaynak boyutları eskiyi aşmadı. Kapasite sorununu gidermek RAM başarısızlığını gidermedi.

Yeni serinin yerel Holm4 p=0,031746 değeri ilk serinin Holm8 hesabının yerine konmaz. Her iki serinin12 planlı eşleşmesini kapsayan keşifsel duyarlılıkta Holm12 p=0,095238; %5 düzeltilmiş anlamlılık veya nedensel üstünlük iddia edilmez. Sabit sıra/aynı host/küçük fixture/n=5 sınırlılığı sürer. Tek bir iyi seriyi seçip önceki olumsuz kayıtlar çıkarılmadı.

[Yeni tam tablolar](../ortam/testler/wbs6-current5-browser6/evidence/TABLES.md), [kapasite](../ortam/testler/wbs6-current5-browser6/evidence/capacity.json), [929 ham kontrol](../ortam/testler/wbs6-current5-browser6/evidence/raw-verification.json), [12 eşleşme duyarlılığı](../ortam/testler/wbs6-current5-browser6/evidence/inference-sensitivity.json), [protokol ve yeniden üretim](../ortam/testler/wbs6-current5-browser6/README.md).

## Teslim, YZ kaydı ve zorunlu açık işler

Bu takipte80 resmi5 VU + yalnız tarayıcı40 hedefli resmi tekrar vardır; iki farklı üretici kotası/katman tek bir karşılaştırma olarak birleştirilmez. Tarihsel160/80/80 üzerine yazılmadı. Pilot/ısınma/profil örnekleri gerekçeli ölçüm kanıtıdır; geçici cache/log/.env/session/DB kopyaları PR dışındadır. Dosya sayısını azaltmak için ham kanıt silinmedi. manifest.json dosyaları SHA256/byte envanteri, [teslim denetimi](../ortam/testler/wbs6-current5/delivery-validation.json) hash/sözdizimi/yerel link/alan sahipliği ve hassas desen kontrolüdür. Bu kontroller ürün veya kabul testi değildir.

**08.12.2026 dokümantasyon kapanışı:** K8 tarayıcı 50 VU, **Ölçülemedi — donanım sınırlılığı** olarak kapatıldı; 50 VU tekrarı açık bir takip görevi olarak tutulmaz. Bu karar, başarılı ölçüm veya kapasite kabulü değildir. Geçerli 5 VU sonuçları aynen korunur; K10 DB RAM başarısızlığı devam eder ve genel performans başarısı iddia edilmez. Süreç-geneli exception sayaçlarının kök nedeni bu aggregate profilde ayrıştırılmadı. Üretim ayarı/kod değiştirilmedi; K11/K12 başkasının kapsamındadır.

Ölçülen1209694 main için build/test/CodeQL iş akışları başarılı olmakla birlikte [ana dal Sonar kapısı](https://sonarcloud.io/dashboard?id=fzzehra_moodle-modernization&branch=main) yeni kod kapsamı %75,6 (<%80) ve güvenilirlik C (istenen A) ile kırmızı görüldü. [İlgili CI](https://github.com/fzzehra/moodle-modernization/actions/runs/47634357982). Bu rapor analiz eşiğini veya ekip kodunu değiştirmez; PR kapısı ile ana dal proje kapısı ayrı raporlanır.

**YZ kaydı:** Codex, GPT-6 tabanlı, kesin alt sürüm görünür değil. Kullanıcı CI sonrası normal mergeyi ve ek insan onayı beklenmemesini yetkilendirdi. Bağlam main/önceki kanıt/fixture/ClamAV/kotalar; YZ ile betikler, ham denetim, profil ve kayıtlar hazırlandı. İlk serideki kapasite başarısızlığı korundu, yalnız etkilenen katman ayrı tekrarlandı; eşikler gevşetilmedi. Aktif YZ ve insan eforu **ölçülmedi**; test/işlem süresi efora çevrilmedi. İnsan incelemesi yapılmış sayılmadı; ayrıca bir bekleme koşulu değildir. Tam WBS-4 kabulü ayrı teknik/veri temsili engeller nedeniyle Draft105 kapsamında açıktır.
