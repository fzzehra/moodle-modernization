# WBS-5 FILE karşılaştırmaları

Bu paket mevcut `karsilastirma.py`, `Senaryo`, `Gozlem`, `calistir` ve tablo üretimini kullanır. T-FILE-01–16 kayıtları `senaryolar/t_file_*.py` ile ortak çalıştırıcıya eklenir. Uygulama kodu değiştirilmez.

## Güvenli ortam ve yeniden üretim

Yalnız `ceren-file-*` konteynerleri kabul edilir. Fixture kodu paylaşılan konteyner adlarında yazmayı reddeder. Kurulum, kaynak Moodle DB'sinin durdurulmuş olduğunu doğrular; salt okunur cold-copy ve ayrı dataroot kullanır. Mevcut isim/dizin varsa üzerine yazmaz. Yedekler, kaynak volume'lar ve WBS-6 dosyaları korunur.

Ön koşullar: WSL/Linux Docker, mevcut PostgreSQL17/PHP8.3/.NET10/ClamAV/Playwright imajları; salt okunur Moodle kaynağı kardeş `moodle-lab/moodle`; mevcut `wbs6-clamav-data` imza volume'u yalnız salt okunur kopya kaynağıdır. Bu volume yoksa ayrıca imza indirme/sağlık adımı gerekir; test başarıyla varsayılmaz. Yerel k6 binary `moodle-lab/bin/k6` olmalı. 8480/8580 portları boş olmalı.

Repo kökünde:

```bash
FILE_LAB_CREATE=YES python3 -B ortam/testler/karsilastirma/file_lab_setup.py
python3 -B ortam/testler/karsilastirma/file_lab_ready.py
python3 -B ortam/testler/karsilastirma/file_lab_run.py 1 2 3 4 5 6
python3 -B ortam/testler/karsilastirma/file_lab_run.py 7 8 9 10 11 12 13 14 16
python3 -B ortam/testler/karsilastirma/file_performance.py
python3 -B ortam/testler/karsilastirma/file_lab_run.py 15
python3 -B ortam/testler/karsilastirma/file_lab_export.py
python3 -B -I -m unittest discover -s ortam/testler/karsilastirma -t ortam/testler/karsilastirma
```

`file_performance.py` daha önceki kampanyanın üzerine yazmayı reddeder. Yeni kampanya için ayrı çıktı/isim planı yapılmalıdır. `file_performance_summary.py` yalnız mevcut araç çıktılarını yeniden hesaplar, yük göndermez. Oturum girdisi private `coverage/wbs5-file-private/perf-sessions.json` içindedir; paylaşılmaz.

Koşu çıktıları repo dışındaki `moodle-lab/ceren-file-wbs5-runs/functional` ve `performance` alanındadır. İlk hazırlık çıktıları ignored coverage'da da korunur. Tekrarlanan işlevsel koşu önceki kaydı `preparation/` altına arşivler. Depoda yalnız kontrol edilmiş `evidence/t-file-XX/kayit.json`, `tablo.md`, performans araç JSON'ları ve özetler bulunur. DB/dataroot, cookie, özel log ve anahtar dosyaları paylaşılmaz. Betiklerdeki parolalar yalnız yeni sentetik fixture hesapları/izole DB içindir; mevcut kullanıcıya uygulanmaz.

## Kanıtların sınırı

