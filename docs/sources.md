# Sources

Add an HTTPS URL or local `index.json` in Settings → Sources. One index can offer
definitions, icon packs, or both. The app stores registrations and cached indexes
in application-local data, outside factory folders.
[Extractors](extractors.md) covers sources written by game mods and tools.

```json
{
  "schemaVersion": 1,
  "id": "community",
  "name": "Community content",
  "iconPacks": [
    { "url": "packs/original/pack.json" },
    { "url": "https://example.org/artwork/pack.json" }
  ]
}
```

Add the `games` array from the [definition contract](game-definitions.md) to offer
definitions alongside packs. Both arrays default to empty, but an index must
declare at least one of `games`, `iconPacks`, or `extractors`. Every pack reference has a `url` pointing to an
[icon-pack manifest](icon-packs.md). Pack manifests and game definitions remain
separate files; indexes only advertise them.

Relative pack URLs resolve against the index. Local references must remain inside
the index directory and cannot traverse symbolic links beneath it. Absolute pack
URLs must use HTTPS; online sources cannot reference local files. Duplicate pack
locations within an index are rejected. Source indexes have an 8 MiB limit;
individual packs retain their own manifest and image limits.

## Extractors

An index can list `extractors`: the catalog of game extractors a user can
download.

```json
"extractors": [
  {
    "gameId": "foundry",
    "name": "FOUNDRY",
    "sourceId": "factory-planner-extractor-foundry",
    "version": "0.1.0",
    "download": "https://example.org/releases/v0.1.0/FactoryPlannerExtractor.zip",
    "guide": "https://example.org/foundry#readme",
    "watch": {
      "windows": ["%APPDATA%/FoundryPlannerExtractor"],
      "linux": ["~/.local/share/FoundryPlannerExtractor"]
    }
  }
]
```

| Field | Use |
|---|---|
| `gameId`, `name` | The game. `gameId` is unique within the index. |
| `sourceId` | Folder the extractor writes in the drop folder. |
| `version` | Latest extractor version, as dotted numbers. The app compares it with the `extractor.version` in the extractor's export. |
| `download`, `guide` | Absolute HTTPS URLs. |
| `art` | Optional HTTPS URL of the image on the game's card. Without it, the card shows the game's initial. |
| `watch` | Optional folders per OS (`windows`, `linux`) where the extractor writes, for mods that cannot write to the local-sources folder. The app scans them only after the user installs the extractor. |

Watch folders must be absolute local paths: rooted at `~`, a `%VARIABLE%`, `/`, or a
drive letter. Network (UNC) paths are rejected. See [extractors](extractors.md) for how
the folders are scanned.

### Install recipes

An optional `install` list adds an Install button for Steam games. Each recipe is one object:

```json
"install": [
  {
    "requires": 1,
    "locate": { "steam": { "appId": 983870 } },
    "archive": { "url": "https://example.org/releases/v0.1.0/FactoryPlannerExtractor.zip", "sha256": "…" },
    "extractTo": "Mods",
    "launch": { "steam": { "appId": 983870 } }
  }
]
```

| Field | Use |
|---|---|
| `requires` | Step vocabulary version the recipe needs. This app supports version 1. The app uses the supported recipe with the highest value. |
| `locate.steam.appId` | Steam app ID used to find the game folder. |
| `archive` | HTTPS `url` of a zip and its lowercase `sha256`. |
| `extractTo` | Folder inside the game folder that receives the zip's contents. No `..`, no leading `/`. |
| `launch.steam.appId` | Optional. Enables the Start game button. |

A recipe with an unknown field or step, or an invalid value, is skipped as a whole. With no usable recipe the card keeps Download and Guide. See the [catalog plan](game-catalog-plan.md) for the consent rules.

The default source's catalog is always used. A source you add contributes its
catalog after you confirm, when adding it, that it may install extractors. A source
that starts listing extractors after it was added stays unapproved until you add it
again. When several sources list the same `gameId`, the default source wins, then the
source added first.

A recipe's `archive.url` must be an absolute HTTPS URL. An index on your own disk may
also use a path relative to the index file, such as `sample-extractor/Sample.zip`.

## Lifecycle

- **Add:** validate the index and load every referenced pack before publishing
  the registration. Adding the same normalized index location twice is rejected.
- **Refresh:** load the index and its packs again. Invalid or inaccessible
  manifests and cancellation leave the previous registration and selections
  intact. Individual unavailable images retain the pack's partial-load behavior.
- **Remove:** stop advertising the source's definitions and packs. Existing
  factories keep their embedded definitions. Selections for packs no longer
  advertised by any source are cleared; cached snapshots remain.

Definition discovery and the pack selector use the same registrations. Cached
indexes and packs can be listed offline after restart. The default source is
always registered and cannot be removed. If the registry lacks it, the app adds
it back on start.

An unreadable or invalid local registry is reported in Sources. Source changes
are blocked rather than overwriting that file.

Factories choose compatible packs independently. Refreshing a source updates its
available packs but does not replace selected snapshots. Users apply an updated
pack through the factory selector. A pack referenced by multiple sources is
listed once by manifest location; refreshing it updates that offering across
all sources without changing pinned selections.

Pack compatibility still targets the definition source's absolute index location
and exact game/version/variant. Combining a pack and definitions in one index does
not select the pack automatically.

There is no migration of old repository or direct-pack registrations. Sources use
the unified index format; direct pack manifests are not accepted by Add source.
