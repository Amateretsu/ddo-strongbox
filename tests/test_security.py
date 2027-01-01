# SPDX-License-Identifier: MPL-2.0
"""Local-only control tests. The scanner positive fixture never enters the real Git history."""
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "security"))


class SecretTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.repo = Path(tmp.name)
        self.git("init", "-q", "-b", "main")
        self.git("config", "user.name", "Test")
        self.git("config", "user.email", "test@example.invalid")
        policy = self.repo / "security/gitleaks.toml"
        policy.parent.mkdir()
        self.marker = "STRONGBOX" + "_OFFLINE_MARKER"
        policy.write_text((ROOT / "security/gitleaks.toml").read_text() +
                          '\n[[rules]]\nid="fixture"\nregex="STRONGBOX[_]OFFLINE_MARKER"\n')
        self.catalog = self.repo / "catalog/catalog.json"
        self.catalog.parent.mkdir()
        self.effect = "ConstructBane2"
        self.catalog.write_text(json.dumps({"Key": self.effect}, separators=(",", ":")))
        self.base = self.commit()

    def git(self, *args):
        return subprocess.check_output(["git", *args], cwd=self.repo, text=True).strip()

    def commit(self):
        self.git("add", ".")
        self.git("commit", "-qm", "fixture")
        return self.git("rev-parse", "HEAD")

    def scan(self, base, head, expected):
        result = subprocess.run([sys.executable, ROOT / "security/scan.py", "--base", base,
                                 "--head", head], cwd=self.repo, text=True, capture_output=True)
        self.assertNotIn(self.marker, result.stdout + result.stderr)
        self.assertEqual(result.returncode, expected, result.stdout + result.stderr)

    def test_history_tree_and_policy(self):
        self.git("checkout", "-qb", "release/v0.0.0-beta.1")
        self.catalog.write_text(json.dumps({"Key": self.effect, "Other": "clean"}, separators=(",", ":")))
        release = self.commit()
        self.scan(self.base, release, 0)
        self.git("checkout", "-qb", "feature")
        (self.repo / "security/gitleaks.toml").write_text("[extend]\nuseDefault = true\n")
        self.catalog.write_text(self.marker + " # gitleaks:allow")
        bad = self.commit()
        self.scan(self.base, bad, 1)
        self.scan(self.base, release, 1)  # simulated merge tree contains extra changes
        self.catalog.write_text("{}")
        clean = self.commit()
        self.scan(self.base, clean, 1)  # removed from tree but present in commit range
        self.scan("f" * 40, clean, 2)
