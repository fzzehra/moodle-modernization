"""Module-scoped .NET measurements. See docs/mutation-coverage.md."""
import argparse
from collections import Counter
from datetime import datetime, timezone
import json
from pathlib import Path
import re
import subprocess
from time import monotonic
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
CONFIG = json.loads((ROOT / "scripts/measurement.json").read_text(encoding="utf-8"))
STATES = ("Killed", "Survived", "Timeout", "NoCoverage", "CompileError",
          "RuntimeError", "Ignored", "Pending")


def ratio(hits, total):
    return round(100 * hits / total, 2) if total else None


def mutation(report, selected):
    files = json.loads(report.read_text(encoding="utf-8-sig"))["files"]
    counts = Counter(dict.fromkeys(STATES, 0))
    matched = False
    for filename, data in files.items():
        if not isinstance(data["mutants"], list):
            raise ValueError(f"Invalid mutant list: {filename}")
        in_scope = matches(filename, selected)
        matched |= in_scope
        if not in_scope:
            # Stryker sometimes lists an out-of-scope file with its mutants already
            # resolved to "Ignored" (filtered by the mutate scope) instead of omitting
            # it entirely. Those don't affect the score, so only a non-Ignored status
            # outside the selected scope is a genuine leak worth failing on.
            if any(m["status"] != "Ignored" for m in data["mutants"]):
                raise ValueError(f"Unexpected mutation scope: {filename}")
            continue
        counts.update(m["status"] for m in data["mutants"])
    if files and not matched:
        raise ValueError("No selected files in mutation report")
    if not sum(counts.values()):
        return None
    detected = counts["Killed"] + counts["Timeout"]
    valid = detected + counts["Survived"] + counts["NoCoverage"]
    complete = not counts["Pending"] and not (counts.keys() - set(STATES))
    return {"counts": dict(counts), "detected": detected, "valid": valid,
            "scorePct": ratio(detected, valid) if complete else None}


def matches(filename, selected):
    path = filename.replace("\\", "/")
    return any(path == f or path.endswith("/" + f) for f in selected)


def coverage(report, assembly, selected):
    lines = {}
    branches = {}
    ambiguous = set()
    root = ET.parse(report).getroot()
    if root.tag != "coverage" or root.find("packages") is None:
        raise ValueError("Invalid Cobertura report")
    packages = root.findall("./packages/package")
    for package in packages:
        if package.get("name") != assembly:
            continue
        for cls in package.findall("./classes/class"):
            filename = cls.attrib["filename"].replace("\\", "/")
            source = next((f for f in selected if matches(filename, [f])), None)
            if source is None:
                continue
            # Class lines already contain method lines. Do not count both.
            for line in cls.findall("./lines/line"):
                key = (source, int(line.attrib["number"]))
                lines[key] = lines.get(key, False) or int(line.attrib["hits"]) > 0
                if line.get("branch", "").lower() == "true":
                    pair = re.search(r"\((\d+)/(\d+)\)", line.attrib["condition-coverage"])
                    if not pair:
                        raise ValueError("Invalid Cobertura branch counts")
                    a, b = map(int, pair.groups())
                    if a > b or not b:
                        raise ValueError(f"Invalid branch counts: {key}")
                    # A line total includes all its conditions. Condition numbers are
                    # local offsets, not globally unique IDs across generated classes.
                    conditions = tuple(sorted(
                        tuple(sorted(c.attrib.items())) for c in line.findall("./conditions/condition")
                    ))
                    record = (cls.get("name"), conditions, a, b)
                    if key in branches and (branches[key] != record or not record[0]):
                        ambiguous.add(key)
                    else:
                        branches[key] = record

    def metric(hit, size):
        return {"covered": hit, "total": size, "percent": ratio(hit, size)} if size else None

    result = {"line": metric(sum(lines.values()), len(lines)), "branch": None}
    if ambiguous:
        result["ambiguousBranchLines"] = [
            f"{filename}:{number}" for filename, number in sorted(ambiguous)
        ]
    else:
        result["branch"] = metric(sum(r[2] for r in branches.values()),
                                  sum(r[3] for r in branches.values()))
    return result


def command(*args):
    return subprocess.check_output(args, cwd=ROOT, text=True).strip()


