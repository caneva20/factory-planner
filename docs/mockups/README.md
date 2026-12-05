# Historical graphite UI studies

This index records earlier HTML studies and their design decisions. Create new and revised mockups in [Graphite Preview](../../FactoryPlanner.GraphitePreview/README.md).

- [Component gallery](components.html): palette, actions, fields, switches, sliders, dropdowns, lists, feedback, dialogs, menus, and editor specimens.
- [Plan settings](plan-settings.html): approved create/edit dialog with icon-led mode choices, plain-language objectives, and a fixed goal for capacity-based plans. Includes missing-name validation and the existing light-theme palette. Preview controls do not save files.
- [Unsaved changes](unsaved-changes.html): approved dialog for quit, close factory, open factory and trash plan. Names the interrupted action, lists affected plans as Draft or Changed, and adds a Discard note only when trashing a plan. Preview actions do not save or discard anything.
- [Sidebar](sidebar.html): approved. expanded and collapsed sidebar. Bottom icon-bar navigation. Plan rows state Unsaved, Draft, Version differs and problems; an unsaved bar offers Save All; long lists get filter and sort. Workspace settings is a compact label/value list with Retarget and the revision check and Update. The collapsed button shows an unsaved count and an update dot. Includes the optional background update-check setting. Preview actions change nothing.
- [Information and errors](information.html): approved. one dialog for errors, results, Help and About. Kind icon beside the heading, selectable fact rows for reasons, paths and revisions, a two-column Help reference, and an About card. Preview actions change nothing.
- [Confirmations](confirmations.html): approved yes/no dialog for trash, remove reference, save before export or clone, import mismatch, open copied or retargeted factory, and definition update. Question as heading, consequences as muted note, labelled fact rows for the new factory and the definition update, amber for removals. Preview actions change nothing.
- [Home](home.html): layout B is approved: a compact Continue strip above the recent factories list. Layouts A and C are alternatives. Preview changes stay in memory and do not open or forget factories.
- [Rename](rename.html): approved shared plan/factory dialog with selected current text, unchanged-name detection, and adjacent empty-name validation. Preserves duplicate names and case-only edits. Preview changes stay in memory and do not rename files or folders.
- [Application settings](settings.html): approved General, Canvas, Definitions, and Advanced composition with compact label/control rows, immediate updates, and dependency help for connection bundling. The production Settings window uses this design. The HTML simulates preferences and repository states without saving files.
- [Workspace](workspace.html): approved layout A with an integrated plan sidebar, compact context header, selectable game icons, merged Workspace settings, and bottom-right zoom controls. Application settings, including Theme, belong in File. Layouts B and C are discarded.
- [Install review](install-review.html): proposal for Install, Update and Remove: the game folder and a short Action / What table in plain words, plus a warning notice for a stopped run. Preview actions change nothing.
- [Games](games.html): layout B is approved: one card per catalog game on a Games screen opened from Home, and on Home while no game is available. Cards show the catalog `art` or the game's initial. The stage switch shows the #89 actions (Download, Guide) and the later ones (Install, Update, Start game, Reinstall, Remove). The Card actions switch compares the current all-buttons card with three proposals: B primary, Guide and a More menu; A primary and a More menu; C primary and a Details dialog. Layout A is an alternative. Preview actions change nothing.
- [App update](app-update.html): proposal for #98. The Home update notification in two layouts (A: notice and button side by side; B: button inside the notice), its states, and the Settings General "App updates" section, whose check result shows in the Version row so the page does not shift. Preview actions change nothing.
- [Node study](index.html): node geometry, attached port tabs, compact and expanded states, horizontal and vertical orientations, and flush body/port selection. Use the default **Graphite industrial** style. The alternate Factorio treatment is comparative, not an approved replacement palette.

Use a current Chromium-based browser to inspect the gallery's styled native dropdown lists. Its `appearance: base-select` treatment is browser-dependent; it describes the desired Avalonia popup appearance, not a browser requirement for the application.

The component gallery's solid-fill treatment is authoritative for shared materials. The node study supplies geometry and port behavior; do not carry older shading or alternate styles into shared controls.

## Approved decisions

- Solid graphite fills, steel framing, subtle edge highlights, and restrained header ribs. No surface shading gradients or excessive stacked depth.
- Amber primary actions and flush selection, with separate diagnostic treatments and distinct keyboard focus.
- One boolean-setting appearance, the Autosave-style rectangular switch, including disabled states.
- Sliders with independently optional numeric entry and clickable snapping marks. Dragging settles on marks; typed values may fall between marks when the setting permits it.
- Themed dropdown option lists, including those inside dialogs, rather than only themed closed fields.
- Nodes and port tabs align to a common grid in both orientations, without visible IN/OUT labels. Body and ports use the same flush selection treatment.

## Unapproved studies

- [Recipe and boundary pickers](picker-grid.html): one item-grid pattern for Add node, Change recipe, External supply and Production goal. Recipe picker: machine dropdown beside search, a tile grid with External supply and Production goal as the first tiles, and a two-column inputs and outputs card. Boundary editor: item grid with a selected-item row, Unlimited switch, and the shared slider with snap points and numeric input. Preview actions change nothing.

- [Plan icon picker](plan-icon-picker.html): approved. icon tile grid with amber selection, name tooltips, search, All/Items/Recipes/Machines segments, and an empty state. Preview actions change nothing.



- [Keybindings settings](keybindings.html): three layouts for the Keybindings page. Layout C (compact table with keycaps, filter, Reset all and hover actions) was chosen for the production page. Shortcuts are simulated and not saved.
- [Planner diagnostics](diagnostics.html): contextual details with 6 px severity dots and an invisible 20×20 px hover area centered on each marker. Errors use a red square. Product icons and item-colored sockets stay unchanged. Details appear after a 450 ms hover near the marker, or on keyboard focus of its port. The rest of the port does not trigger details. Details and markers ignore pointer input; pressing or dragging dismisses details. Ports do not open diagnostic dialogs. Headers show node-wide problems. Plan-wide problems and calculation state stay in the footer; footer details retain Previous/Next. Includes warning, error, pending-result, definition, and field-validation scenarios. Static study only; cause identification and canvas performance remain separate work.
- [Layout and overlay gallery](layouts.html): interactive windows, containers, split panes, inspector tabs, modals, popups, menus, progress, recovery, and empty results. These proposals await review and do not extend the approved standard. Window behavior is a browser simulation, not OS integration or application behavior.
- [Add node](add-node-tier.html): approved picker with one tile per recipe and a footer machine dropdown beside Cancel and Add recipe. Layout A is approved.

## Reference boundaries

The HTML and its example data are documentation, not production UI. No settings, game support, control APIs, or new notice severity variants are introduced by these specimens. Do not port their DOM implementation into Avalonia or add a second component library.

The studies use a 24px demonstration grid. Preserve the application's documented 25px editor grid unless a separate grid-contract change is approved. The gallery's narrow layout is a web stress test, not a replacement for the application's 720px minimum size.

[DESIGN.md](../../../DESIGN.md) defines the standard and [the component guide](../../ui-components.md) defines existing implementation owners. The older `home/` and `editor/` mockup folders are historical where they conflict with this approval.
