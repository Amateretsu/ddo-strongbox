# SPDX-License-Identifier: MPL-2.0
"""Reserve a beta by atomically pushing its tag and the project version update."""
import os
from pathlib import Path
import re
import subprocess
import time


def git(*args):
    return subprocess.check_output(["git", *args], text=True).strip()


version_file = Path("src/Shared/Version.cs")
log_file = Path("CHANGELOG.md")


def version_at(ref):
    source = git("show", f"{ref}:{version_file.as_posix()}")
    match = re.search(r'Version="(\d+\.\d+\.\d+)-beta\.(\d+)"', source)
    if not match:
        raise ValueError("Expected a beta version in Version.cs")
    return match.groups()


def bump(parent, series, number, pr):
    git("switch", "--detach", parent)
    base, previous = version_at(parent)
    if base != series or int(previous) >= number or number > 65534:
        raise ValueError("Check beta series and Windows file version range")
    release = f"{series}-beta.{number}"
    source = version_file.read_text(encoding="utf-8")
    for old, new in [(f'{series}.{previous}', f'{series}.{number}'),
                     (f'{series}-beta.{previous}', release)]:
        if source.count(f'"{old}"') != 1:
            raise ValueError(f"Expected one occurrence of {old}")
        source = source.replace(f'"{old}"', f'"{new}"')
    version_file.write_text(source, encoding="utf-8")
    title, rest = log_file.read_text(encoding="utf-8").split("\n", 1)
    entry = f"## {release}\n\n- Merged pull request #{pr}."
    log_file.write_text(f"{title}\n\n{entry}\n{rest}", encoding="utf-8")
    git("add", "--", str(version_file), str(log_file))
    git("commit", "-m", f"Release {release} for PR #{pr}")
    return git("rev-parse", "HEAD")


def reserve(merge, pr):
    if not re.fullmatch("[0-9a-f]{40}", merge) or not re.fullmatch("[1-9][0-9]*", pr):
        raise ValueError("Invalid pull request metadata")
    git("config", "user.name", "github-actions[bot]")
    git("config", "user.email", "41898282+github-actions[bot]@users.noreply.github.com")
    series, minimum = version_at(merge)
    prefix = f"v{series}-beta."
    marker = f"Strongbox PR #{pr} merged at {merge}"
    for attempt in range(6):
        git("fetch", "--tags", "origin", "refs/heads/main:refs/remotes/origin/main")
        head = git("rev-parse", "origin/main")
        git("merge-base", "--is-ancestor", merge, head)
        highest = max(int(minimum), int(version_at(head)[1]))
        tags = git("for-each-ref", "--format=%(refname:strip=2) %(contents:subject)",
                   "refs/tags/" + prefix + "*")
        for line in tags.splitlines():
            tag, _, subject = line.partition(" ")
            suffix = tag[len(prefix):]
            if suffix.isdecimal():
                if subject == marker and git("rev-parse", tag + "^") == merge:
                    return tag
                highest = max(highest, int(suffix))
        number = highest + 1
        tag = prefix + str(number)
        release = bump(merge, series, number, pr)
        git("tag", "-a", tag, release, "-m", marker)
        # A newer merge may already be on main. Preserve it there, but keep this
        # release's tag on the exact requested merge plus the version changes.
        updated = release if head == merge else bump(head, series, number, pr)
        result = subprocess.run(["git", "push", "--atomic", "origin",
                                 updated + ":refs/heads/main", "refs/tags/" + tag])
        if result.returncode == 0:
            return tag
        # A concurrent run can win either ref. Drop only our unpushed local tag.
        git("tag", "-d", tag)
        time.sleep(attempt + 1)
    raise RuntimeError("Cannot update main and tag. Check repository rules and Actions permissions.")


if __name__ == "__main__":
    tag = reserve(os.environ["MERGE_SHA"], os.environ["PR_NUMBER"])
    with open(os.environ["GITHUB_OUTPUT"], "a", encoding="utf-8") as output:
        print(f"tag={tag}", file=output)
