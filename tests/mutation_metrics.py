"""Read #224 summaries without creating Allure test results."""
from datetime import datetime
import json
import math
import os
from pathlib import Path
import re
import subprocess
import sys


ARCHIVE = Path(__file__).resolve().parents[1] / "docs" / "measurements"


def read_summary(path):
    if path.stat().st_size > 1024 * 1024:
        raise ValueError("Oversized summary")
    data = json.loads(path.read_bytes())
    # Reject non-standard numbers and unpaired surrogates before writing properties.
    json.dumps(data, ensure_ascii=False, allow_nan=False).encode("utf-8")
    if not isinstance(data, dict) or not isinstance(data.get("files"), list):
        raise ValueError("Invalid summary")
    return data


def archive(roots):
    for root in roots:
        for path in Path(root).rglob("summary.json"):
            data = read_summary(path)
            name, _ = run_metrics(data, "N/A")
            if data.get("error"):
                data["status"] = "incomplete"
            # Only publish #224 metadata and metrics, never commands or raw report paths.
            keys = ("schemaVersion module commit runUtc dirty sdk stryker coverlet sourceProject "
                    "testProject files mode smoke testFilter status emptyScopes durationSeconds mutation coverage")
            summary = {k: data[k] for k in keys.split() if k in data}
            target = ARCHIVE.joinpath(*name.split("."), data["runUtc"], "summary.json")
            target.parent.mkdir(parents=True, exist_ok=True)
            if target.exists() and read_summary(target) == summary:
                continue
            with target.open("x", encoding="utf-8", newline="\n") as output:
                json.dump(summary, output, indent=2, ensure_ascii=False)
                output.write("\n")
            print(target)


def report_commit():
    if os.getenv("GITHUB_SHA"):
        return os.environ["GITHUB_SHA"]
    try:
        return subprocess.check_output(
            ["git", "rev-parse", "HEAD"], cwd=Path(__file__).resolve().parent,
            text=True, stderr=subprocess.DEVNULL
        ).strip()
    except (OSError, subprocess.CalledProcessError):
        return "N/A"


def number(value, suffix=""):
    if type(value) not in (int, float) or not math.isfinite(value) or value < 0:
        return "N/A"
    return f"{value}{suffix}"


def run_metrics(data, sha):
    if data["schemaVersion"] != 1:
        raise ValueError("Unsupported summary version")
    layer = re.fullmatch(r"Moodle\.(\w+)\.csproj", data["sourceProject"])[1]
    suite = re.search(r"Moodle\.(\w+)Tests\.csproj$", data["testProject"])[1]
    module = data["module"]
    if not re.fullmatch(r"[A-Za-z0-9_-]+", module):
        raise ValueError("Invalid module")
    date = datetime.strptime(data["runUtc"], "%Y%m%dT%H%M%S%fZ")
    commit = data["commit"]
    if not re.fullmatch(r"[a-fA-F0-9]{40}", commit):
        raise ValueError("Invalid commit")
    relation = "unknown" if sha == "N/A" else "same" if commit == sha else "DIFFERENT"
    status = data["status"]
    mode = data["mode"]
    if status not in ("completed", "empty", "incomplete") or mode not in ("both", "coverage", "mutation"):
        raise ValueError("Invalid status or mode")
    if data.get("error"):
        status = "incomplete"
    empty = data.get("emptyScopes", [])
    mutation = data.get("mutation") or {}
    coverage = data.get("coverage") or {}
    scope = "filtered" if data.get("testFilter") else "full"
    if data.get("smoke"):
        scope = "smoke"
    if data.get("testFilter"):
        scope += f" ({data['testFilter']})"
    if data.get("dirty"):
        scope += ", dirty worktree"
    fields = {
        "Run": f"{status} | {date} UTC | {number(data.get('durationSeconds'), ' s')} | {mode} | {scope}",
        "Commit": f"{commit} ({relation} vs report)",
        "Scope": f"{data['sourceProject']} | {len(data['files'])} files: " + ", ".join(data["files"]),
    }
    if status == "incomplete":
        fields.update(Mutation="N/A (incomplete)", Coverage="N/A (incomplete)")
    else:
        if mode == "coverage":
            fields["Mutation"] = "Not run"
        elif "mutation" in empty or not mutation:
            fields["Mutation"] = "N/A (empty)" if status == "empty" else "N/A"
        else:
            counts = mutation["counts"]
            fields["Mutation"] = " | ".join(
                ["Score " + number(mutation.get("scorePct"), "%")]
                + [f"{key} {number(counts.get(key))}" for key in ("Killed", "Survived", "Timeout", "NoCoverage")]
            )
        if mode == "mutation":
            fields["Coverage"] = "Not run"
        elif "coverage" in empty:
            fields["Coverage"] = "N/A (empty)"
        else:
            fields["Coverage"] = " | ".join(
                key.title() + " " + number((coverage.get(key) or {}).get("percent"), "%")
                for key in ("line", "branch")
            )
    return f"{module}.{layer}.{suite}", fields


def measurement_metrics(roots):
    paths = sorted({p for root in roots for p in Path(root).rglob("summary.json")})
    if not paths:
        return {"Mutation.Status": "Not run"}
    sha = report_commit()
    metrics = {"Mutation.ReportCommit": sha}
    for i, path in enumerate(paths, 1):
        try:
            name, fields = run_metrics(read_summary(path), sha)
            if ARCHIVE in path.resolve().parents:
                fields["Run"] += " | historical"
        except (OSError, ValueError, TypeError, KeyError, AttributeError, OverflowError, RecursionError) as exc:
            print(f"Invalid measurement {path}: {exc}", file=sys.stderr)
            metrics[f"Mutation.{i}.Run"] = "incomplete (invalid summary)"
            continue
        for key, value in fields.items():
            metrics[f"Mutation.{i}.{name}.{key}"] = value
    return metrics


if __name__ == "__main__":
    if sys.argv[1:2] == ["--archive"]:
        archive(sys.argv[2:] or ["coverage/measurements"])
    else:
        for key, value in measurement_metrics(sys.argv[1:] or ["coverage/measurements", ARCHIVE]).items():
            print(f"{key}={value}")
