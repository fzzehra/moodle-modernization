#!/bin/sh
# Eski ve yeni sistemin yalıtılmış ölçüm kopyaları (olc-*). Kaynak Moodle laboratuvarına yazmaz. Kullanım: sh kur.sh <özel-dizin>
# Önkoşul: moodle-docker webserver ve db konteynerleri çalışıyor; docker_clamav-data birimi ve dotnet SDK var.
set -eu
P=$1; HERE=$(cd "$(dirname "$0")" && pwd); ROOT=$(cd "$HERE/../../../.." && pwd); mkdir -p "$P"
dotnet publish "$ROOT/src/Moodle.Api/Moodle.Api.csproj" -c Release -o "$P/yayin"
docker network create olc
for s in old new; do
  docker run -d --name olc-$s-db --network olc --cpus 2 --memory 1g -e POSTGRES_USER=moodle -e POSTGRES_DB=moodle -e POSTGRES_PASSWORD=lab_only -v olc-$s-db:/var/lib/postgresql/data postgres:17
done
cat > "$P/config.php" <<'PHP'
<?php
unset($CFG);global $CFG;$CFG=new stdClass();
$CFG->dbtype='pgsql';$CFG->dblibrary='native';$CFG->dbhost='olc-old-db';$CFG->dbname='moodle';$CFG->dbuser='moodle';$CFG->dbpass=getenv('OLD_DB_PASSWORD');$CFG->prefix='m_';
$CFG->wwwroot='http://localhost:8480';$CFG->dataroot='/var/www/moodledata';$CFG->admin='admin';$CFG->directorypermissions=0777;$CFG->debug=0;$CFG->debugdisplay=0;$CFG->passwordpolicy=0;$CFG->cronclionly=1;
require_once(__DIR__.'/lib/setup.php');
PHP
# Kod ve dosyalar iki sistemde de Docker biriminde durur (Mac klasörü bağlamak dosya okumayı yavaşlatır).
docker run --rm --volumes-from moodle-docker-webserver-1:ro -v olc-old-code:/to --entrypoint sh postgres:17 -c 'cd /var/www/html && tar cf - --exclude=.git . | tar xf - -C /to'
docker run --rm -v olc-old-code:/to -v "$P/config.php":/c.php:ro postgres:17 sh -c 'cp /c.php /to/config.php; chmod 644 /to/config.php'
docker exec moodle-docker-webserver-1 tar cf - -C /var/www/moodledata . | docker run --rm -i -v olc-old-data:/to postgres:17 sh -c 'tar xf - -C /to; chown -R 33:33 /to'
docker run --rm -v docker_clamav-data:/from:ro -v olc-clam:/to --entrypoint sh postgres:17 -c 'cp -a /from/. /to/'
docker run --rm -v "$P/yayin":/from:ro -v olc-new-app:/to postgres:17 sh -c 'cp -a /from/. /to/'
until docker exec olc-old-db pg_isready -U moodle -h 127.0.0.1 && docker exec olc-new-db pg_isready -U moodle -h 127.0.0.1; do sleep 1; done
docker exec moodle-docker-db-1 pg_dump -U moodle moodle | docker exec -i olc-old-db psql -q -U moodle -d moodle
docker run -d --name olc-clam --network olc -v olc-clam:/var/lib/clamav clamav/clamav:stable
until docker exec olc-clam clamdscan --ping=1; do sleep 2; done
docker run -d --name olc-old --network olc --cpus 4 --memory 2g -p 127.0.0.1:8480:80 -e OLD_DB_PASSWORD=lab_only -v olc-old-code:/var/www/html -v olc-old-data:/var/www/moodledata moodlehq/moodle-php-apache:8.3
docker cp "$ROOT/ortam/testler/karsilastirma/file_legacy.php" olc-old:/tmp/file_legacy.php
# İç port dış portla aynı olmalı: ödev sayfası AsgApi__BaseUrl istek adresinden farklıysa içerik yerine hata gösterir.
docker run -d --name olc-new --network olc --cpus 4 --memory 2g -p 127.0.0.1:8580:8580 -w /app -v olc-new-app:/app:ro -v olc-new-files:/var/moodle-files -v olc-new-keys:/var/moodle-keys \
  -e ASPNETCORE_URLS=http://+:8580 -e ASPNETCORE_ENVIRONMENT=Development -e FILES_ROOT=/var/moodle-files -e DataProtection__KeysPath=/var/moodle-keys \
  -e SEED_SAMPLE_DATA=true -e ASG_SEED_SAMPLE=true -e Database__Initialize=true -e Files__CleanupEnabled=false -e ClamAv__Host=olc-clam -e AsgApi__BaseUrl=http://localhost:8580 \
  -e "ConnectionStrings__Default=Host=olc-new-db;Database=moodle;Username=moodle;Password=lab_only" mcr.microsoft.com/dotnet/aspnet:10.0 dotnet Moodle.Api.dll
until curl -fs http://localhost:8580/api/v1/health; do sleep 1; done
docker exec -i olc-new-db psql -v ON_ERROR_STOP=1 -U moodle -d moodle < "$HERE/notlar.sql"
# Moodle'ın ilk ziyaret turu sayfayı örttüğü için ekran görüntüsü ve Lighthouse öncesinde kapatılır (k6'dan sonra).
# docker exec olc-old-db psql -U moodle -d moodle -c 'update m_tool_usertours_tours set enabled=0'
# docker exec -u www-data olc-old php /var/www/html/admin/cli/purge_caches.php
# Kaldırma: docker rm -f olc-old olc-new olc-old-db olc-new-db olc-clam; docker volume rm $(docker volume ls -q -f name=olc-); docker network rm olc