- Yükleme/indirme/ret ve yeni sistem commit/silme/bakım gerçek HTTP ile ölçülür. Moodle fixture, commit, silme ve cron adımları Moodle File API/CLI ile yürür; bütün tarayıcı form akışı doğrulanmış sayılmaz.
- Her senaryoda sentetik private/draft alanları yeniden hazırlanır. Yeni FILE tabloları yalnız izole DB'de sıfırlanır; fiziksel içerik önce–sonra manifestiyle gözlenir. Bir önceki senaryodan kalan sahipsiz fiziksel içerik yokmuş gibi sunulmaz; yeni kalıntılar farkla belirlenir.
- T-FILE-01 1 MiB sentetik PDF başlıklı yükleme fixture'ı kullanır; PDF render kalitesi test edilmez. Diğer normal işlevsel dosyalar küçük sentetik metindir. T-FILE-15 her iki tarafta aynı 1 MiB metin içeriğini kullanır.
- T-FILE-07 paylaşım/son referans sonucu Aynı; Moodle'ın anlık çöp temizliği ile yeni retention davranışı ayrıdır ve kayıtta görünür. Yeni bakım hem süre dolmadan hem kontrollü zaman fixture'ıyla dolduktan sonra çağrıldı.
- T-FILE-08 genç, gerçekten eski ve oluşturulması eski/son etkinliği yeni taslakları ayırır. T-FILE-10 hesap hatasını, kota aşımı reddini ve DB/disk farkını birlikte kaydeder.
- T-FILE-14 gerçek TCP ClamAV, temiz kontrol ve EICAR kullanır. Moodle'da gerçek enfeksiyon mesajı, yeni sistemde `virus_detected` aranır; servis erişilemezliği başarı sayılmaz.
- T-FILE-15 tek sentetik hesaba ait **50 ayrı cookie oturumudur**; 50 farklı kişi/hesap iddiası yoktur. Giriş yük dışındadır. 50 VU, 10 sn ısınma, üçer 30 sn tekrar, 1 sn bekleme; 1 MiB ve SHA-256 her yanıtta kontrol edilir. App4CPU2GiB/DB2CPU1GiB, generator2CPU1GiB. Aynı host, sabit eski-sonra-yeni sıra, sıcak cache ve örneklenmiş kaynak tepeleri sınırdır. Önceki tek oturumlu 20,4 sn veya WBS-6 değerleriyle yüzde karşılaştırması yapılmaz.
- T-FILE-16 bildirilen 5 MiB multipart'ın 1 MiB'ı gönderildikten üç saniye sonra TCP kapatılır. Beş saniye sonra DB, kalıcı depo, `.tmp`, Moodle temp ve `/tmp/php*`/`ASPNETCORE_*` gözlenir. Bu süreç çökmesi veya commit belirsizliği enjeksiyonu değildir.
- Eşzamanlı upload/cleanup ve silme advisory korumaları ayrıca gerçek PostgreSQL .NET testleriyle desteklenir; eski–yeni karşılaştırma yerine sayılmaz.

## Bulgu sahipliği

T-FILE-02 taslağın commit sonrası kalması/tüketilmesi, T-FILE-12 ad temizleme/ret farkları açıkça Fark'tır. Yeni sistemde üretim düzeltmesi yapılmadı. 08.12.2026’da kullanıcı, Zehra’nın bu iki senaryoyu bilinçli tasarım farkı olarak yazılı kesin kabul ettiğini iletti; [karar kaydı](../../../docs/donusum/FILE.md#t-file-02-ve-t-file-12). Bu kabul yeni koşu veya WBS-5 sonucunun Aynı yapılması değildir. T-FILE-07 retention farkı mevcut BUG-03 düzeltmesi bağlamında ayrı anlatılır. Genel K1–K3 oranları bu paket tarafından değiştirilmez.

## .NET ve teslim kontrolleri

`file_regression.sh` seçili FILE entegrasyon/birim testlerini salt okunur source kopyasından /tmp/work içinde çalıştırır. Docker socket ve `TESTCONTAINERS_HOST_OVERRIDE=host.docker.internal`, gerçek clamd için `--network ceren-file-net -e CLAMAV_TEST_HOST=ceren-file-clam` gerekir. Sonuç hedefi /results olarak ignored private coverage alanına bağlanmalıdır. Kaynak test betiğini SDK 10.0 imajında `/source/ortam/testler/karsilastirma/file_regression.sh` yolundan çağırın. Bu testler eski–yeni karşılaştırma yerine sayılmaz.

Ölçüm sırasında main 558a2ff idi. İrem'in yeni `irem/wbs5-asg-karsilastirma` dalı ASG-02/03/05 kayıtları ve ortak senaryo listesine ekleme içeriyor; FILE üretim kodu değişikliği yok. Teslim kontrolü sırasında #92 ile d6e64d8 main'ine merge edildi ve dala alındı. Senaryo listesinde ASG ve FILE ekleri, rapor ve izlenebilirlikte iki tarafın kayıtları korundu. Üretim kodu değişmedi; 16 FILE karşılaştırması ve performans sonuçları 558a2ff ölçüm tabanıyla etiketlenmeye devam eder. Seray'ın IMigrationStep kodu yayımlanmış dallarda bulunmadı.
