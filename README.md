# DDO Strongbox

DDO Strongbox is a Windows inventory viewer for Dungeons & Dragons Online. It reads Dungeon Helper's Trove cache locally. This is an independent project.

Upgrading from Vault? The app continues to read the same VaultTrove folder. Keep that folder in place. Update any shortcuts to the new executable.

## Download

Open [GitHub Releases](https://github.com/Amateretsu/ddo-strongbox/releases) and download **DDO-Strongbox.exe**. Builds with the bundled catalog include Quest Search and item icons offline. The separate converter is optional.

## Use

Run DDO-Strongbox.exe on Windows with .NET Framework 4.8. Quest Search and Collector work before Trove has saved an inventory. To see ownership, open your characters and banks in the game with Trove enabled, then click Refresh in Inventory. Missing cache records can leave gaps. If the Trove folder disappears after a successful load, Strongbox keeps the previous inventory visible and warns you.

- Search by item name or use Quick to select slots, categories and an inclusive ML range. Enter a value or drag a handle. Press Enter to apply typed changes or Escape to undo a pending edit.
- Advanced supports nested rules and saved queries. Hidden categories apply in either mode.
- Quest Search, pack filters and item pictures use the built-in catalog. Quest Search opens on None. Type to search globally and select a specific suggestion by click or with the arrows and Enter. Escape closes suggestions first, then clears the search.
- Open **Collector** beside Quest Search to find an expansion or pack. Expand a quest or other source to see missing items. Clear **Missing only** to include collected gear. Refresh in Inventory updates docked and popped-out tabs.

Collector measures coverage of the active catalog across all cached characters and banks, independent of inventory filters. A matching name and minimum level (ML) count once per pack, even for multiple copies or sources. Different levels count separately. An item can appear under several quests, so their missing counts may add up to more than the pack total. A possible match with blank ML stays missing until confirmed. Items without a pack appear under **Unassigned**. Progress reflects the current cache, so it can decrease if an item leaves the cache.

Collector excludes standard weapons from both lists and completion counts, including Epic and Legendary variants. The filtered families are Barovian's, Calamitous, Defiled Reliquary, Duergarcraft, Ethereal, Ferrocrystal, Flamesalt, Macabre, Morninglord's, Nightmother's, Shining Reliquary, Sworn Silver and Syranian. For example, Ferrocrystal Greataxe is excluded while Ferrocrystal Shield stays visible. Inventory and Quest Search still show these weapons.

## Convert a local DDOBuilderV2 installation

In Settings, **Catalog source** shows which catalog is active. Choose **Built-in database** for the bundled snapshot (the default), **Locally converted database** for the converter output, or **Automatic local import** for a nearby Builder installation. Save settings and click Refresh in Inventory. If the selected local source fails, Strongbox tries the built-in database and records a warning in Cache Coverage. Your choice is retained for the next attempt.

1. Start DDO-Strongbox-Catalog-Converter.exe and browse to DDOBuilderV2, its DataFiles directory or a checkout containing Output\DataFiles.
2. Choose Convert catalog. This reads Quests.xml and Items\*.item and optional ItemBuffs.xml, then copies only referenced images from ItemImages. It does not modify the source files or download data.
3. In Strongbox Settings choose **Locally converted database**, save settings and click Refresh in Inventory. Run the converter again after updating DDOBuilderV2. The converter replaces the previous catalog after validation. Previously copied icons can remain in the local cache.

The catalog stores item names, levels, types, drop locations, quest or source labels, pack assignments and local image keys. It includes structured item effects and excludes descriptions and sets. Run the current converter again to add effects to an older catalog.

## Effect catalog

Settings → Manage effects opens the local editor. Filter by Unmapped to review unknown bonus types. Choose a default type or merge a label into another effect, then save. Reset removes the selected override. DDO Strongbox saves these edits in effect-overrides.json beside the catalog. Refresh discovers new Trove effects even without a converted catalog.

The effect picker includes unowned effects. Explicit Trove types take priority over local defaults and built-in mappings. DDO Strongbox uses matching V2 data to fill unambiguous gaps. Other types remain Unknown. Only exact item name and minimum level matches can add V2-only effects. Hover over an effect or sorted rank to check its source. Compare DDOBuilderV2 results with the actual item because variants can differ.

## Quest matching

The built-in snapshot includes reviewed source corrections. Locally converted catalogs and automatic imports still reflect their own input. An optional `AdditionalQuests` array on an item lists complete quest names for multi-quest descriptions that cannot be split safely. Each extra quest uses its own pack. The viewer ignores unknown labels and deduplicates entries already found in the source text. Chain rewards, crafting templates and challenge turn-ins do not establish a drop in a specific quest.

The review of Builder 2.0.0.88 checked the [Raiding the Raiders](https://ddonexus.com/Quest/Raiding_the_Raiders), [A Blood Pact](https://ddonexus.com/Quest/A_Blood_Pact), [Stealing from Sorcere](https://ddonexus.com/Quest/Stealing_from_Sorcere) and [The Proper Authorities](https://ddonexus.com/Quest/1879295664) records against [wiki-derived item metadata](https://github.com/eddiefiggie/ddo-loadout-optimizer/blob/fecbc86f6cbcf6aa7b16bb847c1b3a75f2835530/data/seed/compendium/wiki_item_meta.json). The [Update 13](https://www.ddo.com/update-notes/ddo-update-13-release-notes) and [Update 17](https://www.ddo.com/update-notes/ddo-update-17-release-notes) notes describe Ioun Stone rewards and adventure packs. A location without an indexed item may still have loot.

The viewer tries the selected source first, then any remaining sources in the order built-in, converted, automatic. Automatic import reads a DDOBuilderV2 folder beside the viewer or an installation with DDOBuilder.exe in the viewer directory. It reads data in memory at startup and on Refresh without copying images or changing saved files.

Quest Search and Collector index additional semicolon-separated locations when a complete quest name matches the location list. For example, Amara's Belt appears under both A New Invasion and Tower of Despair. Item search lists the item once, and Collector counts it once per pack and minimum level. Older converted catalogs use known primary quest names for matching. Convert again to include the full list of quest and epic names.

The standard build requires catalog/catalog.json and catalog/Icons.resources. The latter contains PNG streams keyed by their lowercase SHA-256 hashes. Run build.ps1 -Test -VerifyReproducible and then tests/verify_catalog.ps1 in Windows PowerShell. Each release embeds the snapshot at that revision. To refresh the snapshot, review and replace both files together and update the expected counts in the verification script. The build does not download newer Builder releases.

When Trove omits a quantity for loot marked Named, Strongbox uses 1. Explicit zeroes and stack counts are preserved. A catalog entry alone never counts as an owned item.

Both dropdowns have their own search field. The separate global item and quest search spans all packs. DDO Strongbox matches the longest complete quest or area name before a comma or at the end of the source. Other records keep their full drop text and appear under Other. A pack requires an XML assignment or an exact pack label. Unknown packs stay unassigned. The converter preserves every item record, including items with no location.

Only exact item names and levels assign a catalog icon, quest or pack to cached gear. Missing levels appear as possible matches. Missing or conflicting icons use generic symbols.

For scripted use, run the converter with --convert followed by the input directory and an optional absolute output JSON path. Wait for exit code 0 for success, 1 for conversion errors or 2 for invalid arguments. The viewer looks for saved JSON only at the default catalog location.

## Local data

DDO Strongbox reads %LOCALAPPDATA%\DungeonHelperData\plugins\Trove. The converter saves catalog.json and catalog-images in %LOCALAPPDATA%\VaultTrove. DDO Strongbox saves preferences, queries, views, layout and Always Show exceptions in %LOCALAPPDATA%\VaultTrove. Queries may contain character and server names. Keep both folders and any personal screenshots out of public issues and commits.

Saved account filters use a local identifier derived from the Trove server and account folder names. The displayed number can change when account folders are added or removed. When opening an older query, check the suggested account before confirming. Save the query to remember your choice. If you change an older account rule from “is present” or “is missing” to a comparison, select the account if the field is blank. Strongbox leaves unconfirmed numbers blank and updates confirmed numbers when accounts move. A renamed or missing folder can make an account unavailable.

If a saved query is damaged, Strongbox keeps the readable queries available and protects the file from edits. If a refresh fails, the previous inventory stays visible. Check Cache Coverage for records skipped during a partial read.

## Repository layout

| Folder | Contents |
| --- | --- |
| [src/Viewer](src/Viewer) | Main window, quest search, tabs, settings and theme. Start with [View.xaml](src/Viewer/View.xaml) and [View.cs](src/Viewer/View.cs). |
| [Inventory](src/Viewer/Inventory) | Cache reader, [snapshot preparation](src/Viewer/Inventory/InventoryState.cs), [refresh and rollback](src/Viewer/Inventory/Refresh.cs), coverage, comparisons, details, icons and saved views |
| [Quest Search](src/Viewer/QuestSearch.cs) | Search suggestions, source selection and owned copies |
| [Collector](src/Viewer/Collector.cs) | Pack completion and missing items grouped by source |
| [Filters](src/Viewer/Filters) | [Inventory filtering](src/Viewer/Filters/InventoryFilter.cs), Quick filters, [rule builder](src/Viewer/Filters/RuleBuilder.cs), [saved queries](src/Viewer/Filters/SavedQueries.cs), exclusions and Always Show |
| [Effects](src/Viewer/Effects) | Bonus parsing, catalog editor, effect picker and sorting |
| [src/Converter](src/Converter) | Standalone DDOBuilderV2 import tool |
| [src/Shared](src/Shared) | Catalog schema, [local file handling](src/Shared/LocalFiles.cs) and version information for both executables |
| [assets](assets) | Strongbox application icon |

The root [build script](build.ps1) writes generated files to the ignored dist directory.

## Build

Use 64-bit Windows with .NET Framework 4.8. Install the Windows x64 [.NET SDK](https://dotnet.microsoft.com/download/dotnet) specified by [global.json](global.json). The SDK supplies the compiler. The programs still run on .NET Framework. From PowerShell at the repository root, check that the active dotnet host can see the exact version and build both programs.

    dotnet --list-sdks
    dotnet --version

    powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1

The build writes dist\DDO-Strongbox.exe and dist\DDO-Strongbox-Catalog-Converter.exe with individual SHA-256 checksums. No Trove cache is required to compile. Both executables are unsigned.

Run the regression suite locally with

    powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test

The suite uses temporary Trove records, a temporary viewer profile and synthetic DDOBuilderV2 files. It runs the compiled converter and exercises WPF controls in a Windows desktop session. The Windows workflow runs these checks before packaging. A failure stops the build. The test executable stays out of release assets.

### Regression scenarios

| Area | Checks |
| --- | --- |
| Inventory and comparisons | Storage labels, malformed records, duplicate copies, comparison and quest panes in both themes |
| Refresh and partial reads | Publication, rollback, warnings, same-name characters on different accounts, recovery and valid empty data |
| Saved queries and identity | Protected writes, repair, account confirmation, renumbering and nested rules |
| Layout and settings, views and local files | Locked files, temporary-file cleanup, read-only fallback and preference round trips |
| Rules and filtering | Grouped comparisons, unknown levels, socket scope, exclusions and Quick filters |
| Converter and mappings | Compiled conversion, rejected input, corrected retry, aliases and bonus provenance |
| Search and ranking, Collector | Row reuse, sorted matches, catalog status and collection display |

Strongbox skips Trove account, inventory and bank files larger than 16 MiB each (16,777,216 bytes including any byte order mark). Check Cache Coverage for the affected file. The viewer leaves the original file untouched.

If only some files fail, the viewer displays the fresh readable records and identifies the failure in cache notes. Items from an unreadable file can temporarily disappear. Repair the file and refresh to restore them. When errors leave no usable rows, the last populated view stays in place. A valid empty snapshot clears it.

After building with -Test, run the partial-read scenario in its own process with

    .\dist\InventoryTests.exe --partial-reads

This writes dist/partial-results.json without overwriting the full report. For the full suite, check the build exit code and dist/regression-results.json. The report records the scenario counts, first failure, runner exit code and Git revision when available. A missing report means the runner did not produce evidence. Check compilation and setup first. The success-only build manifest is separate.

For a bug fix, keep the failing assertion, its synthetic input and the original failure output. Rerun the unchanged check after the fix and include both revisions and the full suite result in the PR. Cite the Windows job summary and Strongbox-regression-results artifact for the exact tested commit. Use synthetic labels in assertions because failure messages appear in CI. A test merge can have a different SHA from the branch head.

### Reproducible builds

Add -VerifyReproducible to rebuild the current sources in a clean folder and compare SHA-256 hashes of both executables. This includes uncommitted source edits. It does not contact GitHub. Combine it with -Test to run the regression suite too.

For the same verification as the Windows job, run these commands in a clean checkout or an extracted source ZIP.

    powershell -NoProfile -ExecutionPolicy Bypass -File .\tests\test_build.ps1
    powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test -VerifyReproducible

The first command uses temporary copies to exercise SDK selection, missing inputs and checksum failures. It also injects an intentionally wrong row count into a disposable test copy and checks that both the runner and build fail for that assertion. The second command must report both reproduced binaries and a passing regression suite. Check the exit status before using any output. A failed build may leave older executables in dist.

Compare the viewer and converter SHA-256 values in the local dist/build-info.json with the **Strongbox-build-info** artifact from the same CI revision. A pull request run may build a merge commit. For a ZIP, revision and dirty status are unknown. Compare the input hashes instead. The diagnostic artifact is separate from published assets.

If hashes differ, check source and resource hashes, compiler hashes and flags, then Framework assembly hashes and the Windows image. Keep LF line endings because View.xaml is embedded byte for byte. A matching local rebuild only verifies that toolchain. Investigate unexplained differences before shipping.

If the required SDK is absent, install that version side by side and check PATH. A newer SDK cannot substitute. For a servicing update, change the exact version in global.json, install it and repeat both checks locally and in CI. Compare both output hashes using the same inputs. Revert the pin if verification fails. Add new production C# files to the relevant build.ps1 lists and .gitignore allowlist together.

### Security checks

Run `python -B security/scan.py` from a full clone to check committed files.
After a fresh Windows build, run `python -B security/analyze.py` to check
both targets with the pinned SDK. See [SECURITY.md](SECURITY.md) for PR
comparisons, offline verification, reporting and recovery.

### Local rule-matching pilot

Run from a clean application root on Windows with Python 3.10+, Git and
the normal pinned build environment. The pilot uses committed files at HEAD.
Use a fresh output directory outside the checkout for each run.

```powershell
python -B -m unittest discover -s tests -p test_rule_pilot.py
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test -VerifyReproducible
python -B tests/rule_pilot.py ../rule-results
```

To compare the original suite, use the same runner with a trusted ancestor
that has identical shipping inputs. For the Phase 7 pilot, the following
command applies to its review branch and uses the original beta.39 tests.
The pilot runs the archived build script and test code. Review the revision
before running it.

```powershell
python -B tests/rule_pilot.py ../original-results --baseline 0a345e39aacdd0a3156240bbbb98bddaf9c2af94
```

Each run builds and tests fresh temporary copies. A clean control runs first.
A second copy records true and false observations for selected predicates,
preserving short-circuit evaluation. Twelve independent copies each contain
one deliberate rule change. A final clean copy checks repeatability.
No altered executable is installed or packaged for release.

Read `report.json` for revision and source hashes, check groups, duration,
observations and the first failing assertion per change. The runner stops at
the first failing check in each copy. The outcomes show which predicates ran,
not how often or a project-wide coverage percentage. See `CASES` and `PROBES`
in [the runner](tests/rule_pilot.py) for the exact expressions.

* **Detected** requires the expected assertion and a matching failure report.
  Inspect the causal connection before counting it.
* **Survived** means the suite still passed. Try a concrete counterexample.
  Retain a new check if the difference can affect players. Document any
  equivalent change with reasoning for review.
* **Inconclusive** includes a missing edit site, changed first detector,
  timeout, build error or invalid evidence. Inspect the cause before updating
  the expected assertion. An incomplete run exits nonzero. A partial
  `progress.json` is never a completed report.

This local pilot is advisory. No score blocks CI. Retained behavior tests
run in the usual regression suite. Keep generated reports outside source
control and review diagnostics before sharing them.

### Local performance checks

Run the build script with -Benchmark to measure 500, 2,500 and 10,000 synthetic records with a matching catalog. The benchmark uses a temporary profile and an invisible WPF window. After warming up, it reports medians for three refreshes and seven repetitions of each search, filter and sort. The typing case applies five successive prefixes of Azure. The final three prefixes keep the same matches.

Refresh time includes reading the cache, preparing the catalog and updating the window. The UI figure covers applying the prepared data and processing queued layout work. Allocations measure managed memory allocated during each operation. Retained memory measures the managed heap after collection. It excludes native process memory. Compare consecutive runs on the same desktop under similar load.

#### Compare revisions

Use one Windows desktop on AC power with stable display settings. Prepare
two clean worktrees with identical benchmark sources and toolchains. If the
base predates the harness, commit the harness and benchmark manifest support
in a disposable local checkout. Record the original and measurement commits.
Run this from each application root before comparing.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test -VerifyReproducible -Benchmark
```

Create a desktop JSON file outside the checkout. Replace these examples with
your hardware and settings. Use the Windows version in dist/build-info.json.
Omit machine names and identifying paths.

```json
{"cpu":"model","memoryBytes":17179869184,"dpi":96,"resolution":"1920x1080",
 "power":"AC Balanced","session":"console","windows":"10.0.26100.0"}
```

From the candidate checkout with Python 3.10+, substitute your paths.
Use a fresh output directory each time and add `--reverse` on the second collection.

```powershell
python -B tests/performance.py collect ../base . ../desktop.json ../measurements
python -B tests/performance.py compare ../measurements/session.json
python -B -m unittest discover -s tests -p test_performance.py
```

Collection runs five alternating pairs of fresh processes. Reports include
build identities, timestamps, CPU load and 93 measured iterations per process.
Fixture assertions must pass. A failed collection can leave partial files.
Only a complete session is comparable. The benchmark executable also accepts
a single unused file path for standalone raw JSON output.

Keys combine row count, operation and metric, for example `10000/refresh/ms`.
Units are milliseconds and bytes. Ranges describe run medians on each side.
Delta is the median paired candidate-minus-base change. Percent compares the
two medians and is null for a zero base. Positive values mean increased cost.
Paired changes and percentages are also included.

No default budgets apply. For a local experiment, `compare --budgets FILE`
reads a JSON object mapping selected keys to arrays of absolute and percentage
tolerances, in that order. The larger limit applies, using the base median.
A suspect result requires four of five paired changes and the median change
to exceed it. Equality passes. Fewer exceedances are inconclusive. Other
metrics are observational. Incomplete evidence exits 2. Timings are advisory.

For refresh, catalog, filter, rank or WPF changes, attach sanitized comparisons
to the PR. Repeat suspect or inconclusive sessions with reversed order. Confirm
a regression only after two suspect sessions under comparable conditions.
Investigate and retest or document maintainer approval with the affected metric,
impact, justification, owner, issue and expiry. Recalibrate when the harness,
hardware or toolchain changes. Keep traces private and outside release assets.

## Release process

1. Merge features through normal pull requests to main. Leave the version unchanged and put release notes immediately below the changelog title. The workflow checks that a main push belongs to an exact merged PR. Direct pushes, ordinary PR checks and manual runs build only.
2. After a feature merge, Actions proposes the next available beta on a `release/vX.Y.Z-beta.N` branch. It opens a dedicated PR against main or reuses the pending proposal. If Actions cannot create PRs, follow the comparison link in the warning to open it manually. Keep main protected. No direct push to main or bypass permission is needed.
3. Only [Version.cs](src/Shared/Version.cs) and [CHANGELOG.md](CHANGELOG.md) should change in the release PR. When the release App is configured, the main workflow can squash-merge its own fresh proposal after verification. Otherwise, check the release notes for all changes since the last tag, select **Approve workflows to run** if prompted and wait for checks before merging manually. Use a merge commit or squash merge.
4. The merged release PR runs the Windows build on the exact main commit. After tests, packaging and checksum verification, Actions creates an annotated tag on that commit and publishes a GitHub prerelease with both executables, SHA-256 files, matching source, license and notices. No second version PR is opened. A manually pushed matching version tag still creates a draft only.

Retrying the same merge reuses its pending proposal or matching tag. An existing tag on another commit stops publication. Existing release assets stay unchanged. Inspect any partial draft before publishing.

### Rehearse verification and recovery

Use a clean Windows checkout with the pinned SDK. Before a release, compare the
tag target (peel annotated tags to the commit), workflow checkout and both
reports. The development PR, test merge and eventual version commit have
different identities. Require the release PR's changelog heading, product
version and Windows file version to agree with its tag. Repeat verification
on the actual version commit. Never use a development PR as release proof.

1. Run `python -B tests/test_release.py`. This exercises local Git and stubbed
   publication, including the success requirement on the release job.
2. For a local rehearsal, run the commands below from the root. Use an empty
   staging folder and a trusted earlier distribution in `../previous`. Verify
   both earlier executable hashes against independently recorded release
   digests before loading them. Use Windows PowerShell 5.1 in STA mode.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test -VerifyReproducible
if ($LASTEXITCODE) { throw 'Build failed' }
git archive --format=zip --output=dist/DDO-Strongbox-source.zip HEAD
if ($LASTEXITCODE) { throw 'Archive failed' }
Copy-Item LICENSE, NOTICE.md, BRANDING.md, THIRD-PARTY-NOTICES.md -Destination dist
python -B tests/verify_package.py dist dist HEAD
if ($LASTEXITCODE) { throw 'Package verification failed' }
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File tests/rehearse_profile.ps1 -Previous ../previous
if ($LASTEXITCODE) { throw 'Profile recovery failed' }
```

For hosted evidence, verify the downloaded artifact digests against the run.
Extract the Windows artifact to a new folder and the separate build and
regression reports to a second folder. Fetch the tested commit locally, then
run `python -B tests/verify_package.py <package> <reports> <commit>`.
Compare the nine distribution files with the workflow list. The verifier
compares each executable to its own manifest and build report, and the
source ZIP and notices to Git. Only run trusted packages. The profile script
accepts `-Candidate <package>` and initializes the viewer window and profile
readers in memory. It uses disposable settings and a saved query, exercises
a write, restores a backup and compares hashes. Desktop interaction and
live inventory refresh are outside this check.

**Failed build or interrupted publication.** Inspect the failed run, commit,
tag and any draft or published assets first. Automatic tagging follows build
and checksum success. An existing tag alone cannot authorize publication.
To rehearse a failure, use a disposable clone with no remotes, a matching
local version tag and an empty dist folder. Temporarily rename
`src/Viewer/View.cs` there. Run the build above with `-Tag <matching-tag>`,
require a nonzero exit and no verified report or manifests, then restore the
file and repeat on the unchanged tag. For a real failure, retry only the
verified original run when the cause is resolved. Stop on conflicting targets,
partial assets or uncertain state. Never move the tag, replace assets or
issue another version bump as a retry. A manual tag run creates a draft.

**Recover a profile.** Close Strongbox before upgrading and back up the entire
`%LOCALAPPDATA%\VaultTrove` folder, including any custom catalog. Keep both
verified executables from the last working release. If the upgrade fails,
close it and retain the upgraded folder separately to preserve later edits.
Restore the backup into an empty profile location and compare file names
and SHA-256 values before opening the earlier viewer. Check settings, saved
queries and views. Keep both copies until any later edits are reconciled.
Leave the Trove inventory and DDOBuilder inputs untouched.

### Review and release automation

Development merges stay manual. The main branch rules request Copilot review on eligible, ready PRs and new pushes. Copilot feedback is advisory. Require both GitHub Actions checks (`release-tests` and `build`) and an up-to-date branch. Keep the original PR, deletion and force-push protections in place.

For unattended release PRs, install a dedicated private GitHub App only on this repository with **Actions read**, **Contents read and write** and **Pull requests read and write**. No webhook, administration permission or ruleset bypass is needed. Store the PEM as the Actions secret `RELEASE_APP_PRIVATE_KEY`, then set the Actions variable `RELEASE_APP_CLIENT_ID` to the App client ID. Leave the variable unset for manual release PRs. Remove the variable to disable future automatic proposals through the App.

The main workflow passes the new PR number and locally generated commit to the merge job. It checks the PR workflow for that exact head for up to ten minutes. Both jobs must succeed. The PR must still belong to the App, target the same main revision, contain the original single commit and two files, and be cleanly mergeable. The merge request pins that commit. Existing, edited, stale or blocked proposals require manual review. The workflow never submits an approval or executes PR code with the App token.

Run `python -B tests/test_release.py` with Python 3.10 or newer, Git and Bash (included with Git for Windows) to test this flow locally. The tests use temporary file-only Git repositories and simulated GitHub API responses.

## License and branding

DDO Strongbox's C# source, XAML, build script and release workflow are licensed under the [Mozilla Public License 2.0](LICENSE). The [distribution notice](NOTICE.md) explains how to obtain source for a binary release.

The DDO Strongbox name and Strongbox artwork are reserved under the [branding policy](BRANDING.md). The XAML implementation remains MPL-covered. See [third-party notices](THIRD-PARTY-NOTICES.md) for the separately treated quest catalog and game references.

For local distribution, include the matching source archive, license and notices alongside the executable. The GitHub workflow packages them automatically.
