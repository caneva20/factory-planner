# Factory Planner

Plan your factory by drawing it. Add recipes, connect them, and it works out the machines and rates.

- **Any game.** Games and mods are data files you can add yourself.
- **Node canvas.** Connect recipes instead of filling in a table.
- **Local files.** Plans are saved in a folder on your disk. No account, works offline.

![The node canvas with a smelting line](FactoryPlanner.UI.Tests/VisualTests/Snapshots/PlanEditorVisualTests.Nodes_Default_Dark.verified.png)

Early development: expect missing features and breaking changes to file formats.

Built with [Avalonia](https://avaloniaui.net/) on .NET 10. Runs on Windows and Linux. Calculations are based on [factory-graph](https://github.com/caneva20/factory-graph).

## Install

Download a build from [Releases](https://github.com/caneva20/factory-planner/releases):

- Windows: `FactoryPlanner-win-Setup.exe`, or `FactoryPlanner-win-Portable.zip` to run without installing
- Linux: `FactoryPlanner.AppImage` (mark it executable, then run it), or the `.tar.gz`

The Setup, Portable and AppImage builds update from inside the app.

## Supported games

Extractors export game data for Factory Planner. Listed in the app:

| Game | Extractor | Guide |
| --- | --- | --- |
| FOUNDRY | [Download](https://github.com/caneva20/factory-planner-extractor-foundry/releases/latest) | [Guide](https://github.com/caneva20/factory-planner-extractor-foundry#readme) |

Other extractors are on GitHub under the [`factory-planner-extractor`](https://github.com/topics/factory-planner-extractor) topic. Add one in Settings → Sources. To write your own, see [docs/extractors.md](docs/extractors.md).

## Get started

1. Open Factory Planner and find your game on Home.
2. Install its extractor: press **Install**, or follow the game's guide.
3. Run the extractor as its guide describes to export the game data.
4. Return to Factory Planner. The game appears once the export finishes.

## Build and run

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```sh
dotnet run --project FactoryPlanner.UI
```

## Game definitions

A definition lists the items, recipes and machines for one game version and variant. In the app, add a source in Settings → Sources by pointing it at an `index.json`, either an HTTPS URL or a local path. See [docs/sources.md](docs/sources.md) for the index format and [docs/extractors.md](docs/extractors.md) for generating definitions from a game.

`dev-repository/` holds definitions for development, including a small Factorio 2.1 slice. See [dev-repository/README.md](dev-repository/README.md) to regenerate them and [docs/game-definitions.md](docs/game-definitions.md) for the format.

## Project layout

| Path | Contents |
| --- | --- |
| `FactoryPlanner` | Application entry point |
| `FactoryPlanner.UI` | Views, controls and view models |
| `FactoryPlanner.Abstractions` | Shared contracts |
| `FactoryPlanner.GraphitePreview` | Component preview |
| `docs/` | Design notes, UI components, schemas |

## Testing

```sh
dotnet test
```

For UI snapshot tests, see [docs/visual-regression-testing.md](docs/visual-regression-testing.md).

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md). Read [DESIGN.md](DESIGN.md) and [docs/ui-components.md](docs/ui-components.md) before changing the UI.

## License

[MIT](LICENSE)

## Credits

Factorio data in `dev-repository` comes from [FactorioLab](https://github.com/factoriolab/factoriolab). Factorio belongs to Wube Software. This project is not affiliated with or endorsed by Wube.
