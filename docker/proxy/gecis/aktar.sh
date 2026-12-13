#!/usr/bin/env sh
# 8081 örneğini kurar ve Moodle verisini ona aktarır. Moodle'dan yalnız okur.
#   sh docker/proxy/gecis/aktar.sh
# Ön koşul: moodle-docker ve 8080 projesi (ClamAV için) açık. Hata olursa durur; vekil değiştirilmez.
# Aktarım arşivi ve raporları "moodle-gecis-arsiv" birimindedir (ham satır ve parola özeti içerir; paylaşmayın).
set -eu
export MSYS_NO_PATHCONV=1
DIR=$(cd "$(dirname "$0")" && pwd)
ROOT=$(cd "$DIR/../../.." && pwd)
if command -v cygpath >/dev/null 2>&1; then ROOT=$(cygpath -m "$ROOT"); fi
cd "$ROOT"
SDK=mcr.microsoft.com/dotnet/sdk:10.0
WEB=moodle-docker-webserver-1
MDB=moodle-docker-db-1
TOOL=moodle-gecis-aktarim

compose() { docker compose -f docker/docker-compose.gecis.yml "$@"; }

echo "== 8081 veritabanı ve şema"
compose up -d --build
i=0
until curl -fsS -o /dev/null http://localhost:8081/api/v1/health 2>/dev/null; do
    i=$((i + 1))
    [ $i -lt 60 ] || { echo "gecis-app sağlıklı olmadı" >&2; exit 1; }
    sleep 2
done
compose stop gecis-app   # aktarım hedef kapalıyken yapılır (--offline-target)

echo "== Moodle dosyaları (kopya; kaynak değişmez)"
docker exec "$WEB" tar -C /var/www/moodledata -cf - filedir |
    docker run -i --rm -v moodle-gecis-kaynak:/legacy "$SDK" tar -xf - -C /legacy

# Parolalar diske yazılmaz; konteyner koşu sonunda silinir.
menv() { docker exec "$MDB" printenv "$1"; }
SRC="Host=$MDB;Database=$(menv POSTGRES_DB);Username=$(menv POSTGRES_USER);Password=$(menv POSTGRES_PASSWORD);Options=-c default_transaction_read_only=on"
DST="Host=gecis-db;Database=moodle_gecis;Username=moodle;Password=${GECIS_DB_PASSWORD:-local_dev_only}"
export SRC DST

echo "== Aktarım (deneme, gerçek, tekrar)"
docker rm -f "$TOOL" >/dev/null 2>&1 || true
docker create --name "$TOOL" --network moodle-gecis_default -e SRC -e DST \
    -v "$ROOT:/repo:ro" -v moodle-gecis-kaynak:/legacy:ro -v moodle-gecis_gecis-files:/store \
    -v moodle-gecis-arsiv:/results "$SDK" sh -c '
set -eu
mkdir /tmp/build
tar -C /repo --exclude=bin --exclude=obj -cf - src Moodle.slnx | tar -xf - -C /tmp/build
dotnet publish /tmp/build/src/Moodle.Migration/Moodle.Migration.csproj -c Release -o /tmp/tool -v quiet --nologo
run() {
    name=$1; shift
    echo "-- $name"
    dotnet /tmp/tool/Moodle.Migration.dll --source "$SRC" --target "$DST" \
        --source-filedir /legacy/filedir --target-filedir /store --offline-target \
        --approved-archive-directory /results/archive --clamav-host clamav \
        --report-dir "/results/$name" "$@"
}
run deneme --dry-run
run ilk
run tekrar
' >/dev/null
docker network connect moodle-docker_default "$TOOL"
docker network connect docker_default "$TOOL"
code=0
docker start -a "$TOOL" || code=$?
docker rm "$TOOL" >/dev/null
[ $code -eq 0 ] || { echo "Aktarım durdu (çıkış $code). Moodle'a ve araca dokunmadan raporlayın." >&2; exit $code; }

echo "== Uygulama ve eşleme"
compose start gecis-app
sh "$DIR/harita-uret.sh"
docker compose -f docker/docker-compose.proxy.yml -f docker/docker-compose.proxy-gecis.yml up -d --force-recreate
