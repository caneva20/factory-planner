# Epic 17: Factory Workspace Plan

Status: shared planning source for epic #17. Update it when confirmed decisions or delivery boundaries change.

## Goal

Turn the single global editor into a folder-based application that manages one active factory and multiple persistent plans. The Plans sidebar is the only plan navigator; there are no editor tabs.

## Delivery Principle

- The plan document and workspace repository are completed foundations.
- Every remaining delivery slice must expose its behavior through the Avalonia application before its issue closes.
- Backend operations, application state, commands, dialogs, and visible success or failure states ship together when they form one user workflow.
- Do not add temporary developer-only screens or bootstrap paths solely to exercise backend code.

## Confirmed Product Behavior

### Startup and factory lifecycle

- Always start on Home. Never auto-open the last factory.
- Home provides Create Factory, Open Folder, and Recent Factories.
- Opening uses the exact folder the user selects.
- New Factory is a dialog with a name, a game/version/variant, and a location. It creates a folder named after the factory inside the location. The location defaults to the parent of the last created factory, or `Documents/Factory Planner`. The game defaults to the only offering or the last created game.
- The factory folder must be new or empty. Creation requires a name and a supported game/version/variant.
- Only one factory can be active.
- Opening another factory, closing the active factory, or exiting with dirty work uses Save All, Discard All, or Cancel.
- A failed save keeps the current factory and window open and reports the failure.
- Recents are deduplicated by normalized folder path and ordered by most recent successful open.
- Missing, invalid, and unsupported recent factories remain visible with their reason and a non-destructive Forget action.
- A structurally valid factory opens from its embedded game definition, even when no repository lists its game/version/variant. See `docs/game-definitions-plan.md`.

### Plans and navigation

- The Plans sidebar lists every active, non-trashed plan. It replaces tabs and the open/closed-plan concept.
- One selected plan drives the editor and Plan Settings.
- Reopening a factory restores its selected plan and each plan's durable pan/zoom state.
- Switching plans preserves every loaded plan's working content and viewport state.
- Plan rows show selected, dirty, draft, mismatched, and unavailable states.
- A new plan remains an in-memory draft until its first explicit save. It is not added to the manifest before that save.
- Closing or leaving a factory with drafts includes them in the Save All, Discard All, or Cancel decision.
- Crash and hot-exit recovery for drafts is deferred.

### Graphite workspace follow-up

- Use the integrated sidebar and compact context header from `docs/mockups/graphite/workspace.html`, layout A. The header omits game name and version.
- Collapsing the sidebar removes its reserved width. A compact button at the canvas's top-left shows the active section and reopens it. Preserve selection, zoom, and the graph's window-relative position. Compensate and persist canvas-local pan when the sidebar changes the canvas origin. Keep section navigation in the expanded footer.
- Workspace settings combines factory settings and settings for the selected plan. A plan row's settings action edits that plan without selecting it.
- Application settings opens from File and contains the theme preference.
- Keep zoom controls at the editor's bottom-right. Preserve restored viewports, the existing zoom range and increments, and independent coordinate preferences.
- Plan rows use player-selected game-item, recipe, or machine icons instead of graph thumbnails.
- Store icon choices as game and entity references, not asset paths. Existing plans use a built-in default. Missing entities render a fallback without replacing the stored choice.
- Icon changes persist immediately for saved plans without saving dirty graph content. Draft icon changes stay in memory until the draft's first save.
- Preserve icon references through save, discard, import, export, copying, and metadata retargeting.

### Popup review follow-up

Review one surface at a time. Start with an interactive Avalonia mockup in [Graphite Preview](../FactoryPlanner.GraphitePreview/README.md), get approval, then implement with shared production components. Do not treat an existing implementation or snapshot as design approval.

Plan settings is approved and implemented in `be128a4`. Application settings is already approved. Keep this inventory current so later work does not need to rediscover the remaining surfaces.

