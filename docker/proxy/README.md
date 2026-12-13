# Ters vekil (modül modül geçiş)

WBS-2 §2.7'deki geçiş tasarımı: tek adresten girilir, taşınan yollar yeni sisteme, geri kalan her şey eski Moodle'a gider. Araç: Caddy 2.

| Adres | Ne |
| --- | --- |
| http://localhost:8088 | Vekil (tek giriş adresi) |
| http://localhost:8080 | Yeni sistem (doğrudan erişim sürer) |
| http://localhost:8000 | Eski Moodle (doğrudan erişim sürer) |

Adres olarak `localhost` yazın; `127.0.0.1:8088` Moodle koşulunu tutmaz ve Moodle başka adrese yönlendirir.

## Yönlendirme

| Yol | Hedef |
| --- | --- |
| `/api/v1/*`, `/_blazor*`, `/_framework/*`, `/_content/*` | Yeni |
| `/login` (tam), `/logout`, `/change-password` | Yeni |
| `/courses`, `/courses/*`, `/assignments/*`, `/grades`, `/plan`, `/students/*` | Yeni |
| `/advising/*`, `/my-enrollment-requests`, `/my-enrollment-requests/*`, `/admin/files` | Yeni |
| `/` (sorgusuz ve yeni sistemin oturum çerezi varsa) | Yeni |
| Diğer her şey (`/login/index.php`, `/course/…`, `/my/`, `/api/rest/…`) | Moodle |

Yeni sistemde oturum açıkken Moodle ana sayfası için `/index.php` kullanılır. İki sistemde ayrı oturum açılır (tek oturum açma yok).

Yeni sisteme `Host: localhost:8080` gönderilir: ödev sayfaları gelen `Host`'u `AsgApi__BaseUrl` ile karşılaştırır.

## Ön koşul

1. Moodle çalışıyor (`ortam/README.md`).
2. Yeni sistem çalışıyor: `docker compose -f docker/docker-compose.yml up -d`. Test betiği örnek veri (`SEED_SAMPLE_DATA=true`) ve test kullanıcısının görebildiği en az bir ödev ister.
3. Moodle'ın `config.php` dosyasında, `wwwroot` bloğunun hemen ardından şu satır (önce dosyayı **depo dışına** yedekleyin; dosya veritabanı parolası içerir):

   ```php
   if (($_SERVER['HTTP_HOST'] ?? '') === 'localhost:8088') { $CFG->wwwroot = 'http://localhost:8088'; } // ters-vekil (docker/proxy)
   ```

   Satır yalnız 8088'den gelen istekleri etkiler. Ardından önbellek temizlenir (WSL, `~/moodle-lab/moodle-docker`): `bin/moodle-docker-compose exec webserver php admin/cli/purge_caches.php`

Vekil, `host.docker.internal` ile ana makinedeki 8000 ve 8080'e bağlanır. Yalnız Docker Desktop'ta (Windows) denendi.

## Çalıştırma ve test

```bash
docker compose -f docker/docker-compose.proxy.yml up -d
PROXY_TEST_USER=<kullanici> PROXY_TEST_PASSWORD=<parola> sh docker/proxy/test-routes.sh
```

Örnek kullanıcılar `ortam/README.md`'de. Betik iki sistemde de oturum açar ve yalnız okur.

## Yeni bir özelliği taşımak

1. Veriyi aktarın. Mevcut aktarım aracı boş veritabanı ister; kullanımdaki sisteme sonradan tek modül aktarılamaz.
2. Yolunu `Caddyfile` içindeki `@modern path` satırına ekleyin.
3. Yeniden yükleyin (PowerShell; Git Bash'te başına `MSYS_NO_PATHCONV=1` yazın):

   ```powershell
   docker compose -f docker/docker-compose.proxy.yml exec proxy caddy reload --config /etc/caddy/Caddyfile
   ```

4. `test-routes.sh`'e bir `route modern <yol>` satırı ekleyip testi çalıştırın.
5. Moodle'da o işlevi kapatın: bir modül aynı anda yalnız bir sistemde yazılır.

Yolu geri almak için satırdan çıkarıp yeniden yükleyin. Yeni sistemde yazılan veri Moodle'a geri kopyalanmaz.

## Kapatma ve geri alma

1. `docker compose -f docker/docker-compose.proxy.yml down` (8000 ve 8080 etkilenmez).
2. `config.php`'yi yedekten geri yükleyin (ya da `ters-vekil` yorumlu satırı silin), `localhost:8088` geçmediğini okuyarak doğrulayın, önbelleği temizleyin.
