# Game catalog and extractor install plan

Status: shared planning source for epic #85. Update it when decisions, boundaries, delivery order or verification change. Child issues state their objective, dependencies and observable boundary, and reference this plan.

## Goal

A fresh install reaches a usable game in a few clicks. The same page adds, updates and removes games later.

The default source lists no game definitions. Games arrive through [extractors](extractors.md), which supply the icons. The catalog tells the user which games have an extractor and helps install it.

## Catalog

The default source's index (`default-source/index.json`) gains an `extractors` list. The default source's catalog is always used. A source the user adds contributes its catalog only after the user confirms when adding it, and removing the source removes its entries. When several sources list one game, the default source wins, then the source added first. Install reviews name the offering source and the download host. An index on the user's disk may point `archive.url` to a file beside it; remote indexes need HTTPS.

| Field | Use |
|---|---|
| `gameId`, `name` | The game. |
| `sourceId` | Folder the extractor writes in the drop folder. Matches the entry to a discovered source. |
| `version` | Latest extractor version. |
| `download` | HTTPS URL of the latest archive. |
| `guide` | HTTPS URL of the user guide. |
| `art` | Optional HTTPS URL of the card image. |
| `watch` | Optional folders per OS (`windows`, `linux`) where the extractor writes when it cannot use the drop folder. Scanned only after the user installs the extractor. |
| `install` | Optional list of [install recipes](#install-recipes). |

Adding a game or announcing an update edits the default index only. Update `version` and the recipe `sha256` together on each extractor release.

Extractors write `extractor.version` into their `index.json`. The app compares it with the catalog `version` to show Update available. Without the field, the row shows Installed with no update check.

First entry: FOUNDRY, [`factory-planner-extractor-foundry`](https://github.com/caneva20/factory-planner-extractor-foundry). Satisfactory is added when its extractor ships (tracked under #78).

Check before publishing the new field to `master`: the app reads that index from `master`, so confirm 0.1.0 ignores unknown properties. If it rejects them, add the field to the schema first and populate it after the next release.

## Detection

The app watches the drop folder, plus the `watch` folders of each installed extractor, read from the current catalog. A folder that does not exist yet is picked up when the registrations change or on Reload. Removing the install stops the watching. When a source's `index.json` is written, it rescans the discovered sources after a debounce of about 1 second. The rescan covers every discovered source because a scan is cheap and keeps removals in step. Extractors write `index.json` last, so the write marks a finished export. Reload in Sources stays as a manual fallback.

## Install recipes

A recipe is a list of steps from a fixed vocabulary. The app runs no game-specific code. A game that needs a step outside the vocabulary has no Install button and keeps Download and Guide.

```json
"install": [
  {
    "requires": 1,
    "locate": { "steam": { "appId": 983870 } },
    "archive": { "url": "https://…/FactoryPlannerExtractor.zip", "sha256": "…" },
    "extractTo": "Mods",
    "launch": { "steam": { "appId": 983870 } }
  }
]
```

### Recipe versions

The vocabulary has an integer version. Each app release supports every vocabulary version up to its own. Each recipe declares the version it needs in `requires`.

- An entry can list several recipes. The app uses the recipe with the highest `requires` it supports.
- A new step raises the vocabulary version. Add a recipe that uses it and keep the older recipe, so older apps can still install that game.
- Raising one game's recipe does not affect other games' recipes.
- When no recipe is supported, the row shows Download and Guide and says that a newer Factory Planner adds Install.
- A recipe with an unknown step or field is unsupported as a whole. The app never runs part of a recipe.

| Step | Behavior |
|---|---|
| `locate.steam` | Reads the Steam libraries for the app ID, including native, Flatpak and Proton installs. If the game is not found, the user picks the game folder. |
| `archive` | HTTPS download. `sha256` is required. |
| `extractTo` | Path relative to the game folder. It must stay inside it. |
| `launch.steam` | Start game through `steam://run/<appId>`. |

Locators for GOG and Epic, mod-loader steps and automatic version lookup are deferred. Add a step to the vocabulary only when a game needs it.

## Consent

Actions fall into three classes.

| Class | Examples | Rule |
|---|---|---|
| Read-only | Locate the game, read Steam libraries, compare versions, read install records | Runs without a prompt. |
| File changes | Download, verify, extract, replace, remove | The app builds an action plan and shows it as a review table. One Approve runs the whole batch. |
| External launch | Start game, open a link in the browser | Always its own button. Never part of a batch. Install never launches the game. |

Review for Install, Update and Remove ([mockup](mockups/install-review.html)): a dialog with the game folder and a short Action / What table in plain words. It lists only the major actions, with no sizes, hashes, file counts or per-file rows.

| Action | What |
|---|---|
| Download | FOUNDRY extractor 0.1.0 from GitHub |
| Add | The extractor to Mods |

- Update lists Download and Replace. Remove lists one Delete row for the files the extractor installed.
- The full path of the game folder is shown once, above the table.
- The table is built from a plan object. The executor runs exactly that object and does not re-derive steps from the recipe.
- An approval covers one plan, once. There is no "don't ask again".
- The download starts after Approve, into a temporary folder, and is verified before the game folder is touched. A failure at that stage leaves the game folder unchanged.
- The executor stops before changing anything if the run differs from the review: hash mismatch, a changed target folder, files that are not in the install record and would be overwritten, or a locked file because the game is running. A warning explains the stop and the user reviews again. The mockup covers the changed folder and the running game.
- The extract path must resolve inside the game folder. Installs go only into a folder the app located or the user picked.

## Install records

Install records live in `installs.json` in the settings directory. The first version holds only the `gameId`: Install records it and starts watching the extractor's `watch` folders, and Remove deletes the record without touching game files. The install action adds the version, game folder and file list below.

The app stores, per installed extractor, the game folder, the version and the list of installed files, in application-local data. Update replaces those files. Remove deletes only those files.

## UI

- **Games screen** inside Home, opened from a `Games` button in Home's header. One card per catalog game: `art` on top, or the game's initial without it, then name, status and actions. Each card has one primary action.
- **Home** shows the same list as its empty state while no game definitions are available. It returns to normal once a game is installed.
- **New factory** opens the Games screen when no game definitions are available, instead of "Can't load game definitions". The New Factory dialog has a `Get more games…` button, which opens the Games screen.

The [games study](mockups/games.html) is the approved layout: cards, with the primary button, Guide and the ⋯ menu below.

Each card has one primary button, a Guide button and a **⋯** menu on the right. The menu holds the rarely used actions and is hidden when it would be empty.

| Status | Primary | Menu |
|---|---|---|
| Not installed, installable | Install | Download zip |
| Not installed, no recipe | Download | none |
| Installed by the app | Start game | Reinstall, Remove |
| Update available | Update | Remove |
| Installed, no recipe | none | none |

A game with a recipe counts as installed only when the app has an install record. A leftover export alone shows Not installed with Install. Installing over files the app did not install stops first, then reviews replacing exactly those files.

Layout and copy go to the user for approval before implementation. The page reuses existing components and adds no styling.

## Delivery order

1. **Add the extractor catalog to the source index.** Schema, docs, the FOUNDRY entry, validation tests and the 0.1.0 compatibility check.
2. **Detect extractor exports without a restart.** Folder watcher and per-source rescan.
   **Record installed extractors and watch their folders** (#95). The `watch` field replaces `integrations`; Install and Remove manage `installs.json`.
3. **Add the Games screen and the Home onboarding state.** Entries with Download and Guide and their statuses.
4. **Record the extractor version and show updates.** The `extractor.version` contract field, the Update available status, and an issue in the FOUNDRY repository to write the field.
5. **Run install actions through a reviewed action plan** (#91) and
6. **Install, update and remove extractors from the catalog** (#92) ship together: recipe versions and selection, recipe to plan to review to execute, single-use approval and stop-on-change, Steam locator, folder-pick fallback, verified download and extract, install records, and the Start game button.
7. **List supported games in the README.** Supported-games table with download and guide links, and the getting-started steps. Update the FOUNDRY README's Reload step once the app release includes detection.

The Satisfactory extractor is a separate issue under #78. It needs only a catalog entry when it ships.

## Verification

- Non-UI tests: schema and catalog validation, recipe selection by `requires`, rejection of recipes with unknown steps, recipe validation (hash, path containment), Steam library parsing, action plans and approval, install records.
- Headless state assertions for the Games screen and the Home state. No new snapshot baselines.
- Manual check of the FOUNDRY install on Linux (Proton) and Windows.

## Deferred

- GOG and Epic locators.
- Mod-loader steps.
- Automatic extractor version lookup.
- App update checker and auto-updater: a separate epic. Once it exists, the "newer Factory Planner adds Install" message links to it.
- Release of these changes.
