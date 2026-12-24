#!/usr/bin/env python3
"""İki sistemin CodeCharta haritalarını (.cc.json) quality/scope kapsamıyla üretir.

Gerekenler: Java 22+, cloc, ccsh (npm i -g codecharta-analysis).
Kullanım: python3 quality/scripts/codecharta.py --moodle <moodle-dizini> [--out docs/mimari/codecharta]
Moodle dizini cfe123f26fc7071981fe949cb16cd5a08a8234f1 revizyonunda olmalı.

ccsh Razor'ı desteklemediği için .razor dosyalarının satır sayısı cloc'tan eklenir; karmaşıklıkları ölçülmez.
"""
import argparse
import csv
import json
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
SCOPE = REPO / "quality/scripts/scope.py"


def run(*command: object) -> None:
    subprocess.run([str(c) for c in command], check=True)


def build(name: str, scope: str, root: Path, out: Path, work: Path) -> None:
    work.mkdir()
    listing, staged, parsed = work / "files.txt", work / "src", work / "parsed.cc.json"
    run(sys.executable, SCOPE, "list", "--scope", REPO / "quality/scope" / scope, "--root", root, "--out", listing)
    run(sys.executable, SCOPE, "cloc", "--list", listing, "--root", root, "--out-dir", work)
    files = [f for f in listing.read_text(encoding="utf-8").splitlines() if f]
    for file in files:
        target = staged / file
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(root / file, target)
    # -ibf: "target" gibi derleme klasörü adı taşıyan kaynak klasörleri de sayılır.
    run("ccsh", "unifiedparser", staged, "--bypass-gitignore", "-ibf", "-nc", "-o", parsed)
    result = out / f"{name}.cc.json"
    cloc = json.loads((work / "cloc-by-file.json").read_text(encoding="utf-8"))
    razor = {p.removeprefix("./"): v for p, v in cloc.items() if p.endswith(".razor")}
    if not razor:
        shutil.copyfile(parsed, result)
        return
    table, imported = work / "razor.csv", work / "razor.cc.json"
    with table.open("w", newline="", encoding="utf-8") as stream:
        writer = csv.writer(stream)
        writer.writerow(["path", "rloc", "loc", "comment_lines"])
        for path, v in sorted(razor.items()):
            writer.writerow([path, v["code"], v["code"] + v["blank"] + v["comment"], v["comment"]])
    run("ccsh", "csvimport", "--path-column-name=path", "-nc", "-o", imported, table)
    run("ccsh", "merge", parsed, imported, "-nc", "-o", result)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--moodle", required=True, type=Path)
    parser.add_argument("--out", type=Path, default=REPO / "docs/mimari/codecharta")
    args = parser.parse_args()
    args.out.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory() as temp:
        build("yeni-sistem", "modern.scope", REPO, args.out.resolve(), Path(temp) / "yeni")
        build("eski-moodle", "legacy.scope", args.moodle.resolve(), args.out.resolve(), Path(temp) / "eski")


if __name__ == "__main__":
    main()
