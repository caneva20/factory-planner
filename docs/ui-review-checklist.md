# UI review checklist

Review the main Factory Planner app's windows, pages, dialogs, popups, and
meaningful states. Each checkbox is a separate review item. Check items off after
reviewing and polishing them.

Sections are ordered by estimated prominence and frequency, not usage telemetry.
The order favors the main editing workflow and highly visible surfaces over
occasional setup, exceptional, and error states. States within a section can
appear together. Game data, settings, operating system, and failures affect
which combinations are reachable.

The separate Graphite Preview app is out of scope.

## 1. Plan editor and workspace

Open or create a factory, then select an available plan in the Plans sidebar.

- [ ] **Populated canvas:** open a plan with nodes and connections, or add them.
- [ ] **Empty plan:** create a plan with no nodes. Review the Add production goal action.
- [ ] **No plan selected:** open a factory without an active plan.
- [ ] **Plan loading:** select a plan while its editor is being prepared.
- [ ] **Node selection:** click a node; use Ctrl+click or drag a selection for multiple nodes.
- [ ] **Group selection:** select a node group, including groups with selected nodes.
- [ ] **Connections and waypoints:** hover or select a connection; add, drag, and remove waypoints.
- [ ] **Plan calculation status:** open a plan with calculation notices or errors.
- [ ] **Plan diagnostics popup:** open the status bar's diagnostics control; review Previous, Next, and Review plan settings where available.
- [ ] **Node or port diagnostic popup:** open an issue badge on an affected node or port.
- [ ] **Game-context mismatch notice:** open a plan whose game context differs from the factory.

### Editor pickers and menus

- [ ] **Add-node picker:** double-click empty canvas. Review search, machine filtering, results, and boundary actions.
- [ ] **Connected-node picker:** drag an item port onto empty canvas. Review producer and consumer variants and the boundary action where offered.
- [ ] **Change-recipe picker:** activate the recipe-changing action on a recipe node. Review the current recipe and choices constrained by existing connections.
- [ ] **Machine menu:** open a recipe node's machine menu. Review machine details and Apply to all when available.
- [ ] **Empty-canvas context menu:** right-click empty canvas. Review Undo, Redo, boundary actions, grouping actions, and disabled states.
- [ ] **Recipe output-port context menu:** right-click a recipe output port and review Set production goal.
- [ ] **Node context menu:** right-click a node. Review remove, rotate, flip, mirror, and group actions.
- [ ] **Group context menu:** right-click a group with and without eligible selected nodes. Review Add to group and the Color submenu.
- [ ] **Group color submenu:** open Color on a group and review the choices and selected color.

### Boundary dialogs

- [ ] **Add production goal:** click the empty-plan action, use the canvas context menu, or select the goal action in the node picker.
- [ ] **Add external supply:** use the canvas context menu or the supply action in the node picker.
- [ ] **Set production goal from output:** right-click a recipe output port and choose Set production goal. Review the locked item.
- [ ] **Edit production goal:** edit an existing goal node. Compare connected and unconnected item selection.
- [ ] **Edit external supply:** edit an existing supply node. Compare connected and unconnected item selection.
- [ ] **Boundary search and validation:** search items, produce no matches, and review rate and selection validation in a boundary dialog.

## 2. Workspace sidebar and plan management

- [ ] **Plans sidebar:** open a factory and select Plans.
- [ ] **Collapsed sidebar:** collapse and expand the sidebar; review the unsaved count when present.
- [ ] **No plans:** open a factory without plans.
- [ ] **Plan filter with no matches:** enter a filter that matches no plan.
- [ ] **Plan sort:** use Manual, A–Z, and Unsaved.
- [ ] **Unsaved plans notice:** change a plan and review the count and Save All action.
- [ ] **Plan row:** review selected, unselected, saved, unsaved, and mismatched plan states.
- [ ] **Plan row context menu:** right-click an available plan. Review Rename, Change icon, Settings, Export, and Move to Trash.
- [ ] **Unavailable plan row:** open a factory with an unavailable plan reference. Review its reason, Retry, and Remove.
- [ ] **Trash:** select Trash in the sidebar. Review empty, available, and unavailable entries and Restore.
- [ ] **Workspace settings:** select the workspace-settings icon. Review factory details, definition status, icon-pack status, and selected-plan details.
- [ ] **Workspace settings with no selected plan:** open workspace settings without an active plan.
- [ ] **Icon-pack error:** open workspace settings when icon-pack management has an error.

### Plan and factory dialogs

- [ ] **Create Plan:** click the add-plan control in the Plans sidebar.
- [ ] **Create Plan: production target:** choose Meet a production target and review each available objective.
- [ ] **Create Plan: available capacity:** choose Use available capacity and review its fixed objective.
- [ ] **Plan machine defaults:** create or edit a plan with machine defaults available.
- [ ] **Plan Settings:** right-click a plan and choose Settings, or use its settings action.
- [ ] **Plan Icon Picker:** right-click a plan and choose Change icon, or use its icon action.
- [ ] **Rename Plan:** right-click a plan and choose Rename.
- [ ] **Rename Factory:** use the rename action in workspace settings.
- [ ] **Move Plan to Trash confirmation:** move a saved plan to Trash.
- [ ] **Unsaved plan before trash:** move an unsaved plan to Trash. Review save, discard, and cancel choices.
- [ ] **Remove Plan Reference confirmation:** click Remove on an unavailable plan. Review the notice that the plan file is not deleted.

## 3. Home and factory entry

Close the current factory or start the app without one open.

