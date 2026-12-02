# Extractors

An extractor is a game mod or tool that reads a game's data and writes a
[source](sources.md) folder: an index, its [game definitions](game-definitions.md),
and their icons. The [extractor template](https://github.com/caneva20/factory-planner-extractor-template)
has an example output and AI skills for building one. Factory Planner registers these folders without an Add source
step. Prefer a game mod where the game supports one: it reads the game as loaded,
including other mods.

The app discovers the drop folder on startup, then watches the folders that
exist. Writing a source's `index.json`, or removing a source folder, rescans about
a second later, so exports appear without a restart. Extractors write `index.json`
last. Reload in Sources rescans on demand: new folders appear, deleted folders
disappear, and timestamps update.

An extractor that cannot write to the drop folder lists `watch` folders in its
catalog entry in the default source's [index](sources.md#extractors). The app scans
those folders only for extractors the user installed from the Games screen, and
stops when the user removes the install. Install records are kept in
`installs.json` in the settings directory. The folders are read from the cached
catalog, so a corrected path takes effect without reinstalling. Sources found there
behave like drop-folder sources.

## Locations

Extractors write to the drop folder, inside the app's settings directory:

| OS | Drop folder |
|---|---|
| Linux | `$XDG_CONFIG_HOME/FactoryPlanner/local-sources/`, by default `~/.config/FactoryPlanner/local-sources/` |
| Windows | `%APPDATA%\FactoryPlanner\local-sources\` |

Some games cannot write there: their mod API restricts file access, or the game
runs under Proton or Wine and sees a different file system. Their catalog entry
lists `watch` folders per OS, including Proton prefix paths. An extractor for such
a game writes to one of them instead. The app scans watch folders the same way as
the drop folder and runs no game-specific code. No catalog entry lists watch
folders yet.

On startup, the app registers each `<source-id>/index.json` directly inside a
scanned folder. Discovered sources show when they were loaded and cannot be
removed. A source that fails to load keeps its previous registration and shows the
error. Deleting the folder removes the source on the next startup. A source added
by hand at the same location stays a manual registration and is not rescanned.

## Layout

Each extractor owns one folder, named after its index `id`:

```
local-sources/<source-id>/index.json
local-sources/<source-id>/<game>/<version>/<variant>.json
local-sources/<source-id>/<game>/<version>/icons/<variant>/<kind>/<id>.png
```

Only `index.json` has a fixed location. The other paths are a convention. Keep icons
under the variant so variants of one version do not overwrite each other's art.
Relative locations must stay inside the folder and cannot traverse symbolic
links.

Choose a source ID that no other extractor is likely to use, such as the
extractor's repository name.

## Exports

Factories record the index location of their definition source, and update
checks match it. Keep the folder and `index.json` at the same path across
exports.

Declare the extractor's own release in the index, so the Games screen can show
Update available when the catalog lists a newer one:

```json
"extractor": { "version": "0.1.0" }
```

The version is dotted numbers such as `0.1.0`. The app compares it with the
catalog `version`; a value that is not dotted numbers, or no field, shows
Installed with no update check. Write it on every export.

The index lists every version and variant the extractor has exported. Each
export:

1. Reads the existing `index.json`, if any.
2. Writes the definition and icons for the exported game, version, and variant.
3. Replaces only that entry in the index. Other versions and variants stay.
4. Increases the entry's `revision` when the definition's SHA-256 changed, and
   keeps it otherwise.
5. Writes `index.json` last.

Write each file to a temporary name in the same directory, then rename it over
the target. An index read during an export then either matches the previous
definitions or fails its hash check, and a failed load keeps the previous
registration. Icons are not hashed, so a load during an export can pick up new
icons with the previous definition.

Let the user name the variant, so a modded game does not overwrite `vanilla`.

## Content

- Follow the [definition contract](game-definitions.md), including its
  semantic rules and [ID stability](game-definitions.md#identity-and-stability).
  IDs come from game identifiers and never change once published.
- Include icons whenever the extractor can read them. Icons are SVG or PNG files
  of at most 64 KiB.
- Write data only. Sources contain no scripts or extraction instructions.
