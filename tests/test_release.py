# SPDX-License-Identifier: MPL-2.0
"""Exercise the release path with local Git only. Never contact GitHub."""
import os
from pathlib import Path
import runpy
import shutil
import textwrap
import subprocess
import tempfile
import unittest
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[1]
release = runpy.run_path(str(ROOT / ".github/bump.py"))
git = release["git"]
VERSION = "src/Shared/Version.cs"
LOG = "CHANGELOG.md"
TAG = "v0.1.0-beta.29"
BRANCH = "release/" + TAG
REPO = "example/strongbox"


class ReleaseTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.addCleanup(os.chdir, Path.cwd())
        os.chdir(temp.name)
        env = patch.dict(os.environ, GIT_ALLOW_PROTOCOL="file", GIT_CONFIG_NOSYSTEM="1", GIT_CONFIG_COUNT="0",
                         GIT_CONFIG_GLOBAL=os.devnull, GITHUB_REPOSITORY=REPO)
        env.start()
        self.addCleanup(env.stop)
        git("init", "-q", "-b", "main", "work")
        os.chdir("work")
        git("config", "user.name", "Test")
        git("config", "user.email", "test@example.invalid")
        Path(VERSION).parent.mkdir(parents=True)
        Path(VERSION).write_text('Version="0.1.0-beta.28"\n[assembly: AssemblyFileVersion("0.1.0.28")]\n')
        Path(LOG).write_text("# Releases\n\n- Pending fix\n\n## 0.1.0-beta.28\n")
        git("add", ".")
        git("commit", "-qm", "Initial")
        git("commit", "--allow-empty", "-qm", "Feature")
        self.base = git("rev-parse", "HEAD")
        git("clone", "-q", "--bare", ".", "../protected.git")
        git("remote", "add", "origin", "../protected.git")
        hook = Path("../protected.git/hooks/pre-receive")
        hook.write_text('#!/bin/sh\nwhile read old new ref; do\n  if [ "$ref" = refs/heads/main ]; then exit 1; fi\ndone\n', newline="\n")
        hook.chmod(0o755)
        git("fetch", "-q", "origin")

    def propose(self):
        return release["prepare"](self.base, "4")

    def test_protected_main(self):
        self.assertNotIn(":refs/heads/main", (ROOT / ".github/bump.py").read_text())
        self.assertEqual(self.propose(), BRANCH)
        self.assertEqual(git("rev-parse", "origin/main"), self.base)
        self.assertEqual(git("tag"), "")
        self.assertEqual(set(git("diff", "--name-only", self.base, "origin/"+BRANCH).splitlines()),
                         {LOG, VERSION})
        self.assertIn('AssemblyFileVersion("0.1.0.29")', git("show", "origin/"+BRANCH+":"+VERSION))
        self.assertIn("## 0.1.0-beta.29", git("show", "origin/"+BRANCH+":"+LOG))

    def pull(self, sha, branch=BRANCH, repo=REPO):
        return dict(number=5, merged_at="today", merge_commit_sha=sha,
                    base=dict(ref="main", repo=dict(full_name=REPO)),
                    head=dict(ref=branch, repo=dict(full_name=repo)))

    def merge(self):
        self.propose()
        git("switch", "-q", "main")
        git("merge", "--no-ff", "-qm", "Merge release", "origin/"+BRANCH)
        return git("rev-parse", "HEAD")

    def test_new_proposal_and_retry(self):
        glob = release["plan"].__globals__
        feature = [self.pull(self.base, "feature")]
        url = {"html_url": "example/pull/5"}
        calls = unittest.mock.Mock(side_effect=[feature, [], url, feature, [url]])
        with patch.dict(glob, api=calls):
            self.assertIsNone(release["plan"](REPO, self.base))
            self.assertIsNone(release["plan"](REPO, self.base))
        self.assertEqual(calls.call_count, 5)
        self.assertIn("head="+BRANCH, calls.call_args_list[2].args)
        self.assertIn("base=main", calls.call_args_list[2].args)
        self.assertIsNone(release["prepare"](self.base+"^1", 3))

    def test_only_fresh_app_proposal_emits_merge_inputs(self):
        fn = release["plan"]
        output = Path("outputs")

        def simulated(path, *args):
            if "/commits/" in path:
                return [self.pull(self.base, "feature")]
            if "GET" in args:
                return []
            pr = self.pull(self.base)
            pr.update(html_url="example/pull/5", user={"login": "strongbox[bot]"})
            pr["head"]["sha"] = git("rev-parse", "origin/"+BRANCH)
            return pr

        with patch.dict(fn.__globals__, api=simulated), patch.dict(
                os.environ, GITHUB_OUTPUT=str(output), RELEASE_APP_SLUG="strongbox"):
            fn(REPO, self.base)
            head = git("rev-parse", "origin/"+BRANCH)
            self.assertEqual(output.read_text().splitlines(), ["proposal=5", "branch="+BRANCH, "head="+head])
            output.unlink()
            git("switch", "-q", "main")
            fn(REPO, self.base)
            self.assertFalse(output.exists())

    def test_reuse_pending_branch_and_skip_reserved_numbers(self):
        git("tag", TAG)
        git("tag", "v0.2.0-beta.99")
        git("tag", "v0.1.0-beta.bad")
        branch = self.propose()
        self.assertEqual(branch, "release/v0.1.0-beta.30")
        tip = git("rev-parse", "origin/"+branch)
        self.assertEqual(self.propose(), branch)
        self.assertEqual(git("rev-parse", "origin/"+branch), tip)
        self.assertEqual(git("rev-parse", "origin/main"), self.base)

    def test_release_merge_and_retry(self):
        sha = self.merge()
        with patch.dict(release["plan"].__globals__, api=lambda *a: [self.pull(sha)]):
            self.assertEqual(release["plan"](REPO, sha), (TAG, 5))
        self.assertEqual(git("tag"), "")
        release["tag_merge"](sha, TAG)
        first = git("rev-parse", TAG)
        release["tag_merge"](sha, TAG)
        self.assertEqual(git("cat-file", "-t", TAG), "tag")
        self.assertEqual(git("rev-parse", TAG), first)
        self.assertEqual(git("rev-parse", TAG+"^{commit}"), sha)
        self.assertEqual(git("ls-remote", "origin", "refs/tags/"+TAG).split()[0], first)
        self.assertEqual(git("rev-parse", "origin/main"), self.base)

    def test_reject_fork_wrong_name_and_ordinary_version_change(self):
        sha = self.merge()
        for pr in (self.pull(sha, repo="other/fork"), self.pull(sha, "release/v9"),
                   self.pull(sha, "feature")):
            with patch.dict(release["plan"].__globals__, api=lambda *a: [pr]):
                with self.assertRaises(ValueError):
                    release["plan"](REPO, sha)
        self.assertEqual(git("tag"), "")

    def test_unmatched_push_only_builds(self):
        other = self.pull(self.base)
        other["base"]["ref"] = "dev"
        unmerged = self.pull(self.base)
        unmerged["merged_at"] = None
        with patch("time.sleep"), patch.dict(release["plan"].__globals__,
                api=lambda *a: [self.pull("other"), other, unmerged]):
            self.assertIsNone(release["plan"](REPO, self.base))
        self.assertEqual(git("branch", "-r", "--list", "origin/release/*"), "")

    def test_conflicting_tag_never_moves(self):
        sha = self.merge()
        git("tag", TAG, self.base)
        with self.assertRaisesRegex(ValueError, "different commit"):
            release["tag_merge"](sha, TAG)
        self.assertEqual(git("rev-parse", TAG), self.base)
        self.assertEqual(git("ls-remote", "--tags", "origin"), "")

    def test_reject_unrelated_files_bad_heading_and_overflow(self):
        self.propose()
        with self.assertRaises(ValueError):
            release["updated_version"](self.base, "0.1.0", 65535)
        Path(LOG).write_text("# Releases\n\n## 0.1.0-beta.30\n")
        git("commit", "-qam", "Wrong heading")
        with self.assertRaisesRegex(ValueError, "heading"):
            release["validate"](self.base, "HEAD", BRANCH)
        Path("extra").touch()
        git("add", "extra")
        git("commit", "-qm", "Unexpected change")
        with self.assertRaisesRegex(ValueError, "only"):
            release["validate"](self.base, "HEAD", BRANCH)

    def test_manual_pr_link_when_actions_cannot_open_prs(self):
        denied = subprocess.CalledProcessError(1, "gh", stderr="gh: GitHub Actions is not permitted to create or approve pull requests (HTTP 403)")
        calls = unittest.mock.Mock(side_effect=[[], denied])
        with patch.dict(release["open_pr"].__globals__, api=calls), patch("builtins.print") as log:
            release["open_pr"](REPO, BRANCH)
            self.assertIn("compare/main..."+BRANCH, str(log.call_args))
        self.assertEqual(git("tag"), "")

    def test_other_api_failures_surface(self):
        failed = subprocess.CalledProcessError(1, "gh", stderr="HTTP 500")
        with patch.dict(release["open_pr"].__globals__, api=unittest.mock.Mock(side_effect=[[], failed])):
            with self.assertRaises(subprocess.CalledProcessError):
                release["open_pr"](REPO, BRANCH)

    def test_release_review_before_merge(self):
        sha = self.merge()
        check = release["check_pr"]
        self.assertEqual(check(REPO, sha, self.pull(sha)["head"]), TAG)
        with self.assertRaises(ValueError):
            check(REPO, sha, self.pull(sha, "feature")["head"])
        self.assertIsNone(check(REPO, self.base, self.pull(self.base, "feature")["head"]))



