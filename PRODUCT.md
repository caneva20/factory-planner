# Product

<!-- impeccable:product-schema 1 -->

## Platform

adaptive

## Users

Players of factory and automation games. They return to the same few factories most sessions, so reopening a recent factory is the main job on Home. First-time creation matters, but it is the minority case.

## Product Purpose

Factory Planner is a desktop app (Avalonia, Windows/Linux/macOS) for planning production chains. A factory is a folder on disk holding several persistent plans, each edited on a visual node canvas. Success is a player reopening their factory and continuing a plan in one click.

## Positioning

- Local and folder-based: the user owns the factory folder, works offline, needs no account.
- Multi-game and multi-version: one tool for several games, versions and variants, with a catalog behind each.
- Multi-plan: one active factory with many plans in a sidebar, no editor tabs.
- Visual node editor instead of tables.

## Operating Context

- Always starts on Home. Never auto-opens the last factory.
- Home offers Create Factory, Open Folder and Recent Factories. Folders can be dragged onto the window.
- Recents are ordered by most recent successful open. Missing, invalid and unsupported recents stay visible with a reason and a non-destructive Forget action.
- Only one factory is active at a time. Minimum window size is 720px wide.
- Light and dark themes both ship.

## Capabilities and Constraints

- Creating a factory needs a name, a folder (new or empty) and a game, version and variant.
- Terminology: factory, plan, recent, Forget (not delete), game, version, variant.
- Visual regression snapshots exist for Home (default and minimum size, light and dark).

## Brand Commitments

None binding. The current circle logo is a placeholder and can be replaced. The name "Factory Planner" is the current name; voice is open.

## Evidence on Hand

No real logo, screenshots or user testimonials exist. Do not invent them.

## Product Principles

- Resuming work is faster than starting new work.
- Local files stay visible: show real paths and states, hide nothing behind accounts or cloud.
- Problems stay visible with a reason and a safe action; never silently drop a factory.
- The same tool serves many games, so game identity must be shown without hardcoding one game's look.
