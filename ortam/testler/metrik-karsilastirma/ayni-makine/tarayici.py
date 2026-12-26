"""Lighthouse ve yan yana ekran görüntüleri, eski ve yeni sistem. Kullanım: python3 tarayici.py <özel-dizin> <node> <lighthouse-cli.js> [--ekran|--lighthouse]
Python Playwright gerekir. Kurulum: README.md. Lighthouse masaüstü ayarıyla, sayfa başına üç koşu, medyan."""
import base64, json, pathlib, statistics, subprocess, sys, tempfile
from playwright.sync_api import sync_playwright

HERE = pathlib.Path(__file__).resolve().parent
OUT = HERE / "evidence/lighthouse"
IMG = HERE.parents[3] / "docs/ekran-karsilastirma"
PRIVATE, NODE, LH = pathlib.Path(sys.argv[1]).resolve(), sys.argv[2], sys.argv[3]
MODE = sys.argv[4] if len(sys.argv) > 4 else ""
BASE = {"old": "http://localhost:8480", "new": "http://localhost:8580"}
# ad: (başlık, hesap, eski yol, yeni yol, eskide beklenen seçici, yenide beklenen metin/seçici)
PAGES = {
    "giris": ("Giriş", None, "/login/index.php", "/login", "#username", "input[type=password]"),
    "dersler": ("Dersler", "ogrenci1", "/course/index.php", "/courses", "#region-main .category", "text=SENG101"),
    "ders": ("Ders sayfası", "ogrenci1", "/course/view.php?id=2", "/courses/1", "#region-main .activityname:visible", "text=Programlamaya Giriş"),
    "odev": ("Ödev", "ogrenci1", "/mod/assign/view.php?id=1", "/assignments/1", "#region-main >> text=Submission status", "text=SENG101 Ödev 1"),
    "notlarim": ("Notlarım", "ogrenci1", "/grade/report/user/index.php?id=2", "/courses/1/my-grades", "#region-main >> text=85.00", "main >> text=85"),
}
CATS = ("performance", "accessibility", "best-practices")


def login(page, system, user):
    if system == "old":
        page.goto(BASE["old"] + "/login/index.php")
        page.fill("#username", user)
        page.fill("#password", user)
        page.click("#loginbtn")
        page.locator("#user-menu-toggle").wait_for(state="visible")
    else:
        page.goto(BASE["new"] + "/login")
        r = page.request.post(BASE["new"] + "/api/v1/auth/login", data={"username": user, "password": user})
        assert r.ok, r.status


def open_browser(p, system, user, port):
    ctx = p.chromium.launch_persistent_context(tempfile.mkdtemp(prefix="profil-", dir=PRIVATE), headless=True, channel="chromium",
                                               viewport={"width": 1280, "height": 800}, device_scale_factor=2, locale="en-US",
                                               args=[f"--remote-debugging-port={port}"])
    if user:
        login(ctx.pages[0], system, user)
    return ctx


def screenshots(p):
    IMG.mkdir(parents=True, exist_ok=True)
    shots = {}
    for system in BASE:
        for user in (None, "ogrenci1"):
            ctx = open_browser(p, system, user, 9400)
            page = ctx.pages[0]
            for name, (_, who, old, new, s_old, s_new) in PAGES.items():
                if who != user:
                    continue
                page.goto(BASE[system] + (old if system == "old" else new))
                page.locator(s_old if system == "old" else s_new).first.wait_for(state="visible", timeout=20000)
                page.wait_for_timeout(1500)
                shots[system, name] = base64.b64encode(page.screenshot()).decode()
            ctx.close()
    ctx = open_browser(p, "old", None, 9401)
    page = ctx.pages[0]
    page.set_viewport_size({"width": 1640, "height": 560})
    for name, v in PAGES.items():
        cells = "".join(f'<figure><figcaption>{t}</figcaption><img src="data:image/png;base64,{shots[s, name]}"></figure>'
                        for s, t in (("old", f"Eski: Moodle 5.3.1 · {v[2]}"), ("new", f"Yeni sistem · {v[3]}")))
        page.set_content("<style>body{margin:16px;display:flex;gap:16px;background:#fff;font:600 16px system-ui;color:#222}figure{margin:0;width:796px}"
                         "figcaption{padding:0 0 8px}img{width:100%;border:1px solid #bbb;display:block}</style>" + cells)
        page.wait_for_timeout(300)
        page.screenshot(path=str(IMG / f"{name}.jpg"), type="jpeg", quality=82, full_page=True)
    ctx.close()


def lighthouse(p):
    OUT.mkdir(parents=True, exist_ok=True)
    rows = {}
    for name, (title, user, old, new, *_rest) in PAGES.items():
        rows[name] = {}
        for system in BASE:
            url = BASE[system] + (old if system == "old" else new)
            ctx = open_browser(p, system, user, 9402)
            runs = []
            for i in range(3):
                out = PRIVATE / f"lh-{system}-{name}-{i}.json"
                subprocess.run([NODE, LH, url, "--port=9402", "--preset=desktop", "--quiet", "--output=json", f"--output-path={out}",
                                "--only-categories=" + ",".join(CATS)], check=True, timeout=120)
                r = json.loads(out.read_text())
                assert r["finalDisplayedUrl"].split("#")[0] == url and not r.get("runtimeError"), (name, system, r["finalDisplayedUrl"])
                a = r["audits"]
                runs.append({**{c: round(r["categories"][c]["score"] * 100) for c in CATS},
                             "fcp_ms": round(a["first-contentful-paint"]["numericValue"]), "lcp_ms": round(a["largest-contentful-paint"]["numericValue"]),
                             "tbt_ms": round(a["total-blocking-time"]["numericValue"]), "cls": round(a["cumulative-layout-shift"]["numericValue"], 3),
                             "ttfb_ms": round(a["server-response-time"]["numericValue"]), "kib": round(a["total-byte-weight"]["numericValue"] / 1024),
                             "requests": len(a["network-requests"]["details"]["items"]), "version": r["lighthouseVersion"]})
            ctx.close()
            med = {k: statistics.median(x[k] for x in runs) for k in runs[0] if k != "version"}
            failing = [k for k, v in r["audits"].items() if v.get("score") == 0 and k in {x["id"] for x in r["categories"]["accessibility"]["auditRefs"]}]
            rows[name][system] = {"url": url, "median": med, "runs": runs, "a11y_failing": failing}
            print(title, system, med, failing, flush=True)
    (OUT / "ozet.json").write_text(json.dumps(rows, indent=1, ensure_ascii=False) + "\n")


with sync_playwright() as pw:
    if MODE != "--lighthouse":
        screenshots(pw)
    if MODE != "--ekran":
        lighthouse(pw)
