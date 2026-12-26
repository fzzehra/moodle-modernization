"""Eski ve yeni sistem, aynı makine, k6. Kullanım: python3 -I olc.py <özel-dizin> [--pilot] [hedef ...]. Kurulum: README.md.

Koşular dönüşümlüdür (tek tekrar eski-yeni, çift tekrar yeni-eski); ölçülmeyen sistem 'docker pause' ile durdurulur.
"""
import base64, hashlib, http.cookiejar, json, pathlib, re, shutil, statistics, subprocess, sys, threading, time, urllib.parse, urllib.request, uuid

HERE = pathlib.Path(__file__).resolve().parent
OUT = HERE / "evidence"
PRIVATE = pathlib.Path(sys.argv[1]).resolve()
PILOT = "--pilot" in sys.argv
ALL = ("list", "course", "assignment", "grades", "file")
PICK = [a for a in sys.argv[2:] if a in ALL] or ALL
STAGE = PRIVATE / "s"  # betikler ve çıktılar buradan bağlanır: Docker Desktop /Applications altını paylaşmaz
FILE_JS = HERE.parents[1] / "karsilastirma/file_performance.js"
OLD, NEW = "http://localhost:8480", "http://localhost:8580"
INNER = {"old": "http://olc-old", "new": "http://olc-new:8580"}  # Host başlığı AsgApi__BaseUrl ile aynı olmalı, yoksa ödev sayfası hata gösterir
HOSTS = {"old": "localhost:8480", "new": "localhost:8580"}
DATA = b"x" * 1048576
SHA = hashlib.sha256(DATA).hexdigest()
TARGETS = {
    "old": {
        "list": {"path": "/course/index.php", "marker": "page-course-index"},
        "course": {"path": "/course/view.php?id=2", "marker": "page-course-view-"},
        "assignment": {"path": "/mod/assign/view.php?id=1", "marker": "page-mod-assign-view"},
        "grades": {"path": "/grade/report/user/index.php?id=2", "marker": "page-grade-report-user-index",
                   "own": {"ogrenci1": "85.00", "ogrenci2": "72.00", "ogrenci3": "90.00", "ogrenci4": "55.00"}},
    },
    "new": {
        "list": {"path": "/courses", "marker": "<title>Courses · Moodle"},
        "course": {"path": "/courses/1", "marker": "<title>Course details · Moodle"},
        "assignment": {"path": "/assignments/1", "marker": "SENG101 &#xD6;dev 1"},
        "grades": {"path": "/courses/1/my-grades", "marker": "<title>My grades · Moodle"},
    },
}


def docker(*args, data=None):
    p = subprocess.run(["docker", *args], input=data, capture_output=True, check=True)
    return p.stdout


def browser():
    jar = http.cookiejar.CookieJar()
    return urllib.request.build_opener(urllib.request.ProxyHandler({}), urllib.request.HTTPCookieProcessor(jar)), jar


def get(opener, url, data=None, headers=None, method=None):
    with opener.open(urllib.request.Request(url, data, headers or {}, method=method), timeout=60) as r:
        return r.geturl(), r.read()


def cookie(jar):
    return "; ".join(f"{c.name}={c.value}" for c in jar)


def login(system, user):
    opener, jar = browser()
    if system == "old":
        form = get(opener, OLD + "/login/index.php")[1].decode()
        token = re.search(r'name="logintoken"[^>]*value="([^"]+)"', form).group(1)
        url, _ = get(opener, OLD + "/login/index.php", urllib.parse.urlencode({"username": user, "password": user, "logintoken": token}).encode())
        assert "/login/" not in url, "Moodle girişi başarısız: " + user
    else:
        get(opener, NEW + "/api/v1/auth/login", json.dumps({"username": user, "password": user}).encode(), {"Content-Type": "application/json"})
    return opener, jar


def legacy(op, **args):
    out = docker("exec", "-i", "-u", "www-data", "olc-old", "php", "/tmp/file_legacy.php", data=json.dumps({"op": op, **args}).encode())
    return json.loads(out.split(b"__FILE_LAB_JSON__")[-1])


def file_urls():
    info = legacy("prepare")
    legacy("create", name="perf.txt", data=base64.b64encode(DATA).decode())
    old = f"/pluginfile.php/{info['context']}/user/private/perf.txt"
    opener, _ = login("new", "ogrenci1")
    csrf = {"X-CSRF-TOKEN": json.loads(get(opener, NEW + "/api/v1/antiforgery")[1])["token"]}
    draft = json.loads(get(opener, NEW + "/api/v1/file-drafts/", b"{}", {**csrf, "Content-Type": "application/json"})[1])["draftId"]
    b = uuid.uuid4().hex
    form = (f'--{b}\r\nContent-Disposition: form-data; name="path"\r\n\r\n/\r\n--{b}\r\nContent-Disposition: form-data; '
            f'name="file"; filename="perf.txt"\r\nContent-Type: text/plain\r\n\r\n').encode() + DATA + f"\r\n--{b}--\r\n".encode()
    up = json.loads(get(opener, NEW + f"/api/v1/file-drafts/{draft}/files", form, {**csrf, "Content-Type": f"multipart/form-data; boundary={b}"})[1])
    return {"old": old, "new": f"/api/v1/files/{up['fileId']}/content"}


