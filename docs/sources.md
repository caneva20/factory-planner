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
declare at least one of `games`, `iconPacks`, `integrations`, or `extractors`. Every pack reference has a `url` pointing to an
[icon-pack manifest](icon-packs.md). Pack manifests and game definitions remain
separate files; indexes only advertise them.

Relative pack URLs resolve against the index. Local references must remain inside
the index directory and cannot traverse symbolic links beneath it. Absolute pack
URLs must use HTTPS; online sources cannot reference local files. Duplicate pack
locations within an index are rejected. Source indexes have an 8 MiB limit;
individual packs retain their own manifest and image limits.

## Integrations

An index can also list `integrations`: folders where a game's extractor writes,
for mods that cannot write to the local-sources folder.

```json
"integrations": [
  {
    "gameId": "foundry",
    "windowsFolders": ["%APPDATA%/FoundryPlannerExtractor"],
    "linuxFolders": ["~/.local/share/FoundryPlannerExtractor"]
  }
]
```

Folders must be absolute local paths: rooted at `~`, a `%VARIABLE%`, `/`, or a
drive letter. Network (UNC) paths are rejected. Only the app's default source
contributes folders; integrations in sources you add are ignored. See
[extractors](extractors.md) for how the folders are scanned.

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
    "guide": "https://example.org/foundry#readme"
  }
]
```

| Field | Use |
|---|---|
| `gameId`, `name` | The game. `gameId` is unique within the index. |
| `sourceId` | Folder the extractor writes in the drop folder. |
| `version` | Latest extractor version. |
| `download`, `guide` | Absolute HTTPS URLs. |
| `art` | Optional HTTPS URL of the image on the game's card. Without it, the card shows the game's initial. |

Only the app's default source contributes its catalog; extractors in sources you
add are ignored. See the [catalog plan](game-catalog-plan.md).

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
