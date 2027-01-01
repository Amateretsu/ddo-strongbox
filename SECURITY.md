# Security checks

Report suspected exposures privately to the maintainer. Keep credentials, personal
files, raw logs and scanner output out of public issues and PRs. For a confirmed
credential, contact its owner to revoke or rotate it immediately, even if the
commit was reverted. Never approve an exception for a live credential.

## Local verification

Use Git with full history, Python 3.10+ and a clean, committed checkout.
The scanner supports Windows and Linux x64. Analysis requires the Windows
build environment in [README.md](README.md). Only build trusted revisions.
The comparison executes the base commit's build script.

```powershell
$base = git rev-parse origin/main
python -B security/scan.py --base $base --head (git rev-parse HEAD)
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test -VerifyReproducible
python -B security/analyze.py --base $base
python -B -m unittest discover -s tests -p test_security.py
```

Refresh origin/main and merge it into your branch first if it has advanced.
For a tree-only scan or a strict analysis without a comparison, omit the
arguments. The secret scan reads the committed index and excludes local edits
and untracked files. Set `STRONGBOX_GITLEAKS_ARCHIVE` to a local copy of the
pinned Gitleaks release archive for offline use. Otherwise the wrapper downloads
it from GitHub. It verifies SHA-256 before extracting the executable.

## Required checks

* **release-tests** uses Gitleaks 8.30.1 on tracked files, including the PR merge
  result, and on commits in the PR base-to-head range. Branch updates use the
  previous and current commits. New branches, tags and manual runs use the tree
  alone. Missing history fails the range check. Only counts are published.
  The catalog policy limits known false positives to specific game effect
  identifiers in the catalog Key field for one rule. Inline ignores are disabled.
* **build** uses the SDK pinned in global.json. It recompiles the viewer and
  converter separately from the fresh build manifest in temporary storage.
  CA3075 checks XML processing, CA5369 checks XML deserialization and CA5359
  checks certificate validation. Each target must flag the compile-only positive
  controls and accept the corrected control. Other analyzer suggestions are
  advisory. No analysis executable or raw report is packaged.

PRs compare both revisions under the base policy and candidate SDK. New
diagnostics block by target, rule, relative path and trimmed source line,
including duplicate counts. Moving an unchanged line within a file preserves
its identity. The first adoption uses the initial policy because the previous
revision has none. Review changes to workflows, wrappers, suppressions and pins
explicitly. Verify upstream commit IDs and package digests before updating them
and rerun the fixture suite. Checks in a PR can themselves be edited by that PR.

## Triage and recovery

Exit 0 means clean, 1 means blocking findings and 2 means incomplete verification.
For a finding, reproduce privately and fix the cause. For an incomplete check,
verify Git history, archive integrity, the SDK, fresh build metadata and policy
before retrying. Keep the PR blocked until both checks pass.

For a justified temporary analyzer exception, submit a separate review of
one entry in the JSON array in `security/exceptions.json`. Supply the exact
`fingerprint` from analysis, `reason`, `owner`, a remediation `issue` and
`expires` in YYYY-MM-DD format. Approval covers one occurrence and expires
at the start of that UTC date. A PR cannot grant itself a new exception.
Resolve and remove exceptions before expiry. Review any new secret false
positive as a separate, tightly scoped policy change.

If a check is faulty after merge, revert its workflow and supporting files
together through a reviewed PR. Preserve required jobs, release restrictions,
tests, push protection and native secret scanning.
