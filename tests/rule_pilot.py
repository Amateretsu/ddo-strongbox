# SPDX-License-Identifier: MPL-2.0
"Run the local Windows rule-matching pilot against an archived snapshot of HEAD."
import argparse
import hashlib
import json
from pathlib import Path
import re
import subprocess
import sys
import tempfile
import time
import zipfile

ROOT = Path(__file__).resolve().parents[1]
RULES = "src/Viewer/Filters/Rules.cs"
REPORT = "dist/regression-results.json"

# Exact original expression, one replacement, expected first assertion prefix.
CASES = {
    "01": ("n>=target", "n>target", "Inclusive and exclusive numeric thresholds"),
    "02": ("n<=target", "n<target", "Upper bound includes equality"),
    "03": ('Field=="Minimum level"?x.MinimumLevel:x.Quantity',
           'Field=="Minimum level"?(x.MinimumLevel??0):x.Quantity',
           "Unknown level cannot pass numeric comparison"),
    "04": ("AccountKey!=null?AccountKey==x.AccountKey:World==null||World==x.World",
           "World==null||World==x.World", "Stable account key wins over a reused display label"),
    "05": ("Owner==null||Owner==x.Owner", "true", "Owner excludes other characters"),
    "06": ("!r.Active", "false", "Empty subgroup cannot satisfy Match any"),
    "07": ("if(r.Accept(x,gems,catalog)==Any)return Any;\n   }\n   return !anyActive||!Any;",
           "if(!r.Accept(x,gems,catalog))return false;\n   }\n   return true;",
           "Nested Match any stays constrained by parent Match all"),
    "08": ('BonusType=="All"||b.Type==BonusType', "true", "Second branch accepts only the requested type"),
    "09": ("gems&&MatchesAny(x.Slotted,catalog)", "MatchesAny(x.Slotted,catalog)", "Socketed gem follows augment switch"),
    "10": ('Op=="absent"?!found:found', "found", "Flavor text cannot satisfy an effect rule"),
    "11": ("n==1||n==2", "n==1||n==2||n==3", "Lower Mythic band excludes +3"),
    "12": ('if(Field=="Expansion / pack"&&!values.Any())return false;', "",
           "Unassigned pack excluded from negative pack comparison"),
}

# Most probes observe the original predicate. These sites need a narrower decision.
PROBES = {
    "03": ("return number.HasValue&&Fields.Compare", 'return Probe.Hit("03",number.HasValue,Field=="Minimum level")&&Fields.Compare'),
    "04": ("?AccountKey==x.AccountKey:World", '?Probe.Hit("04",AccountKey==x.AccountKey):World'),
    "07": ("if(r.Accept(x,gems,catalog)==Any)", 'if(Probe.Hit("07",r.Accept(x,gems,catalog),Any)==Any)'),
    "09": ("gems&&MatchesAny(x.Slotted,catalog)", 'Probe.Hit("09",gems)&&MatchesAny(x.Slotted,catalog)'),
    "10": ('Op=="absent"?!found:found', 'Probe.Hit("10",Op=="absent")?!found:found'),
    "12": ('Field=="Expansion / pack"&&!values.Any()', 'Field=="Expansion / pack"&&Probe.Hit("12",!values.Any())'),
}

TRACER = '''
internal static class Probe {
 static readonly HashSet<string> seen=new HashSet<string>();
 internal static bool Hit(string id,bool value,bool enabled=true){
  if(enabled)lock(seen){
   string key=id+" "+value;
   if(seen.Add(key))Console.WriteLine("PROBE "+key);
  }
  return value;
 }
}
'''


def edit(text, old, new):
    if not old or text.count(old) != 1 or old == new:
        raise ValueError("expected exactly one distinct edit")
    return text.replace(old, new)


def instrument(text):
    for key, (original, _, _) in CASES.items():
        old, new = PROBES.get(key, (original, f'Probe.Hit("{key}",{original})'))
        text = edit(text, old, new)
    return text + TRACER


def classify(rc, report, log, groups, expected):
    if (not isinstance(report, dict) or type(report.get("exitCode")) is not int
            or report["exitCode"] != rc or "failure" not in report or not report.get("scenario")):
        return "inconclusive"
    counts = report.get("groups")
    if not isinstance(counts, dict) or not all(type(n) is int and n > 0 for n in counts.values()):
        return "inconclusive"
    if type(report.get("passed")) is not int or report["passed"] != sum(counts.values()):
        return "inconclusive"
    failure = report.get("failure")
    if rc == 0 and counts and counts == groups and failure is None:
        return "survived"
    message = f"FAIL {report.get('scenario')}: System.Exception: {failure}"
    if (rc == 1 and expected and isinstance(failure, str) and failure.startswith(expected)
            and message in log and "at View.Check(" in log and report.get("scenario") in groups):
        return "detected"
    return "inconclusive"


