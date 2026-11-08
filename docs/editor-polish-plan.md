# Editor polish plan

Status: draft. Mockups live in `docs/mockups/editor/` (open `index.html`). Update this file when a direction is chosen.

## Goal

Make the plan editor screen read as one coherent desktop tool: Plans panel, canvas controls and nodes share the Home visual language (flat, compact, tokens from `Colors.axaml`) in both themes, and work at the 720px minimum width.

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
- Orientation is per node: horizontal has inputs left and outputs right, vertical has inputs on top and outputs at the bottom. Rotate with `R` or a context menu entry.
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
