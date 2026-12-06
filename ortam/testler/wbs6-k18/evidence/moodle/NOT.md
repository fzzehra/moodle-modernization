# K18 eski sistem ölçümü (05.12.2026, 19:33 UTC, Moodle cfe123f2, moodle-docker, WSL)

- Komut: `sh ortam/testler/wbs6-k18/olcum-moodle.sh ortam/testler/wbs6-k18/evidence/moodle` (çıkış 0).
- Yalnız `bin/moodle-docker-compose stop` + `start` (3 tekrar); süre `start` komutunun başından
  `http://localhost:8000/login/index.php` 200'e kadar. `down` veritabanını sildiği için (ortam/README.md) soğuk
  kurulum ölçülmedi; README'deki "kurulum yaklaşık 3 dakika" belge değeridir, ölçülmedi.
- Moodle veritabanına ve ayarlarına yazılmadı; konteynerler ölçüm sonunda çalışır durumda (`ps-son.txt`).
- İlk kurulum tek komut değildir (ortam/README.md §3–4): ortam değişkenleri (`MOODLE_DOCKER_WWWROOT`, `_DB`,
  `_PHP_VERSION`), Moodle kaynağının ayrıca indirilmesi, `up -d`, `install_database.php`, composer ve örnek veri.
- İmaj boyutları `imajlar.txt` (inspect, sıkıştırılmış) ve `imajlar-disk.txt` (diskte). Çalışma için gereken:
  moodle-php-apache ve postgres; selenium, exttests ve mailpit moodle-docker'ın varsayılan olarak açtığı test
  yardımcılarıdır. Moodle kaynak ağacı imajda değil, bağlı klasördedir (`moodle_kaynak_bayt`).
