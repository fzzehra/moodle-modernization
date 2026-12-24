"""Prepare downloaded CI results for the Allure 2 JUnit reader."""
import json
import sys
import uuid
import xml.etree.ElementTree as ET
from pathlib import Path

from allure_features import annotate, load_matrix
from k6_metrics import performance_metrics
from mutation_metrics import measurement_metrics

results = Path(sys.argv[1])
results.mkdir(parents=True, exist_ok=True)
missing = []
playwright = list(results.glob("*-result.json"))


def coverage_counts(directory):
    reports = list(directory.rglob("coverage.cobertura.xml"))
    if len(reports) != 1:
        print(f"{directory}: expected one coverage report, found {len(reports)}", file=sys.stderr)
        return {}
    try:
        root = ET.parse(reports[0]).getroot()
    except (OSError, ET.ParseError) as error:
        print(f"{directory}: {error}", file=sys.stderr)
        return {}
    return root.attrib if root.tag == "coverage" else {}


def format_ratio(covered, total):
    try:
        covered, total = int(covered), int(total)
    except (TypeError, ValueError):
        return "N/A"
    if not 0 <= covered <= total or total == 0:
        return "N/A"
    return f"{covered / total:.2%} ({covered}/{total})"


def write_metrics(directory, performance):
    # Allure Environment uses stable scope.metric keys, independent of test results.
    metrics = {}
    for suite in ("Unit", "Integration"):
        counts = coverage_counts(directory / suite)
        for metric, field in (("LineCoverage", "lines"), ("BranchCoverage", "branches")):
            metrics[f"{suite}.{metric}"] = format_ratio(
                counts.get(f"{field}-covered"), counts.get(f"{field}-valid")
            )
    metrics.update(performance)
    metrics.update(measurement_metrics(sys.argv[4:] or [directory / "measurements"]))
    escapes = str.maketrans({"\\": "\\\\", "\r": " ", "\n": " "})
    (results / "environment.properties").write_text(
        "".join(f"{key}={str(value).translate(escapes)}\n" for key, value in metrics.items()), encoding="utf-8"
    )


performance, performance_failed = performance_metrics(sys.argv[3] if len(sys.argv) > 3 else None)
if len(sys.argv) > 2:
    write_metrics(Path(sys.argv[2]), performance)


def mark_missing(source):
    missing.append(source)
    identifier = str(uuid.uuid4())
    record = {
        "uuid": identifier,
        "name": f"{source} sonuçları eksik veya geçersiz",
        "status": "broken",
        "labels": [{"name": "suite", "value": "CI"}],
    }
    (results / f"{identifier}-result.json").write_text(json.dumps(record), encoding="utf-8")


for source in ("Moodle.UnitTests", "Moodle.IntegrationTests", "node"):
    path = results / f"TEST-{source}.xml"
    try:
        root = ET.parse(path).getroot()
    except (OSError, ET.ParseError):
        mark_missing(source)
        continue
    cases = root.findall(".//testcase")
    if not cases:
        mark_missing(source)
    elif source == "node":
        # Node can put cases directly under testsuites. Allure expects a suite.
        suite = ET.Element("testsuite", name="Node.js", tests=str(len(cases)))
        for case in cases:
            case.set("classname", case.get("file") or case.get("classname") or "Node.js")
            suite.append(case)
        ET.ElementTree(suite).write(path, encoding="utf-8", xml_declaration=True)

def reject_constant(value):
    # Python otherwise accepts NaN and Infinity outside the JSON standard.
    raise ValueError(value)


native = {}
for path in playwright:
    try:
        record = json.loads(path.read_text(encoding="utf-8-sig"), parse_constant=reject_constant)
        if not isinstance(record, dict) or not all(
            isinstance(record.get(key), str) and record[key].strip()
            for key in ("uuid", "name", "status")
        ):
            raise ValueError("Invalid Playwright result fields")
        if record["status"] not in {"passed", "failed", "broken", "skipped", "unknown"}:
            raise ValueError("Invalid Allure status")
    except (OSError, ValueError, RecursionError):
        mark_missing(f"Playwright ({path.name})")
        # Preserve the raw input outside Allure's result file pattern.
        path.rename(path.with_suffix(".json.invalid"))

    else:
        native[path] = record


for path in annotate(native, load_matrix()):
    path.write_text(json.dumps(native[path]), encoding="utf-8")


if not playwright:
    mark_missing("Playwright")

if missing:
    sys.exit("Eksik veya geçersiz sonuçlar: " + ", ".join(missing))

if performance_failed:
    sys.exit("k6: check thresholds and summary files")
