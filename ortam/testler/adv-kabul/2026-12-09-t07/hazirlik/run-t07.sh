#!/bin/sh
# T-ADV-07 kabul koşusu (adve2e). Git Bash: MSYS_NO_PATHCONV=1 sh run-t07.sh
# run-isolated.sh ile aynı fixture yöntemi; ek olarak depo dışı hazırlık/temizlik ve yalnız adv-alternatives.spec.mjs.
# Parola ve bağlantı dizesi yazdırılmaz; fixture dosyası koşu sonunda kullanıcılarla birlikte silinir.
set -eu
W=C:/moodle-modernization/moodle-modernization-adv-t07
L=C:/moodle-modernization/adve2e-local
T=$L/t07
R=$T/run
NET=adve2e_default
SDK=mcr.microsoft.com/dotnet/sdk:10.0
PWI=mcr.microsoft.com/playwright:v1.56.1-noble
set -a; . "$L/secret.env"; set +a
export E2E_AUTH_CONNECTION="Host=modern-db;Port=5432;Database=moodle_modern;Username=moodle;Password=$MODERN_DB_PASSWORD"
unset MODERN_DB_PASSWORD
mkdir -p "$R/out"

pw() { # $1: adım adı, $2: konteyner içi komut
  docker run --rm --network "$NET" -e E2E_BASE_URL=http://modern:8080 -e E2E_ADMIN_FIXTURE=/fixtures/admin.json \
    -v "$W:/work:ro" -v "$T:/t07:ro" -v "$R:/fixtures:ro" -v "$R/out:/out" "$PWI" sh -c '
      set -eu
      mkdir -p /tmp/e2e/t07
      cp -r /work/tests/e2e/. /tmp/e2e/
      cp /t07/t07.config.mjs /t07/t07-helpers.mjs /tmp/e2e/
      cp /t07/t07/*.spec.mjs /tmp/e2e/t07/
      cd /tmp/e2e
      npm ci --no-audit --no-fund --loglevel=error >/dev/null
      '"$2"
}

db() { docker exec -i adve2e-modern-db-1 psql -U moodle -d moodle_modern "$@"; }

cleanup() {
  status=$?
  set +e
  if [ -f "$R/out/t07-state.json" ] && ! grep -q '"cleaned": true' "$R/out/t07-state.json"; then
    echo "== temizlik =="
    pw cleanup 'npx playwright test -c t07.config.mjs t07-cleanup' || echo "TEMIZLIK BASARISIZ"
  fi
  if [ -f "$R/admin.json" ]; then
    echo "== fixture kullanıcıları siliniyor =="
    docker run --rm --network "$NET" -e E2E_AUTH_CONNECTION -v "$R:/results" "$SDK" \
      dotnet /results/fixture/Moodle.E2eFixtures.dll /results/admin.json || echo "FIXTURE SILME BASARISIZ"
  fi
  echo "run-t07 exit=$status"
}
trap cleanup EXIT

echo "== fixture build ve kullanıcılar =="
docker run --rm --network "$NET" -e E2E_AUTH_CONNECTION -v "$W:/source:ro" -v "$R:/results" "$SDK" sh -c '
  set -eu
  mkdir -p /tmp/work && cd /source
  tar --exclude=.git --exclude=coverage --exclude=node_modules --exclude=bin --exclude=obj -cf - . | tar -xf - -C /tmp/work
  cd /tmp/work
  dotnet build tests/Moodle.E2eFixtures -c Release -o /results/fixture -v q -nologo
  if [ -f /results/admin.json ]; then dotnet /results/fixture/Moodle.E2eFixtures.dll /results/admin.json; fi
  dotnet /results/fixture/Moodle.E2eFixtures.dll /results/admin.json'

echo "== hazırlık =="
pw prep 'npx playwright test -c t07.config.mjs t07-prep'

echo "== T-ADV-07 (specs/adv-alternatives.spec.mjs, değiştirilmeden) =="
spec_status=0
pw spec 'node -e "
const s=require(\"/out/t07-state.json\"), c=require(\"/fixtures/admin.json\");
const v={ADV_ALTERNATIVES_STUDENT:c.learnerUsername, ADV_ALTERNATIVES_PASSWORD:c.password,
  ADV_ALTERNATIVES_REQUEST_ID:s.requestId, ADV_ALTERNATIVES_REJECTED_COURSE_ID:s.rejectedCourseId,
  ADV_ALTERNATIVES_VISIBLE_SHORT_NAME:s.visibleShortName, ADV_ALTERNATIVES_HIDDEN_SHORT_NAME:s.hiddenShortName};
console.log(Object.entries(v).map(([k,x])=>\"export \"+k+\"=\x27\"+x+\"\x27\").join(\"\n\"));
" > /tmp/env.sh
. /tmp/env.sh
rm /tmp/env.sh
npx playwright test specs/adv-alternatives.spec.mjs --reporter=list --output=/out/spec-artifacts' || spec_status=$?
echo "spec exit=$spec_status"

echo "== veritabanı: talep ve dersler (temizlik öncesi) =="
ids=$(node -e 'const s=require(process.argv[1]);console.log(s.courses.map(c=>c.id).join(","))' "$R/out/t07-state.json" 2>/dev/null \
  || sed -n 's/.*"id": \([0-9]*\).*/\1/p' "$R/out/t07-state.json" | paste -sd, -)
req=$(sed -n 's/.*"requestId": \([0-9]*\).*/\1/p' "$R/out/t07-state.json")
db -c "select \"Id\", \"ShortName\", \"Visible\" from crs_courses where \"Id\" in ($ids) order by 1;" \
   -c "select \"Id\", \"CourseId\", \"Status\", \"Reason\", \"DecidedAt\" is not null as decided, \"DecidedByUserId\" is not null as decided_by_user, \"CourseDeletedAt\" is not null as course_deleted from adv_enrolment_requests where \"Id\" = $req;" \
   > "$R/out/db-before-cleanup.txt" 2>&1
exit $spec_status
