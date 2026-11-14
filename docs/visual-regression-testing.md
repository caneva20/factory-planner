# Visual Regression Testing

`FactoryPlanner.UI.Tests` renders the production Avalonia application with the headless Skia backend. It does not require a desktop session.

Coverage comes in two forms: snapshot baselines that capture one stable state, and headless state tests that assert real control state after interactions. New tests default to the state form.

## Snapshot baselines

Each baseline produces two approved files under `FactoryPlanner.UI.Tests/VisualTests/Snapshots`:

- `*.verified.png` contains the rendered window.
- `*.verified.txt` contains the serialized Avalonia control tree.

The set is fixed. Most additions are forbidden; the exceptions are the per-theme smoke pairs, `MainWindowVisualTests.Home_Default_Dark/Light` and `PlanEditorVisualTests.Nodes_Default_Dark/Light`, which are the only snapshot evidence for the main surfaces. The remaining baselines are maintenance only:

- `MainWindowVisualTests` Home variants: minimum size and populated workspaces, light and dark.
- `PlanEditorVisualTests` pass-through captures: `Diagnostics_Badges/Details/ReadableZoom` and the boundary-graph states `Boundaries_TargetDriven_Dark` and `Boundaries_CapacityDriven_Light`.
- Dialogs: `BoundaryDialog_*` and `PlanSettingsDialog_Dark`.
- `GridCanvasVisualTests` and `WorkspaceSidebarVisualTests` canvas and sidebar variants.

Do not add a baseline for selection, hover, open pickers, diagnostics results, settings pages, or other interaction outcomes. Those belong in state tests.

## Headless state tests

State assertions live beside the snapshot tests in `FactoryPlanner.UI.Tests/VisualTests`:

- `EditorConnectionStateTests`, `EditorDiagnosticsStateTests`, `EditorPickerStateTests`, `NodeEditorStateTests`
- `SettingsWindowPageTests`
- `WorkspaceChromeStateTests`: integrated sidebar routes, merged settings, bottom-right zoom, and icon picker selection in both themes and supported window sizes. Optional temporary captures use `FP_UI_CAPTURE_DIRECTORY`; they are not snapshot baselines.
- Shared support: `PlanEditorTestGraph` (seeded definitions and a stub calculation service) and `PlanEditorStateFixture` (mounts the real `WorkspaceView` in a headless window).

The pattern for editor state:

```csharp
using var fixture = PlanEditorStateFixture.Open(1100, 720, ThemeVariant.Dark,
    ConnectionStyle.AutoRoutedOrthogonal, waypoint: true);
await CalculationVisualTestSupport.WaitForCalculation(fixture.View);
fixture.EnableCalculation(feedback); // stub service, deterministic
fixture.Flush();
Assert.True(fixture.View.GetVisualDescendants().OfType<NodeView>()
    .Single(view => view.Node.Label == "Smelt iron").TileHost, ...);
```

Assert what the reader can observe from the real controls: `Text`, `IsVisible`, `Classes`, `ValueLabel` ports, `RoutingPoints` and `InsertionPreview` on wires, badge visibility, view-model values such as `RecipePickerViewModel.Matches`, and selection flags. Wire routes settle through a dispatcher timer that `Flush` does not advance, so poll for route state (`EditorConnectionStateTests.SettleRoutes`) instead of trusting one layout pass.

For settings pages, `SettingsWindowPageTests.Open(page)` shows the real `SettingsWindow` per page and asserts the visible controls (`PageNav` selection, toggles, combo values, repository rows, the settings directory).

## Run The Tests

```bash
dotnet test FactoryPlanner.UI.Tests/FactoryPlanner.UI.Tests.csproj
```

Verify compares new output with the committed `*.verified.*` files. A mismatch fails the test and writes ignored `*.received.*` files beside the baselines. PNG comparisons use SSIM to tolerate minor rasterization differences.

## Review A Failure

1. Inspect each `*.received.png` and compare it with the matching `*.verified.png`.
2. Inspect the text diff when the control hierarchy or presentation state may have changed.
3. Fix unintended changes and rerun the tests.
4. For an intentional change, replace both verified files with their received counterparts, rerun the tests, and commit the updated baselines.

Do not approve snapshots only to make a test pass. The minimum-size snapshots currently record the application's existing left-edge clipping.

Example approval for one test:

```bash
mv FactoryPlanner.UI.Tests/VisualTests/Snapshots/MainWindowVisualTests.Home_Default_Light.received.png \
   FactoryPlanner.UI.Tests/VisualTests/Snapshots/MainWindowVisualTests.Home_Default_Light.verified.png
mv FactoryPlanner.UI.Tests/VisualTests/Snapshots/MainWindowVisualTests.Home_Default_Light.received.txt \
   FactoryPlanner.UI.Tests/VisualTests/Snapshots/MainWindowVisualTests.Home_Default_Light.verified.txt
```

## Add Coverage

Reach for state tests first. Reuse `PlanEditorStateFixture` and the seeded graph instead of building new editor scaffolding, and put new non-editor assertions in their own state test class. Keep each state test focused on one behavior.

Snapshot coverage is reserved for the smoke pairs and maintenance of the list above. A review of new pixel output must state why a state assertion could not prove the change.

For affected controls, cover selected and disabled states, field validation, and open dropdown or menu content where the headless renderer supports it. Check both node orientations and body/port selection together for editor work. Verify switch keyboard operation, slider numeric synchronization and snap presets, and dialog focus restoration through interaction tests. A screenshot alone does not prove those behaviors. Use desktop automation only for gaps that the headless tests cannot exercise, and state those gaps in the verification report.
