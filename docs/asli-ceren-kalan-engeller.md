# Aslı Ceren — güncel kabul ve kalan sınırlar (08.12.2026)

[WBS-4 §5 nihai sonuçları](WBS-4-yeni-islevler-aktarim.md#5-veri-aktarımı-2-aslı-ceren) · [Gerçek ham kanıt özeti/protokol](../ortam/testler/asg-grd/aktarim-gercek/APPROVED-ARCHIVE.md).

| Önceki engel | Güncel gerçek sonuç |
| --- | --- |
| D03 |4 new özgün durumda özel arşivde; 10 canlıteslim, sahte içerik yok |
| D09 |4 ödev bildirim ayarı/toplam 199 metadata-config kaydı özel arşivde; eksikdavranış etkinleştirilmedi |
| D13 |6 dosya+3 dizin metadata, 5 blob; özgünmetadata/MoodleSHA1/size/SHA256 eşleşti; teslimdiyeetiketlenmedi |
| GRD entegrasyonu |#149 korundu; 7 min/max aynı(6×0–100, 1×0–200); backfill 4 mevcutödev kalemini değiştirmedi, mükerrer 0 |
| Gerçek aktarım/tekrar/kesinti |58 ürün+13 arşivsatırı=71 kaynak; 4 CLIkoşuexit 0, ikigerçekkill/devambaşarılı, 499 kaynak tablo aynı |

Onay, kullanıcının ilettiği Zehra/Sinem yazılı ekip mesajlarıdır; GitHub review uydurulmaz. Arşiv gerçekten uygulanmış/doğrulanmıştır; önceki 06.12 karar matrisi ve başarısızraporlar Gitgeçmişi/özgünkanıtlarda korunur. İzolesnapshot kabulü üretim cutover veya eksikdavranışların yeniüründeeşdeğerliği değildir. TeslimCI/normalmergePR105 üzerinden izlenir.

| Kalan sınır / ekip kararı | Durum |
| --- | --- |
| K8 tarayıcı 50 VU | **Ölçülemedi — donanım sınırlılığı olarak kapatıldı.** Başarılı ölçüm değildir; geçerli 5 VU verileri ve eski başarısız/pilot kayıtlar korunur. Yeni ölçüm yapılmadı |
| K10 |Son geçerli 5 VUbrowser 4 hedefteDBRAMbaşarısızlığı korunur; profil sonuçları eşik düşürülmeden [raporda](WBS-6-performans-takip-asli-ceren.md) |
| T-FILE-02/12 | **Bilinçli tasarım farkı olarak kesin kabul edildi.** Kaynak: kullanıcının ilettiği Zehra’nın yazılı kabulü (08.12.2026). WBS-5 Fark sonuçları korunur |

K17’nin üç kendi kapsamı için **Ölçülmedi** kayıtları kabul edildi; COCOMO ve kanıtları aynı. Diğer tamamlanmış görevler bu oturumda yeniden yapılmadı. Aktif YZ/insan eforu Ölçülmedi; başkasınıngörevi üstlenilmedi.
