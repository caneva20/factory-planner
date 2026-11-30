# Dev repository

Local test definitions. Add `index.json` as a repository in the app (a local path works).

`python3 dev-repository/generate.py` regenerates `demo-game` and `tiny-game`, then rewrites `index.json` with the revision and SHA-256 of every definition. Bump a definition's revision when its content changes.

## Factorio

`factorio/2-1/vanilla.json` is a hand-maintained early-game slice: science packs 1 and 2, basic oil, and what they need. `generate.py` only indexes it.

- Source: [FactorioLab](https://github.com/factoriolab/factoriolab) data for Factorio 2.1.20, converted once.
- Icons: none. The definition ships without icons.
- Factorio belongs to Wube Software.
