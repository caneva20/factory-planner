# Epic 17: Factory Workspace Plan

Status: shared planning source for epic #17. Update it when confirmed decisions or delivery boundaries change.

## Goal

Turn the single global editor into a folder-based application that manages one active factory and multiple persistent plans. The Plans sidebar is the only plan navigator; there are no editor tabs.

## Confirmed Product Behavior

### Startup and factory lifecycle

- Always start on Home. Never auto-open the last factory.
- Home provides Create Factory, Open Folder, and Recent Factories.
- A factory location is the exact workspace folder selected by the user.
- Creation accepts only a new or empty folder and requires a name plus a supported game/version/variant.
- Only one factory can be active.
- Opening another factory, closing the active factory, or exiting with dirty work uses Save All, Discard All, or Cancel.
- A failed save keeps the current factory and window open and reports the failure.
- Recents are deduplicated by normalized folder path and ordered by most recent successful open.
- Missing, invalid, and unsupported recent factories remain visible with their reason and a non-destructive Forget action.
- A structurally valid factory whose game/version/variant is absent from the current catalog does not open.

### Plans and navigation

- The Plans sidebar lists every active, non-trashed plan. It replaces tabs and the open/closed-plan concept.
- One selected plan drives the editor and Plan Settings.
- Reopening a factory restores its selected plan and each plan's durable pan/zoom state.
- Switching plans preserves every loaded plan's working content and viewport state.
- Plan rows show selected, dirty, draft, mismatched, and unavailable states.
- A new plan remains an in-memory draft until its first explicit save. It is not added to the manifest before that save.
- Closing or leaving a factory with drafts includes them in the Save All, Discard All, or Cancel decision.
- Crash and hot-exit recovery for drafts is deferred.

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
- Save Factory As creates a complete independent copy in a new or empty folder, including trash and retained unavailable references.
- A complete workspace copy gets a new factory ID and preserves plan and editor-item IDs.
- Individual and Import From plan imports always assign new plan IDs and preserve internal editor-item IDs.
- Plan export uses the same versioned plan document as internal storage.
- Cross-game imports are rejected. Version or variant mismatches require confirmation and retain the source context.
- Import From reads a valid inactive source factory and imports one or more selected valid active plans as one all-or-nothing operation.
- Successful Save Factory As asks whether to stay in the source or switch to the copy.

### Metadata retargeting

- This epic supports metadata retargeting, not version-aware content migration.
- Retargeting creates a new factory for another catalog-supported version/variant of the same game.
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
- Extract the editor portion of `MainWindow` into a reusable plan editor bound to the selected plan session.
- Remove application-global debug nodes and editor services from `App`.
- Keep the shell responsible for Home versus active-workspace presentation, the activity bar, menus, prompts, and selected editor.
- Store recents and autosave options in application settings. A settings write failure must not prevent startup.

## Delivery Order

### 1. Complete plan documents

Define stable editor identities and a versioned plan document. Round-trip nodes, ports, connections, positions, and groups without UI dependencies.

### 2. Workspace storage

Implement the folder layout, manifest, plan and trash repositories, schema validation, partial plan load results, unsupported-context rejection, safe writes, and moved-folder tests.

### 3. Workspace sessions and saving

Implement selected-plan sessions, draft/dirty state, structural persistence, Save, Save All, autosave rules, discard behavior, trash transitions, and unavailable-plan retry/removal.

### 4. Home and factory lifecycle

Implement the always-first Home screen, exact-folder creation, opening, recents, Forget, one-active-factory transitions, and save prompts.

### 5. Sidebar and selected-plan editor

Extract the reusable plan editor. Add Plans, Trash, Factory Settings, and Plan Settings activities; plan status markers; mismatch surfaces; app autosave options; and minimum-size behavior. Preserve existing editor interactions.

### 6. Plan transfer

Implement saved-plan export, individual import, and multi-plan Import From with compatibility checks, new plan IDs, and all-or-nothing destination changes.

### 7. Workspace copy and metadata retargeting

Implement one staged clone pipeline for Save Factory As and same-game metadata retargeting, including identity rules, trash policy, save prerequisites, failure cleanup, and stay-or-switch prompts.

## Verification

- Unit-test document validation and full editor graph round trips.
- Use temporary directories for repository, safe-write, partial-load, trash, and relocation tests.
- Test workspace session transitions for draft, dirty, save, save-all, autosave, discard, trash, and unavailable references.
- Test source and destination state for every transfer failure path.
- Test Home and selected-plan behavior through view models or application services where possible.
- Manually verify create/open/close/exit prompts, invalid recents, sidebar collapse, status markers, mismatch warnings, and supported minimum window size.
- Run the complete solution test suite after every delivery slice.

## Tracker Plan

Keep #18 closed as the completed domain-model foundation. Replace #19 through #26 with seven short implementation stories matching the delivery order above. Each replacement is a subissue of #17 and uses project Priority P2.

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
