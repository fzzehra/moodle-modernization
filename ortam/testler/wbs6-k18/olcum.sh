#!/usr/bin/env bash
# WBS-6 K18: tek komutla çalışma, imaj boyutu, açılış süresi (yeni sistem).
# Deponun kökünden: sh ortam/testler/wbs6-k18/olcum.sh <kanıt-klasörü>
# Eşik komutu: docker compose -f docker/docker-compose.yml up --build
# Burada yalıtım için -p wbs6k18 (ayrı birimler, mevcut "docker" projesine dokunmaz)
# ve beklemeden süre ölçmek için -d eklenir; ikisi de çalışmayı değiştirmez.
# Ön koşul: 8080 ve 55432 portları boş (mevcut "docker" projesi `stop` ile durdurulur).
set -u
hata() { echo "HATA: $*" | tee -a "$OUT/sonuclar.txt" >&2; exit 1; }
OUT=${1:?kanıt klasörü}
mkdir -p "$OUT" || exit 1
curl -s -o /dev/null --max-time 3 http://localhost:8080 && { echo "8080 dolu"; exit 1; }
P="docker compose -p wbs6k18 -f docker/docker-compose.yml"
BASE=http://localhost:8080
simdi() { date +%s.%N; }
fark() { awk -v a="$1" -v b="$2" 'BEGIN{printf "%.1f", b-a}'; }
bekle() { # $1 url, $2 başlangıç; 200 gelene kadar 1 sn aralıkla, en çok 600 sn (10 dk); aşılırsa betik hata verip çıkar
  local t
  while :; do
    t=$(simdi)
    [ "$(curl -s -o /dev/null -w '%{http_code}' --max-time 5 "$1")" = 200 ] && { fark "$2" "$t"; return 0; }
    [ "$(fark "$2" "$t" | cut -d. -f1)" -ge 600 ] && { echo "zaman_asimi"; return 1; }  # çağıran hata() ile çıkar
    sleep 1
  done
}
giris_denemesi() { # var olmayan kullanıcıyla yanlış giriş: 500 değil 4xx beklenir
  local jar tok
  jar=$(mktemp)
  tok=$(curl -s -c "$jar" -b "$jar" "$BASE/api/v1/antiforgery" | sed -n 's/.*"token":"\([^"]*\)".*/\1/p')
  curl -s -c "$jar" -b "$jar" -o "$OUT/giris-yaniti.json" -w '%{http_code}' \
    -H 'Content-Type: application/json' -H "X-CSRF-TOKEN: $tok" \
    -d '{"username":"k18_olmayan_kullanici","password":"yanlis"}' "$BASE/api/v1/auth/login"
  rm -f "$jar"
}

{
echo "tarih_utc: $(date -u +%FT%TZ)"
echo "depo_head: $(git rev-parse HEAD)"
docker version --format 'docker: {{.Server.Version}}'
docker compose version
} > "$OUT/ortam.txt"

# 1) Önbelleksiz derleme süresi (bilgi; temel imajlar yerelde, çekme hariç)
t0=$(simdi); timeout 600 $P build --no-cache > "$OUT/build-no-cache.log" 2>&1 || hata "build --no-cache başarısız/zaman aşımı"; t1=$(simdi)
echo "build_no_cache_sn: $(fark "$t0" "$t1")" > "$OUT/sonuclar.txt"

# 2) Soğuk açılış: boş birimler, tek komut (derleme önbellekte)
t0=$(simdi); timeout 600 $P up --build -d > "$OUT/up-soguk.log" 2>&1 || hata "up başarısız (bkz. up-soguk.log)"
s=$(bekle $BASE/api/v1/health "$t0") || hata "soğuk health zaman aşımı"; echo "soguk_health_sn: $s" >> "$OUT/sonuclar.txt"
s=$(bekle $BASE/login "$t0") || hata "soğuk /login zaman aşımı"; echo "soguk_login_sayfasi_sn: $s" >> "$OUT/sonuclar.txt"
echo "giris_denemesi_http: $(giris_denemesi)" >> "$OUT/sonuclar.txt"
$P ps > "$OUT/ps-soguk.txt" 2>&1

# 3) Sıcak açılış: stop + start, 3 tekrar
for i in 1 2 3; do
  timeout 600 $P stop > /dev/null 2>&1 || hata "stop başarısız"
  t0=$(simdi); timeout 600 $P start > /dev/null 2>&1 || hata "start başarısız"
  s=$(bekle $BASE/api/v1/health "$t0") || hata "sıcak $i health zaman aşımı"; echo "sicak_${i}_health_sn: $s" >> "$OUT/sonuclar.txt"
done

# 4) ClamAV durumu (modern ona bağlı değil; sağlık süresine girmez)
t0=$(simdi)
while [ "$(docker inspect -f '{{.State.Health.Status}}' wbs6k18-clamav-1)" != healthy ]; do
  [ "$(fark "$t0" "$(simdi)" | cut -d. -f1)" -ge 600 ] && hata "ClamAV 10 dk içinde sağlıklı olmadı"; sleep 2; done
echo "clamav_saglik: $(docker inspect -f '{{.State.Health.Status}}' wbs6k18-clamav-1) (sıcak 3. başlangıçtan +$(fark "$t0" "$(simdi)") sn)" >> "$OUT/sonuclar.txt"

# 5) İmaj boyutları (down --rmi local'dan önce)
for im in wbs6k18-modern postgres:17 clamav/clamav:stable; do
  docker image inspect -f "$im {{.Size}} {{.Id}}" "$im"
done > "$OUT/imajlar.txt"
docker image history wbs6k18-modern > "$OUT/imaj-katmanlari.txt"

# 6) Temizlik: yalnız yalıtılmış proje
$P down -v --rmi local > "$OUT/down.log" 2>&1
echo "down_cikis_kodu: $?" >> "$OUT/sonuclar.txt"
