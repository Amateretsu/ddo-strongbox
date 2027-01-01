# SPDX-License-Identifier: MPL-2.0
"""Collect and compare five alternating pairs of synthetic WPF benchmarks."""
import argparse
import ctypes
from datetime import datetime, timezone
import hashlib
import json
import math
from pathlib import Path
import re
from statistics import median
import subprocess
import sys
import tempfile

SIZES = (500, 2500, 10000)
RUNS = {"refresh": 3, "name": 7, "typing": 7, "advanced": 7, "rank": 7}
ORDER = "ABBAABBAAB"


def require(condition, message):
    if not condition:
        raise ValueError(message)


def number(value):
    return type(value) in (float, int) and math.isfinite(value) and value >= 0


def metrics(samples):
    result = {}
    expected = {(size, op) for size in SIZES for op in RUNS}
    for sample in samples:
        size, op = sample["rows"], sample["operation"]
        require((size, op) in expected, "unexpected or duplicate scenario")
        expected.remove((size, op))
        fields = {"ms", "bytes"}
        if op == "refresh":
            fields.update(("ui_ms", "heap_bytes"))
        require(set(sample) == fields | {"rows", "operation"}, "incorrect metrics or units")
        for field in fields:
            values = sample[field]
            if field == "heap_bytes":
                values = [values]
            require(isinstance(values, list) and len(values) == (1 if field == "heap_bytes" else RUNS[op])
                    and all(number(v) for v in values), f"bad {size} {op} {field} samples")
            result[f"{size}/{op}/{field}"] = median(values)
    require(not expected, "incomplete matrix")
    return result


def percent(base, candidate):
    return 100 * (candidate - base) / base if base else None


def evaluate(a, b, absolute, relative):
    require(len(a) == len(b) == 5 and number(absolute) and number(relative), "invalid pairs or limits")
    changes = [y-x for x, y in zip(a, b)]
    limit = max(absolute, median(a)*relative/100)
    above = sum(d > limit for d in changes)
    if above >= 4 and median(changes) > limit:
        return "suspect"
    return "inconclusive" if above else "within"


def timestamp(run):
    require(run["schema"] == 1 and run["started"].endswith("Z"), "unsupported report")
    # C# round-trip timestamps have seven fractional digits. Python 3.10 accepts six.
    stamp = re.sub(r"(\.\d{6})\dZ$", r"\1Z", run["started"])
    return datetime.fromisoformat(stamp[:-1] + "+00:00")


def check_inputs(session):
    builds = session["builds"]
    desktop = session["desktop"]
    require(isinstance(desktop, dict) and
            {"cpu", "memoryBytes", "dpi", "resolution", "power", "session", "windows"} <= desktop.keys()
            and desktop["windows"] == builds["A"]["windows"], "missing or incompatible desktop description")
    for build in (builds["A"], builds["B"]):
        require(re.fullmatch("[a-f0-9]{40}", build["revision"]) and
                all(re.fullmatch("[a-fA-F0-9]{64}", build[key]) for key in ("binary", "harness", "compiler")),
                "invalid provenance")
    for key in ("harness", "sdk", "compiler", "framework", "windows", "architecture"):
        require(builds["A"][key] and builds["A"][key] == builds["B"][key], "incompatible " + key)


def compare(session, budgets):
    check_inputs(session)
    builds = session["builds"]
    order = "".join(run["side"] for run in session["runs"])
    require(order in (ORDER, ORDER[::-1]), "expected five alternating pairs")
    sides = {"A": [], "B": []}
    previous = None
    for run in session["runs"]:
        side = run["side"]
        require(run["binary"] == builds[side]["binary"], "wrong executable")
        start = timestamp(run)
        require(previous is None or previous < start, "stale or duplicate report")
        previous = start
        sides[side].append(metrics(run["samples"]))
    keys = sides["A"][0].keys()
    require(isinstance(budgets, dict) and budgets.keys() <= keys, "unknown budget")
    rows = {}
    for key in sorted(keys):
        a, b = ([r[key] for r in sides[side]] for side in "AB")
        deltas = [y-x for x, y in zip(a, b)]
        status = evaluate(a, b, *budgets[key]) if key in budgets else "observe"
        rows[key] = dict(base=median(a), candidate=median(b), baseRange=[min(a), max(a)],
                         candidateRange=[min(b), max(b)], paired=deltas, delta=median(deltas),
                         percent=percent(median(a), median(b)),
                         pairedPercent=[percent(x, y) for x, y in zip(a, b)], increased=sum(d > 0 for d in deltas),
                         status=status)
    return rows


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest().upper()


