# Game definitions contract

Factory Planner has no built-in game data. It reads games, items, machines, and recipes from external repositories. This document defines the two file formats and the rules that apply to them. Both formats have JSON Schemas in `docs/schemas/`:

- `repository-index.schema.json`
- `game-definition.schema.json`

Schemas cover structure only. The rules under "Semantic rules" need code checks, which the app and the definitions repository CI both run.

## Repository index

An index is a JSON file at an HTTPS URL or a local path. It can list definitions,
icon packs, or both. The [source contract](sources.md) defines registration,
refresh, and pack references. An index holds no recipes.

```json
{
  "schemaVersion": 1,
  "id": "official",
  "name": "Official definitions",
  "games": [
    {
      "id": "satisfactory",
      "name": "Satisfactory",
      "versions": [
        {
          "id": "1-0",
          "name": "1.0",
          "variants": [
            {
              "id": "vanilla",
              "name": "Vanilla",
              "definition": {
                "url": "satisfactory/1-0/vanilla.json",
                "revision": 3,
                "sha256": "<64 lowercase hex characters>",
                "minAppVersion": "0.5.0"
              }
            }
          ]
        }
      ]
    }
  ]
}
```

- `id` is the repository identity. The app warns when two configured repositories declare the same `id`.
- `definition.url` and every `icon` may be relative. Relative locations resolve against the file that contains them.
- `definition.revision` and `sha256` must match the definition file. The app rejects a download whose hash differs.
- `minAppVersion` is optional. The app hides entries that need a newer version.
- `requiredFeatures` is optional. The app ignores an index that lists a feature it does not know.
- `games`, `iconPacks`, and `extractors` default to empty. An index must declare at least one of them.
- `iconPacks` lists objects with a `url` pointing to an [icon-pack manifest](icon-packs.md).

## Game definition

One file per game, version, and variant. Data only, no scripts.

```json
{
  "schemaVersion": 1,
  "revision": 3,
  "game": { "id": "satisfactory", "version": "1-0", "variant": "vanilla" },
  "rateUnit": "minute",
  "items": [
    { "id": "iron-ore", "name": "Iron Ore", "icon": "icons/iron-ore.svg" },
    { "id": "iron-ingot", "name": "Iron Ingot", "icon": "icons/iron-ingot.svg" }
  ],
  "machines": [
    { "id": "smelter", "name": "Smelter", "speed": 1 }
  ],
  "recipes": [
    {
      "id": "iron-ingot",
      "name": "Iron Ingot",
      "machineIds": ["smelter"],
      "duration": 2,
      "inputs": [{ "itemId": "iron-ore", "amount": 1 }],
      "outputs": [{ "itemId": "iron-ingot", "amount": 1 }]
    }
  ]
}
```

### Fields

- `revision` is an integer that grows with every published change to the file.
- `game` must match the index entry that points to the file.
- `rateUnit` is the unit the app shows rates in: `second`, `minute`, or `hour`.
- `duration` is the time of one craft, in seconds.
- `inputs` and `outputs` are amounts per craft. `outputs` needs at least one entry.
- `outputs[].chance` is the probability that the output drops on a craft, greater than 0 and at most 1. It defaults to 1. `amount` is the quantity when it drops. A file that uses `chance` must list `outputChance` in `requiredFeatures`.
- `machines[].speed` multiplies crafting speed. It defaults to 1.
- `recipes[].families` lists the recipe families a recipe belongs to. `machines[].familySpeeds` maps a family to the speed that machine crafts it at. A machine crafts a recipe at the speed of the recipe family it lists, and at `speed` when it lists none. A file that uses either field must list `machineFamilySpeeds` in `requiredFeatures`.
- A family in `familySpeeds` must be used by some recipe. A machine must not list several families of one recipe at different speeds.
- `icon` is optional on items, machines, modules, and recipes.
- `inputs` may be empty. A recipe with no inputs is a source, so a plan produces the item without a supply node.
### Machine modifications

A plan can set a clock and fill module slots on each recipe node. The settings apply to every machine of the node.

- `machines[].clock` is a speed multiplier the plan chooses between `min` and `max`. The range must include 1, which is the default. `unlockItem` names the item a machine needs for each `step` of clock above 1, so a clock of 2.2 with `step` 0.5 needs 3 of that item per machine. A file that uses `clock` must list `machineClock` in `requiredFeatures`.
- `modules[]` lists items that go into machine slots. `effects.speed` and `effects.productivity` are fractions added to the base: 0.2 is +20%. Speed may be negative. An omitted effect is 0.
- `machines[].moduleSlots.count` is the number of slots. A machine without `moduleSlots` takes no modules. `effectScale` multiplies the effects of each module in the machine and defaults to 1. `forbiddenEffects` lists effects the slots reject: a module with a non-zero value for one of them cannot go in these slots.
- `recipes[].forbiddenEffects` lists effects the recipe rejects, in the same way.
- `effectLimits.minSpeed` is the lowest speed multiplier modules can bring a machine to, and `effectLimits.maxProductivity` is the highest total productivity bonus. Both are optional.
- A file that uses `modules`, `moduleSlots`, `effectLimits`, or `forbiddenEffects` must list `machineModules` in `requiredFeatures`.

