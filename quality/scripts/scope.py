#!/usr/bin/env python3
"""K6 ve K13–K15 için ortak kapsam, cloc ve SonarCloud raporlama aracı.

Alt komutlar:
  list         Kapsam dosyasına göre beklenen dosya listesini üretir.
  sonar-props  Aynı kapsamdan sonar.inclusions / sonar.exclusions değerlerini üretir.
  cloc         Beklenen dosya listesi üzerinde cloc çalıştırır ve özetler.
  sonar-export SonarCloud analizinin bitmesini bekler ve ölçüleri JSON olarak indirir.
  report       Beklenen, cloc'un saydığı ve SonarCloud'un taradığı dosyaları karşılaştırır.

SONAR_TOKEN yalnız ortam değişkeninden okunur; hiçbir çıktıya, dosyaya veya günlüğe yazılmaz.
"""
from __future__ import annotations

import argparse
import json
import os
import re
import subprocess
import sys
import time
import urllib.error
import urllib.parse
import urllib.request
import xml.etree.ElementTree as ET
from collections import Counter
from pathlib import Path

SECTIONS = ("extensions", "include", "exclude", "thirdparty")
THIRDPARTY_MODES = ("none", "moodle")
FILE_METRICS = "ncloc,complexity,cognitive_complexity,duplicated_lines_density,code_smells,vulnerabilities,security_hotspots"
PROJECT_METRICS = (
    "ncloc,ncloc_language_distribution,lines,files,functions,complexity,cognitive_complexity,"
    "duplicated_lines,duplicated_lines_density,code_smells,sqale_index,sqale_rating,"
    "bugs,reliability_rating,vulnerabilities,security_rating,security_hotspots"
)
COGNITIVE_RULES = {"cs": "csharpsquid:S3776", "php": "php:S3776", "js": "javascript:S3776"}
RATINGS = {1: "A", 2: "B", 3: "C", 4: "D", 5: "E"}


def die(message: str) -> None:
    print(f"::error::{message}" if os.environ.get("GITHUB_ACTIONS") else f"HATA: {message}", file=sys.stderr)
    sys.exit(1)


def warn(message: str) -> None:
    print(f"::warning::{message}" if os.environ.get("GITHUB_ACTIONS") else f"UYARI: {message}", file=sys.stderr)


# --- Kapsam dosyası ve desenler ---------------------------------------------------------------

def load_scope(path: Path) -> dict[str, list[str]]:
    data: dict[str, list[str]] = {name: [] for name in SECTIONS}
    current = None
    for number, raw in enumerate(path.read_text(encoding="utf-8").splitlines(), 1):
        line = raw.split("#", 1)[0].strip()
        if not line:
            continue
        header = re.fullmatch(r"\[(\w+)\]", line)
        if header:
            current = header.group(1)
            if current not in SECTIONS:
                die(f"{path}:{number}: bilinmeyen bölüm [{current}]")
            continue
        if current is None:
            die(f"{path}:{number}: bölüm başlığından önce değer var")
        if any(c in line for c in " ,\\") or line.startswith("/"):
            die(f"{path}:{number}: desen boşluk, virgül, ters bölü içeremez ve / ile başlayamaz: {line}")
        data[current].append(line)
    if not data["include"]:
        die(f"{path}: [include] boş")
    if not data["extensions"] or any(not e.startswith(".") for e in data["extensions"]):
        die(f"{path}: [extensions] boş ya da . ile başlamayan değer içeriyor")
    mode = data["thirdparty"] or ["none"]
    if len(mode) != 1 or mode[0] not in THIRDPARTY_MODES:
        die(f"{path}: [thirdparty] yalnız şunlardan biri olabilir: {', '.join(THIRDPARTY_MODES)}")
    data["thirdparty"] = mode
    return data


def glob_regex(pattern: str) -> re.Pattern[str]:
    """SonarQube dosya deseni (** , *, ?) için tam eşleşen düzenli ifade."""
    out, i = [], 0
    while i < len(pattern):
        if pattern.startswith("**/", i):
            out.append("(?:[^/]+/)*")
            i += 3
        elif pattern.startswith("/**", i) and i + 3 == len(pattern):
            out.append("(?:/.*)?")
            i += 3
        elif pattern.startswith("**", i):
            out.append(".*")
            i += 2
        elif pattern[i] == "*":
            out.append("[^/]*")
            i += 1
        elif pattern[i] == "?":
            out.append("[^/]")
            i += 1
        else:
            out.append(re.escape(pattern[i]))
            i += 1
    return re.compile("".join(out) + r"\Z")


