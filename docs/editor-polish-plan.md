# Editor polish plan

Status: historical delivery notes. The visual decisions below are superseded by [the graphite design standard](../DESIGN.md) and [the approved studies](mockups/graphite/README.md). The old mockups in `docs/mockups/editor/` remain historical references, not acceptance targets for new UI. Implementation statuses below describe the earlier work and are not a current worktree report.

## Goal

Make the plan editor screen read as one coherent desktop tool. Plans panel, canvas controls, and nodes follow the shared graphite standard in both supported themes and work at the 720px minimum width. Preserve existing product behavior while changing presentation.

## Current visual requirements

- Use solid graphite fills, steel framing, recessed controls, and amber selection. Subtle edge highlights are allowed; shading gradients and detached glows are not.
- Plans selection follows the row edge, not the historical 2px side bar described below.
- Nodes and port tabs share flush, consistent selection. Both orientations align with the application grid; no visible IN/OUT labels are added.
- Use the Autosave-style switch for boolean settings. Slider numeric inputs and clickable snap points are independently optional. Style open dropdowns and menus as well as closed fields.
- The approved HTML is a reference, not evidence of completed Avalonia migration. Follow `docs/ui-components.md` for reuse and `docs/visual-regression-testing.md` for verification.

The remaining sections record the earlier proposal. Their rounded cards, selection rings, and rejected game-panel direction do not override the current requirements above.

## Scope

| Area | Decision |
| --- | --- |
| Plans panel | Redo. Mockup: `plans-panel.html`. |
| Canvas controls (zoom, fit, coordinates) | Redo. Mockup: `canvas-controls.html`. |
| Machine nodes | Implemented, uncommitted. Group output shows a `—` placeholder until rate data exists. Mockup: `nodes-ports.html`. |

## Decisions

- Plans panel: thumbnails variant.
- Canvas controls: side strip.
- Nodes: the first three styles are rejected. Port rows were closest, but nodes need machine controls (below).

## Plans panel

- Each row has a graph thumbnail, the name and a second line (node count).
- A "New plan" bordered button sits in the header.
- Selection is a faint fill with a 2px accent bar, with an accent border on the thumbnail.
- Status glyphs: saved shows nothing, unsaved changes is a filled amber dot, draft is a dashed ring, version mismatch is a warning triangle. Each has a tooltip.
- Truncated names get a tooltip with the full name.
- Unavailable plans keep the reason, Retry and Remove.

## Canvas controls

- A vertical strip on the right edge: zoom in, zoom percentage (click resets to 100%), zoom out, fit to content, grid toggle.
- Coordinates are plain text at the bottom left, in fixed-width monospace fields.

## Machine nodes

Mockup: `nodes-ports.html` (horizontal, vertical, mixed). Direction: flat and simple on the app's own tokens. The game-panel look (bevels, square corners) was rejected as disconnected from the rest of the app.

- A flat card with a 1px border and 7px corners. The selected node gets an accent border and a soft ring.
- A header shows the machine name in muted text. It is not editable and is the drag handle.
- Item slots are small rounded tiles with the item icon. The rate is a number in the bottom-right corner. A short input shows its number in the warning color.
- The machine tile (52px) is accent-tinted and sits between the input and output slots. Clicking it picks the machine and the recipe together. A node without a machine shows "No machine" and a dashed `+` tile.
- A footer holds two editable values: machine count (`×1.5`, decimals allowed) and group output (`60/min`, count x per-machine rate).
- Ports are round dots on the node edge, tinted by direction. An unconnected port is hollow.
- Wires are 2.5px, colored by item, with a small direction arrow. No rate chips.
- Orientation is per node: horizontal has inputs left and outputs right, vertical has inputs on top and outputs at the bottom. Rotate with `R`, flip 180° with `Shift+R`, or use the context menu entries.
- Mirroring is per node and reverses the port order along each side. Toggle it with `M`.
- New nodes take their orientation and mirroring from Application settings, Canvas page.
- In vertical nodes the input slots sit against the top edge and the output slots against the bottom edge. The name, machine tile and footer form a middle block between them.
- Sizes: about 140x102 horizontal and 104x170 vertical.
- Machine and item icons in the mockups are placeholders.

## Deferred

These came up in review and are not decided:

- Grid contrast (fade minor lines, stronger major lines).
- Wire color by item.
- Empty-canvas hint on a new plan.
- Rail tooltips and an active bar on the rail item (the mockups already show the bar).
- Breadcrumb truncation order.

## Delivery order

1. Plans panel (implemented, uncommitted).
2. Canvas controls (implemented, uncommitted).
3. Machine nodes, after the node model supports machine, rate, count and orientation.

Each slice updates the headless visual snapshots (`docs/visual-regression-testing.md`) and `DESIGN.md` where tokens or components change.
