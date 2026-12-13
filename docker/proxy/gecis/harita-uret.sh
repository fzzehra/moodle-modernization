#!/usr/bin/env sh
# Caddy eşleme tablolarını üretir: gecis/harita-odev.txt (cmid -> ödev) ve harita-ders.txt (ders).
# Moodle'dan ve 8081 veritabanından yalnız okur (salt okunur oturum). Yalnız iki tarafta da aynı kimlik,
# ders ve adla bulunan kayıt yazılır; diğerleri Moodle'da kalır.
#   sh docker/proxy/gecis/harita-uret.sh
# Vekil çalışıyorsa ardından "caddy reload" (README.md).
set -eu
export MSYS_NO_PATHCONV=1
DIR=$(cd "$(dirname "$0")" && pwd)
MOODLE_DB="${MOODLE_DB_CONTAINER:-moodle-docker-db-1}"
GECIS_DB="${GECIS_DB_CONTAINER:-moodle-gecis-gecis-db-1}"

moodle() {
    docker exec "$MOODLE_DB" sh -c 'PGOPTIONS="-c default_transaction_read_only=on" psql -X -v ON_ERROR_STOP=1 -At -F "	" -U "$POSTGRES_USER" -d "$POSTGRES_DB" -c "$1"' sh "$1"
}
modern() {
    docker exec "$GECIS_DB" sh -c 'PGOPTIONS="-c default_transaction_read_only=on" psql -X -v ON_ERROR_STOP=1 -At -F "	" -U "$POSTGRES_USER" -d "$POSTGRES_DB" -c "$1"' sh "$1"
}

TMP=$(mktemp -d)
trap 'rm -rf "$TMP"' EXIT
# satır: kimlik<TAB>ders<TAB>ad (ödevde ilk sütun assign.id; cmid Moodle sorgusunda ayrıca gelir)
moodle "select cm.id, a.id, a.course, a.name from m_course_modules cm join m_modules m on m.id=cm.module and m.name='assign' join m_assign a on a.id=cm.instance where cm.deletioninprogress=0 order by cm.id" >"$TMP/m-odev"
modern 'select "Id", "CourseId", "Title" from "Assignments"' >"$TMP/y-odev"
moodle "select id, shortname from m_course where id<>1 order by id" >"$TMP/m-ders"
modern 'select "Id", "ShortName" from crs_courses' >"$TMP/y-ders"

awk -F '\t' 'NR==FNR { y[$0]=1; next } y[$2 FS $3 FS $4] { print $1, $2 }' "$TMP/y-odev" "$TMP/m-odev" >"$TMP/odev"
awk -F '\t' 'NR==FNR { y[$0]=1; next } y[$0] { print $1, $1 }' "$TMP/y-ders" "$TMP/m-ders" >"$TMP/ders"
cp "$TMP/odev" "$DIR/harita-odev.txt"
cp "$TMP/ders" "$DIR/harita-ders.txt"

count() { wc -l <"$1" | tr -d ' '; }
echo "Ödev: Moodle $(count "$TMP/m-odev"), eşlenen $(count "$TMP/odev"). Ders: Moodle $(count "$TMP/m-ders"), eşlenen $(count "$TMP/ders")."
[ -s "$TMP/odev" ] && [ -s "$TMP/ders" ] || { echo "Harita boş: aktarım yapılmış mı?" >&2; exit 1; }
