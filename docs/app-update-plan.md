# App update plan

Status: shared planning source for epic #86. Update it when decisions, boundaries, delivery order or verification change. Child issues state their objective, dependencies and observable boundary, and reference this plan.

## Goal

The app tells the user when a newer Factory Planner exists and updates itself on Windows and Linux. The catalog's "A newer Factory Planner adds Install." message leads to the update.

## Releases

[Velopack](https://velopack.io) packages and updates the app from GitHub releases.

| OS | Easy install | Portable |
|---|---|---|
| Windows | `Setup.exe`: per-user, no elevation, self-updating | `Portable.zip`: self-updating |
| Linux | `.AppImage`: self-updating | `.tar.gz`: update check and release link only |

The WiX `.msi`, the bare portable `.exe` and `packaging/` are removed. Velopack's AppImage has no menu entry. Releases with `-` in the tag stay prereleases. The README Install section lists the new assets and the AppImage first-run step (make it executable, then run it).

## Behavior

- The app checks GitHub releases on startup and from **Check for updates** in Settings. The check only reads the release list.
- The check reports stable releases only. A prerelease build also sees prereleases.
- Install types:

| Install | Update |
|---|---|
| Velopack (Setup.exe, Portable.zip, AppImage) | In the app: download, then restart. |
| `.tar.gz` and dev builds | The notification links to the release page. |

- Updating replaces only the app, so it needs no review table. Clicking **Update** is the consent.
- Velopack verifies package hashes. Settings and plans live outside the install folder and are untouched.

## UI

Layout and copy go to the user for approval before implementation. The surfaces reuse existing components and add no styling.

- **Home** shows an `InlineNotice` when an update is available, with its action inside the notice: **Update to X**, then **Downloading N%**, then **Restart**. A failed download offers **Retry**. A `.tar.gz` or dev build shows **View release**. Mockup: `docs/mockups/app-update.html`, layout B.
- `InlineNotice` gained an optional action (`ActionText`, `ActionCommand`). The button shows only while `ActionText` is set.
- **Settings, General** gets an "App updates" section with the current version, **Check for updates**, **Check for updates on startup** (on by default) and, from the auto-update issue, **Install updates automatically** (off by default). The check result shows in the Version row (`0.3.0 · Up to date`), so the page does not shift.
- The startup check runs from `App` when the switch is on.
- With automatic updates on, the app downloads in the background and applies the update on the next start.
- **One-time offer:** restarting into a manual update stores a pending flag. The next start shows an `InlineNotice` on Home: "Updated to X. Install future updates automatically?" with **Not now** and **Enable**. Either answer clears the flag and records the answer, so the offer never returns. `InlineNotice` gained an optional secondary action for this.
- **Automatic install:** with the switch on, a found update downloads without a notice (Settings shows "X installs on next start") and applies when the app closes. A failed background download falls back to the normal notice. `.tar.gz` and dev builds never stage.
- The catalog message on the game card is an `AppText` link (`Command`). Clicking it leaves the Games screen for Home, where the notice shows, and runs a check first when none has run. A failed check adds nothing to the card.

## Delivery order

1. **Package releases with Velopack.** Release workflow, `VelopackApp` startup hook, README Install section, removal of the MSI packaging.
2. **Add the update service.** Release check, channel and version selection, install-type detection, settings fields.
3. **Show updates on Home and in Settings.** Notification, manual update, restart, Settings section.
4. **Update automatically.** Background download, apply on next start, the one-time offer.
5. **Link the catalog message to the update.**

## Verification

- Non-UI tests: version and channel selection, install-type handling, settings persistence, one-time offer state.
- Headless state assertions for the Home notification and the Settings section. No new snapshot baselines.
- Manual: install one prerelease tag and update to the next on Windows and Linux. Confirm the in-app update shows no browser download warning. Check the `.tar.gz` shows the release link.

## Deferred

- Code signing and the Windows SmartScreen warning on first install.
- Menu entry and icon for the AppImage.
- Flatpak and Flathub.
- `.deb`, `.rpm` and AUR packages.
- Self-update for the `.tar.gz`.
- macOS.