def read(path):
    return json.loads(path.read_bytes())


def describe(root):
    info = read(root / "dist/build-info.json")
    env = info["environment"]
    revision = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=root, text=True).strip()
    require(info["verified"]["benchmark"] and env["revision"] == revision and env["dirty"] is False,
            "rebuild from clean HEAD with -Benchmark")
    for name, expected in info["filesSHA256"].items():
        require(digest(root / name) == expected, "stale build input " + name)
    return dict(revision=revision, harness=info["filesSHA256"]["tests/Benchmarks.cs"],
                sdk=info["compiler"]["sdk"], compiler=info["compiler"]["cscSHA256"],
                framework=info["frameworkSHA256"], binary=info["benchmarkSHA256"],
                windows=env["windows"], architecture=env["architecture"])


def cpu_times():
    idle, kernel, user = (ctypes.c_ulonglong() for _ in range(3))
    if not ctypes.windll.kernel32.GetSystemTimes(ctypes.byref(idle), ctypes.byref(kernel), ctypes.byref(user)):
        raise ctypes.WinError()
    return idle.value, kernel.value + user.value


def collect(args):
    roots = {"A": args.base.resolve(), "B": args.candidate.resolve()}
    require(roots["A"] != roots["B"], "separate worktrees required")
    builds = {side: describe(root) for side, root in roots.items()}
    session = dict(builds=builds, desktop=read(args.desktop), runs=[])
    check_inputs(session)
    args.output.mkdir()
    for index, side in enumerate(ORDER[::-1] if args.reverse else ORDER):
        root = roots[side]
        exe = root / "dist/Benchmarks.exe"
        require(digest(exe) == builds[side]["binary"], "changed benchmark executable")
        started = datetime.now(timezone.utc)
        with tempfile.TemporaryDirectory() as temp:
            path = Path(temp) / "samples.json"
            idle, total = cpu_times()
            subprocess.run([exe, path], cwd=root, check=True, timeout=300)
            end_idle, end_total = cpu_times()
            require(end_total > total, "missing CPU reading")
            run = read(path)
            run["cpuDuring"] = 100 * (1 - (end_idle-idle)/(end_total-total))
        require(started <= timestamp(run) <= datetime.now(timezone.utc), "stale benchmark report")
        metrics(run["samples"])
        run.update(side=side, binary=builds[side]["binary"])
        session["runs"].append(run)
        (args.output / f"{index+1}-{side}.json").write_text(json.dumps(run))
    compare(session, {})
    (args.output / "session.json").write_text(json.dumps(session, indent=2))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    actions = parser.add_subparsers(dest="action", required=True)
    gather = actions.add_parser("collect")
    for arg in ("base", "candidate", "desktop", "output"):
        gather.add_argument(arg, type=Path)
    gather.add_argument("--reverse", action="store_true")
    report = actions.add_parser("compare")
    report.add_argument("session", type=Path)
    report.add_argument("--budgets", type=Path)
    args = parser.parse_args()
    try:
        if args.action == "collect":
            collect(args)
        else:
            print(json.dumps(compare(read(args.session), read(args.budgets) if args.budgets else {}), indent=2))
    except (ValueError, TypeError, KeyError, AttributeError, OSError, OverflowError, subprocess.SubprocessError) as exc:
        print(f"Incomplete benchmark evidence ({exc})", file=sys.stderr)
        sys.exit(2)
