"""Recompute the upload evidence from the two anonymized reports."""
import csv
import json
import math
import statistics
from pathlib import Path

root = Path(__file__).resolve().parent
for system in ("old", "new"):
    report = json.loads((root / (system + ".json")).read_text())
    assert report["retiredAccounts"] == report["deniedSessions"] == 5
    assert 180 <= report["load"]["duration"] < 181
    for phase, count in (("pilot", 5), ("warm", 15), ("load", 180)):
        rows = report[phase]["rows"]
        assert len(rows) == count
        assert all(row["verified"] and row["stage"] == "complete" for row in rows)
        assert all(row["http"] == (200 if system == "old" else 201) for row in rows)
    times = sorted(row["ms"] for row in rows)
    print(system, "p50/p95/p99", [times[math.ceil(len(times)*p)-1] for p in (.5,.95,.99)])
    with (root / (system + ".csv")).open() as f:
        samples = list(csv.DictReader(f))
    n = len(samples)
    assert n == report["samples"]
    for scope, group in (("series", samples), ("loadEstimate", samples[round(n*20/202):round(n*200/202)])):
        for name, key in (("cpu_pct","cpu"),("ram_mib","ram")):
            values = [float(x[name]) for x in group]
            actual = [round(statistics.mean(values),3),max(values)]
            assert report[scope][key] == actual
            print(scope,key,actual)
