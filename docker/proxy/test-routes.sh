#!/usr/bin/env sh
# Ters vekil yönlendirmelerini doğrular. Hiçbir veriyi değiştirmez (yalnız oturum açar ve okur).
#   PROXY_TEST_USER=... PROXY_TEST_PASSWORD=... sh docker/proxy/test-routes.sh
# Kullanıcı iki sistemde de tanımlı ve yeni sistemde bir ödevi görebilir olmalı (README.md).
# Gerekenler: curl, node 22+ (WebSocket denetimi).
# Geçiş kipi (vekil docker-compose.proxy-gecis.yml ile): ayrıca PROXY_REDIRECTS=1 verin.
set -u
: "${PROXY_TEST_USER:?PROXY_TEST_USER tanimli degil}"
: "${PROXY_TEST_PASSWORD:?PROXY_TEST_PASSWORD tanimli degil}"
BASE="${PROXY_URL:-http://localhost:8088}"

TMP=$(mktemp -d)
trap 'rm -rf "$TMP"' EXIT
cd "$TMP" || exit 1
PASS=0
FAIL=0

ok()  { PASS=$((PASS + 1)); printf 'GECTI  %s\n' "$1"; }
bad() { FAIL=$((FAIL + 1)); printf 'KALDI  %s\n' "$1"; }
check() { if [ "$2" = "$3" ]; then ok "$1 ($3)"; else bad "$1: beklenen '$2', gelen '$3'"; fi; }

# get YOL [curl secenekleri]: başlıklar h, gövde b
get() { p=$1; shift; : > h; : > b; curl -s --max-time 120 -D h -o b "$@" "$BASE$p"; }
status() { sed -n '1s/^[^ ]* \([0-9]*\).*/\1/p' h | tr -d '\r'; }
hdr() { grep -i "^$1:" h | tail -1 | sed 's/^[^:]*: *//' | tr -d '\r'; }
# Eski doğrudan adresler: düz, JSON kaçışlı ve URL kodlu biçimler
leaks() { grep -qE 'localhost(:|%3A)(8000|8080|8081)' "$1"; }

# route SISTEM YOL [DURUM]
route() {
    get "$2"
    check "$2 -> $1" "$1" "$(hdr X-Served-By)"
    [ -n "${3:-}" ] && check "$2 durum" "$3" "$(status)"
    case "$(hdr Location)" in
        *localhost:8000* | *localhost:8080* | *localhost:8081*) bad "$2 Location vekil disina cikiyor: $(hdr Location)" ;;
    esac
}

echo "== Yeni sistem yollari"
route modern /api/v1/health 200
route modern /login 200
route modern /logout 302
check "/logout hedefi" /login "$(hdr Location)"
for p in /change-password /courses /courses/1 /assignments/1 /grades /plan /students/1/plan \
    /advising/requests /my-enrollment-requests /admin/files; do
    route modern "$p"
    case "$(status)" in 404 | 502 | 000 | "") bad "$p durum $(status)" ;; esac
done
route modern /_content/Moodle.Web/app.css 200
route modern /_framework/blazor.web.js 200

echo "== Moodle yollari"
route moodle / 303
route moodle '/?redirect=0'
route moodle /login/index.php 200
cp b moodle-login.html
if [ "${PROXY_REDIRECTS:-}" = 1 ]; then
    route moodle '/course/index.php?moodle=1'
else
    route moodle /course/index.php
fi
route moodle /my/
route moodle /api/rest/v2/openapi.json

echo "== Moodle adresleri vekilde kaliyor"
if grep -qF '"wwwroot":"http:\/\/localhost:8088"' moodle-login.html; then ok "M.cfg.wwwroot 8088"; else bad "M.cfg.wwwroot 8088 degil"; fi
if leaks moodle-login.html; then bad "giris sayfasinda 8000/8080 adresi var"; else ok "giris sayfasinda 8000/8080 adresi yok"; fi
css=$(grep -oE 'theme/styles\.php/[^"]*' moodle-login.html | head -1)
if [ -n "$css" ]; then
    route moodle "/$css" 200
    if leaks b; then bad "tema CSS'inde 8000/8080 adresi var"; else ok "tema CSS'inde 8000/8080 adresi yok"; fi
else
    bad "tema CSS baglantisi bulunamadi"
fi

echo "== Kok yol"
get / -H 'Cookie: .AspNetCore.Identity.Application=x'
check "/ yeni cerezle" modern "$(hdr X-Served-By)"
get '/?redirect=0' -H 'Cookie: .AspNetCore.Identity.Application=x'
check "/?redirect=0 yeni cerezle" moodle "$(hdr X-Served-By)"

echo "== Moodle girisi"
get /login/index.php -c mj -b mj
token=$(grep -oE 'name="logintoken" value="[^"]*"' b | head -1 | sed 's/.*value="//; s/"$//')
get /login/index.php -c mj -b mj -L --data-urlencode "username=$PROXY_TEST_USER" \
    --data-urlencode "password=$PROXY_TEST_PASSWORD" --data-urlencode "logintoken=$token"