class AutomaticReleaseTests(unittest.TestCase):
    def setUp(self):
        self.sha, self.base = "a"*40, "b"*40
        self.pr = dict(state="open", number=9, draft=False, changed_files=2, commits=1,
                       user=dict(login="strongbox[bot]"), mergeable_state="clean",
                       base=dict(sha=self.base, ref="main", repo=dict(full_name=REPO)),
                       head=dict(sha=self.sha, ref=BRANCH, repo=dict(full_name=REPO)))
        self.run = dict(id=123, head_sha=self.sha, head_branch=BRANCH, event="pull_request",
                        head_repository=dict(full_name=REPO), conclusion="success")
        self.jobs = [dict(name=n, conclusion="success") for n in ("build", "release-tests")]
        self.merges = []

    def fake(self, path, *args):
        if path.endswith("/pulls/9"):
            return self.pr
        if "/workflows/build.yml/runs?" in path:
            return {"workflow_runs": [self.run]}
        if path.endswith("/123/jobs"):
            return {"jobs": self.jobs}
        if path.endswith("/pulls/9/merge"):
            self.merges.append(args)
            return {"merged": True}
        self.fail(path)

    def attempt(self):
        fn = release["merge_proposal"]
        with patch.dict(fn.__globals__, api=self.fake), patch("time.sleep"), patch("builtins.print"):
            fn(REPO, self.base, "9", BRANCH, self.sha, "strongbox")

    def test_success_merges_only_verified_sha(self):
        self.attempt()
        self.assertEqual(self.merges, [("--method", "PUT", "-f", "sha="+self.sha,
                                        "-f", "merge_method=squash")])

    def test_refuse_untrusted_or_changed_proposals(self):
        for target, key, value in [
                (self.pr["head"], "ref", "feature/dev"), (self.pr["head"], "sha", "c"*40),
                (self.pr["head"]["repo"], "full_name", "other/fork"),
                (self.pr["base"], "sha", "d"*40), (self.pr["base"], "ref", "dev"),
                (self.pr["user"], "login", "other[bot]"), (self.pr, "draft", True),
                (self.pr, "commits", 2), (self.pr, "changed_files", 3),
                (self.pr, "mergeable_state", "blocked"), (self.pr, "state", "closed")]:
            with self.subTest(key=key), patch.dict(target, {key:value}):
                self.attempt()
                self.assertFalse(self.merges)

    def test_missing_failed_skipped_or_duplicate_checks_never_merge(self):
        for state in ("failure", "skipped", "cancelled", None):
            for job in self.jobs:
                with patch.dict(job, conclusion=state):
                    self.attempt()
        self.jobs.pop()
        self.attempt()
        self.jobs.append(self.jobs[0])
        self.attempt()
        self.assertFalse(self.merges)

    def test_wrong_run_never_merges(self):
        for key, value in [("head_sha", "f"*40), ("head_branch", "dev"),
                           ("event", "push"), ("conclusion", "failure"),
                           ("head_repository", {"full_name": "other/fork"})]:
            with patch.dict(self.run, {key:value}):
                self.attempt()
        self.assertFalse(self.merges)

    def test_no_automation_without_new_app_proposal(self):
        fn = release["candidate"]
        self.assertIsNone(fn(None, BRANCH, self.sha, "strongbox"))
        self.assertIsNone(fn(self.pr, BRANCH, self.sha, ""))
        self.assertIsNone(fn(self.pr, BRANCH, self.base, "strongbox"))
        self.assertIsNone(fn(self.pr, "feature/dev", self.sha, "strongbox"))
        self.assertEqual(fn(self.pr, BRANCH, self.sha, "strongbox"), 9)


