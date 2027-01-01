# SPDX-License-Identifier: MPL-2.0
"""Compile the two manifest targets with SDK analyzers in a disposable directory."""
import argparse
from collections import Counter
from datetime import datetime, timezone, date
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import sys
import tempfile
from urllib.parse import urlparse
from urllib.request import url2pathname
import zipfile

from scan import BOOTSTRAP, git

RULES = {"CA3075", "CA5369", "CA5359"}
TARGETS = ("viewer", "converter")
CONFIG = "security/rules.globalconfig"
EXCEPTIONS = "security/exceptions.json"

# Never run either control. Require positive evidence of each rule in both compilations.
CONTROL = """using System.Xml;
using System.Xml.Serialization;
class AnalyzerControl {
 void Parse(XmlDocument doc, string xml, XmlSerializer reader, System.IO.Stream data){
  doc.LoadXml(xml);
  reader.Deserialize(data);
  System.Net.ServicePointManager.ServerCertificateValidationCallback = (sender,cert,chain,errors)=>true;
 }
}"""
SAFE = """using System.Xml;
using System.Xml.Serialization;
class SafeControl {
 void Parse(XmlDocument doc, XmlSerializer reader, XmlReader input){
  doc.Load(input);
  reader.Deserialize(input);
 }
}"""


def identity(target, rule, source, line):
    context = "\n".join((target, rule, source, line.strip()))
    return hashlib.sha256(context.encode()).hexdigest()


def exceptions(entries):
    if not isinstance(entries, list):
        raise ValueError("expected an exception list")
    allowed = Counter()
    for item in entries:
        key = item["fingerprint"]
        if (not re.fullmatch("[a-f0-9]{64}", key) or key in allowed
                or not all(item[k].strip() for k in ("reason", "owner", "issue"))
                or date.fromisoformat(item["expires"]) <= datetime.now(timezone.utc).date()):
            raise ValueError("invalid or expired exception")
        allowed[key] = 1
    return allowed


def blocking(before, after, previous, current):
    allowed = exceptions(current)
    if previous is None:
        return after - allowed
    # A revoked or expired waiver must not become a permanent baseline finding.
    # A PR fixing the cause can still remove the expired entry.
    inherited = before - Counter(item["fingerprint"] for item in previous)
    approved = exceptions([item for item in previous if item in current])
    return after - (inherited + approved)


def read_results(path):
    run, = json.loads(path.read_text(encoding="utf-8-sig"))["runs"]
    results = run["results"]
    if not isinstance(results, list):
        raise ValueError("invalid SARIF")
    for finding in results:
        code = finding["ruleId"]
        if code.startswith(("AD", "CS")) and finding.get("level") != "note":
            raise ValueError("compiler or analyzer diagnostic " + code)
    return results


def compile_targets(root, work, config, sdk, *, candidate):
    info = json.loads((root / "dist/build-info.json").read_text(encoding="utf-8-sig"))
    if info["compiler"]["sdk"] != sdk.name:
        raise ValueError("SDK mismatch")
    for name, digest in info["filesSHA256"].items():
        if hashlib.sha256((root / name).read_bytes()).hexdigest().upper() != digest:
            raise ValueError("inputs changed since build")
    fx = Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework64/v4.0.30319"
    refs = ["/r:" + str(fx / name) for name in info["frameworkSHA256"]]
    analyzers = sdk / "Sdks/Microsoft.NET.Sdk/analyzers"
    files = [analyzers / ("Microsoft.CodeAnalysis." + kind + "NetAnalyzers.dll") for kind in ("", "CSharp.")]
    if not all(f.is_file() for f in files):
        raise ValueError("SDK analyzer missing")
    findings = Counter()
    for target in TARGETS:
        definition = info[target]
        report = work / (target + ".sarif")
        report.unlink(missing_ok=True)
        sources = definition["sources"]
        if not sources or not definition["flags"]:
            raise ValueError("empty target")
        args = ["dotnet", sdk / "Roslyn/bincore/csc.dll", *definition["flags"], *refs,
                "/out:" + str(work / (target + ".exe")), "/analyzerconfig:" + str(config),
                "/errorlog:" + str(report) + ",version=2.1", *["/analyzer:" + str(f) for f in files],
                *sources, work / "Control.cs", work / "Safe.cs"]
        subprocess.run(args, cwd=root, capture_output=True, check=True, timeout=180)
        controls = set()
        advisory = 0
        results = read_results(report)
        for result in results:
            code = result["ruleId"]
            if code not in RULES:
                advisory += 1
                continue
            loc = result["locations"][0]["physicalLocation"]
            path = Path(url2pathname(urlparse(loc["artifactLocation"]["uri"]).path))
            if path == work / "Control.cs":
                controls.add(code)
                continue
            if path == work / "Safe.cs":
                raise ValueError("corrected control failed")
            relative = path.relative_to(root).as_posix()
            line = loc["region"]["startLine"]
            context = path.read_text(encoding="utf-8-sig").splitlines()[line-1]
            key = identity(target, code, relative, context)
            findings[key] += 1
            print(f"{target} {code} {relative}:{line} {key}")
        if controls != RULES:
            raise ValueError("missing positive control")
        print(f"{'Candidate' if candidate else 'Base'} {target}: controls passed, {advisory} advisory diagnostics including controls")
    return findings