| Review ID | Surface | Source under `FactoryPlanner.UI/` | Decision |
| --- | --- | --- | --- |
| 1 | External supply / production goal | `Views/BoundaryEditorDialog.axaml` | Done. Item grid, selected-item row, Unlimited switch, shared slider with snap points. Mockup `picker-grid.html`. |
| 2 | Add node / Change recipe | `Controls/RecipePicker.axaml` | Done. Machine dropdown beside search, tile grid with boundary tiles, inputs and outputs card. Mockup `picker-grid.html`. |
| 3 | Change plan icon | `Views/PlanIconPickerDialog.axaml` | Approved (`plan-icon-picker.html`) and implemented. Compiles; tests not run; runtime and both-theme verification pending. |
| 4 | Import plans | `Views/ImportPlansDialog.axaml` | Leave as is. No substantive UI review requested. |
| 5 | Retarget factory | `Views/RetargetFactoryDialog.axaml` | Leave as is. No substantive UI review requested. |
| 6 | Rename plan / factory | `Views/TextInputDialog.axaml` | Approved shared dialog implemented. Compiles; runtime and both-theme verification pending. |
| 7 | Unsaved changes | `Views/UnsavedChangesDialog.axaml` | Approved (`unsaved-changes.html`) and implemented. Compiles; tests not run; runtime and both-theme verification pending. |
| 8 | Confirmations | `Views/ConfirmationDialog.axaml` | Approved (`confirmations.html`) and implemented. Compiles; tests not run; runtime and both-theme verification pending. |
| 9 | Information, errors, Help, and About | `Views/InformationDialog.axaml` | Approved (`information.html`) and implemented. Compiles; tests not run; runtime and both-theme verification pending. |
| 10 | Canvas options | `Controls/CanvasZoomStrip.axaml` | Accepted as is. No changes requested. |

#### Sidebar direction (approved, implemented)

- Study: `docs/mockups/graphite/sidebar.html`. Implemented in the sidebar, Application settings (Definitions page), and File menu. Compiles; tests not run; runtime and both-theme verification pending. Not implemented: per-plan problem counts on rows (only the selected plan is calculated).
- Navigation: keep the bottom bar, restyled as three equal icon-over-label buttons (Plans, Trash with count, Settings with update dot). The heading names the active section; a factory strip sits under it on Plans. This replaces the three full-width footer toggles.
- Expanded: unsaved bar with count and Save All; plan rows state Unsaved, Draft, Version differs, and problems in text (no status dots; an alert glyph marks attention) (problems only for the selected plan, the only one calculated); filter and sort from eight plans (Manual, A to Z, Unsaved first; no recency sort because plans store no edit time). Empty states show a title and, for plans, a New plan button. No explanatory sentences.
- Collapsed: same compact button, with an unsaved-count pill and an update dot. No reserved width.
- Workspace settings: compact label/value rows with icon-only Rename. Retarget Factory sits on the Variant row. A Revision row shows the check state with Check, Retry, or Update. Both actions leave the File menu.
- Background check: optional application setting, off by default, because the check downloads the definition from the factory's repository.

Diagnostic popups remain a separate review: plan diagnostics in `Views/WorkspaceView.axaml`, node calculation details in `Controls/CalculationIssueBadge.cs`, and port hover details in `Controls/PlanEditor.PortDiagnostics.cs`. Context menus and ordinary tooltips are not part of the numbered dialog inventory.

#### Rename direction

- Plan and factory rename are confirmed consumers of one reusable dialog, not separate styled implementations.
- Keep the initial study limited to the name, contextual title, and Rename/Cancel actions. Reuse the graphite dialog, field, validation, and button treatments.
- Approved reference: `docs/mockups/graphite/rename.html`. Select the current name on open; trim outer spaces; disable Rename for an unchanged trimmed name; show empty-name validation on blur or submit and clear it when corrected. Keep case-only edits, punctuation, internal spaces, and duplicate names valid. Enter confirms and Escape cancels.
- Reuse and refine the existing `TextInputDialog` for both consumers rather than introducing a second dialog framework. Caller-owned persistence stays outside the input component. No independent work split is needed for this two-consumer presentation change.
- Preserve structural rename semantics: renaming a dirty saved plan must not save its working content; draft rename stays in memory until first save.
- Production implementation is approved for this dialog only. Run tests only when requested; runtime interactions and both-theme appearance remain unverified until focused verification is authorized.
- `TextInputDialog` now reuses `FormField` and graphite components for both consumers. Focused mounted-control assertion source in `FactoryPlanner.UI.Tests/TextInputDialogTests.cs` covers selection, unchanged trimmed names, blur/submit validation, live correction, case-only edits, punctuation, internal spaces, trimmed results, and cancellation. The plan/factory presentation assertions include both themes. No snapshot baseline was added.
- Compilation check: `dotnet build FactoryPlanner.UI.Tests/FactoryPlanner.UI.Tests.csproj --no-restore` succeeded with 0 errors and 14 warnings outside the changed files. Tests were compiled, not run. `git diff --check` passed. Keyboard interactions and rendered appearance remain unverified.

