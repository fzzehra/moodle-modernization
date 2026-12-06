# Main 1209694 — ayrı resmi 5 VU paketi

Bu paket 80 resmi5 VU tekrar +16 işlevsel pilot +16 ısınma içerir. HTML ve Chromium veri-hazır süreleri ayrıdır. Başlangıç/bitiş ve exit code execution.json; ham hedef örnekleri points; app/DB/üretici Docker stats ve gerçek cgroup/VM ölçümleri ayrı jsonl dosyalarıdır. Isınma/pilot dosyaları ölçüm kanıtıdır, resmi sonuçlara katılmaz. Özgün160 ve iki ayrı80 paket değiştirilmez.

[Önceden belirlenen protokol](PROTOKOL.md), [sonuçlar](evidence/TABLES.md), [kapasite](evidence/capacity.json), [rapor](../../../docs/WBS-6-performans-takip-asli-ceren.md). 5 VU tarayıcıda CPU throttle görüldü; kapasite/kabul açık. Eşiklerin sağlanması ve ham doğrulama ayrı kavramlardır.

## Yüksüz yeniden hesaplama

```sh
python3 -B ortam/testler/wbs6-current5/summarize.py
python3 -B ortam/testler/wbs6-current5/verify_raw.py --output ortam/testler/wbs6-current5/evidence/raw-verification.json
python3 -B ortam/testler/wbs6-current5/capacity.py
python3 -B ortam/testler/wbs6-current5/verify_delivery.py
```

1817 bağımsız ham aritmetik kontrolü geçmiştir. Bu sayı ürün testi/ek yük koşusu değildir. manifest.json SHA256/byte envanteridir; manifest ve kendi türetilmiş delivery-validation.json öz-hash döngüsüne dahil edilmez.

## Yeni yük çalıştırma

Yeni çıktı dizini ve PRIVATE yolu belirleyin; yayımlanan kanıtın üstüne çalıştırmayın. [Önceki ortam hazırlama kılavuzu](../wbs6-current-latest/README.md) ve bu paketin protokolüyle ayrı legacy DB/dataroot ve yeni target kopyaları kurulur. Kaynak commit1209694 Release imajı, k6 2.4.0, Playwright1.56.1 ve mevcut tests/e2e/node_modules gerekir. Scriptler coverage altındaki izole worktree konumunu kullanır; başka yerleşimde ROOT/PRIMARY ve özel dosya yolları uyarlanmalıdır. Özel .env, DB/dataroot, oturum ve loglar Git'e girmez. Özgün kaynak DB'de fixture düzenleme/import yapmayın.

`preflight.py` salt okunur sayılar/blob SHA256 + gerçek ClamAV readiness doğrular. ClamAV clean/EICAR ayrı testte geçmeli; test/derleme/ClamAV yük öncesi durmalı. Başarılı önkontrolden sonra `python3 -B ortam/testler/wbs6-current5/run.py --pilot`, daha sonra `python3 -B ortam/testler/wbs6-current5/run.py` çalışır. Bu runner tek sistem/katman yükünü sırayla yürütür; profiling eklenmez. Varsayılan var olan başarılı koşuyu atlar; yeniden deney için her zaman yeni dizin kullanılmalıdır.

ogrenci1..10 ve aynı adlı parolalar yalnız izole sentetik fixture hesaplarıdır; gerçek kullanıcı parolası değildir. Ham özetler setup_data/cookie yazmaz; geçmişte bu alanın özgün özel kopyaları Git dışında tutulmuştur. E-posta, oturum, DB sırları veya heap dump bu pakette yoktur.

Aktif YZ/insan eforu ölçülmedi. Koşu süresi efor sayılmaz. İnsan incelemesi yapılmış varsayılmadı; kullanıcının talimatıyla ek onay beklenmez. Tam WBS-4 ve genel performans kabulü kapatılmaz.
