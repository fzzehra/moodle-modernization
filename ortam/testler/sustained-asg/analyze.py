"""Summarize saved UTC workload windows. No credentials required."""
import csv
import json
import re
import statistics
from datetime import datetime
from pathlib import Path

root = Path(__file__).resolve().parent
mib = 1024 ** 2
for system in ("old", "new"):
    times = (root / (system + ".times")).read_text().splitlines()
    start, end = [datetime.fromisoformat(t).replace(tzinfo=None) for t in times[2:4]]
    stats = list(csv.DictReader((root / (system + ".csv")).open()))
    active = stats
    metrics = json.loads((root / (system + "-180.json")).read_text())["metrics"]
    print(system, len(active))
    for field in ("cpu_pct", "memory_mib"):
        values = [float(r[field]) for r in active]
        print(field, round(statistics.mean(values), 2), max(values), values[0], values[-1])
    for k in ("page_failure_rate", "page_response_ms", "file_errors", "file_requests", "file_ms"):
        if k in metrics:
            print(k, metrics[k]["values"])
counters = {}
with (root / "runtime.csv").open() as f:
    for timestamp, provider, name, kind, value in list(csv.reader(f))[1:]:
        if value:
            counters.setdefault(name, []).append((datetime.strptime(timestamp, "%m/%d/%Y %H:%M:%S"), float(value)))
for key, series in counters.items():
    if not re.search(r"working_set|committed_size|total_allocated|pause.time|collections |heap.size .*loh", key):
        continue
    before = [v for t, v in series if t < start]
    during = [v for t, v in series if start <= t < end]
    after = [v for t, v in series if t >= end]
    scale = mib if "(By" in key else 1
    if not during:
        continue
    if "1 sec" in key:
        print(key, round(sum(during)/scale, 3))
    elif before and after:
        print(key, [round(v/scale, 2) for v in (before[-1], max(during), after[-1])], len(after))
