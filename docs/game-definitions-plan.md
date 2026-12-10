# Game definitions plan

Factory Planner has no built-in game data. Definitions come from external repositories, and each factory embeds a copy. This supplies the recipe and machine data that issue #41 (processor integration) needs. The file formats are in `docs/game-definitions.md`.

## Decisions

- The app ships only the URL of a default repository index. It bundles no definitions.
- An index is a JSON file at a URL or local path. It lists games, versions, and variants, each pointing to a definition file with its revision, SHA-256, and minimum app version.
- There is one definition file per game, version, and variant. Definitions are data only.
- Repository identity is the `id` declared in the index. The repository settings dialog warns about duplicate IDs and games offered by several repositories. Create Factory lists every offering and labels duplicates with the repository name.
- Creating a factory copies the definition and its icons into the factory folder (`definition.json`, `icons/`). The manifest records the repository ID, URL, revision, and hash.
- The repository catalog is only a download source. A factory never depends on it after creation.
- Updating a factory to a newer revision is an explicit user action. The app does not pin cached revisions per factory.
- Recipes use game-native values: amounts and duration per craft, plus a machine speed multiplier and a display rate unit. The app computes the processor's activity rate per machine as `speed / duration`.
- Clock speed, modules, and power are optional features (`machineClock`, `machineModules`, `power`). Power is an item of kind `power` that machines draw through an extra input port. Resource extractors are machines with input-less recipes. Entries are objects and `requiredFeatures` lets older apps refuse newer semantics.
- Icons are SVG or PNG files referenced by URL, downloaded with the definition.
- Home shows an unreachable repository with a Retry action. A fresh install cannot create a factory offline.
- The contract and schemas live in this repository. The definitions repository CI validates against them.
- Supplies and targets are not part of definitions. The #41 adapter owns them.
- Nodes are recipe-driven. A node stores a machine ID and a recipe ID, and its ports come from the recipe. There are no free-form nodes.
- Plan schema 2 persists, per node, the machine ID, recipe ID, position, machine count, orientation, and port GUIDs. Names, icons, and port items resolve from the factory's definition on load. Schema 1 plans are not supported.
- A node with an unknown machine or recipe, a machine that cannot run the recipe, or a port count mismatch shows an error state and keeps its stored IDs.
- Changing a node's recipe keeps ports for items the new recipe still uses. Connections to the other ports are dropped.
- A recipe that several machines can run appears once per machine in the picker. Dropping a connection on empty canvas offers only recipes that produce or consume that port's item.
- A connection requires both ports to carry the same item.

## Changes to epic 17 rules

- A factory whose game is absent from every repository still opens, using its embedded definition.
- Save Factory As copies `definition.json` and `icons/`.
- Metadata retargeting downloads the target definition.

`docs/epic-17-workspace-plan.md` reflects these changes.

## Delivery order

1. **A. Definition contract.** Done. Docs, JSON Schemas, and fixtures.
2. **B. Model, parser, and validator.** Done. Records in `FactoryPlanner` for index and definition. Parsing, semantic checks, `requiredFeatures` and `minAppVersion` handling. Tests load the schema fixtures.
3. **C. Repository client and cache.** Done. Fetch index and definitions from URL or local path, verify SHA-256, download icons, cache downloads, report unreachable state. Depends on B.
4. **D. Factory-embedded definitions.** Done. Replace `GameCatalog`. Write `definition.json` and `icons/` on creation. Record the source in the manifest. Update open, Save Factory As, and retargeting. Rework Create Factory to list games from the repository index. Depends on B and C.
5. **E. Repository settings and updates.** Done. Manage configured repositories, show duplicate warnings in settings and the unreachable state on Home, and update a factory in place to a newer revision after a diff summary and confirmation. Depends on D.
6. **F. Editor recipe and machine data.** Done. Let nodes pick machines and recipes from the embedded definition. Bump the plan document schema. Depends on D.
7. **#41. Processor integration.** Build requests from plans and definitions with the v0.1.0 outlet contract. Depends on F. It does not wait for `factory-graph#1`, which changes the outlet contract later.

C and D can run in parallel after B once the cache interface is agreed. E and F can run in parallel after D.

## Verification

- B: schema fixture tests and parser unit tests, including every semantic rule in the contract.
- C: tests with a local file repository and a fake HTTP handler, covering hash mismatch, unreachable hosts, and oversized icons.
- D: workspace storage tests for create, open, copy, and retarget. Existing epic 17 tests stay green.
- E and F: view-model tests and headless visual snapshots for new screens, following `docs/visual-regression-testing.md`.
- Every item finishes with the full test suite.

## Deferred

- Power port visuals, idle power draw, a module consumption effect, and burner machines. See #111 and #114.
- Multiple recipes per craft step, such as alternates with unlock state.
- Definition authoring tools.
- Signed repositories.
