# Son revizyon ölçüm kanıtı

Önce [protokolü](PROTOKOL.md), [ortamı](evidence/environment-latest.json) ve [fixture envanterini](evidence/fixture-current.json) okuyun. Bu dizin faea297 revizyonu için ayrı kanıttır; c33aadd ve tarihsel 9b99f11 paketleri değiştirilmez.

## Sonuçları ham veriden tekrar üretme

Repository kökünde Python3 ile, çalışan servis veya hesap bilgisi gerekmeden:

```sh
python3 -B ortam/testler/wbs6-current-latest/summarize.py
python3 -B ortam/testler/wbs6-current/verify_raw.py --evidence ortam/testler/wbs6-current-latest/evidence --output /tmp/wbs6-latest-raw-check.json
```

Özet betiği beşli resmi koşuların tamamını ve exit0 kaydını gerektirir; ürün hataları ayrıca hata oranında sayılır. TABLES.md HTML/tarayıcı gecikme, hata ve app/DB CPU/RAM tablolarını içerir. JSONL dosyaları oturum veya response body kaydetmez. stats örnekleri zaman penceresine göre süzülür; kurulum sırasındaki tepe kabul hesabına katılmaz.

## Yeni yük koşusu

Bu işlem mevcut kanıtı yeniden üretmekten farklıdır. Ayrı çıktı dizini ve uygun fixture hazırlanmalı; mevcut evidence üzerine yazılmamalıdır. run.py içindeki OUT/PRIVATE ile konteyner adları izole kopyalara yöneltilmelidir. Başlangıçta 9b99f11 kaynak DB'si ve dosya deposu bağımsız cold-copy olarak alınmıştır; eski kaynak ve volume silinmemiştir. Gerçek migration/import yapılmamıştır.

Gereksinimler: Docker/WSL2, PostgreSQL ve Moodle imajları ortam JSON'undaki sürümlerle, yeni Release uygulama imajı sabit faea297 kaynağından; k6 2.4.0 `/home/asl_ceren_can/moodle-lab/bin/k6`, Playwright1.56.1 Node bağımlılıkları `tests/e2e/node_modules`. İmaj kimlikleri ortam kaydındadır. Uygulama4CPU/2GiB, DB2CPU/1GiB, üretici4CPU/3GiB/1GiBshm; seed/cleanup kapalı. Hostta başka derleme veya yük testi çalışmamalıdır.

Sabit uygulama kaynağında derleme komutu `docker build -f docker/Dockerfile -t ceren-wbs6:faea297 .` biçimindedir. Çalışan kaynak çalışma ağacını değiştirmek yerine ayrı checkout kullanılmalıdır; oluşturulan branch adı `ceren/` ile başlamalıdır. Bu paket boş veritabanından tek komutla fixture kurmaz: yeni yük için korunmuş sentetik kaynak yedeği veya aynı kullanıcı/rol/kayıt/not/dosya envanterini sağlayan bağımsız fixture gerekir. DB dump, gerçek bağlantı sırları ve oturumlar paylaşılmaz. Yalnız sayı eşitliği yeterli değildir; hedef JSON'daki kimlikler ve hesap başına beklenen içerik de sağlanmalıdır. Bu ön koşul yoksa sonuçlar doğrudan karşılaştırılmamalıdır.

`preflight.py` salt okunur SQL ve blob SHA256 kontrolü yapar; yerel dosya kökü ayrı `coverage/night-perf-private/new-files` kopyasıdır. Bağımsız ortamda bu yol uyarlanmalıdır. ClamAV başlatılıp gerçek TCP PING ve INSTREAM ile temiz/EICAR uçtan uca testleri doğrulanmalı, ön koşul kaydedilmelidir. Sonra okuma ölçümü boyunca ClamAV durdurulmalıdır. Yalnız Unix ping, arka uç TCP sağlığına kanıt değildir; son koşuda gerçek TCP ve EICAR da doğrulanmıştır. preflight ortam kaydını yeniden yazar; özgün kanıt dizininde tekrar çalıştırmayın.

`targets.json` yalnız sentetik kullanıcı kimlikleri, hedefler ve beklenen notları içerir. `ogrenci1..10` kullanıcı adı/parolası yalnız izole test fixture'ıdır; gerçek hesap parolası değildir. Gerçek oturum cookie veya tokenları bellekte tutulur ve paketlenmez. Yerel bağlantı sırları private env dosyalarında kalır; repository'ye girmez.

Yeni ayrı dizinde önce `python3 -B <dizin>/run.py --pilot`, sonra `python3 -B <dizin>/run.py` çalıştırılır. Pilot16 adet5VU/3sn işlevsel kontrol, resmi seri16ısınma+80adet50VU/15sn ölçümdür. Betik mevcut tamamlanmış koşuyu atlar; eski çıktıyla yeni imajı karıştırmamak için yeni dizin zorunludur. Kurulum/çıkış günlükleri özel coverage altında, resmi points/summary/stats/execution bu pakette tutulur. Sonrasında summarize ve verify_raw çalıştırılır; dosya manifesti/hash doğrulanır.

## Saklama

Ham points, summary, stats ve execution; pilot ve ısınma kayıtları; fixture/ortam/target JSON ve betikler kanıttır. Bunlar dosya sayısını azaltmak için atılmaz. Tam stdout, tarayıcı trace/oturum, node_modules, env, DB dump/volume ve Docker cache repository dışındadır. Gerekirse paket manifestiyle birlikte salt okunur ZIP/TAR arşivi alınabilir; özgün yerel kopya silinmez ve arşivin hash'i ayrı kaydedilir. GitHub tek dosya100MiB sınırı altında olma ve toplam boyut son teslim envanterinde kontrol edilir.

[GitHub dosya sınırları](https://docs.github.com/en/repositories/working-with-files/managing-large-files/about-large-files-on-github): normal Git dosyalarında50MiB uyarı,100MiB engel; dosyaların tekil boyutları teslim envanterinde bulunur. Repository'nin mevcut WBS-6 kanıt saklama standardı [özgün envanterde](../wbs6/INVENTORY.md) açıklanır.
