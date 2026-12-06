# Ayrı kapasite kalibrasyonu ve K10 profil kanıtı

[Protokol](PROTOKOL.md), [ayrıntılı gerçek sonuç raporu](../../../docs/WBS-6-performans-takip-asli-ceren.md). Bu paket resmi80 adet5 VU seriye katılmaz. 6 CPU50 VU kalibrasyonu8 pilot, beşli kabul tekrarı değildir. İki sistemin her hedefi için ayrıca10 sn ısınma vardır. Tarihsel4 CPU kontroller yeniden kullanılmadı.

K10 için ayrı50 VU HTML ödev profili: eski/yeni başlangıç15 sn, yük30 sn, ilk60 sn quiescence eşleşir; yeni sistemde360 sn'ye kadar ek gözlem vardır. Profilde eski/yeni süre farkından hızlanma veya istatistiksel kabul çıkarılmaz. System.Runtime aggregate CSV, cgroup memory.stat/memory.current/cpu.stat ve PostgreSQL durum bazlı bağlantı/settings sayıları saklanır. İş verisi hashleri öncesi/sonrası aynı olmalıdır. Cgroup bellek cache'i içerir; managed heap veya Docker working set ile eş anlamlı değildir.

## Yeniden üretim

Önce [5 VU ortamını](../wbs6-current5/README.md) ayrı kopyalarda hazırlayın. Yayımlanan dizinlerin üzerine yazmayın; bütün OUT/PRIVATE yollarını yeni koşuya taşıyın. Kalibrasyon ve profil kodu aktif başka Docker container varsa durur. Varsayılan imaj/kotalar protokolde sabittir.

```sh
python3 -B ortam/testler/wbs6-profile/calibrate50.py
python3 -B ortam/testler/wbs6-current5/capacity.py --evidence ortam/testler/wbs6-profile/evidence/calibration6cpu --quota 6 --vus 50 --label calibration
python3 -B ortam/testler/wbs6-profile/profile.py
```

`dotnet-counters`10.0.750501, dotnet10 SDK sidecar içindeki ayrı ceren-diagnostics-tools volume'unda önceden kurulmalıdır:

```sh
docker run --rm --cpus 1 --memory 512m -v ceren-diagnostics-tools:/tools mcr.microsoft.com/dotnet/sdk:10.0 dotnet tool install dotnet-counters --tool-path /tools --version 10.0.750501
python3 -B ortam/testler/wbs6-profile/analyze.py
```

Araç kurulumunda volume zaten doluysa var olan sürüm doğrulanır; dosya üzerine kurulum yapılmaz. `analyze.py` yalnız profil tamamlandıktan sonra CSV/faz örneklerini yeniden hesaplar. Kurulum yük penceresinde yapılmaz. Collector yalnız özel Unix diagnostic socket kullanır; host PID/capability yetkileri eklenmez. App/DB4 CPU2 GiB/2 CPU1 GiB korunur, collector1 CPU512 MiB ek yükü profil sınırlılığıdır. Profil klonu geçici olarak ek diagnostic environment alır; varsayılan main uygulaması sonrasında aynı adla geri yüklenir, eski container silinmez. Pooling/üretim ayarları değiştirilmez.

ENV, bağlantı bilgisi, socket, DB/dataroot, özel log ve GCM kimlikleri ignored coverage'da kalır. Public kanıt kullanıcı içeriği/SQL metni/heap dump içermez. manifest.json SHA256 envanteridir; sonuçlar raporda gerçek kapasite kapısıyla birlikte değerlendirilir. Sadece dosya sayısını azaltmak için ham örnek silinmedi. Aktif YZ/insan süresi ölçülmedi.
