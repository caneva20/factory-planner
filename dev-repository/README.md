# Dev repository

Local test definitions. Add `index.json` as a repository in the app (a local path works).

`python3 dev-repository/generate.py` regenerates `demo-game`, `tiny-game`, `mining-game`, `probability-game`, `loop-game`, `setup-game` and `power-game`, then rewrites `index.json` with the revision and SHA-256 of every definition. Bump a definition's revision when its content changes.

## Mining game
`mining-game/1-0/base.json` has resource extraction: Mk.1 to Mk.3 miners with impure, normal and pure iron ore recipes that have no inputs, plus a smelter.
## Probability game
`probability-game/1-0/base.json` tests output chances: a guaranteed output beside a 25% one, a single 50% output, and a recipe whose 50% output is also its input.
## Loop game
`loop-game/1-0/base.json` tests cycles: a catalyst that a recipe consumes and returns, ore to ingot to scrap and back to ore, and a seed that regrows itself.
## Setup game
`setup-game/1-0/base.json` tests machine setup. Smelter (1 slot) and Foundry (2 half-effect slots) have a clock from 1% to 250% with a Power Shard per 50% above 100%, and accept only the Somersloop. Assembler 1 and 2 have 2 and 4 slots, no clock, and accept speed and productivity modules. Make Gear forbids productivity.
## Power game
`power-game/1-0/base.json` tests power. Electricity is a power item in watts. The smelter draws 4 kW with a clock exponent of 1.321928 and a productivity exponent of 2, and a Somersloop adds productivity. The coal generator burns coal and water into electricity.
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
