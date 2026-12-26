"""Attach matrix metadata without converting JUnit cases or creating test results."""
import base64
import csv
import json
import os
import re
import sys
from collections import defaultdict
from pathlib import Path

DOCS = Path(__file__).resolve().parents[1] / "docs"
KINDS = {"korunan", "iyileştirilen", "yeni", "bilinçli değiştirilen", "taşınmayan"}
SCENARIO = re.compile(r"(?<![\w-])T-[A-Z0-9]+-[A-Z0-9]+(?:-[A-Z0-9]+)*(?![\w-])")


def load_matrix(directory=DOCS):
    index = defaultdict(set)
    for path in sorted(directory.glob("ozellik-eslestirme-*.csv")):
        if path.name == "ozellik-eslestirme-matrisi.csv":
            continue
        with path.open(encoding="utf-8-sig", newline="") as stream:
            for row in csv.DictReader(stream):
                module, requirement, kind, tests = (
                    (row.get(field) or "").strip()
                    for field in ("Modül", "Gereksinim ID", "Sınıflandırma", "Doğrulayan test")
                )
                if not module or not requirement or kind not in KINDS:
                    continue
                # Backticks keep punctuation in Playwright titles and JUnit arguments intact.
                for item in re.findall(r"`[^`\n]+`|[^,;\n`]+", tests):
                    key = item.strip(" \t\r`")
                    if key.endswith(" (Playwright)") and SCENARIO.fullmatch(key.split()[0]):
                        key = key.split()[0]
                    # A class, wildcard or requirement alone cannot identify a case.
                    if not key or "*" in key or key.endswith("Tests") or key == requirement:
                        continue
                    index[key].add((module, requirement, kind))
    return index


def keys(record, parameterized=False):
    name = record["name"].strip()
    labels = {item["name"]: item.get("value") for item in record.get("labels", [])
              if isinstance(item, dict) and isinstance(item.get("name"), str)}
    owner = labels.get("testClass") or labels.get("package")
    if isinstance(owner, str) and owner and not name.startswith(owner + "."):
        yield owner + "." + name
        yield owner.rsplit(".", 1)[-1] + "." + name
    yield name
    full_name = record.get("fullName")
    if isinstance(full_name, str) and not parameterized:
        yield full_name
    # JunitXml.TestLogger can put the namespace, class and method in name.
    if re.fullmatch(r"(?:\w+\.)+\w+Tests\.\w+", name):
        yield ".".join(name.split(".")[-2:])


def summary(source, counts=None, warning=None):
    values = counts if counts is not None else ["N/A"] * 4
    text = (f"### Allure özellik eşleştirmesi · {source}\n\n"
            "| Toplam | Eşleşen | Eşleşmeyen | Belirsiz (atlandı) |\n"
            "| ---: | ---: | ---: | ---: |\n"
            "| " + " | ".join(map(str, values)) + " |\n\n")
    if warning:
        print(f"::warning::{warning}", file=sys.stderr)
        text += f"**Uyarı** — {warning}\n\n"
    print(text)
    if destination := os.getenv("GITHUB_STEP_SUMMARY"):
        with open(destination, "a", encoding="utf-8") as stream:
            stream.write(text)