class PackageTests(unittest.TestCase):
    def test_manifest_cannot_redirect_or_hide_a_changed_binary(self):
        from verify_package import check_binary
        with tempfile.TemporaryDirectory() as folder:
            exe = Path(folder, "viewer.exe")
            exe.write_bytes(b"abc")
            digest = "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad"
            manifest = exe.with_suffix(".exe.sha256")
            manifest.write_text(digest + "  viewer.exe\n")
            check_binary(exe, digest)
            with self.assertRaises(ValueError):
                check_binary(exe, "0"*64)
            for name in ("converter.exe", "viewer.exe\nextra", "viewer.exe"):
                manifest.write_text(digest + "  " + name)
                if name == exe.name:
                    exe.write_bytes(b"changed")
                with self.assertRaises(ValueError):
                    check_binary(exe, digest)


class ReportTests(unittest.TestCase):
    def test_reject_untrusted_reports_before_reading_assets(self):
        import json
        from verify_package import verify
        sha = "a"*40
        with tempfile.TemporaryDirectory() as folder, patch(
                "verify_package.subprocess.check_output", return_value=sha):
            path = Path(folder)
            info = dict(environment=dict(revision=sha, dirty=False),
                        verified=dict(tests=True, reproducible=True))
            tests = dict(revision=sha, dirty=False, passed=1, groups={"a": 1},
                         exitCode=0, failure=None)
            for record, change in [(info["environment"], dict(dirty=True)),
                                   (tests, dict(revision="f"*40)), (tests, dict(passed=2)),
                                   (info["verified"], dict(reproducible=False))]:
                with self.subTest(change=change), patch.dict(record, change):
                    (path / "build-info.json").write_text(json.dumps(info))
                    (path / "regression-results.json").write_text(json.dumps(tests))
                    with self.assertRaisesRegex(ValueError, "clean reports|successful tests"):
                        verify(path, path, sha)


