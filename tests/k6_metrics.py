"""Read k6 handleSummary and summary-export metrics without creating Allure tests."""
import json
import math
from pathlib import Path


# Prefer scenario metrics: HTTP totals can include login and setup requests.
PROFILES = (
    ("file_response_ms", "file_failure_rate", "file_requests"),
    ("file_ms", "file_errors", "file_requests"),
    ("page_response_ms", "page_failure_rate", "page_requests"),
    ("http_req_duration", "http_req_failed", "http_reqs"),
)


def read_summary(path):
    metrics = json.loads(path.read_text(encoding="utf-8"))["metrics"]
    if not isinstance(metrics, dict) or not all(isinstance(v, dict) for v in metrics.values()):
        raise ValueError("Invalid metrics")
    thresholds = []
    failed = False
    for name, metric in metrics.items():
        for rule, outcome in metric.get("thresholds", {}).items():
            # Legacy summary-export stores a failure flag, handleSummary stores ok.
            ok = outcome.get("ok") if isinstance(outcome, dict) else (
                not outcome if isinstance(outcome, bool) else None
            )
            label = "PASS" if ok is True else "FAIL" if ok is False else "UNKNOWN"
            failed |= ok is not True
            thresholds.append(f"{name} {rule}: {label}")

    def value(name, field):
        metric = metrics.get(name, {})
        values = metric.get("values", metric)
        number = values.get(field, values.get("value") if field == "rate" else None)
        if type(number) in (int, float) and math.isfinite(number) and number >= 0:
            return number
        return None

    result = {"Thresholds": "; ".join(thresholds) or "Not configured"}
    for duration, errors, requests in PROFILES:
        if duration in metrics or errors in metrics:
            p95 = value(duration, "p(95)")
            rate = value(errors, "rate")
            count = value(requests, "count")
            if p95 is not None and count:
                result["P95"] = f"{p95:.2f} ms"
            if rate is not None and rate <= 1 and count:
                result["ErrorRate"] = f"{rate:.2%}"
            if count is not None and count == int(count):
                result["Requests"] = int(count)
            break
    if len(result) != 4:
        result["Status"] = "Incomplete metrics"
        failed = True
    return result, failed


def performance_metrics(source):
    if not source:
        return {"Performance.Status": "Not run"}, False

    path = Path(source)
    # The optional FILE-NFR-01 job discards warm-up and measures three runs.
    files = [path] if path.is_file() else [path / f"run{i}.summary.json" for i in range(1, 4)]
    output = {}
    failed = False
    for i, file in enumerate(files, 1):
        prefix = "Performance." if len(files) == 1 else f"Performance.Run{i}."
        try:
            values, problem = read_summary(file)
        except (OSError, ValueError, TypeError, KeyError, AttributeError, OverflowError):
            values, problem = {"Status": "Missing or invalid summary"}, True
        failed |= problem
        for key, value in values.items():
            output[prefix + key] = value
    status = "Failed threshold or incomplete results" if failed else "Completed"
    return {"Performance.Status": status, **output}, failed
