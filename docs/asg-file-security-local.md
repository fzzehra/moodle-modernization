# ASG ve FILE test ortamlarının güvenlik taraması

İzole Docker ağlarında oturumsuz ZAP baseline (2.17.0, bir dakika spider, pasif kurallar) çalıştırıldı. Moodle kök adresinde 51 PASS, 17 WARN, 0 FAIL; yeni sistemde 60 PASS, 8 WARN, 0 FAIL görüldü. Giriş gerektiren teslim ve yükleme işlemleri bu kapsamın dışında. Moodle için 20020 uyarıları robots.txt ve sitemap.xml yanıtlarındaki PHP ve Apache sürüm bilgisine dayanıyor. Dağıtım yamaları ayrıca incelenmeli. Yeni uygulamada 10021, 10049, 10055, 10063, 10109, 10111, 10112 ve 90004 raporlandı. Oturum ve giriş tanımlaması tek başına güvenlik açığı kanıtlamaz.

Trivy imaj taraması, DB şeması 2, UpdatedAt 2026-12-25T13:08:08Z. Sayılar paket ve güvenlik açığı eşleşmeleridir.

| İmaj / kapsam | Kritik | Yüksek | Orta | Düşük | Bilinmeyen | Düzeltilmiş sürümü olan |
|---|---:|---:|---:|---:|---:|---:|
| moodlehq/moodle-php-apache:8.3 OS | 24 | 772 | 3780 | 1756 | 77 | 3447 |
| ceren-ntf:local OS | 0 | 0 | 35 | 5 | 0 | 0 |
| ceren-ntf:local .NET | 0 | 0 | 1 | 0 | 0 | 1 |

Eski imaj kimliği `sha256:495711228a26e352819ce5005c83a28f88eca292f971853b994b66025fb16b9f`, yeni imaj kimliği `sha256:e8f77614bb1b0cff1b0e3a594eff072813985e1b063558c84916b7249ad38bdf` (#238, 60c3d38). Moodle kaynakları dışarıdan bağlandığı için PHP uygulama bağımlılıklarının kapsamı eksik. Yeni imaj uygulamayı içeriyor. İmajlar arasında uygulama güvenliği sıralaması yapılmadı.

İzole ortamda her hedef için kullanılan komutlar

```sh
zap-baseline.py -t http://wbs6-old -m 1 -J old.json
zap-baseline.py -t http://modern:8080 -m 1
trivy image --scanners vuln --format json --output old-trivy.json --input old.tar
trivy image --scanners vuln --format json --output new-trivy.json --input new.tar
```

Yerel ham kayıtlar coverage/p2-asg-local altında old.json ve iki Trivy JSON dosyası, yeni ortamın konsol raporu /tmp/newzap.log. Ham raporlar erişim kontrollü ortamda tutulmalıdır.