class PublishTests(unittest.TestCase):
    def test_failed_build_blocks_even_an_existing_tag(self):
        workflow = (ROOT / ".github/workflows/build.yml").read_text()
        job = workflow.split("  release:\n", 1)[1].split("    runs-on:", 1)[0]
        self.assertIn("needs: [version, build]", job)
        condition = " ".join(job.split("if: >-", 1)[1].split())
        self.assertEqual(condition, "${{ !cancelled() && needs.build.result == 'success' && "
                         "(needs.version.outputs.tag != '' || "
                         "(github.event_name == 'push' && startsWith(github.ref, 'refs/tags/v'))) }}")

    def test_publication_failure_after_tag_is_visible(self):
        failed = self.publish("5", create_error=True)
        self.assertNotEqual(failed.returncode, 0)
        self.assertIn("python .github/bump.py tag", failed.stdout)
        self.assertEqual(failed.stdout.count("gh release create"), 1)
        retry = self.publish("5", existing=True)
        self.assertEqual(retry.returncode, 0)
        self.assertNotIn("gh release create", retry.stdout)

    def publish(self, pr=None, fail=False, existing=False, create_error=False):
        # Run the workflow's Bash with stubbed external commands and no credentials.
        workflow = (ROOT / ".github/workflows/build.yml").read_text(encoding="utf-8")
        script = textwrap.dedent(workflow.split("  release:\n", 1)[1].split("run: |\n", 1)[1])
        stubs = """
sha256sum() { echo checksums; return "$FAIL"; }
python3() { echo "python $*"; }
gh() {
  if [[ "$2" == view ]]; then return "$MISSING"; fi
  echo "gh $*"
  return "$CREATE_ERROR"
}
"""
        bash = "bash"
        if os.name == "nt":
            bash = str(Path(shutil.which("git")).parents[1] / "bin" / "bash.exe")
        env = {k: os.environ[k] for k in ("PATH", "SYSTEMROOT", "TEMP", "TMP") if k in os.environ}
        env.update(CREATE_ERROR=str(int(create_error)), TAG=TAG, GITHUB_REPOSITORY=REPO,
                   FAIL=str(int(fail)), MISSING=str(int(not existing)))
        if pr:
            env["PR_NUMBER"] = pr
        with tempfile.TemporaryDirectory() as temp:
            Path(temp, "source").mkdir()
            return subprocess.run([bash, "--noprofile", "--norc", "-s"], input=stubs+script,
                                  text=True, cwd=temp, env=env, capture_output=True)

    def test_manual_tag_without_pr_stays_draft(self):
        result = self.publish()
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertIn("--draft", result.stdout)
        self.assertNotIn("python", result.stdout)

    def test_bad_checksums_stop_before_tagging(self):
        result = self.publish("5", fail=True)
        self.assertNotEqual(result.returncode, 0)
        self.assertEqual(result.stdout.strip(), "checksums")

    def test_verified_merge_and_existing_release(self):
        result = self.publish("5")
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertIn("checksums\npython .github/bump.py tag\ngh release create", result.stdout)
        self.assertIn("--verify-tag --prerelease", result.stdout)
        self.assertNotIn("--draft", result.stdout)
        retry = self.publish("5", existing=True)
        self.assertEqual(retry.returncode, 0, retry.stderr)
        self.assertNotIn("gh release create", retry.stdout)


if __name__ == "__main__":
    unittest.main()
