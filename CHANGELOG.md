# DDO Strongbox release history

## 0.1.0-beta.43

- Merged pull request #30.

- Skip Trove files larger than 16 MiB each and report the affected file in cache notes. Keep usable records from other files.
- Keep effect aliases local to the active inventory. Centralize account resolution, matching and rule checks while preserving saved queries.

## 0.1.0-beta.42

- Merged pull request #31.

- Correct 16 quest drops and 21 crafting or starter sources in the built-in catalog. Keep nine unverified sources unassigned.
- Add 56 reviewed secondary quest links, including Gianthold loot and Ioun Stones. Group 70 chain rewards under their packs without attributing them to individual quests.

## 0.1.0-beta.41

- Merged pull request #26.

- Strengthen rule matching tests and add a local pilot that checks whether the suite detects deliberate changes.
- Add release package verification and a disposable profile recovery rehearsal for maintainers.

## 0.1.0-beta.40

- Merged pull request #27.

- Browse Quest Search and Collector before Trove creates its cache. Refresh preserves a previously loaded inventory when the folder disappears.
- Find items under each verified drop quest without double-counting them within a pack.
- Choose built-in, converted or automatically imported data in Settings. The converter explains how to activate its output.

## 0.1.0-beta.39

- Merged pull request #24.

- Centralize field changes in the filter rule and verify existing editor and saved-query behavior.

## 0.1.0-beta.38

- Merged pull request #22.

- Add repeatable local performance comparisons and raw benchmark reports for developers.

## 0.1.0-beta.37

- Merged pull request #20.

- Check committed files and introduced history for secrets and analyze both C# targets during CI.

## 0.1.0-beta.36

- Merged pull request #17.

- Collector now excludes standard pack weapons such as Ferrocrystal Greataxe and Barovian's Greatsword from item lists and completion counts. Inventory and Quest Search still show them.

## 0.1.0-beta.35

- Merged pull request #16.

- The standard viewer embeds a curated quest and loot catalog with item icons for offline use.
- Quest Search can read a nearby DDOBuilderV2 installation when no usable local catalog exists. Conversion recognizes epic quest names.
- Inventory and bank items marked Named default to quantity 1 when Trove omits the count. Explicit counts remain unchanged.

## 0.1.0-beta.34

- Merged pull request #14.

- Added regression checks for partial inventory reads, account identity, profile repair, nested rules and converter retries. Windows CI now reports results by scenario.

## 0.1.0-beta.33

- Merged pull request #12.

## 0.1.0-beta.32

- Merged pull request #10.

- Windows builds use a pinned compiler and verify both executables with a clean rebuild in CI.

## 0.1.0-beta.31

- Merged pull request #8.

## 0.1.0-beta.30

- Merged pull request #6.

## 0.1.0-beta.29

- Merged pull request #4.

