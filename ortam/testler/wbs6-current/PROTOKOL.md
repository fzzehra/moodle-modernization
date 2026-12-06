# Güncel 50 VU doğrulama protokolü

Ölçümden önce sabitlenen kapsam: dört okuma senaryosu (katalog, ders, ödev, kişisel not), HTML ve tarayıcı ayrı; iki sistemde beşer15sn tekrar,10sn ısınma,5sn ara,1sn think. Toplam80 resmi koşu; önceki160 koşu korunur. 5VU yalnız3sn işlevsel pilot; güncel5VU performans kabulü veya bütün yük aralıkları için genel kabul iddiası yapılmaz. Öncelik önceki50VU sorunlarını eşdeğer güncel çiftle doğrulamaktır. Ölçülen yeni revizyon ASG arayüz dalının açık commit'i olarak ortam kaydına yazılır; main'e merge edilmiş sayılmaz.

Uygulama4CPU/2GiB,DB2CPU/1GiB,generator4CPU/3GiB+1GiB shm; aynı host; karşı sistem durdurulur. Önce eski sonra yeni; sıra/host etkisi sınırlılıktır. K8 karşılaştırması sansürsüz p95 medyanı ve50VU<=1000ms; K9 hata<%1; K10 app+DB CPU/RAM ortalama/örneklenmiş tepe sekiz koşulun tamamı. Hata/zaman aşımında gerçek veri-hazır p95 sansürlüdür; hızlanma iddiası yapılmaz. Tamamlanmamış beşli seri kabul edilmez. Mann–Whitney yalnız5+5 koşu düzeyinde,8 planlı karşılaştırma ailesi; istekler bağımsız tekrar sayılmaz.

Kaynak DB/ham veriler korunur; güncel yeni DB/dosya deposu ayrı cold-copy'dir. ClamAV gerçek PONG ve dosya envanteri kontrolünden sonra okuma ölçümünde tarihsel protokolle aynı biçimde durdurulur. Metin/dosya yazma yükü ve K11/K12 kapsam dışıdır. Başka test/derleme koşuları ölçümle eşzamanlı çalıştırılmaz.

Tarayıcı üreticisinin önceki2CPU sınırını azaltmak için bu gece iki sisteme de4CPU verildi. Tarihsel160 koşuyla doğrudan hızlanma kıyası yapılmaz; esas kıyas eşit4CPU üreticili taze çift arasındadır. Gerçek CPU/RAM örnekleriyle kapasite sınırları ayrıca değerlendirilir.
