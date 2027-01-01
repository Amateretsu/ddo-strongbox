# SPDX-License-Identifier: MPL-2.0
"""Local-only control tests. The scanner positive fixture never enters the real Git history."""
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import patch
from collections import Counter

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "security"))


class AnalysisTests(unittest.TestCase):
    def test_missing_analyzer(self):
        import analyze
        with tempfile.TemporaryDirectory() as d, patch.object(os, "environ", {"WINDIR": d}):
            work = Path(d)
            (work / "dist").mkdir()
            (work / "dist/build-info.json").write_text(json.dumps({
                "compiler": {"sdk": work.name}, "filesSHA256": {}, "frameworkSHA256": {}
            }))
            with self.assertRaisesRegex(ValueError, "SDK analyzer missing"):
                analyze.compile_targets(work, work, None, work, candidate=True)

    def test_moves_duplicates_and_reintroduction(self):
        import analyze
        a = analyze.identity("viewer", "CA3075", "src/File.cs", "  doc.LoadXml(input);")
        moved = analyze.identity("viewer", "CA3075", "src/File.cs", "doc.LoadXml(input);")
        self.assertEqual(Counter([moved]) - Counter([a]), {})
        self.assertEqual(Counter([moved, moved]) - Counter([a]), {a: 1})
        self.assertEqual(Counter([moved]) - Counter(), {a: 1})
        self.assertNotEqual(a, analyze.identity("converter", "CA3075", "src/File.cs", "doc.LoadXml(input);"))

    def test_broken_reports(self):
        import analyze
        with tempfile.TemporaryDirectory() as d:
            path = Path(d) / "absent.sarif"
            with self.assertRaises(FileNotFoundError):
                analyze.read_results(path)
            for text in ("{", '{"runs":[]}', '{"runs":[{"results":[{"ruleId":"AD0001"}]}]}',
                         '{"runs":[{"results":[{"ruleId":"CS8032"}]}]}'):
                path.write_text(text)
                with self.assertRaises(ValueError):
                    analyze.read_results(path)

    def test_exception_lifetime(self):
        import analyze
        item = dict(fingerprint="a"*64, owner="maintainer", reason="fixture", issue="#1", expires="2000-01-01")
        with self.assertRaises(ValueError):
            analyze.exceptions([item])
        with self.assertRaises(ValueError):
            analyze.exceptions([dict(item, expires="2099-01-01", owner="")])
        self.assertEqual(analyze.exceptions([dict(item, expires="2099-01-01")]), {item["fingerprint"]: 1})

    def test_revocation_and_expiry(self):
        import analyze
        key = "a"*64
        item = dict(fingerprint=key, owner="team", reason="fixture", issue="#1", expires="2000-01-01")
        found = Counter([key])
        self.assertEqual(analyze.blocking(found, found, [item], []), found)
        self.assertFalse(analyze.blocking(found, Counter(), [item], []))
        current = dict(item, expires="2099-01-01")
        self.assertEqual(analyze.blocking(Counter(), found, [], [current]), found)
        self.assertEqual(analyze.blocking(found, found, [item], [current]), found)
        self.assertFalse(analyze.blocking(Counter(), found, [current], [current]))


class SecretTests(unittest.TestCase):
    def test_corrupt_archive(self):
        import scan
        archive = self.repo / "bad.zip"
        archive.write_bytes(b"invalid")
        with patch.object(os, "environ", {"STRONGBOX_GITLEAKS_ARCHIVE": str(archive)}):
            with self.assertRaisesRegex(ValueError, "package digest"):
                scan.install(self.repo)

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
        (self.repo / ".git/shallow").write_text(self.base + "\n", newline="\n")
        self.scan(self.base, clean, 2)
