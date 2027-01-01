# SPDX-License-Identifier: MPL-2.0
import math
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch

import performance as perf


def fixture():
    return [dict(rows=size, operation=op, ms=[10]*n, bytes=[1024]*n,
                 **(dict(ui_ms=[3]*n, heap_bytes=10000) if op == "refresh" else {}))
            for size in (500, 2500, 10000)
            for op, n in (("refresh", 3), ("name", 7), ("typing", 7), ("advanced", 7), ("rank", 7))]


class Reports(unittest.TestCase):
    def test_provenance_rejects_outdated_inputs(self):
        info = {"environment": {"revision": "a"*40, "dirty": False},
                "verified": {"benchmark": True}, "filesSHA256": {"file": "0"*64}}
        with tempfile.TemporaryDirectory() as d, patch.object(perf, "read", return_value=info), \
                patch.object(perf.subprocess, "check_output", return_value="a"*40):
            root = Path(d)
            (root / "file").write_text("changed")
            with self.assertRaisesRegex(ValueError, "stale build input"):
                perf.describe(root)
            info["environment"]["dirty"] = True
            with self.assertRaisesRegex(ValueError, "clean HEAD"):
                perf.describe(root)

    def test_session_contract(self):
        def session():
            builds = {side: dict(revision=side.lower()*40, harness="c"*64, sdk="10",
                                 compiler="d"*64, framework={"System.dll": "e"*64},
                                 binary=side*64, windows="10", architecture="AMD64") for side in "AB"}
            runs = [dict(side=side, binary=builds[side]["binary"], schema=1,
                         started=f"2027-01-01T10:00:0{i}Z", samples=fixture())
                    for i, side in enumerate("ABBAABBAAB")]
            return dict(builds=builds, desktop=dict(cpu="fixture", memoryBytes=123, dpi=96, resolution="1080p",
                                                    power="AC", session="console", windows="10"), runs=runs)

        self.assertEqual(len(perf.compare(session(), {})), 36)
        for change in (lambda s: s["builds"]["B"].update(harness="f"*64),
                       lambda s: s["runs"].pop(),
                       lambda s: s["desktop"].pop("dpi"),
                       lambda s: s["runs"][1].update(started=s["runs"][0]["started"]),
                       lambda s: s["runs"][0].update(binary="e"*64),
                       lambda s: s["runs"][0].update(schema=2)):
            data = session()
            change(data)
            with self.assertRaises(ValueError):
                perf.compare(data, {})
        with self.assertRaises(ValueError):
            perf.compare(session(), {"typo": [1, 2]})

    def test_matrix(self):
        data = fixture()
        self.assertEqual(len(perf.metrics(data)), 36)
        for broken in (data[:-1], data+[data[0]], data[:-1]+[data[0]]):
            with self.assertRaises(ValueError):
                perf.metrics(broken)

    def test_invalid(self):
        for key, value in (("ms", [1]), ("ms", [-1]*3), ("ms", [math.nan]*3),
                           ("ui_ms", [math.inf]*3), ("bytes", [True]*3),
                           ("heap_bytes", -1), ("seconds", [1]*3), ("rows", 123)):
            data = fixture()
            data[0][key] = value
            with self.assertRaises(ValueError):
                perf.metrics(data)

    def test_paired_budget(self):
        self.assertIsNone(perf.percent(0, 1))
        self.assertEqual(perf.percent(10, 12), 20)
        self.assertEqual(perf.evaluate([10]*5, [12]*5, 1, 20), "within")
        self.assertEqual(perf.evaluate([10]*5, [10]*4+[100], 2, 0), "inconclusive")
        self.assertEqual(perf.evaluate([10]*5, [13]*4+[10], 2, 0), "suspect")
        self.assertEqual(perf.evaluate([10]*5, [13]*3+[10]*2, 2, 0), "inconclusive")
        self.assertEqual(perf.evaluate([10]*5, [10]*5, 2, 0), "within")
        self.assertEqual(perf.evaluate([0]*5, [1]*5, 1, 20), "within")
        with self.assertRaises(ValueError):
            perf.evaluate([10]*5, [10]*5, -1, 0)
        with self.assertRaises(ValueError):
            perf.evaluate([1], [2], 0, 0)