get /my/ -c mj -b mj
check "Moodle /my/ oturumla" 200 "$(status)"
if grep -q 'login/logout.php?sesskey=' b; then ok "Moodle oturumu acik"; else bad "Moodle oturumu acilmadi"; fi
if grep -qE 'href="http://localhost:(8000|8080|8081)' b; then bad "/my/ icinde 8000/8080 baglantisi var"; else ok "/my/ baglantilari vekilde"; fi

echo "== Yeni sistem girisi ve odev sayfasi"
get /api/v1/antiforgery -c nj -b nj
csrf=$(sed -n 's/.*"token":"\([^"]*\)".*/\1/p' b)
get /api/v1/auth/login -c nj -b nj -H "X-CSRF-TOKEN: $csrf" -H 'Content-Type: application/json' \
    -d "{\"username\":\"$PROXY_TEST_USER\",\"password\":\"$PROXY_TEST_PASSWORD\"}"
check "yeni sistem girisi" 200 "$(status)"
get / -c nj -b nj
check "giristen sonra /" modern "$(hdr X-Served-By)"

# Kullanıcının görebildiği ilk ödevi bul
aid=""
title=""
get /api/v1/courses -c nj -b nj
for c in $(grep -oE '"id":[0-9]+' b | sed 's/.*://'); do
    get "/api/v1/courses/$c/assignments" -c nj -b nj
    aid=$(grep -oE '"id":[0-9]+' b | head -1 | sed 's/.*://')
    if [ -n "$aid" ]; then
        get "/api/v1/assignments/$aid" -c nj -b nj
        title=$(sed -n 's/.*"title":"\([^"]*\)".*/\1/p' b)
        break
    fi
done
if [ -z "$aid" ] || [ -z "$title" ]; then
    bad "gorulebilen odev yok (ornek veri yuklu mu?)"
else
    get "/assignments/$aid" -c nj -b nj
    check "/assignments/$aid durum" 200 "$(status)"
    # Sayfa API hatasında da 200 döner; içeriğe bakılır.
    if grep -q 'Submit confirmation' b; then ok "odev ayrintilari sayfada"; else bad "odev ayrintilari yok"; fi
    if grep -qF "Assignment" b && ! grep -q 'does not match' b && ! grep -q 'crs-error' b; then
        ok "odev sayfasinda hata yok"
    else
        bad "odev sayfasinda hata var"
    fi
fi

echo "== Bildirim zili (/hubs/notifications)"
get '/hubs/notifications/negotiate?negotiateVersion=1' -X POST
check "zil negotiate oturumsuz" "modern 401" "$(hdr X-Served-By) $(status)"
get '/hubs/notifications/negotiate?negotiateVersion=1' -X POST -b nj
check "zil negotiate oturumla" "modern 200" "$(hdr X-Served-By) $(status)"
# Yükseltilen bağlantı açık kalır; curl süre dolunca kapatır, 101 başlığı yeterlidir.
get /hubs/notifications -b nj --http1.1 --max-time 5 -H 'Connection: Upgrade' -H 'Upgrade: websocket' \
    -H 'Sec-WebSocket-Version: 13' -H 'Sec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ=='
check "zil WebSocket yukseltmesi" "modern 101" "$(hdr X-Served-By) $(status)"

echo "== WebSocket (/_blazor)"
# Node'un WebSocket'i çerez göndermez; negotiate de çerezsiz olmalı (SignalR kimlik eşleşmesi ister).
get '/_blazor/negotiate?negotiateVersion=1' -X POST
id=$(sed -n 's/.*"connectionToken":"\([^"]*\)".*/\1/p' b)
if [ -z "$id" ]; then
    bad "negotiate yanit vermedi ($(status))"
elif WS_URL="$(printf '%s' "$BASE" | sed 's/^http/ws/')/_blazor?id=$id" node -e '
    // process.exit kullanılmaz: Windows üzerinde Node, açık bağlantıyla çıkarken çökebiliyor.
    process.exitCode = 1;
    const ws = new WebSocket(process.env.WS_URL);
    const timer = setTimeout(() => ws.close(), 15000);
    const end = () => { clearTimeout(timer); ws.close(); };
    ws.onopen = () => ws.send("{\"protocol\":\"blazorpack\",\"version\":1}\x1e");
    ws.onmessage = async e => {
        const text = typeof e.data === "string" ? e.data : await new Response(e.data).text();
        if (text === "{}\x1e") process.exitCode = 0;
        end();
    };
    ws.onerror = end;
'; then
    ok "WebSocket el sikismasi"
else
    bad "WebSocket el sikismasi"
fi

