# SPDX-License-Identifier: MPL-2.0
'''Verify extracted Windows assets against a trusted commit and separate CI reports.'''
import argparse
import hashlib
import io
import json
from pathlib import Path
import subprocess
import zipfile


def check_binary(exe, expected):
    digest = hashlib.sha256(exe.read_bytes()).hexdigest()
    manifest = exe.with_suffix(".exe.sha256").read_text(encoding="ascii").splitlines()
    if digest != expected.lower() or manifest != [f"{digest}  {exe.name}"]:
        raise ValueError(f"Binary, build report or checksum mismatch for {exe.name}")


def verify(folder, reports, revision):
    sha = subprocess.check_output(["git", "rev-parse", "--verify", "--end-of-options",
                                   revision + "^{commit}"], text=True).strip()
    info = json.loads((reports / "build-info.json").read_bytes())
    tests = json.loads((reports / "regression-results.json").read_bytes())
    for record in (info["environment"], tests):
        if record["revision"] != sha or record["dirty"] is not False:
            raise ValueError("Expected clean reports from the requested revision")
    if (info["verified"]["tests"] is not True or info["verified"]["reproducible"] is not True
            or tests["exitCode"] != 0 or tests["failure"] is not None
            or tests["passed"] <= 0 or tests["passed"] != sum(tests["groups"].values())):
        raise ValueError("Missing successful tests or reproducibility evidence")
    for target, name in (("viewer", "DDO-Strongbox.exe"),
                         ("converter", "DDO-Strongbox-Catalog-Converter.exe")):
        check_binary(folder / name, info[target]["sha256"])
    archive = subprocess.check_output(["git", "archive", "--format=zip", sha])
    with zipfile.ZipFile(io.BytesIO(archive)) as expected, zipfile.ZipFile(
            folder / "DDO-Strongbox-source.zip") as actual:
        if actual.comment != sha.encode() or sorted(actual.namelist()) != sorted(expected.namelist()):
            raise ValueError("Source revision or file list mismatch")
        for name in expected.namelist():
            if expected.read(name) != actual.read(name):
                raise ValueError(f"Source mismatch for {name}")
        for name in ("LICENSE", "NOTICE.md", "BRANDING.md", "THIRD-PARTY-NOTICES.md"):
            if (folder / name).read_bytes() != expected.read(name):
                raise ValueError(f"Distribution file mismatch for {name}")
    print(f"PASS {sha} both binaries, manifests, source and notices, {tests['passed']} checks")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", type=Path)
    parser.add_argument("reports", type=Path)
    parser.add_argument("revision")
    args = parser.parse_args()
    verify(args.folder, args.reports, args.revision)
