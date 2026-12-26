"""Yeni sistem k6 ölçümü (bulut). Kullanım: python3 run.py <özel-dizin>; konteynerler: lab-new, lab-db, ağ: lab (bkz. README.md)."""
import hashlib, http.cookiejar, json, pathlib, statistics, subprocess, sys, threading, time, urllib.request, uuid
HERE = pathlib.Path(__file__).resolve().parent
OUT = HERE / "evidence"
PRIVATE = pathlib.Path(sys.argv[1]).resolve()
FILE_JS = HERE.parents[1] / "karsilastirma/file_performance.js"
HOST, INNER = "http://localhost:8580", "http://lab-new:8080"


def call(opener, method, path, body=None, ctype="application/json"):
    headers = {"Content-Type": ctype}
    if method != "GET" and path != "/api/v1/auth/login":
        headers["X-CSRF-TOKEN"] = json.loads(call(opener, "GET", "/api/v1/antiforgery"))["token"]
    data = body if isinstance(body, bytes) else None if body is None else json.dumps(body).encode()
    with opener.open(urllib.request.Request(HOST + path, data, headers, method=method)) as r:
        return r.read()


def login(user):
    jar = http.cookiejar.CookieJar()
    opener = urllib.request.build_opener(urllib.request.ProxyHandler({}), urllib.request.HTTPCookieProcessor(jar))
    call(opener, "POST", "/api/v1/auth/login", {"username": user, "password": user})
    return opener, "; ".join(f"{c.name}={c.value}" for c in jar)


def prepare():
    data = b"x" * 1048576
    opener, _ = login("ogrenci1")
    draft = json.loads(call(opener, "POST", "/api/v1/file-drafts/", {}))["draftId"]
    b = uuid.uuid4().hex
    form = (f'--{b}\r\nContent-Disposition: form-data; name="path"\r\n\r\n/\r\n--{b}\r\nContent-Disposition: form-data; '
            f'name="file"; filename="perf.txt"\r\nContent-Type: text/plain\r\n\r\n').encode() + data + f"\r\n--{b}--\r\n".encode()
    up = json.loads(call(opener, "POST", f"/api/v1/file-drafts/{draft}/files", form, f"multipart/form-data; boundary={b}"))
    path = f"/api/v1/files/{up['fileId']}/content"
    sha = hashlib.sha256(data).hexdigest()
    assert hashlib.sha256(call(opener, "GET", path)).hexdigest() == sha
    sessions = [login("ogrenci1")[1] for _ in range(50)]
    assert len(set(sessions)) == 50
    pages = [login(f"ogrenci{i % 10 + 1}")[1] for i in range(50)]
    assert len(set(pages)) == 50
    (PRIVATE / "html-sessions.json").write_text(json.dumps(pages))
    target = PRIVATE / "perf-sessions.json"
    target.write_text(json.dumps({"new": {"url": INNER + path, "host": "localhost:8580", "sha256": sha, "sessions": sessions}}))


def k6(prefix, script, env):
    stop, stats = threading.Event(), []

    def sample():
        while not stop.is_set():
            p = subprocess.run(["docker", "stats", "--no-stream", "--format", "{{json .}}", "lab-new", "lab-db", "lab-load"], capture_output=True, text=True)
            stats.extend(json.loads(x) for x in p.stdout.splitlines() if x.startswith("{"))
            stop.wait(1)
    t = threading.Thread(target=sample)
    t.start()
    cmd = ["docker", "run", "--rm", "--name", "lab-load", "--user", "0", "--network", "lab", "--cpus", "2", "--memory", "1g",
           "-v", f"{script.parent}:/s:ro", "-v", f"{PRIVATE}:/private:ro", "-v", f"{OUT}:/results"]
    for k, v in {**env, "SUMMARY": f"/results/{prefix}.json"}.items():
        cmd += ["-e", f"{k}={v}"]
    try:
        subprocess.run(cmd + ["grafana/k6:latest", "run", "--quiet", "--no-usage-report", f"/s/{script.name}"], check=True, timeout=200)
    finally:
        stop.set()
        t.join()
    peak = {}
    for s in stats:
        peak[s["Name"]] = max(peak.get(s["Name"], 0), float(s["CPUPerc"].rstrip("%")))
    return peak


def main():
    prepare()
    subprocess.run(["docker", "stop", "lab-clam"], check=True, stdout=subprocess.DEVNULL)  # yalnız yükleme için gerekir
    rows = {}
    plans = [(t, "html", [("warmup", 10)] + [(str(i), 15) for i in range(1, 6)]) for t in ("list", "course", "assignment", "grades")]
    plans.append(("file", "file", [("warmup", 10), ("1", 30), ("2", 30), ("3", 30)]))
    for name, kind, runs in plans:
        row = {"p95_ms": [], "requests": 0, "failures": 0, "cpu_peak_pct": {}}
        for label, seconds in runs:
            prefix = f"{name}-{label}"
            env = {"BASE": INNER, "TARGET": name, "SECONDS_PER_RUN": seconds} if kind == "html" else {"SYSTEM": "new", "DURATION": f"{seconds}s"}
            peak = k6(prefix, HERE / "html.js" if kind == "html" else FILE_JS, env)
            m = json.loads((OUT / f"{prefix}.json").read_text())["metrics"]
            if label != "warmup":
                lat, err = ("page_response_ms", "page_failure_rate") if kind == "html" else ("file_ms", "file_errors")
                row["p95_ms"].append(round(m[lat]["values"]["p(95)"], 2))
                row["requests"] += m[err]["values"]["passes"] + m[err]["values"]["fails"]
                row["failures"] += m[err]["values"]["passes"]
                for k, v in peak.items():
                    row["cpu_peak_pct"][k] = max(row["cpu_peak_pct"].get(k, 0), v)
            time.sleep(3)
        row["p95_median_ms"] = statistics.median(row["p95_ms"])
        rows[name] = row
        print(name, row, flush=True)
        (OUT / "ozet.json").write_text(json.dumps(rows, indent=2) + "\n")


main()
