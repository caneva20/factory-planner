# Icon packs

Icon packs replace item, machine, and recipe icons without modifying definitions.
The core API supports local manifests and HTTPS manifests. Settings manages
[source indexes](sources.md) that reference packs; workspace settings selects a
pack for the factory. Direct pack manifests cannot be added as sources. The standalone game
extractor is not implemented.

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

Compatibility is checked against the factory's current definition source.
New or unmapped IDs fall back individually; generators must update mappings when
a definition changes the meaning of an existing ID.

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
var store = new FileIconPackStore(localIconPackDirectory);
var sources = new SourceLibrary(
    contentReader, new FileSourceStore(sourceRegistryPath), store, []);
await sources.AddAsync(indexLocation, cancellationToken);
var library = sources.IconPacks;
var source = library.ListSources().Sources.Single();
var listing = library.ListSources();

using var icons = new FactoryIconService(factorySession, library);
icons.Select(source);
var icon = icons.Resolve(IconEntityKind.Item, itemId);

var pack = library.TryLoad(source);
if (pack is not null) {
    var resolver = new IconPackResolver(pack, factorySession.Definition);
    var coverage = resolver.Coverage(definitionDocument);
}

icons.ClearSelection();
```

`Select` requires a compatible cached pack from a currently registered source.
There is one local selection per factory ID, independent of other factories using
the same definitions. Moving a factory retains its selection on that machine;
opening a copy with the same factory ID shares the selection. New factory IDs
start without a selection. Selections are not stored inside the factory folder.
Coverage counts definition entities whose mapped pack images loaded successfully.

`FactoryIconService` resolves icons for entities in the factory's current catalog.
It loads the selected snapshot once and raises `Changed` after library operations
or definition changes, so rendering consumers can invalidate their image caches.
Dispose it when closing the factory. Unknown entity IDs resolve to `null`, even
when a pack contains mappings for them.

Resolution returns the mapped pack image, then the caller-provided definition
image, then `null`. The caller retains its existing fallback when the result is
`null`. `FactoryIconService` loads embedded definition images for that fallback;
the lower-level `IconPackResolver` accepts a fallback image from its caller.

Snapshots contain the manifest and loaded image bytes. They are content-addressed,
verified on read, and written atomically. Reading a selection never fetches the
original manifest or images. Missing or corrupt snapshots return no selection.
Clearing a selection retains the cached snapshot.

Keep the store in application-local data, outside workspace folders and definition
repositories. Definition files, factory manifests, and shared workspace contents
are unchanged.

## Source management

`SourceLibrary.AddAsync` imports a local or HTTPS index and all its referenced
pack manifests. Locations are normalized before duplicate detection. Its
`IconPacks.ListSources` returns the packs offered by registered indexes without
contacting their hosts. `TryLoad` returns a cached pack, or `null` when its
snapshot is missing or corrupt. Refresh the containing source to restore it.

`SourceLibrary.RefreshAsync` loads the index and all referenced manifests before
publishing the new source. Failed or cancelled loads leave registrations and factory
selections intact. Refresh does not change factory selections: they remain pinned
until the user selects the refreshed snapshot. Selecting a stale source entry is
rejected so callers must reload their source list.

`SourceLibrary.RemoveAsync` unregisters a source. Packs no longer offered by any
source are removed from the selector and their selections are cleared across
factories, including pinned older snapshots. Shared packs remain available until
their last source is removed. Cached snapshots remain on disk. The icon library's
`Changed` event notifies consumers to reload their local state.

A partially loaded pack can be registered and selected; callers should present
its skipped icons and coverage before replacing an existing selection.

## Planner UI

Settings → Sources contains one list. Enter an HTTPS index URL or a local
`index.json` path, or use Browse. Each row shows definition and pack counts and
offers Refresh and Remove. Refresh explicitly imports the source again. Errors
leave existing sources intact.

Workspace settings → Icon pack lists compatible cached packs and a Definition
icons option that clears the factory selection. Coverage describes the selected
snapshot. When a source is refreshed, an older selected snapshot is labeled
Previous version until the user selects the updated pack. Manage packs opens
Settings → Sources.

Editor nodes, ports, pickers, plan icons, and icon-derived connection colors use
entity-specific presentation keys. These distinguish entities that share the same
original image location and work when definitions provide no icon. The keys are
not written into definitions or plans. Selecting or removing a pack replaces the
presentation cache and refreshes mounted controls without changing plan state or
the viewport. An image that cannot be decoded falls back to the definition image
or built-in glyph.

## Generator boundary

The future standalone generator writes a source index referencing its local pack
manifest, images, and explicit mappings for supported definition sources. It does not need to run inside the
planner. The pack format contains no executable code or extraction instructions.
Each game integration remains responsible for permissions and extraction behavior.
