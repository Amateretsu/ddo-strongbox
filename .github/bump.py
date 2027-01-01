# SPDX-License-Identifier: MPL-2.0
"""Propose a beta on a review branch. Tag only a tested release PR merge."""
import json
import os
from pathlib import Path
import re
import subprocess
import sys
import time

VERSION = "src/Shared/Version.cs"
LOG = "CHANGELOG.md"
RELEASE = "release/"


def git(*args):
    return subprocess.check_output(["git", *args], encoding="utf-8").strip()


def api(path, *args):
    return json.loads(subprocess.check_output(["gh", "api", path, *args], encoding="utf-8",
                                              stderr=subprocess.PIPE))


def merged_pr(repo, sha):
    for delay in (0, 3, 6):
        time.sleep(delay)
        pulls = api(f"repos/{repo}/commits/{sha}/pulls")
        matches = [p for p in pulls if p["merged_at"] and p["merge_commit_sha"] == sha
                   and p["base"]["ref"] == "main" and p["base"]["repo"]["full_name"] == repo]
        if len(matches) > 1:
            raise ValueError("Ambiguous merged PR")
        if matches:
            return matches[0]
    return None


def version_at(ref):
    source = git("show", f"{ref}:{VERSION}")
    match = re.search(r'Version="(\d+\.\d+\.\d+)-beta\.(\d+)"', source)
    if not match or f'AssemblyFileVersion("{match[1]}.{match[2]}")' not in source:
        raise ValueError("Expected matching beta and Windows file versions")
    return match[1], int(match[2])


def updated_version(parent, series, number):
    base, previous = version_at(parent)
    if base != series or not previous < number <= 65534:
        raise ValueError("Check beta series and Windows file version range")
    source = git("show", f"{parent}:{VERSION}")
    for prefix in (series + ".", series + "-beta."):
        old = f'"{prefix}{previous}"'
        if source.count(old) != 1:
            raise ValueError(f"Expected one occurrence of {old}")
        source = source.replace(old, f'"{prefix}{number}"')
    return source


def validate(parent, commit, branch):
    series, number = version_at(commit)
    tag = f"v{series}-beta.{number}"
    if branch != RELEASE + tag:
        raise ValueError("Release branch must match the merged version")
    files = git("diff", "--name-only", parent, commit).splitlines()
    if set(files) != {VERSION, LOG}:
        raise ValueError("Release PR must change only Version.cs and CHANGELOG.md")
    if git("show", f"{commit}:{VERSION}") != updated_version(parent, series, number):
        raise ValueError("Unexpected version changes")
    log = git("show", f"{commit}:{LOG}").splitlines()
    heading = "## " + tag[1:]
    if log[2:3] != [heading] or log.count(heading) != 1:
        raise ValueError("Missing or duplicate release heading")
    return tag


def bot():
    git("config", "user.name", "github-actions[bot]")
    git("config", "user.email", "41898282+github-actions[bot]@users.noreply.github.com")


def prepare(merge, pr):
    # Older runs cannot propose another beta after main has moved on.
    git("fetch", "-q", "--tags", "origin")
    if git("rev-parse", "origin/main") != merge:
        print("Skipping superseded main commit.")
        return None
    series, current = version_at(merge)
    prefix = f"v{series}-beta."
    suffixes = [t[len(prefix):] for t in git("tag", "--list", prefix + "*").splitlines()]
    number = max([current] + [int(s) for s in suffixes if s.isdecimal()]) + 1
    tag = prefix + str(number)
    branch = RELEASE + tag
    remote = "refs/remotes/origin/" + branch
    if git("branch", "-r", "--list", "origin/" + branch):
        # Reuse an outstanding proposal without overwriting review edits.
        validate(git("merge-base", merge, remote), remote, branch)
        return branch

    source = updated_version(merge, series, number)
    git("switch", "-q", "--detach", merge)
    Path(VERSION).write_text(source + "\n", encoding="utf-8", newline="\n")
    title, rest = Path(LOG).read_text(encoding="utf-8").split("\n", 1)
    entry = f"## {tag[1:]}\n\n- Merged pull request #{pr}."
    Path(LOG).write_text(f"{title}\n\n{entry}\n{rest}", encoding="utf-8", newline="\n")
    git("add", "--", VERSION, LOG)
    git("commit", "-qm", f"Prepare {tag} after PR #{pr}")
    validate(merge, "HEAD", branch)
    git("push", "-q", "origin", "HEAD:refs/heads/" + branch)
    return branch


def open_pr(repo, branch):
    path = f"repos/{repo}/pulls"
    existing = api(path, "--method", "GET", "-f", "state=open", "-f", "base=main",
                   "-f", f"head={repo.split('/')[0]}:{branch}")
    if existing:
        print("Pending release PR:", existing[0]["html_url"])
        return
    url = f"https://github.com/{repo}/compare/main...{branch}?expand=1"
    body = ("Review the version and changelog. Approve the workflow run if prompted. "
            "Merging this PR publishes a prerelease after the Windows checks pass.")
    try:
        result = api(path, "-f", "base=main", "-f", "head=" + branch,
                     "-f", "title=Release " + branch[len(RELEASE):], "-f", "body=" + body)
    except subprocess.CalledProcessError as error:
        if "not permitted to create or approve pull requests" not in (error.stderr or ""):
            raise
        print(f"::warning::Actions cannot open PRs. Open the release PR manually at {url}")
        return
    print("Created release PR:", result["html_url"])
    return result


