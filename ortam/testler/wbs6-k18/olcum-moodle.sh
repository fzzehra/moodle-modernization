#!/usr/bin/env bash
# WBS-6 K18, eski sistem (moodle-docker, WSL Ubuntu): sıcak açılış süresi ve imaj boyutu.
# Deponun kökünden (Windows Git Bash): sh ortam/testler/wbs6-k18/olcum-moodle.sh <kanıt-klasörü>
# Yalnız `stop` + `start` kullanılır. `down` veritabanını siler (ortam/README.md), `up -d`
# ortam değişkeni farkında konteyneri yeniden oluşturabilir; ikisi de kullanılmaz.
# Moodle veritabanına ve ayarlarına yazılmaz.
set -u
OUT=${1:?kanıt klasörü}
mkdir -p "$OUT" || exit 1
hata() { echo "HATA: $*" | tee -a "$OUT/sonuclar.txt" >&2; exit 1; }
URL=http://localhost:8000/login/index.php
MDC='cd ~/moodle-lab/moodle-docker && bin/moodle-docker-compose'
simdi() { date +%s.%N; }
fark() { awk -v a="$1" -v b="$2" 'BEGIN{printf "%.1f", b-a}'; }
bekle() {
  local t
  while :; do
    t=$(simdi)
    [ "$(curl -s -o /dev/null -w '%{http_code}' --max-time 5 "$URL")" = 200 ] && { fark "$1" "$t"; return 0; }
    [ "$(fark "$1" "$t" | cut -d. -f1)" -ge 600 ] && { echo "zaman_asimi"; return 1; }
    sleep 1
  done
}
{
echo "tarih_utc: $(date -u +%FT%TZ)"
wsl -d Ubuntu -- bash -ic "cd ~/moodle-lab/moodle && git rev-parse HEAD" 2>/dev/null | sed 's/^/moodle_revizyon: /'
wsl -d Ubuntu -- bash -ic "$MDC ps --format '{{.Name}} {{.Image}}'" 2>/dev/null
} > "$OUT/ortam.txt"
: > "$OUT/sonuclar.txt"
for i in 1 2 3; do
  timeout 600 wsl -d Ubuntu -- bash -ic "$MDC stop" > "$OUT/stop-$i.log" 2>&1 || hata "stop $i başarısız"
  t0=$(simdi); timeout 600 wsl -d Ubuntu -- bash -ic "$MDC start" > "$OUT/start-$i.log" 2>&1 || hata "start $i başarısız"
  s=$(bekle "$t0") || hata "sıcak $i login zaman aşımı (10 dk)"; echo "sicak_${i}_login_sn: $s" >> "$OUT/sonuclar.txt"
done
for im in moodlehq/moodle-php-apache:8.3 postgres:17 selenium/standalone-firefox:4 moodlehq/moodle-exttests:latest axllent/mailpit:v1.10; do
  docker image inspect -f "$im {{.Size}} {{.Id}}" "$im"
done > "$OUT/imajlar.txt"
wsl -d Ubuntu -- bash -ic "du -sb ~/moodle-lab/moodle | cut -f1" 2>/dev/null | sed 's/^/moodle_kaynak_bayt: /' >> "$OUT/sonuclar.txt"
docker ps --format '{{.Names}} {{.Status}}' | grep moodle-docker > "$OUT/ps-son.txt"
