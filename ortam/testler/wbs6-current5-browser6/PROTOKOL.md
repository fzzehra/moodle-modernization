# 5 VU tarayıcı — ayrı 6 CPU resmi tekrar protokolü

Önceki4 CPU80 koşu ham olarak korunur;28 browser koşuda throttle kapısı geçmediği için yalnız tarayıcı katmanı yeniden ölçülür. HTML40 kapasite geçerli kontrol yeniden kullanılmaya devam eder ama katmanlar/üretici kotaları birleştirilmez. Yeni40 browser koşuda her sistem/hedef için beş taze15 sn tekrar,10 sn ısınma,5 sn ara,1 sn think vardır.4 CPU eski kontrol kullanılmaz. Beş bağımsız sentetik öğrenci oturumu; giriş/setup ölçüm dışı.

Kaynak main12096949a23b07edc14f6a33c6c7f69a28ad816c Release/Development, seed/cleanup kapalı; app4 CPU2 GiB,DB2 CPU1 GiB aynı, üretici6 CPU3 GiB1GiBshm. Başka yük/test/ClamAV/profiler durur. Profil klonu yerine korunmuş varsayılan main uygulaması kullanılır. Önceki sayısalfixture/blobkontrolü ve profil öncesi/sonrası modül hashleri geçerli olmalı; bu tam WBS4 aktarımı değildir. Her sistem ayrı başlatılır, warm cache/sabit sıra/aynı fiziksel host sınırlılığı belirtilir.

Kapasite kapısı koşu başına ölçüm içi en az2pressure+en az1stats örneği, generator CPU örnek tepe<%540,0throttled period/OOM/OOMkill artışı, VM CPU<%85,MemAvailable≥512 MiB. Bir başarısız koşu bile varsa tüm seri kapasite kabulü verilmez. Eşikler sonuçtan sonra değiştirilmez; başarısızlık halinde daha fazla aynı-host kota denemesiyle kabul aranmaz. Bu yalnız5 VU kapasitesidir;50 VU6 CPU kalibrasyon engeli kalkmaz.

K8 göreli p95≤eski;5 VU için1 sn mutlak sınır yoktur. K9 hata<%1. K10 app/DB ortalama/örnek tepe CPU+RAM tamamı≤eski. p95 beş tekrar medyanı; hata istek ağırlıklı. ExactMWU5+5, bu ayrı browser serisinin dört planlı eşleşmesinde Holm. İlk80 serinin Holm8 hesabı değiştirilmez, seri seçip ortak p-değeri yapılmaz. Sansürlü/hatalı kontrolün göreli hızlanması sonuçlandırılmaz.
