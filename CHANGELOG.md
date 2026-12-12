# Changelog

All notable changes are listed here, newest first. The format follows [Keep a Changelog](https://keepachangelog.com/).

## [Unreleased]

### Added

- Satisfactory extractor in the extractor catalog. It exports recipes, machines, power and icons from the installed game.

## [0.3.0] - 2026-12-10

### Added

- Power. Game definitions can declare power items, machine power draw, and generator recipes. Machines get a compact power port below the node header. Unconnected power ports need no wiring.
- Machine setup. Set a clock speed and modules per recipe node, such as Power Shards and Somersloops in Satisfactory or speed and productivity modules in Factorio, and apply the setup to every node of a machine type. Game definitions describe clocks, modules, and effect limits.
- Resource extraction. Game definitions can describe extractors as machines with input-less recipes, so plans produce raw resources without a supply.
- One machine can craft several recipe families at different speeds. Game definitions can set a speed per family.
- Probabilistic recipe outputs. Game definitions can set a chance per output and the plan uses the expected amount.
- Compact supply and target nodes with calculated flow on their ports.
- New factory dialog.
- App updates shown on Home and in Settings, installed automatically.

### Changed

- Recessed graphite styling for input fields.
- Recipe nodes have a refined machine footer.

### Fixed

- Error notices are marked as errors and announced to assistive technology.
- Slider marks have accessible names.
- Update download progress is reported correctly.

## [0.2.0] - 2026-12-02

### Added

- Games screen with a setup guide per game.
- Install, update, reinstall and remove extractors, with a review before any change.
- Extractors offered by sources you add.
- Automatic reload when a game exports new data.

## [0.1.0] - 2026-11-30

First public release. Expect missing features and breaking changes to file formats.

### Added

- Factories stored as folders on disk, each holding several plans.
- Node canvas for connecting recipes, with calculated machine counts and rates.
- Plan diagnostics and boundaries.
- Game definitions and icon packs loaded from sources, including folders written by game extractors.
- Dark and light themes.
- Windows (`.msi`) and Linux (`.AppImage`, `.tar.gz`) builds.

[Unreleased]: https://github.com/caneva20/factory-planner/compare/v0.3.0...HEAD
[0.3.0]: https://github.com/caneva20/factory-planner/compare/v0.2.0...v0.3.0
[0.2.0]: https://github.com/caneva20/factory-planner/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/caneva20/factory-planner/releases/tag/v0.1.0