def save(path, data):
    path.write_text(json.dumps(data, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


def one(directory, pattern):
    files = list(directory.rglob(pattern))
    if len(files) != 1:
        raise ValueError(f"Expected one {pattern} in {directory}, found {len(files)}")
    return files[0]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("module", choices=CONFIG["modules"])
    parser.add_argument("--layer", choices=["Application", "Domain", "Infrastructure", "Api", "Web"],
                        default="Application")
    parser.add_argument("--suite", choices=["Unit", "Integration"], default="Unit")
    parser.add_argument("--mode", choices=["mutation", "coverage", "both"], required=True)
    parser.add_argument("--smoke", action="store_true")
    parser.add_argument("--filter", help="VSTest expression for both collectors")
    parser.add_argument("--upload-only", action="store_true", help="Only FILE upload sources")
    args = parser.parse_args()
    if args.filter and (args.smoke or not re.fullmatch(r"[A-Za-z0-9_.~!=()|& +,-]+", args.filter) or not args.filter.strip()):
        parser.error("Use a single-line VSTest filter without --smoke")
    assembly = "Moodle." + args.layer
    source = ROOT / "src" / assembly
    tests = "Moodle." + args.suite + "Tests"
    project = ROOT / "tests" / tests / (tests + ".csproj")
    tree = ET.parse(project)
    refs = [item.get("Include").replace("\\", "/").split("/")[-1]
            for item in tree.findall(".//ProjectReference") if item.get("ReferenceOutputAssembly") != "false"]
    if assembly + ".csproj" not in refs:
        parser.error(f"{tests} does not directly reference {assembly}")
    folder = CONFIG["web" if args.layer == "Web" else "modules"][args.module]
    paths = [p.relative_to(source) for p in (source / folder).rglob("*.cs")]
    if (args.module, args.layer) == ("ASG", "Api"):
        paths.append(Path("AssignmentEndpoints.cs"))
    selected = sorted(p.as_posix() for p in paths if not set(p.parts).intersection(CONFIG["exclude"])
                      and (source / p).is_file())
    test_filter = args.filter
    if args.upload_only:
        upload = {"Infrastructure": "Files/DraftUploadService.cs", "Api": "Files/DraftEndpoints.cs",
                  "Application": "Files/UploadValidation.cs"}
        if args.module != "FILE" or args.layer not in upload:
            parser.error("--upload-only requires FILE Infrastructure, Application or Api")
        selected = [f for f in selected if f == upload[args.layer]]
    if args.smoke:
        if (args.module, args.layer, args.suite) != ("CRS", "Application", "Unit"):
            parser.error("Smoke requires CRS Application Unit")
        selected = [f for f in selected if f == CONFIG["smoke"]["file"]]
        test_filter = CONFIG["smoke"]["filter"]
    if not selected:
        parser.error("No matching C# files for this module and layer")
    sha = command("git", "rev-parse", "HEAD")
    tools = json.loads((ROOT / ".config/dotnet-tools.json").read_text(encoding="utf-8-sig"))["tools"]
    collector = tree.find(".//PackageReference[@Include='coverlet.collector']").attrib["Version"]
    run = datetime.now(timezone.utc).strftime("%Y%m%dT%H%M%S%fZ")
    out = ROOT / "coverage" / "measurements" / args.module / args.layer / args.suite / run
    out.mkdir(parents=True)
    summary = {
        "schemaVersion": 1, "module": args.module, "commit": sha, "runUtc": run,
        "dirty": bool(command("git", "status", "--porcelain")),
        "sdk": command("dotnet", "--version"), "stryker": tools["dotnet-stryker"]["version"],
        "coverlet": collector, "sourceProject": assembly + ".csproj",
        "testProject": project.relative_to(ROOT).as_posix(), "files": selected,
        "mode": args.mode, "smoke": args.smoke, "testFilter": test_filter,
        "mutation": None, "coverage": None, "status": "incomplete"
    }
    print(out, flush=True)
    save(out / "summary.json", summary)
    start = monotonic()
    try:
        measure(args, project, assembly, selected, test_filter, out, summary)
    except (OSError, ValueError, KeyError, TypeError, AttributeError, ET.ParseError,
            subprocess.CalledProcessError) as error:
        summary["durationSeconds"] = round(monotonic() - start, 3)
        summary["error"] = str(error)
        save(out / "summary.json", summary)
        raise

    summary["durationSeconds"] = round(monotonic() - start, 3)
    issues = []
    empty = []
    if args.mode != "mutation":
        if summary["coverage"].get("ambiguousBranchLines"):
            issues.append("Ambiguous Cobertura branch counts; see coverage.ambiguousBranchLines")
        if summary["coverage"]["line"] is None:
            empty.append("coverage")
    if args.mode != "coverage":
        result = summary["mutation"]
        if result is None:
            empty.append("mutation")
        elif result["scorePct"] is None:
            issues.append("Mutation score unavailable: pending, unknown status or no valid mutants")
    if empty:
        summary["emptyScopes"] = empty
    if issues:
        summary["error"] = "; ".join(issues)
    else:
        summary["status"] = "empty" if empty else "completed"
    save(out / "summary.json", summary)
    print(json.dumps({k: summary[k] for k in ("status", "mutation", "coverage")}, indent=2))
    if issues:
        raise SystemExit(summary["error"])


def measure(args, project, assembly, selected, test_filter, out, summary):
    if args.mode != "mutation":
        directory = out / "coverlet"
        cmd = ["dotnet", "test", str(project), "--collect:XPlat Code Coverage",
               "--results-directory", str(directory)]
        if test_filter:
            cmd.extend(["--filter", test_filter])
        subprocess.run(cmd, cwd=ROOT, check=True)
        report = one(directory, "coverage.cobertura.xml")
        summary["coverage"] = coverage(report, assembly, selected)
        summary["cobertura"] = report.relative_to(out).as_posix()
        save(out / "summary.json", summary)
    if args.mode != "coverage":
        directory = out / "stryker"
        options = dict(CONFIG["stryker"], project=assembly + ".csproj", mutate=selected)
        if test_filter:
            options["test-case-filter"] = test_filter
        config = out / "stryker-config.json"
        save(config, {"stryker-config": options})
        subprocess.run(["dotnet", "tool", "run", "dotnet-stryker", "--",
                        "--config-file", str(config), "--output", str(directory),
                        "--skip-version-check"], cwd=project.parent, check=True)
        report = one(directory, "mutation-report.json")
        summary["mutation"] = mutation(report, selected)
        summary["json"] = report.relative_to(out).as_posix()
        summary["html"] = one(directory, "mutation-report.html").relative_to(out).as_posix()


if __name__ == "__main__":
    main()
