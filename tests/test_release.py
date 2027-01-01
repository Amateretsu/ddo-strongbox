# SPDX-License-Identifier: MPL-2.0
"""Exercise the release path with local Git only. Never contact GitHub."""
import os
from pathlib import Path
import runpy
import subprocess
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


class PublishTests(unittest.TestCase):
    def publish(self, pr=None, fail=False, existing=False):
        # Run the workflow's Bash with stubbed external commands and no credentials.
        workflow = (ROOT / ".github/workflows/build.yml").read_text(encoding="utf-8")
        script = textwrap.dedent(workflow.split("  release:\n", 1)[1].split("run: |\n", 1)[1])
        stubs = """
sha256sum() { echo checksums; return "$FAIL"; }
python3() { echo "python $*"; }
gh() {
  if [[ "$2" == view ]]; then return "$MISSING"; fi
  echo "gh $*"
}
"""
        bash = "bash"
        if os.name == "nt":
            bash = str(Path(shutil.which("git")).parents[1] / "bin" / "bash.exe")
        env = {k: os.environ[k] for k in ("PATH", "SYSTEMROOT", "TEMP", "TMP") if k in os.environ}
        env.update(TAG=TAG, GITHUB_REPOSITORY=REPO, FAIL=str(int(fail)), MISSING=str(int(not existing)))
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
