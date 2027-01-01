# SPDX-License-Identifier: MPL-2.0
"""Scan committed history and the checked-out index. Never forward scanner output."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import sys
import tarfile
import tempfile
import urllib.request
import zipfile

VERSION = "8.30.1"
PACKAGES = {
    "win32": ("windows_x64.zip", "d29144deff3a68aa93ced33dddf84b7fdc26070add4aa0f4513094c8332afc4e"),
    "linux": ("linux_x64.tar.gz", "551f6fc83ea457d62a0d98237cbad105af8d557003051f41f3e7ca7b3f2470eb"),
}
POLICY = "security/gitleaks.toml"
# First adoption only. All later PRs must load policy from the actual base.
BOOTSTRAP = "25f8174e41538284328ac3048b9e4a47162614c5"


def install(directory):
    suffix, expected = PACKAGES[sys.platform]
    name = f"gitleaks_{VERSION}_{suffix}"
    package = Path(os.environ.get("STRONGBOX_GITLEAKS_ARCHIVE", directory / name))
    if "STRONGBOX_GITLEAKS_ARCHIVE" not in os.environ:
        urllib.request.urlretrieve(f"https://github.com/gitleaks/gitleaks/releases/download/v{VERSION}/{name}", package)
    if hashlib.sha256(package.read_bytes()).hexdigest() != expected:
        raise ValueError("package digest")
    binary = directory / ("gitleaks.exe" if sys.platform == "win32" else "gitleaks")
    if sys.platform == "win32":
        with zipfile.ZipFile(package) as archive:
            binary.write_bytes(archive.read(binary.name))
    else:
        with tarfile.open(package) as archive:
            binary.write_bytes(archive.extractfile(binary.name).read())
        binary.chmod(0o700)
    return binary


def git(*args):
    return subprocess.run(["git", *args], check=True, capture_output=True).stdout


def scan(binary, policy, ignore, mode, *args, cwd=None):
    # Keep reports in memory. Never expose matching lines, arbitrary paths or tool stderr.
    p = subprocess.run([binary, mode, "--config", policy, "--gitleaks-ignore-path", ignore,
                        "--ignore-gitleaks-allow", "--redact=100", "--no-banner", "--no-color",
                        "--report-path=-", "--report-format=json", "--exit-code=42", *args],
                       capture_output=True, timeout=240, cwd=cwd)
    if p.returncode not in (0, 42):
        raise RuntimeError("scanner execution")
    results = json.loads(p.stdout)
    if not isinstance(results, list) or bool(results) != (p.returncode == 42):
        raise ValueError("incomplete report")
    print(f"{mode} findings: {len(results)}")
    return len(results)


def check(base, head):
    if git("rev-parse", "--is-shallow-repository").strip() != b"false":
        raise ValueError("full history required")
    revision = git("rev-parse", "HEAD").decode().strip()
    git("diff", "--cached", "--quiet", "HEAD")
    for sha in (base, head):
        if not re.fullmatch("[0-9a-f]{40}", sha) or git("rev-parse", "--verify", sha+"^{commit}").decode().strip() != sha:
            raise ValueError("missing endpoint")
        git("merge-base", "--is-ancestor", sha, revision)
    with tempfile.TemporaryDirectory() as tmp:
        directory = Path(tmp)
        policy = directory / "policy.toml"
        if base == BOOTSTRAP:
            initial = Path(POLICY).read_bytes()
            if hashlib.sha256(initial).hexdigest() != "cb204121c40edf8131300276f45e6d2ea02f82bec3a524b0618f92f33f6e4cd8":
                raise ValueError("unexpected bootstrap policy")
            policy.write_bytes(initial)
        else:
            policy.write_bytes(git("show", f"{base}:{POLICY}"))
        ignore = directory / ".gitleaksignore"
        ignore.touch()
        binary = install(directory)
        print(f"Gitleaks {VERSION} revision {revision} policy SHA256 {hashlib.sha256(policy.read_bytes()).hexdigest()}")
        tree = directory / "tracked"
        tree.mkdir()
        git("checkout-index", "--all", "--prefix=" + tree.as_posix() + "/")
        count = scan(binary, policy, ignore, "dir", ".", cwd=tree)
        if base != head:
            count += scan(binary, policy, ignore, "git", "--log-opts=" + base + ".." + head, ".")
        return int(count > 0)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--base")
    parser.add_argument("--head")
    options = parser.parse_args()
    try:
        if options.base is None and options.head is None:
            # Standalone check, new branches, tags and dispatches scan the complete tracked tree.
            options.base = options.head = git("rev-parse", "HEAD").decode().strip()
        sys.exit(check(options.base, options.head))
    except Exception as error:
        print(f"Secret scan incomplete ({type(error).__name__}). Check history, policy and verified package.", file=sys.stderr)
        sys.exit(2)