def prepare():
    pages, files, urls = {}, {}, file_urls()
    for system, base in (("old", OLD), ("new", NEW)):
        opener, _ = login(system, "ogrenci1")
        assert hashlib.sha256(get(opener, base + urls[system])[1]).hexdigest() == SHA
        for name, t in TARGETS[system].items():
            body = get(opener, base + t["path"])[1].decode()
            assert t["marker"] in body and t.get("own", {}).get("ogrenci1", "") in body, (system, name)
        same = [cookie(login(system, "ogrenci1")[1]) for _ in range(50)]
        many = [{"user": f"ogrenci{i % 10 + 1}", "cookie": cookie(login(system, f"ogrenci{i % 10 + 1}")[1])} for i in range(50)]
        assert len(set(same)) == 50 and len({s["cookie"] for s in many}) == 50
        pages[system] = {"base": INNER[system], "host": HOSTS[system], "targets": TARGETS[system], "sessions": many}
        files[system] = {"url": INNER[system] + urls[system], "host": HOSTS[system], "sha256": SHA, "sessions": same}
    for name, value in (("html.json", pages), ("perf-sessions.json", files)):
        (PRIVATE / name).write_text(json.dumps(value))
        (PRIVATE / name).chmod(0o600)


def measure(system, target, label, seconds):
    other = "new" if system == "old" else "old"
    names, prefix = [f"olc-{system}", f"olc-{system}-db", "olc-load"], f"{system}-{target}-{label}"
    stop, stats = threading.Event(), []

    def sample():
        while not stop.is_set():
            p = subprocess.run(["docker", "stats", "--no-stream", "--format", "{{json .}}", *names], capture_output=True, text=True)
            stats.extend(json.loads(x) for x in p.stdout.splitlines() if x.startswith("{"))
            stop.wait(1)

    script = FILE_JS if target == "file" else HERE / "html.js"
    env = {"SYSTEM": system, "TARGET": target, "DURATION": f"{seconds}s", "SUMMARY": f"/results/{prefix}.json"}
    cmd = ["docker", "run", "--rm", "--name", "olc-load", "--user", "0", "--network", "olc", "--cpus", "2", "--memory", "1g",
           "-v", f"{STAGE}:/s:ro", "-v", f"{PRIVATE}:/private:ro", "-v", f"{STAGE}/out:/results"]
    for k, v in env.items():
        cmd += ["-e", f"{k}={v}"]
    docker("pause", f"olc-{other}", f"olc-{other}-db")
    t = threading.Thread(target=sample)
    t.start()
    try:
        subprocess.run(cmd + ["grafana/k6:latest", "run", "--quiet", "--no-usage-report", f"/s/{script.name}"], check=True, timeout=200)
    finally:
        stop.set()
        t.join()
        docker("unpause", f"olc-{other}", f"olc-{other}-db")
    peak = {}
    for s in stats:
        peak[s["Name"]] = max(peak.get(s["Name"], 0), float(s["CPUPerc"].rstrip("%")))
    if not (STAGE / "out" / f"{prefix}.json").exists():  # Docker Desktop dosya paylaşımı bir kez özet yazamadı; koşu tekrarlanır
        print("TEKRAR", prefix, flush=True)
        return measure(system, target, label, seconds)
    if not PILOT:
        shutil.copy(STAGE / "out" / f"{prefix}.json", OUT)
    m = json.loads((STAGE / "out" / f"{prefix}.json").read_text())["metrics"]
    lat, err = ("file_ms", "file_errors") if target == "file" else ("page_response_ms", "page_failure_rate")
    return {"p95": round(m[lat]["values"]["p(95)"], 2), "med": round(m[lat]["values"]["med"], 2),
            "fail": m[err]["values"]["passes"], "n": m[err]["values"]["passes"] + m[err]["values"]["fails"], "peak": peak}


def main():
    OUT.mkdir(exist_ok=True)
    (STAGE / "out").mkdir(parents=True, exist_ok=True)
    for f in (FILE_JS, HERE / "html.js"):
        shutil.copy(f, STAGE)
    docker("start", "olc-clam")
    for _ in range(90):
        if subprocess.run(["docker", "exec", "olc-clam", "clamdscan", "--ping=1"], capture_output=True).returncode == 0:
            break
        time.sleep(1)
    prepare()
    subprocess.run(["docker", "stop", "olc-clam"], check=True, stdout=subprocess.DEVNULL)  # yalnız hazırlık için gerekir
    summary = STAGE / "out/pilot.json" if PILOT else OUT / "ozet.json"
    rows = json.loads(summary.read_text()) if summary.exists() else {}  # yalnız seçilen hedefler yenilenir
    for target in PICK:
        runs, seconds = (3, 30) if target == "file" else (5, 15)
        if PILOT:
            runs, seconds = 1, 3
        else:
            for system in ("old", "new"):
                measure(system, target, "warmup", 10)
                time.sleep(3)
        row = {s: {"p95_ms": [], "med_ms": [], "requests": 0, "failures": 0, "cpu_peak_pct": {}} for s in ("old", "new")}
        for i in range(1, runs + 1):
            for system in (("old", "new") if i % 2 else ("new", "old")):
                r = measure(system, target, "pilot" if PILOT else str(i), seconds)
                x = row[system]
                x["p95_ms"].append(r["p95"]); x["med_ms"].append(r["med"]); x["requests"] += r["n"]; x["failures"] += r["fail"]
                for k, v in r["peak"].items():
                    x["cpu_peak_pct"][k] = max(x["cpu_peak_pct"].get(k, 0), v)
                time.sleep(3)
        for x in row.values():
            x["p95_median_ms"] = statistics.median(x["p95_ms"])
        rows[target] = row
        print(target, json.dumps(row), flush=True)
        summary.write_text(json.dumps(rows, indent=2) + "\n")


main()
