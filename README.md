# Factory Planner

Plan your factory by drawing it. Add recipes, connect them, and it works out the machines and rates.

- **Any game.** Games and mods are data files you can add yourself.
- **Node canvas.** Connect recipes instead of filling in a table.
- **Local files.** Plans are saved in a folder on your disk. No account, works offline.

Early development: expect missing features and breaking changes to file formats.

Built with [Avalonia](https://avaloniaui.net/) on .NET 10. Runs on Windows, Linux and macOS. Calculations are based on [factory-graph](https://github.com/caneva20/factory-graph).

## Build and run

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```sh
dotnet run --project FactoryPlanner
```

## Game definitions

A definition lists the items, recipes and machines for one game version and variant. In the app, add a repository by pointing it at an `index.json`, either a URL or a local path.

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

Read [DESIGN.md](DESIGN.md) and [docs/ui-components.md](docs/ui-components.md) before changing the UI.

## License

[MIT](LICENSE)

## Credits

Factorio data in `dev-repository` comes from [FactorioLab](https://github.com/factoriolab/factoriolab). Factorio and its icons belong to Wube Software.
