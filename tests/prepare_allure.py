"""Prepare downloaded CI results for the Allure 2 JUnit reader."""
import json
import sys
import uuid
import xml.etree.ElementTree as ET
from pathlib import Path

results = Path(sys.argv[1])
results.mkdir(parents=True, exist_ok=True)
missing = []
playwright = list(results.glob("*-result.json"))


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


if not playwright:
    mark_missing("Playwright")

if missing:
    sys.exit("Eksik veya geçersiz sonuçlar: " + ", ".join(missing))

