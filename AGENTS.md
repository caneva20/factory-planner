# Factory Planner Agent Instructions

## Epic Planning

- Treat `docs/epic-17-workspace-plan.md` as the detailed source for epic #17.
- Keep epic child issues concise. Each issue should state its objective, dependencies, and observable boundary, then reference the plan.
- Update the plan when product decisions, boundaries, delivery order, verification, or deferred scope change.
- Check the plan and affected issue before implementing an epic slice.

## Model Contracts

- Make required model state non-nullable and use `required` where callers or deserializers must supply it.
- Reserve nullable references for values that the domain permits to be absent.
- Default optional collections to empty instead of making them nullable.

## UI Architecture

- Before editing `.axaml` views, styles, theme resources, or UI copy, and before any UI review, load the `impeccable` skill. Work in Operate mode on the existing graphite identity. `DESIGN.md` is the brief, so refine and do not redesign. This is an Avalonia desktop app: apply Impeccable's principles and playbooks, and skip its web-only tooling (detector, `live` browser mode).
- All new UI and UI changes must follow `DESIGN.md` and `docs/ui-components.md`. The approved graphite references are indexed in `docs/mockups/graphite/README.md`; older mockups do not override them.
- Reuse existing controls and shared theme resources. Do not create a second component library or wrappers for every native Avalonia control.
- Preserve solid graphite fills, steel framing, amber selection, the Autosave-style boolean switch, optional slider numeric inputs and clickable snap points, and themed dropdown option lists. Check open popups as well as closed controls.
- Prefer CommunityToolkit.Mvvm for presentation state and commands when it reduces code-behind.
- Keep Avalonia styled or direct properties for reusable control APIs. Do not add view models that only mirror static control content.

## Visual Verification

- UI work is not done until you have built it, run the affected tests in `FactoryPlanner.UI.Tests`, and opened the rendered output for the touched surface in both themes. For a surface without a snapshot, say so and state what the state assertions cover. Report the commands, their results, what you saw, and any gap.
- Use the headless visual tests before desktop automation or screenshot workarounds.
- Almost never add new snapshot baselines. The sanctioned snapshot set is the per-theme smoke pair, `MainWindowVisualTests.Home_Default_*` and `PlanEditorVisualTests.Nodes_Default_*`, plus maintenance of the existing baselines listed in `docs/visual-regression-testing.md`. Do not create a baseline for a feature's state, selection, diagnostics, or interaction result; verify those with headless state assertions in `FactoryPlanner.UI.Tests/VisualTests` (seeded graph + `PlanEditorStateFixture`).
- Write the state assertions against real mounted controls: text, visibility, classes, routes, and view-model values, not pixel output. Follow `docs/visual-regression-testing.md` to run, inspect, and approve snapshots.