- Refresh now keeps the last usable inventory on read failure. Cache Coverage flags skipped items so you can check partial results. (#3)
- Open comparisons update after refresh and alias changes. Compare and Quest Search show account labels to help distinguish characters with the same name.
- Saved searches follow the same account when its number changes. For older searches, confirm the current match and save the search again to remember it. Switching a presence rule back to a comparison now shows the current account number or leaves the field blank for a new selection.
- Strongbox protects unreadable layouts and saved searches from accidental overwrites. Catalog validation now rejects entries with a missing minimum level and accepts an explicit level of zero.
- Large inventories do more refresh work in the background. Repeated name searches and effect sorting reuse earlier work.

## 0.1.0-beta.28

- Merged pull request #2.

## 0.1.0-beta.27

- Hover tooltips now follow the selected theme and accent across the main window and pop-outs. Long text wraps inside a rounded card.

## 0.1.0-beta.26

- Hover over effects, matched filters and sorted ranks to see their sources. Catalog effects now appear alongside cached effects without inline source labels.

## 0.1.0-beta.25

- Added “Better Viewer for Trove” beneath the DDO Strongbox name in the inventory header.

## 0.1.0-beta.24

- Vault is now DDO Strongbox. Launch DDO-Strongbox.exe to use the new version. Existing settings, saved queries, views, overrides and local catalog continue to use the same VaultTrove folder.

## 0.1.0-beta.23

- Search inside the Pack and Quest / source dropdowns. The global search still spans all packs.
- Convert V2 again to populate the effect catalog. The picker includes effects on unowned gear and automatically adds Trove discoveries.
- Exact item name and ML matches can supply V2-only effects, marked in inventory, details and sort results.
- Settings now opens an effect catalog editor with local aliases, default types and an unmapped list.

## 0.1.0-beta.22

- Cache Coverage opens in a themed, detachable tab with record counts, notices, last read time and Refresh.

- Format set tiers and multiline descriptions, remove game color tags and decode escaped quotes.
- Normalize effect and augment names before filtering and sorting. Existing saved effect rules and views recognize the cleaned names.

## 0.1.0-beta.21

- Quest Search opens with None selected and empty results. Choose None to clear the quest selection.
- Typing suggests quest, source and item names across all packs. Click or use the arrow keys and Enter for an exact selection.
- Cached comparison flags and a short pause before updating the full results reduce work during typing.

## 0.1.0-beta.20

- Build your own local catalog with the separate Vault Catalog Converter. Select a DDOBuilderV2 folder and click Convert catalog, then refresh Inventory.
- The converter copies referenced images into a private cache. Inventory, details and Quest Search use them with generic fallbacks.
- Vault no longer bundles quest data. Inventory remains available without a catalog.
- Quest Search distinguishes other sources and unassigned packs. Only exact item name and ML matches populate inventory quest and pack filters.

## 0.1.0-beta.19

- Quick filters use one ML range bar with two handles and editable endpoints. Enter or leaving a box applies the value. Escape restores it.
- Removed local diagnostics and personal test identifiers from the release build.

## 0.1.0-beta.18

- Quick and Advanced keep separate selections. Only the selected mode filters your inventory, even when collapsed.
- Quick matches any checked slot or category and allows an inclusive minimum level range. Narrowing the range excludes records with no recorded ML.
- Both modes respect name search, server, character, storage, Hidden and Always Show. Loading a saved query activates Advanced.

## 0.1.0-beta.17

- Quest Search, Hidden items, Always Show, Compare copies and Settings open in tabs beside Inventory.
- Sort by effect, Save query and Save inventory view open as compact overlays.
- Pop out any of these views and dock it back with its controls intact. Closing a floating window closes that view.

## 0.1.0-beta.16

- Hold Shift and turn the mouse wheel to scroll horizontally in wide tables and filter groups.
- Strongbox replaces the cube in the Vault header and adapts to light and dark modes.
- The Windows application icon now uses Strongbox with simplified artwork at 16, 20 and 24 pixels.

## 0.1.0-beta.15

- Graphite defaults to Dark. Choose Light, Dark or Follow Windows in Settings → Appearance.
- Preview accent swatches, pick a custom color or enter a six-digit hex value. Save settings to keep the choice. The neutral Graphite swatch resets the accent.
- Inventory names and details now show a vector icon for the primary slot. Either finger uses the same ring. A cube represents a missing or unknown slot.
- Quest Search uses the cached slot where available and the offline item type where identifiable.

## 0.1.0-beta.14

- The header gear and Ctrl + comma open Settings inside Vault. Back to inventory returns to the same search and selection.
- Inventory hide checkboxes and Show everything are saved automatically. Category changes saved from Settings also take effect right away.
- Startup controls set the panel layout, inventory view, builder state and socketed augment preference for the next launch.

## 0.1.0-beta.13

- Open the Settings preview from the gear in the header or use the Ctrl + comma shortcut.
- Choose a specific startup layout and inventory view or reopen the last used ones. Set the initial filter builder and socketed augment options.
- Choose the categories hidden on startup or copy the current inventory selections. Inventory changes stay temporary until you copy and save them.
- Saved settings apply on the next launch. Restore defaults resets the form without removing saved queries, views or Always Show exceptions.

## 0.1.0-beta.12

- **Quest Search** opens the quest drops window from the top header next to the inventory name search.
- Narrow windows keep the search controls visible and scope labels paired with their dropdowns. The header status hides at minimum width.

## 0.1.0-beta.11

- **Show everything** unchecks all 15 categories in the hidden dropdown. The dropdown stays open so you can reselect categories. The current search, scope and rules still apply.
- Vault starts with the filter builder collapsed in the saved layout. Inventory only continues to hide the builder.

## 0.1.0-beta.10

- **Augments** hides loose Trove Augment records by default, including filigrees, Sentient Jewels and Sentient XP. The separate **Include socketed augments** option still controls socketed bonuses in effect searches and sorting.

## 0.1.0-beta.9

- **Claim tickets** hides claim tickets, Saltmarsh VIP Reward Tickets and Keep on the Borderlands Bonus Items Packs by default.
- **Reward boxes** controls reward boxes separately from Consumables, including both versions of Raider’s Reward Box. Both new categories support Always Show.

## 0.1.0-beta.8

- **Bags** hides ingredient, augment, gem and collectable bags by default. Items inside keep their own filters. Quivers, mount bags, hireling folders, cookie jars and tapestry pouches stay outside this category.

## 0.1.0-beta.7

- Added independent, default-on checkboxes for **Tomes**, **Hearts of Wood** and **Teleport items**.
- Tomes covers progression tomes, upgrades and fragments. Collectible books retain their category. Tome: Binding and Tome: Legend III remain visible.
- Teleport items covers Expanded Teleport items, the Eveningstar key, Stormreach D12, teleport scrolls and guild airship beacons. Uncheck this category to see them even with Consumables hidden.

## 0.1.0-beta.6

- **Cosmetics** hides cosmetic equipment and cosmetic pet tokens by default in inventory and quick search. Uncheck it in the hidden-count menu to show them, or use **Always Show** for individual exceptions.
- Quest drops and copy comparisons still include cosmetics.

## 0.1.0-beta.5

- The hidden count opens a dropdown with seven category checkboxes and **View hidden items**. Changes apply immediately. The menu remains available when the hidden count reaches zero.
- Armor now shows **Chest** as its equipment slot. Armor remains the item type. Existing saved slot rules migrate automatically, and Cosmetic Armor is unchanged.
- Repeated metadata tags appear only once in item details.

## 0.1.0-beta.4

- Thin dividers separate heading and status information.
- Soft tags group list values in the inventory, quest drops, copy comparisons, hidden items and item details.
- Hover over table tags to read the full list. Detail tags wrap to fit the pane.

## 0.1.0-beta.3

- **Any** shows each item's highest matching value and all bonus types tied for that value. Hover to see the full text in narrow columns.
- Removed dot separators. Lists temporarily use slashes pending style selection.
- Existing saved queries with the previous server / account separator are converted when loaded.

## 0.1.0-beta.2

- The active inventory sort has a teal column header with ▲ for ascending or ▼ for descending. Effect sorts mark the column showing the selected effect's values.
- The effect sort now defaults to **Any** bonus type. Each item uses its highest matching value across bonus types. You can still choose a specific type.
- Saved views remember **Any** and continue to support previously saved bonus types.

## 0.1.0-beta.1

First versioned prerelease of Vault. Windows shows product version 0.1.0-beta.1 and numeric file version 0.1.0.1.

- Drag inventory column headers to rearrange them. Drag a header edge to resize it.
- Use **Views → Columns** to choose which columns appear. At least one regular column stays visible.
- Use **Views → Save view…** to name your setup. Save under the same name to update it or use a new name for a separate view.
- Views remember column order, widths, visibility and sorting. Effect sorts retain the selected effect, bonus type and direction. The rank column appears while an effect sort is active.
- Select a saved view from **Views** to restore it. Vault reopens the last selected view on startup. Save any changes you want to keep.
- **Default view** restores the original columns and sort. Deleting the active view also restores the default.
- Views are local to your Windows profile in `%LOCALAPPDATA%\VaultTrove\views.json`. Saved queries, inventory filters and panel layout remain separate.

Future prereleases in this series increment the beta number and the final Windows file version component together.
