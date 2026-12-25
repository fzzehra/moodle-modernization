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
| `/api/v1/*`, `/_blazor*`, `/_framework/*`, `/_content/*`, `/hubs/*` | Yeni |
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

## Gerçek geçiş kipi (aktarılmış veri + eski bağlantı yönlendirmesi)

Vekil, Moodle'dan aktarılmış veriyle çalışan ikinci bir yeni sisteme (http://localhost:8081, proje `moodle-gecis`, ayrı veritabanı) bağlanır; Moodle sayfalarındaki taşınmış özellik bağlantıları yeni sayfayı açar. 8000, 8080 ve `docker-compose.yml` değişmez.

Ön koşul: yukarıdaki `config.php` satırı; moodle-docker ve 8080 projesi açık (ClamAV oradan kullanılır).

```bash
sh docker/proxy/gecis/aktar.sh
```

Betik sırasıyla: 8081 veritabanını ve şemasını kurar; Moodle `filedir` kopyasını alır; aktarım aracını (deneme, gerçek, tekrar) Moodle'a salt okunur bağlantıyla çalıştırır; eşleme tablolarını üretir; vekili geçiş kipinde yeniden oluşturur. Aktarım durursa betik de durur ve vekil değişmez. Raporlar ve özel arşiv `moodle-gecis-arsiv` birimindedir (ham satır ve parola özeti içerir; paylaşmayın, depoya koymayın).

Kullanıcılar Moodle'daki kullanıcı adı ve parolayla girer. Tek oturum açma yoktur: ilk taşınmış bağlantıda yeni sistemin giriş sayfası açılır, girişten sonra istenen sayfaya dönülür (10 dakikalık `proxy_return` çerezi).

| Moodle | Yeni sistem |
| --- | --- |
| `/mod/assign/view.php?id=CM` (action yok ya da `view`) | `/assignments/A` |
| `…&action=editsubmission` | `/assignments/A/submit` |
| `…&action=grading`, `…&action=grader` (userid yok) | `/assignments/A/submissions` |
| `…&action=grader&userid=U` | `/assignments/A/learners/U/grade` |
| `/mod/assign/index.php?id=C` | `/courses/C/assignments` |
| `/grade/report/grader/index.php?id=C` | `/courses/C/gradebook` |
| `/grade/report/user/index.php?id=C` (userid yok) | `/courses/C/my-grades` |
| `/grade/report/overview/index.php` (sorgusuz) | `/grades` |
| `/course/index.php` | `/courses` (kategori süzgeci kaybolur) |

Moodle'da kalanlar: ders sayfası (`/course/view.php`; aktarılmayan içerik orada), katılımcılar (yeni sayfa öğrenciye kapalı), ders kaynakları, eşlemede olmayan id'ler, POST istekleri. Herhangi bir bağlantıya `moodle=1` eklenirse Moodle'da açılır.

Yalnız yönlendirme yapılır; Moodle'da işlev kapatılmaz (8000'den doğrudan ve Moodle web servisleriyle yazma açık kalır).

### Eşleme tablosunu yeniden üretme

Moodle bağlantısındaki ödev kimliği `course_modules.id`'dir; yeni sistem `assign.id` kullanır. `gecis/harita-uret.sh`, iki veritabanından salt okuyarak `gecis/harita-odev.txt` (cmid → ödev) ve `harita-ders.txt` dosyalarını üretir (Git'e girmez). Yalnız iki tarafta aynı kimlik, ders ve adla bulunan kayıt yazılır.

```bash
sh docker/proxy/gecis/harita-uret.sh
docker compose -f docker/docker-compose.proxy.yml -f docker/docker-compose.proxy-gecis.yml exec proxy caddy reload --config /etc/caddy/Caddyfile
```

(Git Bash'te ikinci komutun başına `MSYS_NO_PATHCONV=1` yazın.)

### Test

```bash
PROXY_REDIRECTS=1 PROXY_TEST_USER=ogretmen1 PROXY_TEST_PASSWORD=<parola> sh docker/proxy/test-routes.sh
```

`PROXY_REDIRECTS` verilmeden çalıştırılan testler varsayılan kip (override'sız vekil, 8080) içindir.

### Geri alma

1. `docker compose -f docker/docker-compose.proxy.yml up -d --force-recreate` (vekil 8080'e ve yönlendirmesiz davranışa döner; 8081 kapalıyken de bunu çalıştırın).
2. `docker compose -f docker/docker-compose.gecis.yml down` (veriyi de silmek için `-v`).
3. `docker volume rm moodle-gecis-kaynak moodle-gecis-arsiv`.

Moodle'da geri alınacak bir şey yoktur.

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