if [ "${PROXY_REDIRECTS:-}" = 1 ]; then
    cat mj nj >both
    # legacy MOODLE_YOLU YENI_YOL: iki oturumla istek, 302 ve hedef sayfa açılıyor
    legacy() {
        get "$1" -b both
        check "$1 durum" 302 "$(status)"
        check "$1 hedefi" "$2" "$(hdr Location)"
        get "$2" -b nj
        check "$2 sayfasi" 200 "$(status)"
        if grep -qF 'Page not found' b; then bad "$2 bulunamadi sayfasi"; fi
    }
    stays() {
        p=$1; shift
        get "$p" -b both "$@"
        check "$p Moodle'da $*" moodle "$(hdr X-Served-By)"
    }

    echo "== Moodle ders sayfasi -> odev baglantisi"
    get '/course/view.php?id=2' -b mj
    check "/course/view.php?id=2 Moodle'da" moodle "$(hdr X-Served-By)"
    check "/course/view.php?id=2 durum" 200 "$(status)"
    cms=$(grep -oE "href=\"$BASE/mod/assign/view\.php\?id=[0-9]+\"" b | grep -oE 'id=[0-9]+' | cut -d= -f2 | sort -u)
    [ -n "$cms" ] || bad "ders sayfasinda odev baglantisi yok"
    for cm in $cms; do
        get "/mod/assign/view.php?id=$cm&moodle=1" -b mj
        eski=$(sed -n 's/.*<h1[^>]*>\([^<]*\)<\/h1>.*/\1/p' b | head -1)
        get "/mod/assign/view.php?id=$cm" -b both
        hedef=$(hdr Location)
        case "$hedef" in
            /assignments/[0-9]*) ok "cm $cm -> $hedef" ;;
            *) bad "cm $cm yonlenmedi: '$hedef'"; continue ;;
        esac
        get "/api/v1$hedef" -b nj
        yeni=$(node -e 'try { console.log(JSON.parse(require("fs").readFileSync("b","utf8")).assignment.title) } catch {}')
        check "cm $cm dogru odev" "${eski:-?}" "$yeni"
        get "$hedef" -b nj
        if grep -qF 'crs-error' b; then bad "$hedef sayfasinda hata"; else ok "$hedef sayfasi hatasiz"; fi
    done

    echo "== Diger yonlendirmeler"
    legacy '/mod/assign/view.php?id=1&action=editsubmission' /assignments/1/submit
    legacy '/mod/assign/view.php?id=1&action=grading' /assignments/1/submissions
    legacy '/mod/assign/view.php?id=1&action=grader' /assignments/1/submissions
    legacy '/mod/assign/view.php?id=1&action=grader&userid=9' /assignments/1/learners/9/grade
    legacy '/mod/assign/index.php?id=2' /courses/2/assignments
    legacy '/grade/report/grader/index.php?id=2' /courses/2/gradebook
    legacy '/grade/report/user/index.php?id=2' /courses/2/my-grades
    legacy /grade/report/overview/index.php /grades
    legacy /course/index.php /courses
    get '/grade/report/index.php?id=2' -b both -L
    check "ogretmen 'Grades' baglantisi yeni sisteme gider" modern "$(hdr X-Served-By)"

    echo "== Moodle'da kalanlar"
    stays '/course/view.php?id=2'
    stays '/user/index.php?id=2'
    stays '/mod/assign/view.php?id=5'
    stays '/mod/assign/view.php?id=999'
    stays '/mod/assign/view.php?id=abc'
    stays '/mod/assign/view.php?id=1&moodle=1'
    stays '/mod/assign/view.php?id=1&action=removesubmissionconfirm'
    stays '/grade/report/user/index.php?id=2&userid=9'
    stays '/grade/report/grader/index.php?id=1'
    stays '/mod/assign/view.php?id=1' -X POST

    echo "== Giris yapmadan ve giris sonrasi donus"
    get '/mod/assign/view.php?id=1'
    check "anonim odev baglantisi" /login "$(hdr Location)"
    check "donus cerezi" /assignments/1 "$(hdr Set-Cookie | sed -n 's/^proxy_return=\([^;]*\).*/\1/p')"
    get '/mod/assign/view.php?id=1' -H 'Cookie: .AspNetCore.Identity.Application=x'
    check "gecersiz oturumla odev baglantisi" /login "$(hdr Location)"
    get / -H 'Cookie: .AspNetCore.Identity.Application=x; proxy_return=/assignments/1'
    check "gecersiz oturumla / donusu" /login "$(hdr Location)"
    get '/mod/assign/view.php?id=1' -c rj -b rj
    get /api/v1/antiforgery -c rj -b rj
    csrf=$(sed -n 's/.*"token":"\([^"]*\)".*/\1/p' b)
    get /api/v1/auth/login -c rj -b rj -H "X-CSRF-TOKEN: $csrf" -H 'Content-Type: application/json' \
        -d "{\"username\":\"$PROXY_TEST_USER\",\"password\":\"$PROXY_TEST_PASSWORD\"}"
    check "donus icin giris" 200 "$(status)"
    get / -c rj -b rj
    check "giristen sonra donus" /assignments/1 "$(hdr Location)"
    get / -c rj -b rj
    check "donus cerezi silindi" 200 "$(status)"
    token=$(sed -n 's/.*\.AspNetCore\.Identity\.Application\t//p' nj | tr -d '\r')
    get / -H "Cookie: .AspNetCore.Identity.Application=$token; proxy_return=//ornek.invalid"
    check "disari adres yok sayilir" 200 "$(status)"
fi

printf '\n%s gecti, %s kaldi\n' "$PASS" "$FAIL"
[ "$FAIL" -eq 0 ]