### Save behavior

- Plan content has saved, dirty, or draft state.
- Save writes the selected plan. Save All writes every dirty plan and draft.
- Autosave is enabled by default every two minutes and has a configurable positive whole-minute interval.
- Autosave writes every dirty plan that has been saved at least once. It never performs a draft's first save.
- Factory name, plan name, plan inventory, trash, selected plan, viewport state, and unavailable-reference removal persist as structural or session changes. They do not mark plan content dirty.
- Renaming a dirty plan must not silently save its working content. The stored name changes while the last saved content remains unchanged.
- Moving a dirty saved plan to trash requires Save, Discard, or Cancel.
- Moving a draft to trash requires Save or Discard.
- Discard reloads the last saved content and removes discarded drafts.

### Partial loading and compatibility

- A manifest failure does not replace the current workspace.
- Missing, unreadable, or invalid active plan files do not block other plans from loading.
- The manifest retains unavailable plan IDs across later saves.
- Plans shows unavailable references as disabled placeholders with the failure reason, Retry, and confirmed Remove Reference.
- A plan may differ from its factory by version or variant, but never by game.
- Mismatches appear in Plans, a persistent non-blocking editor banner, and Plan Settings.
- Operation failures are returned by the operation. Failure reasons are not persisted as plan state.

### Copy and transfer

- Save Factory As, metadata retargeting, and plan export require relevant source plans to be saved first. Cancellation or save failure aborts the operation.
- Save Factory As creates a complete independent copy in a new or empty folder, including trash, retained unavailable references, and the embedded game definition.
- A complete workspace copy gets a new factory ID and preserves plan and editor-item IDs.
- Individual and Import From plan imports always assign new plan IDs and preserve internal editor-item IDs.
- Plan export uses the same versioned plan document as internal storage.
- Cross-game imports are rejected. Version or variant mismatches require confirmation and retain the source context.
- Import From reads a valid inactive source factory and imports one or more selected valid active plans as one all-or-nothing operation.
- Successful Save Factory As asks whether to stay in the source or switch to the copy.

### Metadata retargeting

- This epic supports metadata retargeting, not version-aware content migration.
- Retargeting creates a new factory for another repository-listed version/variant of the same game. It downloads and embeds the target definition.
- It requires all source plans to be saved and available.
- Every active plan is copied with the target game reference. Trash is not copied.
- The destination gets a new factory ID and preserves plan and editor-item IDs.
- The source remains unchanged by the retarget operation.
- Success asks whether to stay in the source or switch to the destination.
- Real content transformation, plan-level migration failures, and fallback behavior belong to a future draft epic.

## Storage Contract

Use a relocatable layout with no absolute internal paths:

```text
<factory>/
  factory.json
  plans/
    <plan-id>.json
  trash/
    <plan-id>.json
```

`factory.json` contains:

- Schema version.
- Factory ID, name, and fixed game reference.
- Ordered active plan IDs, including retained unavailable IDs.
- Selected plan ID when one is selected.
- Per-plan pan/zoom state.

Each plan document contains:

- Schema version.
- Plan ID, name, and own game reference.
- Icon reference, with a built-in default when absent in an existing schema-3 document.
- Nodes and ordered input/output ports.
- Connections expressed through stable endpoint IDs.
- Groups expressed through stable group and member IDs.
- All other durable plan content required to reconstruct current editor behavior.

Selections, open menus, hover state, and other transient UI state are not persisted.

Use explicit persistence document types rather than serializing interface-typed runtime collections. Validate duplicate IDs, dangling connection endpoints, dangling group members, malformed values, and unsupported schema versions before replacing runtime state.

Write each file through a valid same-directory temporary file, then replace the destination. Multi-file destination operations use a staging folder and expose the destination only after every required file succeeds. A failed cleanup may leave staging artifacts, but the application must not present them as a valid destination.

## Runtime Design

