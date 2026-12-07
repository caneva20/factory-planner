# Dev repository

Local test definitions. Add `index.json` as a repository in the app (a local path works).

`python3 dev-repository/generate.py` regenerates `demo-game`, `tiny-game` and `mining-game`, then rewrites `index.json` with the revision and SHA-256 of every definition. Bump a definition's revision when its content changes.

## Mining game
`mining-game/1-0/base.json` has resource extraction: Mk.1 to Mk.3 miners with impure, normal and pure iron ore recipes that have no inputs, plus a smelter.
## Factorio

`factorio/2-1/vanilla.json` is a hand-maintained early-game slice: science packs 1 and 2, basic oil, and what they need. `generate.py` only indexes it.

- Source: [FactorioLab](https://github.com/factoriolab/factoriolab) data for Factorio 2.1.20, converted once.
- Icons: none. The definition ships without icons.
- Factorio belongs to Wube Software.

## Sample extractor

`sample-extractor/SampleExtractor.zip` is a dummy extractor that tests Install, Update and Remove without a real game. The index lists it as `Sample Game` with a recipe that points to the zip beside `index.json`; only a source on your own disk may do that.

1. Run `python3 dev-repository/generate.py`.
2. In Settings, Sources, add `dev-repository/index.json`. Confirm that the source may install extractors.
3. Open Games and choose Install on `Sample Game`. Steam does not know the game, so pick any empty folder as the game folder.
4. The review lists the game folder and the actions. Approve. The zip's files appear in `<folder>/Mods/SampleExtractor/`.
5. To test Update, raise `SAMPLE_EXTRACTOR_VERSION` in `generate.py`, run it, then choose Refresh on the source. Remove deletes the installed files and keeps the rest of `Mods`.
6. To test a stopped run, change a file in `Mods/SampleExtractor/` between opening the review and approving it.

The sample does not export game data, so the card shows Installed from the install record only.