def execute(stage):
    path = stage / REPORT
    if path.exists():
        raise ValueError("stale report")
    process = subprocess.Popen(["powershell.exe", "-NoProfile", "-ExecutionPolicy", "Bypass",
                                "-File", "build.ps1", "-Test"], cwd=stage,
                               stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
    try:
        output, _ = process.communicate(timeout=180)
    except subprocess.TimeoutExpired:
        subprocess.run(["taskkill.exe", "/PID", str(process.pid), "/T", "/F"], capture_output=True)
        process.wait(timeout=10)
        raise
    report = json.loads(path.read_bytes()) if path.exists() else None
    return process.returncode, report, output.decode(errors="replace")


def digest(content):
    return hashlib.sha256(content).hexdigest()


def verify_observations(row, control):
    if row["status"] in ("passed", "survived") and (
            not row.get("checksSHA256") or row["checksSHA256"] != control.get("checksSHA256")):
        row.update(status="inconclusive", reason="passing checks changed")


def trial(archive, key, groups):
    start = time.monotonic()
    result = dict(case=key, status="inconclusive")
    try:
        with tempfile.TemporaryDirectory(prefix="StrongboxPilot-") as folder:
            stage = Path(folder)
            archive.extractall(stage)
            source = stage / RULES
            text = source.read_text(encoding="utf-8")
            expected = None
            if key in CASES:
                old, new, expected = CASES[key]
                text = edit(text, old, new)
            elif key == "probe":
                text = instrument(text)
            if key in CASES or key == "probe":
                source.write_text(text, encoding="utf-8", newline="\n")
            if source.read_text(encoding="utf-8") != text:
                raise ValueError("unexpected staged contents")
            result["rulesSHA256"] = digest(source.read_bytes())
            rc, report, log = execute(stage)
            if not isinstance(report, dict):
                result["reason"] = "no report " + " ".join(sorted(set(re.findall(r"CS\d{4}", log))))
                return result
            result.update(exitCode=rc, scenario=report.get("scenario"), passed=report.get("passed"),
                          groups=report.get("groups"), failure=report.get("failure"))
            status = classify(rc, report, log, groups if groups is not None else result["groups"], expected)
            if key not in CASES and status == "survived":
                status = "passed"
            if status in ("passed", "survived"):
                checks = [line for line in log.splitlines() if line.startswith("PASS ")]
                if len(checks) == report["passed"]:
                    result["checksSHA256"] = digest("\n".join(checks).encode())
                else:
                    status = "inconclusive"
            if key == "probe":
                hits = re.findall(r"^PROBE (\d\d) (True|False)\s*$", log, re.M)
                result["outcomes"] = {k: sorted({v for i, v in hits if i == k}) for k in CASES}
                if not hits:
                    status = "inconclusive"
            result["status"] = status
    except (OSError, ValueError, subprocess.SubprocessError) as exc:
        result.update(status="inconclusive", reason=type(exc).__name__)
    finally:
        result["seconds"] = round(time.monotonic()-start, 2)
    return result


def run(output, baseline):
    if output.resolve().is_relative_to(ROOT):
        raise ValueError("choose a new output directory outside the checkout")
    head = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=ROOT, text=True).strip()
    revision = baseline or head
    if not re.fullmatch("[0-9a-f]{40}", revision):
        raise ValueError("supply a trusted full commit SHA")
    subprocess.run(["git", "merge-base", "--is-ancestor", revision, head], cwd=ROOT, check=True)
    subprocess.run(["git", "diff", "--exit-code", "--quiet", revision, head, "--", "src",
                    "global.json", "build.ps1", "assets", "catalog"], cwd=ROOT, check=True)
    output.mkdir()
    original = digest((ROOT / RULES).read_bytes())
    with tempfile.TemporaryDirectory() as tmp:
        snapshot = Path(tmp) / "source.zip"
        subprocess.run(["git", "archive", "--format=zip", "--output", snapshot, revision], cwd=ROOT, check=True)
        with zipfile.ZipFile(snapshot) as archive:
            if digest(archive.read(RULES)) != original:
                raise ValueError("working rule source differs from HEAD")
            data = dict(revision=revision, rulesSHA256=original, runnerSHA256=digest(Path(__file__).read_bytes()),
                        sdk=json.loads(archive.read("global.json"))["sdk"]["version"], results=[])
            groups = None
            for key in ("control", "probe", *CASES, "replay"):
                result = trial(archive, key, groups)
                verify_observations(result, data["results"][0] if data["results"] else result)
                data["results"].append(result)
                (output / "progress.json").write_text(json.dumps(data, indent=2), encoding="utf-8")
                print(key, result["status"], result.get("failure") or result.get("reason", ""), flush=True)
                if key == "control":
                    groups = result.get("groups")
                if key in ("control", "probe") and result["status"] != "passed":
                    break
    changes = [row for row in data["results"] if row["case"] in CASES]
    data["counts"] = {status: sum(row["status"] == status for row in changes)
                      for status in ("detected", "survived", "inconclusive")}
    data["counts"]["notRun"] = len(CASES) - len(changes)
    print(data["counts"])
    data["unchanged"] = digest((ROOT / RULES).read_bytes()) == original
    (output / "report.json").write_text(json.dumps(data, indent=2), encoding="utf-8")
    (output / "progress.json").unlink()
    return 2 if not data["unchanged"] or any(r["status"] == "inconclusive" for r in data["results"]) else 0


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("output", type=Path)
    parser.add_argument("--baseline", help="trusted ancestor commit with identical shipping inputs")
    args = parser.parse_args()
    sys.exit(run(args.output, args.baseline))
