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

- Prefer CommunityToolkit.Mvvm for presentation state and commands when it reduces code-behind.
- Keep Avalonia styled or direct properties for reusable control APIs. Do not add view models that only mirror static control content.

## Visual Verification

- Use the headless visual tests before desktop automation or screenshot workarounds.
- Follow `docs/visual-regression-testing.md` to run, inspect, and approve snapshots.
