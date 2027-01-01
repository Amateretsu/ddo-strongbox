# DDO Strongbox

DDO Strongbox is a Windows inventory viewer for Dungeons & Dragons Online. It reads Dungeon Helper's Trove cache locally. This is an independent project.

Upgrading from Vault? The app continues to read the same VaultTrove folder. Keep that folder in place. Update any shortcuts to the new executable.

## Download

Open [GitHub Releases](https://github.com/Amateretsu/ddo-strongbox/releases) and download **DDO-Strongbox.exe** from the newest prerelease. To import a local DDOBuilderV2 catalog, also download **DDO-Strongbox-Catalog-Converter.exe** from the same release.

## Use

Run DDO-Strongbox.exe on Windows with .NET Framework 4.8. Open your characters and banks in the game with Trove installed, then click Refresh in DDO Strongbox. Missing cache records can leave gaps.

- Search by item name or use Quick to select slots, categories and an inclusive ML range. Enter a value or drag a handle. Press Enter to apply typed changes or Escape to undo a pending edit.
- Advanced supports nested rules and saved queries. Hidden categories apply in either mode.
- Quest Search, pack filters and item pictures use an optional local catalog. Inventory works without it. Quest Search opens on None. Type to search globally and select a specific suggestion by click or with the arrows and Enter. Escape closes suggestions first, then clears the search.

## Convert a local DDOBuilderV2 installation

1. Start DDO-Strongbox-Catalog-Converter.exe and browse to DDOBuilderV2, its DataFiles directory or a checkout containing Output\DataFiles.
2. Choose Convert catalog. This reads Quests.xml and Items\*.item and optional ItemBuffs.xml, then copies only referenced images from ItemImages. It does not modify the source files or download data.
3. Start DDO Strongbox or click Refresh on Inventory. Run the converter again after updating DDOBuilderV2. The converter replaces the previous catalog after validation. Previously copied icons can remain in the local cache.

The catalog stores item names, levels, types, drop locations, quest or source labels, pack assignments and local image keys. It includes structured item effects and excludes descriptions and sets. Run the current converter again to add effects to an older catalog.

## Effect catalog

Settings → Manage effects opens the local editor. Filter by Unmapped to review unknown bonus types. Choose a default type or merge a label into another effect, then save. Reset removes the selected override. DDO Strongbox saves these edits in effect-overrides.json beside the catalog. Refresh discovers new Trove effects even without a converted catalog.

The effect picker includes unowned effects. Explicit Trove types take priority over local defaults and built-in mappings. DDO Strongbox uses matching V2 data to fill unambiguous gaps. Other types remain Unknown. Only exact item name and minimum level matches can add V2-only effects. Hover over an effect or sorted rank to check its source. Compare DDOBuilderV2 results with the actual item because variants can differ.

## Quest matching

Both dropdowns have their own search field. The separate global item and quest search spans all packs. DDO Strongbox matches the longest complete quest or area name before a comma or at the end of the source. Other records keep their full drop text and appear under Other. A pack requires an XML assignment or an exact pack label. Unknown packs stay unassigned. The converter preserves every item record, including items with no location.

Only exact item names and levels assign a catalog icon, quest or pack to cached gear. Missing levels appear as possible matches. Missing or conflicting icons use generic symbols. No catalog, game images or DDOBuilder files are supplied in this project. Keep generated files private.

For scripted use, run the converter with --convert followed by the input directory and an optional absolute output JSON path. Wait for exit code 0 for success, 1 for conversion errors or 2 for invalid arguments. DDO Strongbox reads only the default catalog location.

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
| [Filters](src/Viewer/Filters) | [Inventory filtering](src/Viewer/Filters/InventoryFilter.cs), Quick filters, [rule builder](src/Viewer/Filters/RuleBuilder.cs), [saved queries](src/Viewer/Filters/SavedQueries.cs), exclusions and Always Show |
| [Effects](src/Viewer/Effects) | Bonus parsing, catalog editor, effect picker and sorting |
| [src/Converter](src/Converter) | Standalone DDOBuilderV2 import tool |
| [src/Shared](src/Shared) | Catalog schema, [local file handling](src/Shared/LocalFiles.cs) and version information for both executables |
| [assets](assets) | Strongbox application icon |

The root [build script](build.ps1) writes generated files to the ignored dist directory.

## Build

Use 64-bit Windows with .NET Framework 4.8 and a stable .NET SDK 8 or later. From PowerShell at the repository root run

    powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1

The build writes dist\DDO-Strongbox.exe and dist\DDO-Strongbox-Catalog-Converter.exe with individual SHA-256 checksums. No Trove cache is required to compile. Both executables are unsigned.

Run the regression suite locally with

    powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test

The suite uses temporary Trove records, a temporary viewer profile and synthetic DDOBuilderV2 files. It runs the compiled converter and exercises WPF controls in a Windows desktop session. The Windows workflow runs these checks before packaging. A failure stops the build. The test executable stays out of release assets.

### Reproducible builds

Add -VerifyReproducible to rebuild the current sources in a clean folder and compare SHA-256 hashes of both executables. This includes uncommitted source edits. It does not contact GitHub. Combine it with -Test to run the regression suite too.

Compiler selection uses the last stable SDK of version 8 or later listed by dotnet. The build logs the selected SDK, Roslyn version, C# compiler library hash and embedded XAML hash. Compare those values first if two builds differ. Matching local rebuilds only verify the current toolchain. Different compiler versions can emit different iterator cleanup code. Keep the repository LF line endings because View.xaml is embedded byte for byte.

### Local performance checks

Run the build script with -Benchmark to measure 500, 2,500 and 10,000 synthetic records with a matching catalog. The benchmark uses a temporary profile and an invisible WPF window. After warming up, it reports medians for three refreshes and seven repetitions of each search, filter and sort. The typing case applies five successive prefixes of Azure. The final three prefixes keep the same matches.

Refresh time includes reading the cache, preparing the catalog and updating the window. The UI figure covers applying the prepared data and processing queued layout work. Allocations measure managed memory allocated during each operation. Retained memory measures the managed heap after collection. It excludes native process memory. Compare consecutive runs on the same desktop under similar load.

## Release process

Merge a pull request into main to publish a GitHub prerelease. Leave the beta number unchanged in the PR. The workflow increments the highest beta in the current series, updates both versions in [Version.cs](src/Shared/Version.cs), adds the PR number to the changelog and pushes the version commit and tag together. Pull main after a release to pick up the new version.

The Windows job builds the tagged source with read access. Publication requires a successful build and checksum verification. Each prerelease includes both executables, SHA-256 checksums, matching source, license and notices. If another PR has already merged, the tag isolates the requested merge and version changes while main retains the newer work.

On a push to main, the workflow verifies that the commit matches a merged PR targeting main. Direct pushes, open PRs and manual runs build only. Closing an unmerged PR skips publication. Manually pushing a matching version tag retains the draft prerelease workflow. The Actions token needs permission to update main, create tags and publish releases. Repository rules must allow those operations.

Retry a failed merge run from GitHub Actions to reuse its tag. Existing releases are preserved. If a partial draft exists, inspect its assets before publishing or retrying.

The Git ignore list allows only the intended project files. Add new source files to .gitignore and build.ps1 when extending the project.

## License and branding

DDO Strongbox's C# source, XAML, build script and release workflow are licensed under the [Mozilla Public License 2.0](LICENSE). The [distribution notice](NOTICE.md) explains how to obtain source for a binary release.

The DDO Strongbox name and Strongbox artwork are reserved under the [branding policy](BRANDING.md). The XAML implementation remains MPL-covered. See [third-party notices](THIRD-PARTY-NOTICES.md) for the separately treated quest catalog and game references.

For local distribution, include the matching source archive, license and notices alongside the executable. The GitHub workflow packages them automatically.