def inclusion_groups(scope: dict[str, list[str]]) -> list[tuple[str, list[str]]]:
    """Her [include] deseni için uzantıya göre Sonar dahil etme desenleri."""
    exts = scope["extensions"]
    groups = []
    for pattern in scope["include"]:
        last = pattern.rsplit("/", 1)[-1]
        if "*" not in last and "?" not in last:
            if not any(pattern.endswith(e) for e in exts):
                die(f"Dosya deseni kapsam uzantılarından biriyle bitmiyor: {pattern}")
            groups.append((pattern, [pattern]))
        elif pattern.endswith("/**"):
            groups.append((pattern, [f"{pattern}/*{e}" for e in exts]))
        elif pattern.endswith("/*"):
            groups.append((pattern, [f"{pattern}{e}" for e in exts]))
        else:
            die(f"Desteklenmeyen dahil etme deseni (dosya, dizin/** veya dizin/* olmalı): {pattern}")
    return groups


def tracked_files(root: Path) -> list[str]:
    result = subprocess.run(["git", "-C", str(root), "ls-files", "-z"], capture_output=True, check=False)
    if result.returncode != 0:
        die(f"git ls-files başarısız: {root}")
    return sorted(f for f in result.stdout.decode("utf-8").split("\0") if f)


def thirdparty_exclusions(root: Path, files: list[str], inclusions: list[re.Pattern[str]]) -> list[str]:
    """thirdpartylibs.xml konumlarından kapsamla kesişenleri hariç tutma desenine çevirir."""
    tracked = set(files)
    in_scope = [f for f in files if any(rx.match(f) for rx in inclusions)]
    patterns = set()
    for manifest in (f for f in files if f.rsplit("/", 1)[-1] == "thirdpartylibs.xml"):
        base = manifest.rsplit("/", 1)[0] if "/" in manifest else ""
        try:
            tree = ET.parse(root / manifest)
        except (OSError, ET.ParseError):
            die(f"thirdpartylibs.xml okunamadı: {manifest}")
        for location in tree.getroot().iter("location"):
            value = (location.text or "").strip().strip("/")
            if not value:
                continue
            target = f"{base}/{value}" if base else value
            pattern = target if target in tracked else f"{target}/**"
            regex = glob_regex(pattern)
            if any(regex.match(f) for f in in_scope):
                patterns.add(pattern)
    return sorted(patterns)


def resolve(scope_path: Path, root: Path) -> dict:
    scope = load_scope(scope_path)
    files = tracked_files(root)
    groups = inclusion_groups(scope)
    inclusions = [p for _, pats in groups for p in pats]
    inclusion_rx = [glob_regex(p) for p in inclusions]
    exclusions = list(scope["exclude"])
    if scope["thirdparty"][0] == "moodle":
        exclusions += [p for p in thirdparty_exclusions(root, files, inclusion_rx) if p not in exclusions]
    exclusion_rx = [glob_regex(p) for p in exclusions]

    def selected(path: str) -> bool:
        return any(rx.match(path) for rx in inclusion_rx) and not any(rx.match(path) for rx in exclusion_rx)

    expected = [f for f in files if selected(f)]
    for original, pats in groups:
        rxs = [glob_regex(p) for p in pats]
        if not any(any(rx.match(f) for rx in rxs) for f in files):
            die(f"Dahil etme deseni hiçbir izlenen dosyayla eşleşmedi (yol değişmiş olabilir): {original}")
    missing = [f for f in expected if not (root / f).is_file()]
    if missing:
        die(f"Beklenen {len(missing)} dosya çalışma ağacında yok; ilk: {missing[0]}")
    for pattern in scope["exclude"]:
        if not any(glob_regex(pattern).match(f) for f in files):
            print(f"Not: hariç tutma deseni şu an hiçbir izlenen dosyayla eşleşmiyor: {pattern}", file=sys.stderr)
    return {"inclusions": inclusions, "exclusions": exclusions, "expected": expected}


# --- Alt komutlar -----------------------------------------------------------------------------

