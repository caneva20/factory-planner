# Visual Regression Testing

`FactoryPlanner.UI.Tests` renders the production Avalonia application with the
headless Skia backend. It does not require a desktop session.

The suite covers the Home window in light and dark themes at:

- Default size: 1100x720
- Minimum size: 720x480

For new UI and UI changes, use [the graphite design standard](../DESIGN.md),
[the component guide](ui-components.md), and [the approved studies](mockups/graphite/README.md)
as the presentation requirements. Existing snapshots record the implemented UI;
they do not override the approved standard. The HTML studies are not Avalonia
test fixtures and do not establish that the application has been migrated.

Each size has an empty (first-run) and a populated baseline. The populated tests
seed recent factories, including a missing one, under the system temporary
directory.

Each test produces two approved files under
`FactoryPlanner.UI.Tests/VisualTests/Snapshots`:

- `*.verified.png` contains the rendered window.
- `*.verified.txt` contains the serialized Avalonia control tree.

## Run The Tests

```bash
dotnet test FactoryPlanner.UI.Tests/FactoryPlanner.UI.Tests.csproj
```

Verify compares new output with the committed `*.verified.*` files. A mismatch
fails the test and writes ignored `*.received.*` files beside the baselines.
PNG comparisons use SSIM to tolerate minor rasterization differences.

## Review A Failure

1. Inspect each `*.received.png` and compare it with the matching
   `*.verified.png`.
2. Inspect the text diff when the control hierarchy or presentation state may
   have changed.
3. Fix unintended changes and rerun the tests.
4. For an intentional change, replace both verified files with their received
   counterparts, rerun the tests, and commit the updated baselines.

Do not approve snapshots only to make a test pass. The minimum-size snapshots
currently record the application's existing left-edge clipping.

Example approval for one test:

```bash
mv FactoryPlanner.UI.Tests/VisualTests/Snapshots/MainWindowVisualTests.Home_Default_Light.received.png \
   FactoryPlanner.UI.Tests/VisualTests/Snapshots/MainWindowVisualTests.Home_Default_Light.verified.png
mv FactoryPlanner.UI.Tests/VisualTests/Snapshots/MainWindowVisualTests.Home_Default_Light.received.txt \
   FactoryPlanner.UI.Tests/VisualTests/Snapshots/MainWindowVisualTests.Home_Default_Light.verified.txt
```

## Add Coverage

Use `[AvaloniaFact]`, fixed dimensions, explicit theme selection, and isolated
settings. Verify the real view or window rather than duplicating production
markup in the test project. Keep each baseline focused on one stable state.

For affected controls, include selected and disabled states, field validation,
and open dropdown or menu content where the headless renderer supports it.
Check both node orientations and body/port selection together for editor work.
Verify switch keyboard operation, slider numeric synchronization and snap presets,
and dialog focus restoration through interaction tests. A screenshot alone does
not prove those behaviors. Use desktop automation only for gaps that the
headless tests cannot exercise, and state those gaps in the verification report.