- [ ] **First-factory home:** start without recent factories. Review creation, opening, and game choices.
- [ ] **Returning-user home:** visit Home with recent factories. Review the continue option and recent list.
- [ ] **Recent factory row:** review open, Show in folder, and Forget actions.
- [ ] **Unavailable recent factory:** make a recent factory unavailable and revisit Home.
- [ ] **Filtered recents:** filter the recent-factory list, including a no-match search.
- [ ] **Open Factory folder picker:** click Open folder, use File → Open Factory, or drop a folder on Home.
- [ ] **New Factory dialog:** click New factory. Review name, game, location, Change…, and the open game list, with one and several games.
- [ ] **New Factory validation and notices:** review a missing name or game, a non-empty target folder, a failed creation, and unavailable, incompatible, or loading game definitions.
- [ ] **App-update offer:** review the Home offer when available, including Enable and Not now.
- [ ] **App-update notice:** review Home's update notice and its available action when present.

## 4. Application menus and settings

- [ ] **File menu:** open File on Home and in a factory. Review availability of open, close, save, save all, save as, import, settings, and exit.
- [ ] **Help menu:** open Help and review Help and About.
- [ ] **Factory Planner Help dialog:** choose Help → Help.
- [ ] **About Factory Planner dialog:** choose Help → About.
- [ ] **Settings: General:** choose File → Application settings. Review theme, item names, autosave, interval, app version, and update controls.
- [ ] **Settings: Canvas:** review grid, connections, readouts, and new-node options.
- [ ] **Settings dropdowns:** open the General and Canvas selectors and review their option lists.
- [ ] **Settings: Keybindings:** filter shortcuts; review customized, unbound, change, clear, and Reset all states.
- [ ] **Shortcut capture and error:** choose Change for a keybinding, then review capture and any validation error.
- [ ] **Settings: Sources:** review discovered and added sources, refresh/remove, add-source controls, and update checking.
- [ ] **Sources: empty, loading, and error states:** reach each state on the Sources page.
- [ ] **Open source index picker:** choose Sources → Browse.
- [ ] **Add Source confirmation:** add a source that can install extractors.
- [ ] **Settings: Advanced:** review the settings-folder location and Open folder action.
- [ ] **Unable to Open Folder:** cause the Advanced page's Open folder action to fail.

## 5. Save, import, export, and factory transfer

- [ ] **Unsaved workspace changes:** close or switch factories or quit with unsaved plans. Review the plan list and save, discard, and cancel choices.
- [ ] **Save Plan Before Export:** export an unsaved plan.
- [ ] **Export Plan picker:** right-click a plan and choose Export.
- [ ] **Plan Exported:** complete a plan export.
- [ ] **Import Plan picker:** choose File → Import Plan.
- [ ] **Import Plans From Factory picker:** choose File → Import Plans From Factory.
- [ ] **Import Plans selection dialog:** choose a source factory for importing plans.
- [ ] **Import Mismatched Plan confirmation:** import a plan or source whose game context differs from the current factory.
- [ ] **Save Factory As picker:** choose File → Save Factory As.
- [ ] **Save Plans First:** copy or retarget a factory with unsaved plans.
- [ ] **Factory Copied:** complete Save Factory As. Review Switch Factory and Stay Here.
- [ ] **Retarget Factory selection:** choose Retarget in workspace settings and review the available game contexts.
- [ ] **Retarget Factory destination picker:** select a target and choose a destination folder.
- [ ] **Factory Retargeted:** complete a retarget. Review Switch Factory and Stay Here.

## 6. Games, installation, and definition updates

- [ ] **Games page:** choose Games on Home or Get more games in New Factory.
- [ ] **Games loading, empty, and source-error states:** open Games while sources load, have no supported games, or fail.
- [ ] **Not-installed game card:** review Install or the available Download and Guide actions.
- [ ] **Installed game card:** review installed status and Start game where available.
- [ ] **Installed game awaiting export:** review the instruction to start the game to export its data.
- [ ] **Game update available:** review the Update action.
- [ ] **Game operation in progress:** review card progress during an install or update.
- [ ] **Game card More actions menu:** review Download zip, Reinstall, and Remove in the states where each is available.
- [ ] **Game compatibility notice:** review the notice when a newer Factory Planner is needed for Install.
- [ ] **Install dialog:** start an installation and review its approval and install-plan details.
- [ ] **Install progress and stopped state:** review progress and a stopped installation in the Install dialog.
- [ ] **Game Definition Up to Date:** check the definition from workspace settings when already current.
- [ ] **Update Game Definition confirmation:** check the definition when an update is available.
- [ ] **Game Definition Updated:** complete a definition update.

## 7. Failure and warning dialogs

Trigger each failure in the named operation. Details depend on the underlying error.

- [ ] **Unable to Open Factory:** fail to open a factory.
- [ ] **Unable to Create Factory:** fail to create a factory.
- [ ] **Autosave Failed:** cause an autosave write failure. Review the warning that autosave has stopped for the session.
- [ ] **Unable to Save Factory:** fail a workspace save.
- [ ] **Unable to Rename Factory:** fail a factory rename.
- [ ] **Unable to Rename Plan:** fail a plan rename.
- [ ] **Unable to Update Plan Settings:** fail to save plan settings.
- [ ] **Unable to Change Plan Icon:** fail to change a plan icon.
- [ ] **Unable to Retry Plan:** fail to retry an unavailable plan.
- [ ] **Unable to Export Plan:** fail a plan export.
- [ ] **Unable to Save Factory As:** fail to copy a factory.
- [ ] **Unable to Retarget Factory:** fail to retarget a factory.
- [ ] **Unable to Switch Factory:** create a copied or retargeted factory but fail to open it.
- [ ] **Unable to Update Game Definition:** fail a definition update.
- [ ] **Inline operational errors:** review source, game-install, icon-pack, plan-loading, and calculation errors in their owning surfaces.

Native file and folder pickers and any OS-owned subdialogs vary by platform.
