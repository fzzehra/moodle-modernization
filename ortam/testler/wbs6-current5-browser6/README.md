# 5 VU tarayıcı — taze eski/yeni 6 CPU serisi

[Önceden belirlenen protokol](PROTOKOL.md). Önceki4 CPU80 koşu, yeni6 CPU50 VU kalibrasyonu ve K10 profili ayrı tutulur. Bu paket yalnız tarayıcıdaki40 resmi5 VU tekrar ve8 ısınmadır. HTML karşılaştırması4 CPU serisinde kendi geçerli40 koşusuyla kalır; farklı üretici kotaları/katmanlar ortak hız oranı veya tek kabul testi olarak birleştirilmez.

[Yeniden ortam hazırlama](../wbs6-current5/README.md), [son rapor](../../../docs/WBS-6-performans-takip-asli-ceren.md). Script yolları coverage altındaki izole worktree içindir. Yeni yük için OUT/PRIVATE yeni dizine taşınmalı; yayımlanan ham kanıtın üstüne yazılmamalıdır. K10 profil işi durmalı ve varsayılan main uygulaması geri yüklenmiş olmalıdır. `run.py` aktif başka container varsa durur; profil iş tabloları öncesi/sonrası hashlerini doğrular. Aynı fixture/gerçek ClamAV önkontrolü korunur; ClamAV yük penceresinde durur.

```sh
python3 -B ortam/testler/wbs6-current5-browser6/run.py
python3 -B ortam/testler/wbs6-current5-browser6/summarize.py
python3 -B ortam/testler/wbs6-current5-browser6/verify_raw.py --output ortam/testler/wbs6-current5-browser6/evidence/raw-verification.json
python3 -B ortam/testler/wbs6-current5-browser6/capacity.py
python3 -B ortam/testler/wbs6-current5-browser6/inference.py
```

İlk komut yük üretir, diğerleri yüksüz yeniden hesaplamadır. Genel paket SHA256/bağlantı denetimi önceki5 VU paketin verify_delivery.py betiğindedir. Ham points, stats, generator cgroup ve execution dosyaları saklanır; manifest.json kendi/türetilmiş teslim özeti dışında bütün dosyaları envanterler. Sentetik ogrenci1..5 ad/parolaları yalnız izolefixture içindir. Oturum/cookie/.env/DB sırları/özel loglar Git'e girmez. Aktif YZ/insan eforu ölçülmedi.