def annotate(records, index, source="Playwright"):
    groups = defaultdict(list)
    for identifier, record in records.items():
        # Allure Playwright historyId includes parameters and is stable across retries.
        history = record.get("historyId")
        if source == "Playwright" and isinstance(history, str) and history:
            identifier_key = ("history", history)
        else:
            # Never collapse JUnit parameter rows or infer retries from titles alone.
            identifier_key = ("record", identifier)
        groups[identifier_key].append(identifier)

    hits = defaultdict(set)
    candidates = {}
    ambiguous = set()
    for group, identifiers in groups.items():
        for identifier in identifiers:
            record = records[identifier]
            if not isinstance(record.get("labels", []), list):
                ambiguous.add(group)
                continue
            name = record["name"].strip()
            # A scenario ID in a method argument is data, not a test identifier.
            title = re.split(r"[\[(]", name, maxsplit=1)[0] if source == "JUnit" else name
            ids = set(SCENARIO.findall(title))
            if len(ids) > 1:
                ambiguous.add(group)
            found = (set(keys(record, title != name)) | ids) & index.keys()
            if group in candidates and candidates[group] != found:
                ambiguous.add(group)
            candidates[group] = found
            for key in found:
                hits[key].add(group)

    changed = []
    matched = 0
    for group, identifiers in groups.items():
        found = candidates.get(group)
        if not found or group in ambiguous:
            continue
        # A single matrix key may explicitly cover several requirements. Different
        # keys must agree on the entire mapping, not merely the classification.
        mappings = {frozenset(index[key]) for key in found}
        if len(mappings) != 1 or any(len(hits[k]) > 1 and not SCENARIO.fullmatch(k) for k in found):
            ambiguous.add(group)
            continue
        matches = mappings.pop()
        if len({req for _, req, _ in matches}) != len(matches):
            ambiguous.add(group)
            continue
        matched += 1
        for identifier in identifiers:
            labels = records[identifier].setdefault("labels", [])
            for module, req, kind in sorted(matches):
                for key, value in (("module", module), ("requirement", req), ("classification", kind),
                                   ("tag", f"{module} · {req} · {kind}")):
                    label = {"name": key, "value": value}
                    if label not in labels:
                        labels.append(label)
            changed.append(identifier)
    summary(source, (len(groups), matched, len(groups) - matched - len(ambiguous), len(ambiguous)))
    return changed


# Pinned in tests/e2e/package.json. Recheck the d(path, base64) container,
# resultFormat label and extra.tags projection before upgrading Allure CLI.
ALLURE_VERSION = "2.34.1"
CASE = re.compile(rb"d\('data/test-cases/[^']+\.json','([A-Za-z0-9+/=]+)'\)")


def junit_cases(data):
    cases = {}
    count = 0
    for match in CASE.finditer(data):
        count += 1
        case = json.loads(base64.b64decode(match[1], validate=True))
        labels = case["labels"]
        if not isinstance(labels, list) or not all(isinstance(x, dict) for x in labels):
            raise ValueError("invalid labels")
        if {"name": "resultFormat", "value": "junit"} in labels:
            if not isinstance(case.get("name"), str) or not isinstance(case["extra"]["tags"], list):
                raise ValueError("invalid JUnit case")
            if any("value" not in x or "name" not in x for x in labels):
                raise ValueError("invalid JUnit label")
            cases[match.start()] = case
    if not cases or count != data.count(b"data/test-cases/"):
        raise ValueError("missing or incompatible embedded cases")
    return cases


def label_junit(html):
    data = html.read_bytes()
    try:
        package = Path(__file__).parent / "e2e" / "package.json"
        version = json.loads(package.read_text(encoding="utf-8-sig"))["devDependencies"]["allure-commandline"]
        if version != ALLURE_VERSION:
            raise ValueError("unsupported Allure version")
        cases = junit_cases(data)
    except (ValueError, TypeError, KeyError, RecursionError):
        summary("JUnit", warning=(
            f"Allure CLI {ALLURE_VERSION} tek dosya formatı doğrulanamadı veya JUnit kaydı yok. "
            "JUnit etiketlemesi atlandı, mevcut HTML korundu. Sayaçlar hesaplanamadı."
        ))
        return
    changed = set(annotate(cases, load_matrix(), "JUnit"))
    if not changed:
        return

    def replace(match):
        case = cases.get(match.start())
        if match.start() not in changed:
            return match[0]
        # Allure builds this UI projection before writing the single-file HTML.
        tags = case.setdefault("extra", {}).setdefault("tags", [])
        for label in case["labels"]:
            if label["name"] == "tag" and label["value"] not in tags:
                tags.append(label["value"])
        payload = json.dumps(case, ensure_ascii=False, separators=(",", ":")).encode()
        return match[0].replace(match[1], base64.b64encode(payload))

    temp = html.with_suffix(".tmp")
    temp.write_bytes(CASE.sub(replace, data))
    temp.replace(html)


if __name__ == "__main__":
    label_junit(Path(sys.argv[1]))
