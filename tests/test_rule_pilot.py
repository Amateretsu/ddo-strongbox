# SPDX-License-Identifier: MPL-2.0
import subprocess
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

import rule_pilot as pilot


class PilotTests(unittest.TestCase):
    def test_single_edit(self):
        self.assertEqual(pilot.edit("left middle right", "middle", "new"), "left new right")
        for text in ("absent", "x and x"):
            with self.assertRaises(ValueError):
                pilot.edit(text, "x", "y")

    def test_outcomes(self):
        clean = dict(exitCode=0, failure=None, scenario="Rules", groups={"Rules": 2}, passed=2)
        caught = dict(exitCode=1, failure="Boundary", scenario="Rules", groups={"Rules": 1}, passed=1)
        trace = "FAIL Rules: System.Exception: Boundary\n   at View.Check(Boolean ok, String message)\n"
        self.assertEqual(pilot.classify(0, clean, "", clean["groups"], "Boundary"), "survived")
        self.assertEqual(pilot.classify(1, caught, trace, clean["groups"], "Boundary"), "detected")
        for rc, report, log in ((0, dict(clean, exitCode=False), ""), (0, caught, trace), (1, clean, ""), (1, None, "error CS1002"),
                                (1, caught, "crash"), (1, caught, trace.replace("Boundary", "Other")),
                                (0, dict(clean, passed=3), ""), (0, dict(clean, groups={"Other": 2}), ""),
                                (1, dict(caught, failure="Other"), trace.replace("Boundary", "Other"))):
            self.assertEqual(pilot.classify(rc, report, log, clean["groups"], "Boundary"), "inconclusive")

    def test_probes_and_unique_mutations(self):
        text = (pilot.ROOT / pilot.RULES).read_text(encoding="utf-8")
        measured = pilot.instrument(text)
        for key, (old, new, _) in pilot.CASES.items():
            self.assertEqual(measured.count(f'Probe.Hit("{key}",'), 1)
            self.assertNotIn("Probe.Hit", pilot.edit(text, old, new))

    def test_changed_passing_observations(self):
        control = {"status": "passed", "checksSHA256": "a"}
        for digest in ("b", None):
            row = dict(status="passed", checksSHA256=digest)
            pilot.verify_observations(row, control)
            self.assertEqual(row["status"], "inconclusive")

    def test_stale_report(self):
        with tempfile.TemporaryDirectory() as tmp:
            stage = Path(tmp)
            (stage / "dist").mkdir()
            (stage / "dist/regression-results.json").write_text("{}")
            with self.assertRaises(ValueError):
                pilot.execute(stage)

    def test_timeout(self):
        with tempfile.TemporaryDirectory() as tmp, patch.object(subprocess, "Popen") as start:
            child = start.return_value
            child.communicate.side_effect = subprocess.TimeoutExpired("build", 120)
            with patch.object(subprocess, "run") as stop, self.assertRaises(subprocess.TimeoutExpired):
                pilot.execute(Path(tmp))
            stop.assert_called_once()
