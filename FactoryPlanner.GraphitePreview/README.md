# Graphite Avalonia preview

Standalone mockup windows for reviewing the graphite component reference in native
Avalonia. This project has no reference to the production app and does not read
settings, open factories, or write plans. It source-links the production
`FactoryPlanner.UI/Styles/NodeCountStyles.axaml` stylesheet without an app or solver
dependency.

```sh
dotnet run --project FactoryPlanner.GraphitePreview/FactoryPlanner.GraphitePreview.csproj
```

Open the node window directly with:

```sh
dotnet run --project FactoryPlanner.GraphitePreview/FactoryPlanner.GraphitePreview.csproj -- --nodes
```

The navigation buttons open four preview windows:

- Controls, including fields, dropdowns, switches and slider variants.
- Containers and lists, including plan selection, notices and an empty state.
- Dialogs and overlays, including real modal dialogs and a context menu.
- Nodes, with one isolated body-and-ports component, sample recipes, four flow
  directions, long names and selection. Rendering stays at actual size.
  Click or Tab into the machine count to edit it. Enter or blur commits; Escape
  reverts. Valid counts are above zero and at most 1,000,000. Editing changes
  preview state only and does not recalculate the sample rates.
  A small amber dot marks a committed count that differs from the sample default.
  Hover the field for the "Manually set" tooltip. Restoring the default clears it.
  This sample-default comparison belongs to the preview. Production marks every
  authored capacity count, including `1`, and leaves computed counts unmarked.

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

Node artwork in `Assets/Nodes/` is cropped from the locally installed Factorio
base-game icons, copyright Wube Software. It is preview reference material, not
application artwork. The embedded copies need no local game installation at run
time. Review redistribution rights before publishing this preview or its assets.