def analyze(base):
    root = Path.cwd()
    version = subprocess.check_output(["dotnet", "--version"], text=True).strip()
    hosts = subprocess.check_output(["dotnet", "--list-sdks"], text=True).splitlines()
    sdk = next(Path(h[len(version)+2:-1]) / version for h in hosts if h.startswith(version+" ["))
    meta = json.loads((root / "dist/build-info.json").read_text(encoding="utf-8-sig"))["environment"]
    if (root / ".git").exists() and meta["revision"] != git("rev-parse", "HEAD").decode().strip():
        raise ValueError("stale build")
    if base:
        if not re.fullmatch("[a-f0-9]{40}", base):
            raise ValueError("invalid base")
        git("merge-base", "--is-ancestor", base, "HEAD")
    with tempfile.TemporaryDirectory() as tmp:
        work = Path(tmp).resolve()
        (work / "Control.cs").write_text(CONTROL)
        (work / "Safe.cs").write_text(SAFE)
        config = work / "rules.globalconfig"
        def trusted(path):
            return git("show", f"{base}:{path}") if base and base != BOOTSTRAP else Path(path).read_bytes()
        config.write_bytes(trusted(CONFIG))
        current = json.loads(Path(EXCEPTIONS).read_bytes())
        previous = None
        if base:
            previous = [] if base == BOOTSTRAP else json.loads(trusted(EXCEPTIONS))
        digest = hashlib.sha256(config.read_bytes()).hexdigest()
        if base == BOOTSTRAP and digest != "9d14bc3c3a1cb3adb76c2158826cf9c17e0a366e92ba375dc1722708585dca58":
            raise ValueError("unexpected initial analyzer configuration")
        print(f"SDK {version} revision {meta['revision']} policy {digest} rules {sorted(RULES)} exception entries {len(current)}")
        before = Counter()
        if base:
            # Use the trusted base's build recipe and candidate SDK, not the candidate's source list.
            old = work / "base"
            archive = work / "base.zip"
            git("archive", "--format=zip", "--output="+str(archive), base)
            with zipfile.ZipFile(archive) as source:
                source.extractall(old)
            (old / "global.json").write_bytes(Path("global.json").read_bytes())
            # Launch Windows PowerShell with its own module search path, even from pwsh.
            environment = os.environ.copy()
            environment.pop("PSMODULEPATH", None)
            subprocess.run(["powershell.exe", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", "build.ps1"],
                           cwd=old, env=environment, check=True, capture_output=True, timeout=180)
            before = compile_targets(old, work, config, sdk, candidate=False)
        after = compile_targets(root, work, config, sdk, candidate=True)
        blocked = blocking(before, after, previous, current)
        print(f"Selected findings: base {sum(before.values())}, candidate {sum(after.values())}, blocking {sum(blocked.values())}")
        return int(bool(blocked))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--base", help="Trusted comparison commit, built locally on Windows")
    options = parser.parse_args()
    try:
        sys.exit(analyze(options.base))
    except Exception as error:
        if isinstance(error, subprocess.CalledProcessError):
            print(f"{Path(error.cmd[0]).name} exit {error.returncode}")
            # Report diagnostic IDs and build script offsets without disclosing source.
            details = (error.stdout or b"") + (error.stderr or b"")
            for marker in sorted(set(re.findall(rb"(?:CS\d{4}|build\.ps1:\d+|MSB\d{4}|NETSDK\d+)", details))):
                print(marker.decode())
        print(f"Analysis incomplete ({type(error).__name__}). Verify the SDK, reports, policy and exceptions.", file=sys.stderr)
        sys.exit(2)