- Keep UI-independent models, persistence documents, repositories, and workspace sessions in `FactoryPlanner`.
- Keep Avalonia controls, dialogs, application settings presentation, and autosave scheduling in `FactoryPlanner.UI`.
- Do not add a new project for this epic.
- Extend editor entities with stable persisted identities where references require them.
- Give each loaded plan a plan session containing working content, last-saved content, dirty/draft state, editor services, and viewport state.
- Give the active factory one workspace session containing the repository path, workspace model, ordered plan sessions, unavailable entries, trash inventory, and selected plan ID.
- In the first workspace UI slice, extract the editor portion of `MainWindow` into a reusable plan editor bound to the selected plan session.
- Remove application-global debug nodes and editor services from `App`.
- Keep the shell responsible for Home versus active-workspace presentation, the activity bar, menus, prompts, and selected editor.
- Store recents and autosave options in application settings. A settings write failure must not prevent startup.

## Delivery Order

Current status:

- Completed: plan documents (#55), workspace storage (#48), open/edit/save (#47), Home and factory lifecycle (#49), plan sidebar management (#50), plan transfer workflows (#51), and workspace copy and metadata retargeting (#53).
- Epic #17 is complete.

### 1. Complete plan documents (#55, foundation)

Define stable editor identities and a versioned plan document. Round-trip nodes, ports, connections, positions, and groups without UI dependencies.

### 2. Workspace storage (#48, foundation)

Implement the folder layout, manifest, plan and trash repositories, schema validation, partial plan load results, unsupported-context rejection, safe writes, and moved-folder tests.

### 3. Open, edit, and save a workspace (#47)

Ship the first end-to-end workspace workflow. Add the application shell and minimal Home Create/Open actions, extract the reusable plan editor, and bind it to the selected plan session. Remove global debug editor state. Editor changes mark the plan dirty; Save, Save All, autosave settings and scheduling, viewport restoration, and close/exit prompts operate on the active session. Keep the session support for drafts, trash, and unavailable plans ready for the plan-management slice that exposes those actions.

### 4. Complete Home and factory lifecycle (#49)

Complete the always-first Home experience with persistent recents, unavailable reasons, Forget, opening another factory, and all one-active-factory transition and failure handling. Reuse the workspace shell and save prompts from #47.

### 5. Manage plans in the sidebar (#50)

Add Plans, Trash, Factory Settings, and Plan Settings activities. Expose plan creation, switching, rename, draft state, trash and restore, unavailable Retry and Remove Reference, status markers, mismatch surfaces, and minimum-size behavior. The selected plan continues to drive the reusable editor, and all existing editor interactions remain available.

### 6. Transfer plans (#51)

Implement saved-plan export, individual import, and multi-plan Import From with their file pickers, plan selection, compatibility confirmations, visible results, new plan IDs, and all-or-nothing destination changes. Successful imports appear in Plans without reopening the factory.

### 7. Copy and retarget workspaces (#53)

Implement one staged clone pipeline for Save Factory As and same-game metadata retargeting. Include destination selection, save prerequisites, identity rules, trash policy, failure presentation and cleanup, and stay-or-switch prompts. Switching opens the resulting workspace in the existing shell.

## Verification

- Unit-test document validation and full editor graph round trips.
- Use temporary directories for repository, safe-write, partial-load, trash, and relocation tests.
- Test workspace session transitions for draft, dirty, save, save-all, autosave, discard, trash, and unavailable references.
- Test source and destination state for every transfer failure path.
- Test Home and selected-plan behavior through view models or application services where possible.
- For each non-foundation slice, test the UI-facing command or view-model path that invokes the backend operation and updates visible state.
- Manually verify create/open/close/exit prompts, invalid recents, sidebar collapse, status markers, mismatch warnings, and supported minimum window size.
- Run the complete solution test suite after every delivery slice.

## Tracker Plan

Keep #18 closed as the completed domain-model foundation. #55 and #48 are completed persistence foundations. #47, #49, #50, #51, and #53 are completed vertical application slices. Each story is a subissue of #17 and uses project Priority P2.

Update #17 to remove tabs, startup auto-load, true migration, and persisted migration failures. Its acceptance criteria should summarize the user-visible outcome and point local work to this file.

Close #19 through #26 as not planned after commenting with their replacement links.

Create separate P2 backlog items for:

- A draft epic for version-aware content migration.
- Hot-exit and crash recovery for dirty plans and drafts.

## Out of Scope

- Multiple active factories or application instances.
- Editor tabs or an open/closed-plan collection.
- Version-aware game-content transformation.
- Persisted migration failure history.
- Temporary recovery of unsaved work.
- External file-change detection or merge handling.
