# Game extractors plan

Detailed source for the game extractors epic. Child issues state their objective,
dependencies, and observable boundary, and reference this plan.

## Goal

Users run an extractor for their game and open Factory Planner. The extracted
definitions are available with no Add source step. Extractors are open source,
and anyone can write one by following the same conventions.

## Extractor contract

An extractor is any game mod or tool that writes a valid source folder: a
[source index](sources.md), its [game definitions](game-definitions.md), and their
icons. Game mods are preferred where the game supports them, because they read the
game as loaded, including other mods. The user runs the extractor in the game and
chooses the variant name there.

- Output layout: `<drop-folder>/<source-id>/index.json`, with definitions and
  icons below that folder.
- Write order: definitions and icons first, `index.json` last. A load during an
  export then fails the hash check and keeps the previous version.
- Icons go in the definition whenever the extractor can read them. They are not
  a user option.
- IDs stay stable once published. `revision` increases when content changes.
- Each extractor owns one folder with one index listing every version and variant
  it has exported. An export replaces only its own entry and files, so the index
  location stays stable for factories that recorded it.

The contract and schemas live in this repository and version with the app. The
contract is documented in [extractors.md](extractors.md).

## App behavior

- **Drop folder:** `<settings directory>/local-sources/`, next to `sources.json`.
- **Watch folders:** an optional `watch` list on an extractor's catalog entry in the
  default source's index (`default-source/index.json`), with extractor folders per
  OS, including Proton prefix paths for Windows games on Linux. They cover games
  whose mods cannot write to the drop folder, and change without an app update. The
  app scans them only for installed extractors. Only the default source contributes
  folders. Watch folders run no game-specific code.
- **Scan:** on startup the app scans the drop folder and the watch folders of installed extractors,
  and registers each `<source-id>/index.json` it finds.
- **Reload:** Sources has a Reload action that rescans and refreshes discovered
  sources.
- **Discovered sources:** listed in Sources with a loaded-at timestamp. They
  cannot be removed or hidden; deleting the files removes them on the next scan.
  A failed load keeps the previous registration and reports the error on the row.
- Factories keep their embedded definitions when a discovered source changes or
  disappears.

## Repositories

- **This repository:** the extractor contract and the app behavior above.
- **Base repository:** [`factory-planner-extractor-template`](https://github.com/caneva20/factory-planner-extractor-template),
  a template repository with an example output and AI skills for writing an
  extractor. It links to the contract here rather than copying it. Game
  repositories are named `factory-planner-extractor-<game>`.
- **One repository per game extractor.** Each owns its build, release, and mod
  portal publishing.

## Delivery order

1. Document the extractor contract.
2. Discover extracted sources in the drop folder on startup.
3. Reload discovered sources from Sources.
4. Scan the watch folders of installed extractors.
5. Create the base repository with the template and skills.
6. Build the FOUNDRY extractor mod,
   [`factory-planner-extractor-foundry`](https://github.com/caneva20/factory-planner-extractor-foundry).
7. Build the Satisfactory extractor, `factory-planner-extractor-satisfactory`, and
   add it to the [game catalog](game-catalog-plan.md).

FOUNDRY is the first game. Its mod supersedes `fp-extractor-foundry`, whose mapping
rules carry over. The mod includes icons. Under Wine or Proton it writes to the
Linux drop folder through the `Z:` drive, so FOUNDRY needs no `watch` folders.

## Verification

- App slices: core tests for scanning, registration, failed loads, and write-order
  safety; headless state assertions for the Sources rows and Reload.
- FOUNDRY: the mod's output loads through the drop folder under Proton and validates
  against both schemas.

## Deferred

- File watcher for live reload.
- Hide or remove for discovered sources.
- Validator CLI, conformance fixtures, and shared writer libraries.
- Further games, including Factorio.
