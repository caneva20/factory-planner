# Contributing

Open an issue before starting a large change.

## Build and test

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```sh
dotnet build
dotnet test
```

UI snapshot tests are described in [docs/visual-regression-testing.md](docs/visual-regression-testing.md). Do not add snapshot baselines for new states; assert them in the headless state tests instead.

## UI changes

Read [DESIGN.md](DESIGN.md) and [docs/ui-components.md](docs/ui-components.md) first. Reuse the existing components and variants. Views arrange components and do not restyle them. Keep UI copy minimal.

## Game data

Definitions, sources and extractors are documented in [docs/game-definitions.md](docs/game-definitions.md), [docs/sources.md](docs/sources.md) and [docs/extractors.md](docs/extractors.md). Do not commit game artwork you do not own.

## Pull requests

- Branch from `master` as `<type>/<slug>`, for example `fix/node-drag-jitter`. Types are `feat`, `fix`, `refactor`, `perf`, `test`, `docs` and `chore`.
- Start commit messages with the same type, for example `fix: keep ports aligned after a flip`.
- Add user-visible changes to the `[Unreleased]` section of [CHANGELOG.md](CHANGELOG.md). The release workflow publishes the section for the tag as the release notes, or `[Unreleased]` when the tag has none, as for a release candidate.
- Keep nullable annotations accurate. Do not add null checks for non-nullable references.
- Reference the issue the change closes, for example `Closes #123`.
