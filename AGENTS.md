# Factory Planner Agent Instructions

## Epic Planning

- Treat `docs/epic-17-workspace-plan.md` as the detailed source for epic #17.
- Keep epic child issues concise. Each issue should state its objective, dependencies, and observable boundary, then reference the plan.
- Update the plan when product decisions, boundaries, delivery order, verification, or deferred scope change.
- Check the plan and affected issue before implementing an epic slice.

## Changelog

- When a user-visible feature, change, or fix is finished, add one line to the `Unreleased` section of `CHANGELOG.md` under `Added`, `Changed`, or `Fixed`. Add it in the same change, before reporting the work done.
- Write entries for the player, not the code. Skip refactors, tests, CI, and docs.
- Release notes come from the changelog section for the tag, so keep `Unreleased` accurate. At release time, rename `Unreleased` to `<version> - <date>` and add a fresh empty `Unreleased` above it.

## Model Contracts

- Make required model state non-nullable and use `required` where callers or deserializers must supply it.
- Reserve nullable references for values that the domain permits to be absent.
- Default optional collections to empty instead of making them nullable.

## UI Architecture

- Work on one UI part at a time. Do not expand into other controls, views, or cleanup without the user's approval.
- Keep UI copy minimal. Do not add explanatory sentences, hints, or notes that restate what the control or state already shows. Add a note only when it prevents a mistake the user could not otherwise foresee.
- Reuse existing components and their supported variants. Views arrange components; they must not add styling or override component internals.
- Do not add or change UI styling without the user's explicit approval. If existing components cannot meet the requirement, propose a change to the actual shared component and wait for approval before implementing it.
- Before editing `.axaml` views, styles, theme resources, or UI copy, and before any UI review, load the `impeccable` skill. Work in Operate mode on the existing graphite identity. `DESIGN.md` is the brief, so refine and do not redesign. This is an Avalonia desktop app: apply Impeccable's principles and playbooks, and skip its web-only tooling (detector, `live` browser mode).
- All new UI and UI changes must follow `DESIGN.md` and `docs/ui-components.md`.
- Create new UI mockups and revise design proposals in `FactoryPlanner.GraphitePreview` using Avalonia. Do not create or update HTML mockups. Keep existing HTML studies as historical references in `docs/mockups/README.md`.
- Show competing mockups only while the design is under review. Once a version is chosen, keep that version in `FactoryPlanner.GraphitePreview` and remove the rejected alternatives.
- Reuse existing controls and shared theme resources. Do not create a second component library or wrappers for every native Avalonia control.
- Preserve solid graphite fills, steel framing, amber selection, the Autosave-style boolean switch, optional slider numeric inputs and clickable snap points, and themed dropdown option lists. Check open popups as well as closed controls.
- Prefer CommunityToolkit.Mvvm for presentation state and commands when it reduces code-behind.
- Keep Avalonia styled or direct properties for reusable control APIs. Do not add view models that only mirror static control content.

## Visual Verification

- Do not run tests unless the user asks. When requested, limit testing to the changed part; broader suites require explicit approval.
- When verification is authorized, build the changed UI, run only the approved affected tests in `FactoryPlanner.UI.Tests`, and inspect the touched surface in both themes. For a surface without a snapshot, say so and state what the state assertions cover. Report what was checked and any gaps. If verification was not requested, state that it remains unverified rather than running tests automatically.
- Use the headless visual tests before desktop automation or screenshot workarounds.
- Almost never add new snapshot baselines. The sanctioned snapshot set is the per-theme smoke pair, `MainWindowVisualTests.Home_Default_*` and `PlanEditorVisualTests.Nodes_Default_*`, plus maintenance of the existing baselines listed in `docs/visual-regression-testing.md`. Do not create a baseline for a feature's state, selection, diagnostics, or interaction result; verify those with headless state assertions in `FactoryPlanner.UI.Tests/VisualTests` (seeded graph + `PlanEditorStateFixture`).
- Write the state assertions against real mounted controls: text, visibility, classes, routes, and view-model values, not pixel output. Follow `docs/visual-regression-testing.md` to run, inspect, and approve snapshots.
