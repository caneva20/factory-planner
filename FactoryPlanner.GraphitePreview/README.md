# Graphite Avalonia preview

Avalonia galleries for new and revised Factory Planner mockups. Use the preview
for design review and keep existing HTML studies as historical references.
Keep alternatives only while a design is under review. Once a version is chosen,
remove the rejected alternatives from the gallery.
The preview uses shared UI controls and styles with sample data. It does not
open factories or write plans.

```sh
dotnet run --project FactoryPlanner.GraphitePreview/FactoryPlanner.GraphitePreview.csproj
```

Open the node window directly with:

```sh
dotnet run --project FactoryPlanner.GraphitePreview/FactoryPlanner.GraphitePreview.csproj -- --nodes
```

Open the supply and target node study directly with:

```sh
dotnet run --project FactoryPlanner.GraphitePreview/FactoryPlanner.GraphitePreview.csproj -- --endpoints
```

The navigation buttons open these galleries:

- Controls, including fields, dropdowns, switches and slider variants.
- Field studies, with recessed inputs, search and filter, validation, and a dropdown inside a dialog.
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
- Endpoints, with compact supply and goal nodes beside a recipe. Open a rate
  flyout to click a preset, drag the slider, or type a rate. Press Enter to confirm
  and close the flyout. Turn off Unlimited to set a supply limit.
  Supply and goal ports show the sample flow. Click a port to highlight its connection.
- Power (`--power`), with recessed, item-tinted ports pinned below the node
  header and plan totals for unconnected power.

Marked sliders snap while dragging. Numeric entry accepts values between marks.

Run the isolated headless checks with:

```sh
dotnet test FactoryPlanner.GraphitePreview.Tests/FactoryPlanner.GraphitePreview.Tests.csproj
```

Review captures in `/tmp/opencode/graphite-preview/`. These are inspection
artifacts, not approved production snapshots.

Node artwork in `Assets/Nodes/` is placeholder art for the preview, not
application artwork.
