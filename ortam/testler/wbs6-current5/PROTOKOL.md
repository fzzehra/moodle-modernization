# Resmi 5 VU doğrulaması — önceden belirlenen protokol

Ölçülen yeni uygulama `12096949a23b07edc14f6a33c6c7f69a28ad816c` main commit'inden oluşturulan Release imajıdır (Development ortamı, seed/cleanup kapalı). Önceki 9b99f11/160, c33aadd/80 ve faea297/80 kanıtları değiştirilmez veya birleştirilmez. #109 main'e alınmıştır; yeni ölçüm yeni kaynak revizyonuna aittir.

Dört okuma hedefi: katalog, SENG101, Ödev1, kişisel not. HTML ve tarayıcı ayrı; eski/yeni ayrı ve sırayla. Her katman/sistem/hedef için beşer15 sn **resmi5 VU** tekrar =80 koşu. Her grupta10 sn ısınma,5 sn ara,1 sn think. Ayrı16adet5 VU/3 sn pilot yalnız işlevsel kontroldür. Giriş/setup ölçüm dışı; beş bağımsız oturum beş sentetik öğrenci hesabını kullanır. Sonuçlara bakıp beşli tekrar seçilmez.

Uygulama4 CPU/2 GiB,DB2 CPU/1 GiB,üretici4 CPU/3 GiB/1GiBshm; aynı8 CPU host. Diğer sistem, ClamAV ve yerel test/derlemeler yük penceresinde durur. Gerçek ClamAV temiz/EICAR testi ve salt okunur fixture/blob SHA256 denetimi önceden geçti. Dosya alanları birebir eşit değildir; dört okuma hedefi blob indirmez.15 kullanıcı,3ders,4ödev,10 içerikli teslim,5 not ortak altkümedir; eski4new satırı tam aktarım eşdeğerliği sayılmaz.

K8: p95≤eski;1 sn mutlak sınır yalnız50 VU içindir. K9:hata<%1. K10:app+DB ortalama/örnek tepe CPU/RAM boyutlarının tamamı≤eski. p95 beş koşu medyanı; hata isteklerle ağırlıklı. Hatalı browser denemeleri sansürlüdür; göreli hızlanma çıkarılmaz.5+5 koşu düzeyinde exact Mann–Whitney,8 planlı eşleşmede Holm; istek sayısı deney tekrarı değildir.

Kaynak örneklerine ek olarak gerçek üretici cpu.stat/memory.events ve host /proc/stat/MemAvailable alınır; iki sistemde aynı toplama yükü vardır. Kapasite ön kontrolü:ölçüm penceresinde en az2 örnek,throttle/OOM artışı0,üretici CPU örnek tepe<%360 (4 CPU'nun%90'ı),host CPU<%85 ve kullanılabilir bellek≥512 MiB. Başlangıç/login örnekleri ayrı tutulur. Bu kontroller tek host/sabit sıra sınırlılığını kaldırmaz ve50 VU kapasitesine kanıt değildir.

K10 için dotnet-counters/DB bellek ve bağlantı ölçümleri **ayrı profil penceresinde** alınacaktır; resmi koşulara profiler eklenmez.50 VU için varsa6 CPU üreticiyle aynı hedeflerde ayrı kalibrasyon pilotları yapılabilir. Önceki4 CPU kontroller yeniden kullanılmaz;6 CPU'da aynı kapasite eşikleri (%540 CPU tepe,0throttle/OOM,%85host,512 MiB) sağlanmadan resmi50 VU kabulü veya tam seri yapılmış gibi raporlanmaz. Ayrı host yoksa ve kalibrasyon başarısızsa zorunlu tekrar açık kalır. Pilot ve yeni sonuçlar eski ham verinin üzerine yazılmaz.
