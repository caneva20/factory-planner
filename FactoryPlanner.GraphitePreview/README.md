# Graphite Avalonia preview

Standalone mockup windows for reviewing the graphite component reference in native
Avalonia. This project has no reference to the production app and does not read
settings, open factories, write plans, or change production styles.

```sh
dotnet run --project FactoryPlanner.GraphitePreview/FactoryPlanner.GraphitePreview.csproj
```

The navigation buttons open three preview windows:

- Controls, including fields, dropdowns, switches and slider variants.
- Containers and lists, including plan selection, notices and an empty state.
- Dialogs and overlays, including real modal dialogs and a context menu.

The source reference is `docs/mockups/graphite/components.html` with both its base
and industrial stylesheets. The unapproved layout gallery is not implemented.
All data and actions are demonstration-only. The preview does not change the main
application. Marked sliders snap while dragging; numeric entry accepts values
between marks.

Run the isolated headless checks with:

```sh
dotnet test FactoryPlanner.GraphitePreview.Tests/FactoryPlanner.GraphitePreview.Tests.csproj
```

Review captures in `/tmp/opencode/graphite-preview/`. These are inspection
artifacts, not approved production snapshots.