def write_lines(path: Path, lines: list[str]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text("".join(f"{line}\n" for line in lines), encoding="utf-8")


def cmd_list(args: argparse.Namespace) -> None:
    resolved = resolve(Path(args.scope), Path(args.root))
    expected = resolved["expected"]
    if args.out:
        write_lines(Path(args.out), expected)
    else:
        sys.stdout.write("".join(f"{f}\n" for f in expected))
    by_ext = Counter(Path(f).suffix for f in expected)
    print(f"{len(expected)} dosya: " + ", ".join(f"{k}={v}" for k, v in sorted(by_ext.items())), file=sys.stderr)


def cmd_sonar_props(args: argparse.Namespace) -> None:
    resolved = resolve(Path(args.scope), Path(args.root))
    inclusions = ",".join(resolved["inclusions"])
    exclusions = ",".join(resolved["exclusions"])
    if args.github_output:
        with open(args.github_output, "a", encoding="utf-8") as handle:
            handle.write(f"inclusions={inclusions}\nexclusions={exclusions}\n")
    if args.properties_file:
        props = {
            "sonar.sources": args.sources,
            "sonar.inclusions": inclusions,
            "sonar.exclusions": exclusions,
        }
        for key, env in (("sonar.organization", "SONAR_ORGANIZATION"), ("sonar.projectKey", "SONAR_PROJECT_KEY"),
                         ("sonar.projectVersion", "SONAR_PROJECT_VERSION")):
            if os.environ.get(env):
                props[key] = os.environ[env]
        for extra in args.set or []:
            key, _, value = extra.partition("=")
            if not key or not value or key in ("sonar.token", "sonar.login", "sonar.password"):
                die(f"Geçersiz ya da gizli --set değeri: {key}")
            props[key] = value
        write_lines(Path(args.properties_file), [f"{k}={v}" for k, v in props.items()])
    if not args.github_output and not args.properties_file:
        print(f"sonar.inclusions={inclusions}\nsonar.exclusions={exclusions}")


def cmd_cloc(args: argparse.Namespace) -> None:
    root, out = Path(args.root), Path(args.out_dir)
    out.mkdir(parents=True, exist_ok=True)
    list_file = Path(args.list).resolve()
    version = subprocess.run(["cloc", "--version"], capture_output=True, text=True, check=False)
    if version.returncode != 0:
        die("cloc bulunamadı")
    by_file = (out / "cloc-by-file.json").resolve()
    ignored = (out / "cloc-ignored.txt").resolve()
    command = ["cloc", f"--list-file={list_file}", "--by-file", "--skip-uniqueness", "--json", "--quiet",
               f"--ignored={ignored}", f"--report-file={by_file}"]
    if subprocess.run(command, cwd=root, check=False).returncode != 0:
        die("cloc başarısız oldu")
    data = json.loads(by_file.read_text(encoding="utf-8"))
    languages: dict[str, dict[str, int]] = {}
    for name, entry in data.items():
        if name in ("header", "SUM"):
            continue
        lang = languages.setdefault(entry.get("language", "?"), {"files": 0, "blank": 0, "comment": 0, "code": 0})
        lang["files"] += 1
        for key in ("blank", "comment", "code"):
            lang[key] += int(entry.get(key, 0))
    summary = {"cloc_version": version.stdout.strip(), "languages": languages,
               "total_code": sum(v["code"] for v in languages.values()),
               "total_files": sum(v["files"] for v in languages.values())}
    (out / "cloc-summary.json").write_text(json.dumps(summary, indent=2, ensure_ascii=False), encoding="utf-8")
    print(f"cloc {summary['cloc_version']}: {summary['total_files']} dosya, {summary['total_code']} kod satırı", file=sys.stderr)


def sonar_error_detail(error: urllib.error.HTTPError) -> str:
    # Server messages may echo request values. Emit only fixed descriptions.
    try:
        payload = json.loads(error.read(8192))
    except (ValueError, OSError):
        return "API yanıtı okunabilir bir hata ayrıntısı içermiyor"
    errors = payload.get("errors") if isinstance(payload, dict) else None
    if isinstance(errors, list):
        for entry in errors:
            message = entry.get("msg") if isinstance(entry, dict) else None
            if not isinstance(message, str):
                continue
            message = message.lower()
            if "is not of type long" in message:
                return "API, dalın uzun ömürlü olmadığını bildirdi"
            if re.search(r"branch.*(?:not found|does not exist)|could not find.*branch", message):
                return "API, dalın bulunamadığını bildirdi"
            if re.search(r"project.*(?:not found|does not exist)|could not find.*project", message):
                return "API, projenin bulunamadığını bildirdi"
            if "insufficient privileges" in message or "browse permission" in message:
                return "API, proje erişim yetkisinin yetersiz olduğunu bildirdi"
            if "parameter" in message:
                for name in ("project", "branch", "pullrequest", "organization", "p", "ps"):
                    if re.search(rf"['\"]{name}['\"]", message):
                        return f"API, `{name}` parametresiyle ilgili hata bildirdi"
    return "API hata ayrıntısı güvenli biçimde özetlenemedi"


class Sonar:
    def __init__(self, base_url: str, organization: str | None):
        self.base = base_url.rstrip("/")
        self.organization = organization
        self._token = os.environ.get("SONAR_TOKEN") or None

    def get(self, path: str, params: dict) -> dict:
        query = urllib.parse.urlencode({k: v for k, v in params.items() if v is not None})
        request = urllib.request.Request(f"{self.base}{path}?{query}", headers={"Accept": "application/json"})
        if self._token:
            request.add_header("Authorization", f"Bearer {self._token}")
        for attempt in range(6):
            try:
                with urllib.request.urlopen(request, timeout=60) as response:
                    return json.load(response)
            except urllib.error.HTTPError as error:
                if error.code in (429, 500, 502, 503, 504) and attempt < 5:
                    time.sleep(5 * (attempt + 1))
                    continue
                with error:
                    detail = sonar_error_detail(error)
                raise RuntimeError(f"SonarCloud API {error.code}: {path} ({detail})") from None
            except urllib.error.URLError as error:
                if attempt < 5:
                    time.sleep(5 * (attempt + 1))
                    continue
                raise RuntimeError(f"SonarCloud API erişilemedi: {path} ({error.reason})") from None
        raise RuntimeError(f"SonarCloud API yanıt vermedi: {path}")

    def paged(self, path: str, params: dict, key: str, page_size: int = 500) -> list:
        items, page = [], 1
        while True:
            data = self.get(path, {**params, "ps": page_size, "p": page})
            items += data.get(key, [])
            paging = data.get("paging") or {}
            total = paging.get("total", data.get("total", len(items)))
            if total > 10000:
                raise RuntimeError(f"SonarCloud API {path}: {total} kayıt 10.000 sınırını aşıyor; sayım eksik kalır")
            if not data.get(key) or len(items) >= total:
                return items
            page += 1


def read_report_task(path: Path) -> dict[str, str]:
    if not path.is_file():
        die(f"report-task dosyası yok: {path}")
    values = {}
    for line in path.read_text(encoding="utf-8").splitlines():
        key, sep, value = line.partition("=")
        if sep:
            values[key.strip()] = value.strip()
    return values


def latest_analysis(sonar: Sonar, key: str, scope: dict) -> dict | None:
    analyses = sonar.get("/api/project_analyses/search", {"project": key, "ps": 1, **scope}).get("analyses", [])
    return analyses[0] if analyses else None


def cmd_sonar_export(args: argparse.Namespace) -> None:
    out = Path(args.out_dir)
    out.mkdir(parents=True, exist_ok=True)
    task_info = read_report_task(Path(args.report_task))
    sonar = Sonar(task_info.get("serverUrl", "https://sonarcloud.io"), os.environ.get("SONAR_ORGANIZATION"))
    key = task_info["projectKey"]
    expected_key = os.environ.get("SONAR_PROJECT_KEY")
    expected_revision = os.environ.get("EXPECTED_REVISION")
    if not expected_revision:
        die("EXPECTED_REVISION tanımlı değil; analizin commit'i doğrulanamaz")
    if expected_key and key != expected_key:
        die(f"report-task başka bir projeye ait: {key} (beklenen {expected_key})")

    deadline = time.time() + args.timeout
    while True:
        task = sonar.get("/api/ce/task", {"id": task_info["ceTaskId"]})["task"]
        if task["status"] in ("SUCCESS", "FAILED", "CANCELED"):
            break
        if time.time() > deadline:
            die(f"SonarCloud işlemi {args.timeout} sn içinde bitmedi: {task['status']}")
        time.sleep(10)
    if task["status"] != "SUCCESS":
        die(f"SonarCloud analiz işlemi {task['status']} durumunda bitti")

    analysis_id = task.get("analysisId")
    is_pr = bool(task.get("pullRequest"))
    scope = {"pullRequest": task["pullRequest"]} if is_pr else {"branch": task.get("branch")}
    problems: list[str] = []
    if task.get("componentKey") != key:
        problems.append(f"Analiz görevi başka bir bileşene ait: {task.get('componentKey')}")

    match = next((a for a in sonar.paged("/api/project_analyses/search", {"project": key, **scope}, "analyses", 100)
                  if a.get("key") == analysis_id), None)
    revision = (match or {}).get("revision")
    if match is None:
        problems.append(f"Analiz {analysis_id} proje analizleri arasında bulunamadı")
    elif revision != expected_revision:
        problems.append(f"Analiz commit'i beklenenden farklı: {revision or 'kayıtsız'} (beklenen {expected_revision})")
    before = latest_analysis(sonar, key, scope)
    if not before or before.get("key") != analysis_id:
        problems.append("Bu bağlamda daha yeni bir analiz var; ölçüler bu koşuya ait olmayabilir")

    main_branch = None
    if not is_pr:
        branches = sonar.get("/api/project_branches/list", {"project": key}).get("branches", [])
        main_branch = next((b.get("name") for b in branches if b.get("isMain")), None)
    official = not is_pr and task.get("branch") == main_branch and not problems

    issue_base = {"componentKeys": key, "resolved": "false", **scope}
    results: dict[str, object] = {}
    results["measures"] = sonar.get("/api/measures/component",
                                    {"component": key, "metricKeys": PROJECT_METRICS, **scope})["component"]
    results["files"] = sonar.paged("/api/measures/component_tree",
                                   {"component": key, "qualifiers": "FIL", "metricKeys": FILE_METRICS, **scope},
                                   "components")
    results["vulnerabilities"] = sonar.paged("/api/issues/search", {**issue_base, "types": "VULNERABILITY"}, "issues")
    try:
        results["security_issues"] = {"available": True, "issues": sonar.paged(
            "/api/issues/search", {**issue_base, "impactSoftwareQualities": "SECURITY"}, "issues")}
    except RuntimeError as error:
        results["security_issues"] = {"available": False, "error": str(error), "issues": []}
    results["hotspots"] = sonar.paged("/api/hotspots/search", {"projectKey": key, **scope}, "hotspots")
    results["cognitive_issues"] = sonar.paged("/api/issues/search",
                                              {**issue_base, "rules": ",".join(COGNITIVE_RULES.values())}, "issues")
    convention = sonar.get("/api/issues/search", {**issue_base, "tags": "convention", "facets": "rules", "ps": 1})
    results["convention"] = {"total": convention.get("total"), "facets": convention.get("facets")}
    profiles = sonar.get("/api/qualityprofiles/search", {"project": key, "organization": sonar.organization})
    results["quality_profiles"] = profiles.get("profiles", [])
    thresholds = {}
    for profile in results["quality_profiles"]:
        rule = COGNITIVE_RULES.get(profile.get("language"))
        if not rule:
            continue
        try:
            shown = sonar.get("/api/rules/show", {"key": rule, "actives": "true", "organization": sonar.organization})
            thresholds[rule] = [a for a in shown.get("actives", []) if a.get("qProfile") == profile.get("key")]
        except RuntimeError as error:
            thresholds[rule] = {"unavailable": str(error)}
    results["cognitive_thresholds"] = thresholds

    after = latest_analysis(sonar, key, scope)
    if not after or after.get("key") != analysis_id:
        problems.append("Dışa aktarma sırasında yeni bir analiz geldi; ölçüler karışmış olabilir")
        official = False
    results["analysis"] = {
        "analysisId": analysis_id, "projectKey": key, "context": "pull_request" if is_pr else "branch",
        "branch": task.get("branch"), "pullRequest": task.get("pullRequest"), "mainBranch": main_branch,
        "revision": revision, "expectedRevision": expected_revision, "executedAt": task.get("executedAt"),
        "official": official, "problems": problems,
    }
    for name, value in results.items():
        (out / f"sonar-{name.replace('_', '-')}.json").write_text(
            json.dumps(value, indent=2, ensure_ascii=False), encoding="utf-8")
    for problem in problems:
        warn(problem)
    print(f"SonarCloud ölçüleri indirildi: {key} {scope}, analiz {analysis_id}, resmî={official}", file=sys.stderr)


def load_json(path: Path, default=None):
    return json.loads(path.read_text(encoding="utf-8")) if path.is_file() else default


def norm(path: str) -> str:
    return path.replace("\\", "/").removeprefix("./")


def security_impact(issue: dict) -> str | None:
    return next((i.get("severity") for i in issue.get("impacts", []) if i.get("softwareQuality") == "SECURITY"), None)


def classify_k6(sonar_dir: Path, ncloc: int) -> dict:
    """Birincil: SECURITY software quality etkisi (BLOCKER/HIGH = kritik/yüksek).
    Çapraz kontrol: kullanımdan kalkan tip sınıflaması (VULNERABILITY, BLOCKER/CRITICAL)."""
    vulns = load_json(sonar_dir / "sonar-vulnerabilities.json", [])
    security = load_json(sonar_dir / "sonar-security-issues.json", {"available": False, "issues": []})
    type_severity = Counter(i.get("severity", "?") for i in vulns)
    high_type = {i.get("key") for i in vulns if i.get("severity") in ("BLOCKER", "CRITICAL")}
    if security.get("available"):
        # Parametre sunucuda yok sayılırsa tüm bulgular dönebilir; yalnız SECURITY etkisi olanlar sayılır.
        primary, basis = [i for i in security["issues"] if security_impact(i)], "software quality: SECURITY"
        impact = Counter(security_impact(i) for i in primary)
        high_primary = {i.get("key") for i in primary if security_impact(i) in ("BLOCKER", "HIGH")}
    else:
        # Etki filtresi kullanılamıyorsa tip sınıflaması birincil olur.
        primary, basis, impact, high_primary = vulns, "VULNERABILITY tipi (yedek)", type_severity, high_type
    return {
        "basis": basis, "findings": len(primary), "by_impact_severity": dict(impact),
        "high_critical": len(high_primary),
        "per_kloc": round(len(primary) / (ncloc / 1000), 4) if ncloc else None,
        "type_crosscheck": {"vulnerabilities": len(vulns), "by_severity": dict(type_severity),
                            "high_critical": len(high_type)},
        "classification_mismatch": sorted(k for k in (high_primary ^ high_type) if k),
        "count_mismatch": len(primary) != len(vulns),
    }


def cmd_report(args: argparse.Namespace) -> None:
    out = Path(args.out_dir)
    out.mkdir(parents=True, exist_ok=True)
    expected = [l.strip() for l in Path(args.expected).read_text(encoding="utf-8").splitlines() if l.strip()]
    expected_set = set(expected)
    report: dict[str, object] = {"title": args.title, "revision": args.revision, "expected_files": len(expected),
                                 "expected_by_extension": dict(sorted(Counter(Path(f).suffix for f in expected).items()))}
    lines = [f"## {args.title}", "", f"- Revizyon: `{args.revision}`",
             f"- Beklenen dosya: **{len(expected)}** ({', '.join(f'{k} {v}' for k, v in report['expected_by_extension'].items())})"]
    problems = []

    cloc_files = load_json(Path(args.cloc_dir) / "cloc-by-file.json") if args.cloc_dir else None
    cloc_summary = load_json(Path(args.cloc_dir) / "cloc-summary.json") if args.cloc_dir else None
    if cloc_files is not None and cloc_summary is not None:
        counted = {norm(k) for k in cloc_files if k not in ("header", "SUM")}
        missing_cloc = sorted(expected_set - counted)
        report["cloc"] = {"summary": cloc_summary, "missing": missing_cloc, "complete": not missing_cloc}
        lines += ["", "### K15: cloc", "", f"- cloc: {cloc_summary['cloc_version']}, kod satırı **{cloc_summary['total_code']}**",
                  "", "| Dil | Dosya | Kod | Yorum | Boş |", "| --- | ---: | ---: | ---: | ---: |"]
        for lang, v in sorted(cloc_summary["languages"].items()):
            lines.append(f"| {lang} | {v['files']} | {v['code']} | {v['comment']} | {v['blank']} |")
        if missing_cloc:
            warn(f"cloc {len(missing_cloc)} beklenen dosyayı saymadı (ör. {missing_cloc[0]}); cloc-ignored.txt'ye bakın.")
            lines += ["", f"- cloc'un saymadığı beklenen dosya: **{len(missing_cloc)}**. K15 sayımı **eksik**; resmî değer olarak kullanılamaz (liste rapor JSON'unda)."]
    elif args.cloc_dir:
        problems.append("cloc çıktısı bulunamadı")

    sonar_dir = Path(args.sonar_dir) if args.sonar_dir else None
    analysis = load_json(sonar_dir / "sonar-analysis.json") if sonar_dir else None
    files = load_json(sonar_dir / "sonar-files.json") if sonar_dir else None
    if sonar_dir and (analysis is None or files is None):
        problems.append("SonarCloud verisi yok; analiz ya da dışa aktarma tamamlanmadı")
        lines += ["", "### SonarCloud", "", "- **SonarCloud verisi yok.** Analiz veya dışa aktarma adımının günlüğüne bakın."]
    elif sonar_dir:
        measures = {m["metric"]: m.get("value") for m in (load_json(sonar_dir / "sonar-measures.json", {}) or {}).get("measures", [])}
        ncloc = int(measures.get("ncloc") or 0)
        is_pr = analysis.get("context") == "pull_request"
        problems += analysis.get("problems", [])
        k6 = classify_k6(sonar_dir, ncloc)
        hotspots = load_json(sonar_dir / "sonar-hotspots.json", [])
        cognitive = load_json(sonar_dir / "sonar-cognitive-issues.json", [])
        convention = load_json(sonar_dir / "sonar-convention.json", {})
        rating = measures.get("sqale_rating")
        k6["hotspots"] = len(hotspots)
        k6["hotspots_by_status"] = dict(Counter(f"{h.get('status')}/{h.get('resolution', '-')}" for h in hotspots))
        sonar_report: dict[str, object] = {
            "analysis": analysis, "measures": measures, "k6": k6,
            "k13": {"maintainability_rating": RATINGS.get(round(float(rating))) if rating else None,
                    "duplicated_lines_density": measures.get("duplicated_lines_density"),
                    "cognitive_over_threshold": dict(Counter(i.get("rule") for i in cognitive)),
                    "thresholds": load_json(sonar_dir / "sonar-cognitive-thresholds.json", {})},
            "k14": {"convention_issues": convention.get("total")},
        }
        context = f"PR #{analysis.get('pullRequest')}" if is_pr else f"dal `{analysis.get('branch')}`"
        lines += ["", "### SonarCloud", ""]
        status_index = len(lines)
        if is_pr:
            lines.append("- PR analizi yalnız PR'ın getirdiği bulguları raporlar; K ölçümlerine girmez, dosya karşılaştırması yapılmaz.")
        else:
            scanned = {norm(c.get("path", "")) for c in files}
            missing = sorted(expected_set - scanned)
            unexpected = sorted(scanned - expected_set)
            sonar_report.update({"scanned_files": len(scanned), "missing_in_sonar": missing, "unexpected_in_sonar": unexpected})
            lines.append(f"- Taranan dosya: **{len(scanned)}**; beklenip taranmayan **{len(missing)}**, beklenmeden taranan **{len(unexpected)}**")
            for label, items in (("Beklenip taranmayan", missing), ("Beklenmeden taranan", unexpected)):
                if items:
                    lines += ["", f"<details><summary>{label} ({len(items)})</summary>", ""] + [f"- `{f}`" for f in items[:200]] + ["", "</details>"]
            if missing or unexpected:
                problems.append(f"SonarCloud kapsamı beklenen listeyle eşleşmiyor (eksik {len(missing)}, fazla {len(unexpected)})")
        for problem in analysis.get("problems", []):
            lines.append(f"- Doğrulama sorunu: {problem}")
        # Resmî ölçüm: ana dal analizi, commit ve analiz kimliği doğrulanmış, dosya kapsamı eşleşmiş.
        official = bool(analysis.get("official")) and not problems
        sonar_report["official"] = official
        status = "**resmî ölçüm**" if official else "**resmî ölçüm değil**"
        lines.insert(status_index,
                     f"- Analiz `{analysis.get('analysisId')}`, {context}, commit `{analysis.get('revision')}`: {status}")
        lines += [f"- ncloc: **{ncloc}** ({measures.get('ncloc_language_distribution')})", "",
                  "| Ölçüt | Değer |", "| --- | --- |",
                  f"| K6 güvenlik bulgusu ({k6['basis']}) | {k6['findings']} (önem: {k6['by_impact_severity'] or '-'}) |",
                  f"| K6 kritik/yüksek (BLOCKER, HIGH) | {k6['high_critical']} |",
                  f"| K6 bulgu / KLOC | {k6['per_kloc']} |",
                  f"| K6 çapraz kontrol: VULNERABILITY tipi | {k6['type_crosscheck']['vulnerabilities']} (BLOCKER/CRITICAL: {k6['type_crosscheck']['high_critical']}) |",
                  f"| K6 security hotspot (ayrı raporlanır) | {k6['hotspots']} ({k6['hotspots_by_status'] or '-'}) |",
                  f"| K13 bakım derecesi | {sonar_report['k13']['maintainability_rating']} |",
                  f"| K13 tekrar oranı (%) | {measures.get('duplicated_lines_density')} |",
                  f"| K13 bilişsel karmaşıklık eşiği aşımı (S3776) | {len(cognitive)} |",
                  f"| K14 `convention` bulgusu | {convention.get('total')} |"]
        if k6["classification_mismatch"] or k6["count_mismatch"]:
            warn("K6: software quality ve tip sınıflamaları farklı sonuç veriyor; birincil sınıflama software quality'dir.")
            lines.append("- K6 sınıflamaları farklı; ayrıntı `report.json` içinde `classification_mismatch` ve `count_mismatch` alanlarında.")
        report["sonar"] = sonar_report

    report["problems"] = problems
    (out / "report.json").write_text(json.dumps(report, indent=2, ensure_ascii=False), encoding="utf-8")
    markdown = "\n".join(lines) + "\n"
    (out / "report.md").write_text(markdown, encoding="utf-8")
    summary = os.environ.get("GITHUB_STEP_SUMMARY")
    if summary:
        with open(summary, "a", encoding="utf-8") as handle:
            handle.write(markdown)
    for problem in problems:
        print(f"::error::{problem}" if os.environ.get("GITHUB_ACTIONS") else f"HATA: {problem}", file=sys.stderr)
    if problems and args.strict:
        sys.exit(1)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = parser.add_subparsers(dest="command", required=True)

    p = sub.add_parser("list", help="beklenen dosya listesi")
    p.add_argument("--scope", required=True)
    p.add_argument("--root", default=".")
    p.add_argument("--out")
    p.set_defaults(func=cmd_list)

    p = sub.add_parser("sonar-props", help="sonar.inclusions/exclusions")
    p.add_argument("--scope", required=True)
    p.add_argument("--root", default=".")
    p.add_argument("--github-output")
    p.add_argument("--properties-file")
    p.add_argument("--sources", default=".")
    p.add_argument("--set", action="append", help="ek gizli olmayan özellik: anahtar=değer")
    p.set_defaults(func=cmd_sonar_props)

    p = sub.add_parser("cloc", help="beklenen liste üzerinde cloc")
    p.add_argument("--list", required=True)
    p.add_argument("--root", default=".")
    p.add_argument("--out-dir", required=True)
    p.set_defaults(func=cmd_cloc)

    p = sub.add_parser("sonar-export", help="SonarCloud ölçülerini indir")
    p.add_argument("--report-task", required=True)
    p.add_argument("--out-dir", required=True)
    p.add_argument("--timeout", type=int, default=900)
    p.set_defaults(func=cmd_sonar_export)

    p = sub.add_parser("report", help="karşılaştırma ve rapor")
    p.add_argument("--expected", required=True)
    p.add_argument("--cloc-dir")
    p.add_argument("--sonar-dir")
    p.add_argument("--title", required=True)
    p.add_argument("--revision", required=True)
    p.add_argument("--out-dir", required=True)
    p.add_argument("--strict", action="store_true", help="SonarCloud kapsamı eşleşmezse başarısız ol")
    p.set_defaults(func=cmd_report)

    args = parser.parse_args()
    try:
        args.func(args)
    except RuntimeError as error:
        die(str(error))


if __name__ == "__main__":
    main()
