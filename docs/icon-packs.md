# Icon packs

Icon packs replace item, machine, and recipe icons without modifying definitions.
The core API supports local manifests and HTTPS manifests. Selection UI and the
standalone game extractor are not implemented.

## Manifest

```json
{
  "schemaVersion": 1,
  "id": "sample-icons",
  "name": "Sample Icons",
  "icons": {
    "metal": "icons/plate.png",
    "furnace": "https://example.org/icons/furnace.svg"
  },
  "mappings": [
    {
      "target": {
        "source": "https://example.org/definitions/index.json",
        "game": "sample-game",
        "version": "1.0",
        "variant": "standard"
      },
      "items": {
        "plate": "metal"
      },
      "machines": {
        "smelter": "furnace"
      },
      "recipes": {
        "smelt": "furnace"
      }
    }
  ]
}
```

`icons` maps pack-owned keys to image locations. Each mapping maps definition
entity IDs to those keys. Item, machine, and recipe IDs have separate namespaces.
Keys and entity IDs are case-sensitive. Missing mapping dictionaries default to
empty.

A pack can contain mappings for multiple definition sources with different IDs,
reusing the same images. Targets match the absolute repository index location and
the exact game, version, and variant. They do not match repository display names,
definition revisions, or hashes. Relative source locations are not supported.
There are no wildcards or automatic name matching. Duplicate targets and
references to unknown pack keys are invalid.

Definition revisions within a target share a selection. New or unmapped IDs fall
back individually; generators must update mappings when a definition changes the
meaning of an existing ID.

## Locations and limits

- Local manifest paths and file URIs are accepted.
- Relative local image paths must stay inside the manifest directory and cannot
  traverse symbolic links beneath that directory.
- Online manifests and absolute image URLs must use HTTPS.
- Relative online image URLs resolve against the manifest URL.
- Online packs cannot read local files.
- Images use the existing PNG/SVG format detection and 64 KiB per-image limit.
- Manifests are limited to 1 MiB and 4,096 icon entries.
- Loaded images are limited to 32 MiB in total.

Missing, inaccessible, unsupported, oversized, or unsafe individual icons are
reported by pack key in `SkippedIcons`. Other images remain usable. Invalid
manifests, unsupported schemas, and an exceeded total image budget fail the load.
Cancellation propagates to the caller.

## Core API

```csharp
var client = new IconPackClient(contentReader);
var store = new FileIconPackStore(localIconPackDirectory);

var pack = await client.LoadAsync(manifestLocation, cancellationToken);
var snapshotId = store.Store(pack);
store.Select(definition.Source, snapshotId);

var selected = store.TryLoadSelected(definition.Source);
if (selected is not null) {
    var resolver = new IconPackResolver(selected, definition.Source);
    var icon = resolver.Resolve(IconEntityKind.Item, itemId, existingDefinitionIcon);
    var coverage = resolver.Coverage(definition.Bundle.Definition);
}

store.ClearSelection(definition.Source);
```

`Select` requires a compatible cached pack. There is one selection per repository
location/game/version/variant. Coverage counts definition entities whose mapped
pack images loaded successfully.

Resolution returns the mapped pack image, then the caller-provided definition
image, then `null`. The caller retains its existing fallback when the result is
`null`.

Snapshots contain the manifest and loaded image bytes. They are content-addressed,
verified on read, and written atomically. Reading a selection never fetches the
original manifest or images. Missing or corrupt snapshots return no selection.
Clearing a selection retains the cached snapshot.

Keep the store in application-local data, outside workspace folders and definition
repositories. It is not wired into workspace persistence, sharing, or UI rendering.

Updates are explicit: load, store, then select a new snapshot. Failures before
selection leave the previous selection intact. A partially loaded pack can be
selected; callers should present its skipped icons and coverage before replacing
an existing selection.

## Generator boundary

The future standalone generator writes a local manifest, images, and explicit
mappings for supported definition sources. It does not need to run inside the
planner. The pack format contains no executable code or extraction instructions.
Each game integration remains responsible for permissions and extraction behavior.