def candidate(pr, branch, generated, app):
    # Only the freshly generated commit is eligible. Never adopt an open PR.
    if (not app or not pr or not re.fullmatch(r"release/v\d+\.\d+\.\d+-beta\.\d+", branch)
            or pr["user"]["login"] != app + "[bot]" or pr["head"]["ref"] != branch
            or pr["head"]["sha"] != generated):
        return None
    return pr["number"]


def merge_proposal(repo, base, number, branch, sha, app):
    """Run only from the trusted main workflow. Never check out a proposed head."""
    path = f"repos/{repo}"
    pull = f"{path}/pulls/{number}"
    runs = f"{path}/actions/workflows/build.yml/runs?event=pull_request&head_sha={sha}"
    for attempt in range(60):
        if attempt:
            time.sleep(10)
        results = api(runs)["workflow_runs"]
        if not results:
            continue
        run = results[0]
        if (run["event"] != "pull_request" or run["head_sha"] != sha or run["head_branch"] != branch
                or (run.get("head_repository") or {}).get("full_name") != repo):
            break
        if run["conclusion"] is None:
            continue
        if run["conclusion"] != "success":
            break
        jobs = api(f"{path}/actions/runs/{run['id']}/jobs")["jobs"]
        required = ("build", "release-tests")
        if any([j["conclusion"] for j in jobs if j["name"] == name] != ["success"] for name in required):
            break

        pr = api(pull)
        if (str(candidate(pr, branch, sha, app)) != number or pr["state"] != "open" or pr["draft"]
                or pr["base"]["ref"] != "main" or pr["base"]["sha"] != base
                or any((pr[side]["repo"] or {}).get("full_name") != repo for side in ("head", "base"))
                or pr["commits"] != 1 or pr["changed_files"] != 2):
            break
        if pr["mergeable_state"] == "unknown":
            continue
        if pr["mergeable_state"] != "clean":
            break
        # GitHub enforces the ruleset and rejects a concurrent head change.
        result = api(pull + "/merge", "--method", "PUT", "-f", "sha="+sha, "-f", "merge_method=squash")
        if not result["merged"]:
            raise RuntimeError("Release PR was not merged")
        print("Merged verified release PR #" + number)
        return
    print("::warning::Release PR left for manual review. Check its head, base and required jobs.")


def check_pr(repo, sha, head):
    branch = head["ref"]
    if branch.startswith(RELEASE):
        if (head.get("repo") or {}).get("full_name") != repo:
            raise ValueError("Release PR must originate in this repository")
        return validate(sha + "^1", sha, branch)
    if version_at(sha + "^1") != version_at(sha):
        raise ValueError("Version changes require a dedicated release PR")
    return None


def plan(repo, sha):
    pr = merged_pr(repo, sha)
    if not pr:
        print("No matching merged PR. Building only.")
        return None
    tag = check_pr(repo, sha, pr["head"])
    if tag:
        return tag, pr["number"]
    proposal = prepare(sha, pr["number"])
    if proposal:
        created = open_pr(repo, proposal)
        # prepare detaches HEAD only when it generated a new release commit.
        generated = git("rev-parse", "HEAD")
        number = candidate(created, proposal, generated, os.environ.get("RELEASE_APP_SLUG"))
        if number and generated != sha:
            with open(os.environ["GITHUB_OUTPUT"], "a", encoding="utf-8") as output:
                print(f"proposal={number}\nbranch={proposal}\nhead={generated}", file=output)
    return None


def tag_merge(sha, tag):
    if validate(sha + "^1", sha, RELEASE + tag) != tag:
        raise ValueError("Invalid release tag")
    ref = "refs/tags/" + tag
    if git("tag", "--list", tag):
        if git("rev-parse", ref + "^{commit}") != sha:
            raise ValueError("Existing tag points at a different commit")
    else:
        git("tag", "-a", tag, sha, "-m", "DDO Strongbox " + tag)
    git("push", "-q", "origin", ref)


if __name__ == "__main__":
    if sys.argv[1:] == ["check"] and os.environ["GITHUB_EVENT_NAME"] == "pull_request":
        event = json.loads(Path(os.environ["GITHUB_EVENT_PATH"]).read_text(encoding="utf-8"))
        check_pr(os.environ["GITHUB_REPOSITORY"], os.environ["GITHUB_SHA"], event["pull_request"]["head"])
        sys.exit(0)
    if os.environ["GITHUB_EVENT_NAME"] != "push" or os.environ["GITHUB_REF"] != "refs/heads/main":
        sys.exit("Release automation requires a main push")
    bot()
    sha = os.environ["GITHUB_SHA"]
    if sys.argv[1:] == ["merge"]:
        merge_proposal(os.environ["GITHUB_REPOSITORY"], sha, os.environ["PROPOSAL"],
                       os.environ["BRANCH"], os.environ["HEAD_SHA"], os.environ["RELEASE_APP_SLUG"])
    elif sys.argv[1:] == ["tag"]:
        tag_merge(sha, os.environ["TAG"])
    elif sys.argv[1:] == ["plan"]:
        result = plan(os.environ["GITHUB_REPOSITORY"], sha)
        if result:
            with open(os.environ["GITHUB_OUTPUT"], "a", encoding="utf-8") as output:
                print(f"tag={result[0]}\npr={result[1]}", file=output)
    else:
        sys.exit("Expected plan, merge or tag")