Effects add up across a machine's modules, each scaled by `effectScale`:

```
speed multiplier        = clock × max(minSpeed, 1 + Σ speed)
productivity multiplier = 1 + min(maxProductivity, max(0, Σ productivity))
```

Speed multiplies the crafts per second of the machine. Productivity multiplies outputs and leaves inputs unchanged.

Satisfactory: a Somersloop adds +100% productivity in a one-slot machine. In a machine with `n` slots, `effectScale` is `1 / n`, so filling every slot adds +100%.
```json
"items": [{ "id": "power-shard", "name": "Power Shard" }],
"modules": [{ "id": "somersloop", "name": "Somersloop", "effects": { "productivity": 1 } }],
"machines": [
  {
    "id": "assembler",
    "name": "Assembler",
    "clock": { "min": 0.01, "max": 2.5, "unlockItem": { "itemId": "power-shard", "step": 0.5 } },
    "moduleSlots": { "count": 2, "effectScale": 0.5 }
  }
]
```

Factorio: a speed module has `effects.speed` 0.2. A productivity module has a positive `productivity` and a negative `speed`. Recipes that do not accept productivity list it in `forbiddenEffects`. `effectLimits` is `{ "minSpeed": 0.2, "maxProductivity": 3 }`. See `docs/schemas/fixtures/valid/definition-modules.json`.

### Resource extraction
An extractor is a machine whose recipes have `inputs: []`. Model its variables as follows:
- **Tier:** one machine per tier, with `speed` as the rate multiplier.
- **Node quality, such as purity:** one recipe per level, with the multiplier in the output `amount`.

Satisfactory miners with `rateUnit` `minute` (see `docs/schemas/fixtures/valid/definition-extraction.json`):
```json
"machines": [
  { "id": "miner-mk1", "name": "Miner Mk.1", "speed": 1 },
  { "id": "miner-mk2", "name": "Miner Mk.2", "speed": 2 }
],
"recipes": [
  {
    "id": "iron-ore-pure",
    "name": "Iron Ore (Pure)",
    "machineIds": ["miner-mk1", "miner-mk2"],
    "duration": 1,
    "inputs": [],
    "outputs": [{ "itemId": "iron-ore", "amount": 2 }]
  }
]
```
A Mk.1 miner on a pure node yields 2 per second, 120 per minute. A Mk.2 miner yields 240 per minute.

### Conversion to processor values

The processor takes recipe amounts per activity unit and an activity rate per machine. For a recipe run on a machine:

```
activity rate per machine = machine speed for the recipe / recipe duration   (crafts per second)
machine count             = activity / activity rate per machine
```

Input amounts are passed through unchanged. Output amounts are passed as `amount × chance`, the long-run average per craft. The app converts crafts per second to `rateUnit` only for display.

## Icons

An icon is an SVG or PNG file of at most 64 KiB. The app downloads icons with the definition and stores them in the factory folder. A missing, oversized, or undecodable icon falls back to the generic icon. The definition hash does not cover icon files.

## Identity and stability

- Every `id` is a slug: lowercase letters, digits, and single hyphens. A game version id may also contain dots, such as `1.0` or `0.8.3`.
- IDs are unique within their list: items, machines, recipes.
- An ID must never be reused for something else. Renaming the display name is fine. Removing an entry is fine. Reusing its ID for a different recipe is not, because saved plans refer to it.

## Evolution

- Loaders ignore unknown optional fields.
- `requiredFeatures` lists features a file needs. A loader that does not know every listed feature refuses the file and tells the user to update the app.
- A breaking change bumps `schemaVersion`.
- Entries are objects, so fields such as power can be added later without breaking old files.

## Semantic rules

The schema cannot express these. The app and the definitions CI must enforce them:

1. IDs are unique per list.
2. Every `itemId` in a recipe exists in `items`.
3. Every `machineIds` entry exists in `machines`.
4. `game` matches the index entry.
5. `sha256` and `revision` in the index match the file.
6. Relative locations stay inside the repository root. They never contain `..` segments that leave it.
7. A clock range includes 1, and `unlockItem.itemId` exists in `items`.
8. `moduleSlots.count` is at least 1, and `effectScale` is positive.

## Fixtures

`docs/schemas/fixtures/` holds files that the schema tests load:

- `valid/` must pass.
- `invalid/` must fail, one defect per file.
