#!/usr/bin/env python3
"""Regenerates the local test repository: icons, the definition and index.json.

Run from anywhere: python3 dev-repository/generate.py
Bump a definition's revision whenever its content changes.
In the app, add dev-repository/index.json as a repository (a local path works).
The sample extractor needs no real game: see README.md.
"""
import hashlib
import json
import struct
import zipfile
import zlib
from pathlib import Path

ROOT = Path(__file__).resolve().parent


def svg(body: str) -> str:
    return f'<svg xmlns="http://www.w3.org/2000/svg" width="64" height="64" viewBox="0 0 64 64">{body}</svg>\n'


def blob(fill: str, accent: str) -> str:
    return svg(f'<circle cx="32" cy="32" r="24" fill="{fill}"/><circle cx="24" cy="26" r="6" fill="{accent}"/>')


def bar(top: str, side: str) -> str:
    return svg(f'<path d="M10 40 L22 22 H54 L42 40 Z" fill="{top}"/><rect x="10" y="40" width="32" height="10" fill="{side}"/>')


def box(body: str, tower: str) -> str:
    return svg(f'<rect x="8" y="22" width="48" height="30" rx="3" fill="{body}"/><rect x="26" y="8" width="12" height="16" fill="{tower}"/>')


def badge(color: str) -> str:
    return svg(f'<rect x="6" y="6" width="52" height="52" rx="12" fill="{color}"/><path d="M16 32 H42 M32 20 L44 32 L32 44" fill="none" stroke="#fff" stroke-width="6" stroke-linecap="round" stroke-linejoin="round"/>')


def with_badges(content: dict, colors: dict) -> tuple:
    """Gives each listed recipe a badge icon and returns the content plus the badge files."""
    recipes = [{**r, "icon": f"icons/recipe-{r['id']}.svg"} if r["id"] in colors else r for r in content["recipes"]]
    files = {f"recipe-{id}.svg": badge(color) for id, color in colors.items()}

    return {**content, "recipes": recipes}, files


def png(path: Path, size: int, color: tuple, shape: str) -> None:
    rows = bytearray()
    center, radius = (size - 1) / 2, size * 0.42
    for y in range(size):
        rows.append(0)
        for x in range(size):
            inside = (
                (x - center) ** 2 + (y - center) ** 2 <= radius**2
                if shape == "disc"
                else abs(x - center) < radius and abs(y - center) < radius
            )
            rows += bytes((*color, 255)) if inside else bytes((0, 0, 0, 0))

    def chunk(kind: bytes, data: bytes) -> bytes:
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))

    path.write_bytes(
        b"\x89PNG\r\n\x1a\n"
        + chunk(b"IHDR", struct.pack(">IIBBBBB", size, size, 8, 6, 0, 0, 0))
        + chunk(b"IDAT", zlib.compress(bytes(rows)))
        + chunk(b"IEND", b"")
    )


def ingredient(item: str, amount: float, chance: float | None = None) -> dict:
    entry = {"itemId": item, "amount": amount}
    if chance is not None:
        entry["chance"] = chance
    return entry


def recipe(id: str, name: str, machines: list, duration: float, inputs: list, outputs: list, icon: str | None = None) -> dict:
    entry = {"id": id, "name": name, "machineIds": machines, "duration": duration,
             "inputs": [ingredient(*pair) for pair in inputs], "outputs": [ingredient(*pair) for pair in outputs]}
    if icon:
        entry["icon"] = icon
    return entry


# Icons shared by the demo-game definitions, written to demo-game/1-0/icons/.
DEMO_SVG = {
    "iron-ore.svg": blob("#8a6f5a", "#b79a82"),
    "copper-ore.svg": blob("#b8693d", "#e0955f"),
    "limestone.svg": blob("#c9c4b4", "#e8e4d6"),
    "iron-ingot.svg": bar("#9fb3c8", "#6b7f95"),
    "copper-ingot.svg": bar("#e0955f", "#a8552a"),
    "smelter.svg": svg('<rect x="10" y="12" width="44" height="42" rx="4" fill="#d9534f"/><path d="M32 20 C24 32 24 40 32 46 C40 40 40 32 32 20Z" fill="#ffd166"/>'),
    "constructor.svg": box("#4f8fd9", "#2c5f9e"),
    "assembler.svg": box("#8e5fd1", "#5d3a94"),
    "press-gear.svg": svg('<circle cx="32" cy="32" r="14" fill="none" stroke="#59b36a" stroke-width="8" stroke-dasharray="6 4"/><circle cx="32" cy="32" r="6" fill="#59b36a"/>'),
}
DEMO_PNG = {
    "iron-plate.png": ((0x7a, 0xa2, 0xd6), "square"),
    "gear.png": ((0x59, 0xb3, 0x6a), "disc"),
    "copper-wire.png": ((0xe0, 0x95, 0x5f), "disc"),
    "concrete.png": ((0x9a, 0x9a, 0x9a), "square"),
    "circuit.png": ((0x2f, 0xa8, 0x8a), "square"),
}

DEMO_VANILLA = {
    "items": [
        {"id": "iron-ore", "name": "Iron Ore", "icon": "icons/iron-ore.svg"},
        {"id": "copper-ore", "name": "Copper Ore", "icon": "icons/copper-ore.svg"},
        {"id": "limestone", "name": "Limestone", "icon": "icons/limestone.svg"},
        {"id": "iron-ingot", "name": "Iron Ingot", "icon": "icons/iron-ingot.svg"},
        {"id": "copper-ingot", "name": "Copper Ingot", "icon": "icons/copper-ingot.svg"},
        {"id": "iron-plate", "name": "Iron Plate", "icon": "icons/iron-plate.png"},
        {"id": "gear", "name": "Gear", "icon": "icons/gear.png"},
        {"id": "copper-wire", "name": "Copper Wire", "icon": "icons/copper-wire.png"},
        {"id": "concrete", "name": "Concrete", "icon": "icons/concrete.png"},
        {"id": "circuit", "name": "Circuit", "icon": "icons/circuit.png"},
        {"id": "scrap", "name": "Scrap (no icon)"},
    ],
    "machines": [
        {"id": "smelter", "name": "Smelter", "speed": 1, "icon": "icons/smelter.svg"},
        {"id": "constructor", "name": "Constructor", "speed": 1, "icon": "icons/constructor.svg"},
        {"id": "assembler", "name": "Assembler", "speed": 1.5, "icon": "icons/assembler.svg"},
        {"id": "plain-machine", "name": "Plain machine (no icon)", "speed": 0.5},
    ],
    "recipes": [
        recipe("iron-ingot", "Iron Ingot", ["smelter"], 2, [("iron-ore", 1)], [("iron-ingot", 1)]),
        recipe("copper-ingot", "Copper Ingot", ["smelter"], 2, [("copper-ore", 1)], [("copper-ingot", 1)]),
        recipe("iron-plate", "Iron Plate", ["constructor", "assembler"], 6, [("iron-ingot", 3)], [("iron-plate", 2)]),
        recipe("copper-wire", "Copper Wire", ["constructor", "assembler"], 4, [("copper-ingot", 1)], [("copper-wire", 2)]),
        recipe("concrete", "Concrete", ["constructor"], 4, [("limestone", 3)], [("concrete", 1)]),
        recipe("gear", "Gear (recipe icon)", ["constructor", "plain-machine"], 4, [("iron-plate", 2)], [("gear", 1)], "icons/press-gear.svg"),
        recipe("circuit", "Circuit", ["assembler"], 8, [("iron-plate", 1), ("copper-wire", 3)], [("circuit", 1)]),
        recipe("scrap-melt", "Scrap Melting", ["smelter"], 3, [("scrap", 2)], [("iron-ingot", 1)]),
    ],
}

DEMO_VANILLA, DEMO_BADGES = with_badges(DEMO_VANILLA, {
    "iron-ingot": "#6b7f95", "copper-ingot": "#a8552a", "iron-plate": "#4f8fd9", "copper-wire": "#e0955f",
    "concrete": "#8a8a8a", "circuit": "#2fa88a",
})
DEMO_SVG.update(DEMO_BADGES)

DEMO_SIMPLE = {
    "items": [
        {"id": "iron-ore", "name": "Iron Ore", "icon": "icons/iron-ore.svg"},
        {"id": "iron-ingot", "name": "Iron Ingot", "icon": "icons/iron-ingot.svg"},
    ],
    "machines": [{"id": "smelter", "name": "Smelter", "speed": 1, "icon": "icons/smelter.svg"}],
    "recipes": [recipe("iron-ingot", "Iron Ingot", ["smelter"], 2, [("iron-ore", 1)], [("iron-ingot", 1)])],
}

TINY = {
    "items": [
        {"id": "wood", "name": "Wood", "icon": "icons/wood.svg"},
        {"id": "plank", "name": "Plank", "icon": "icons/plank.png"},
    ],
    "machines": [{"id": "saw", "name": "Saw", "speed": 1}],
    "recipes": [recipe("plank", "Plank", ["saw"], 1, [("wood", 1)], [("plank", 2)])],
}

TINY, TINY_BADGES = with_badges(TINY, {"plank": "#c29a62"})
TINY_SVG = {"wood.svg": blob("#7a5230", "#a5784a"), **TINY_BADGES}
TINY_PNG = {"plank.png": ((0xc2, 0x9a, 0x62), "square")}

PALETTE = [("#8a6f5a", "#b79a82"), ("#4f8fd9", "#2c5f9e"), ("#59b36a", "#2f7a41"), ("#d9a14f", "#9e7230"),
           ("#8e5fd1", "#5d3a94"), ("#d9534f", "#9e2f2c")]


def generated(items: list, machines: list, recipes: list, features: list | None = None) -> tuple:
    """Returns a definition body and its SVG icons, with one generated icon per item and machine."""
    ids = [entry[0] for entry in items + machines]
    svgs = {f"{id}.svg": blob(*PALETTE[index % len(PALETTE)]) for index, id in enumerate(ids)}
    content = {
        "items": [{"id": id, "name": name, "icon": f"icons/{id}.svg"} for id, name in items],
        "machines": [{"id": id, "name": name, "speed": speed, "icon": f"icons/{id}.svg"} for id, name, speed in machines],
        "recipes": recipes,
    }
    if features:
        content = {"requiredFeatures": features, **content}
    return content, svgs


# Output chances need the outputChance feature. Chance is the third value of an output.
PROBABILITY, PROBABILITY_SVG = generated(
    [("ore", "Ore"), ("dust", "Dust"), ("gem", "Gem"), ("ingot", "Ingot"), ("shard", "Shard")],
    [("crusher", "Crusher", 1), ("smelter", "Smelter", 1)],
    [
        recipe("crush-ore", "Crush Ore", ["crusher"], 2, [("ore", 1)], [("dust", 1), ("gem", 1, 0.25)]),
        recipe("lucky-smelt", "Lucky Smelt", ["smelter"], 2, [("ore", 1)], [("ingot", 1, 0.5)]),
        recipe("grind-dust", "Grind Dust", ["crusher"], 1, [("dust", 2)], [("shard", 1, 0.1), ("dust", 1, 0.5)]),
        recipe("sure-smelt", "Sure Smelt", ["smelter"], 2, [("dust", 1)], [("ingot", 1, 1)]),
    ],
    ["outputChance"],
)

# Cycles: catalyst is consumed and returned, scrap returns as ore, and seed grows itself.
LOOPS, LOOPS_SVG = generated(
    [("ore", "Ore"), ("ingot", "Ingot"), ("part", "Part"), ("scrap", "Scrap"), ("catalyst", "Catalyst"),
     ("seed", "Seed"), ("grain", "Grain")],
    [("smelter", "Smelter", 1), ("press", "Press", 1), ("recycler", "Recycler", 1), ("planter", "Planter", 1)],
    [
        recipe("smelt", "Smelt", ["smelter"], 2, [("ore", 1)], [("ingot", 1)]),
        recipe("catalyzed-smelt", "Catalyzed Smelt", ["smelter"], 2, [("ore", 2), ("catalyst", 1)],
               [("ingot", 3), ("catalyst", 1)]),
        recipe("press-part", "Press Part", ["press"], 2, [("ingot", 1)], [("part", 1), ("scrap", 1)]),
        recipe("recycle-scrap", "Recycle Scrap", ["recycler"], 2, [("scrap", 2)], [("ore", 1)]),
        recipe("regrow", "Regrow", ["planter"], 4, [("seed", 1)], [("seed", 2)]),
        recipe("harvest", "Harvest", ["planter"], 4, [("seed", 1)], [("grain", 3)]),
    ],
)

# Machine setup: foundries and smelters have a clock and slots, assemblers have slots only.
SHARDS = {"itemId": "power-shard", "step": 0.5}
SETUP, SETUP_SVG = generated(
    [("iron-ore", "Iron Ore"), ("iron-ingot", "Iron Ingot"), ("gear", "Gear"), ("cable", "Cable"), ("power-shard", "Power Shard")],
    [("smelter", "Smelter", 1), ("foundry", "Foundry", 2), ("assembler-1", "Assembler 1", 0.75), ("assembler-2", "Assembler 2", 1.25)],
    [
        recipe("smelt-iron", "Smelt Iron", ["smelter", "foundry"], 2, [("iron-ore", 1)], [("iron-ingot", 1)]),
        recipe("make-gear", "Make Gear", ["assembler-1", "assembler-2"], 0.5, [("iron-ingot", 2)], [("gear", 1)]),
        recipe("make-cable", "Make Cable", ["assembler-1", "assembler-2"], 0.5, [("iron-ingot", 1)], [("cable", 2)]),
    ],
    ["machineClock", "machineModules"],
)
for machine in SETUP["machines"]:
    if machine["id"] in ("smelter", "foundry"):
        machine["clock"] = {"min": 0.01, "max": 2.5, "unlockItem": SHARDS}
        machine["moduleSlots"] = ({"count": 1, "forbiddenEffects": ["speed"]} if machine["id"] == "smelter"
                                  else {"count": 2, "effectScale": 0.5, "forbiddenEffects": ["speed"]})
    else:
        machine["moduleSlots"] = {"count": 2 if machine["id"] == "assembler-1" else 4}
for entry in SETUP["recipes"]:
    if entry["id"] == "make-gear":
        entry["forbiddenEffects"] = ["productivity"]
SETUP_SVG.update({"somersloop.svg": blob(*PALETTE[3]), "speed-module.svg": blob(*PALETTE[1]),
                  "productivity-module.svg": blob(*PALETTE[2])})
SETUP["modules"] = [
    {"id": "somersloop", "name": "Somersloop", "icon": "icons/somersloop.svg", "effects": {"productivity": 1}},
    {"id": "speed-module", "name": "Speed Module", "icon": "icons/speed-module.svg", "effects": {"speed": 0.2}},
    {"id": "productivity-module", "name": "Productivity Module", "icon": "icons/productivity-module.svg",
     "effects": {"speed": -0.05, "productivity": 0.04}},
]
SETUP["effectLimits"] = {"minSpeed": 0.2, "maxProductivity": 3}

# Power is an item of kind power. Machines draw it through `power`, and generators are recipes that output it.
POWER, POWER_SVG = generated(
    [("iron-ore", "Iron Ore"), ("iron-ingot", "Iron Ingot"), ("coal", "Coal"), ("water", "Water"), ("electricity", "Electricity")],
    [("smelter", "Smelter", 1), ("coal-generator", "Coal Generator", 1)],
    [
        recipe("smelt-iron", "Smelt Iron", ["smelter"], 2, [("iron-ore", 1)], [("iron-ingot", 1)]),
        recipe("burn-coal", "Burn Coal", ["coal-generator"], 4, [("coal", 1), ("water", 3)], [("electricity", 300000)]),
    ],
    ["machineClock", "machineModules", "power"],
)
for item in POWER["items"]:
    if item["id"] == "electricity":
        item.update({"kind": "power", "unit": "W"})
for machine in POWER["machines"]:
    if machine["id"] == "smelter":
        machine["clock"] = {"min": 0.01, "max": 2.5}
        machine["moduleSlots"] = {"count": 1}
        machine["power"] = {"itemId": "electricity", "rate": 4000, "clockExponent": 1.321928, "productivityExponent": 2}
POWER["modules"] = [{"id": "somersloop", "name": "Somersloop", "effects": {"productivity": 1}}]

MINERS = ["miner-mk1", "miner-mk2", "miner-mk3"]

# Extractors are machines with input-less recipes: tier is machine speed, purity is one recipe per level.
MINING = {
    "items": [
        {"id": "iron-ore", "name": "Iron Ore", "icon": "icons/iron-ore.svg"},
        {"id": "iron-ingot", "name": "Iron Ingot", "icon": "icons/iron-ingot.svg"},
    ],
    "machines": [
        {"id": "miner-mk1", "name": "Miner Mk.1", "speed": 1, "icon": "icons/miner-mk1.svg"},
        {"id": "miner-mk2", "name": "Miner Mk.2", "speed": 2, "icon": "icons/miner-mk2.svg"},
        {"id": "miner-mk3", "name": "Miner Mk.3", "speed": 4, "icon": "icons/miner-mk3.svg"},
        {"id": "smelter", "name": "Smelter", "speed": 1, "icon": "icons/smelter.svg"},
    ],
    "recipes": [
        recipe("iron-ore-impure", "Iron Ore (Impure)", MINERS, 1, [], [("iron-ore", 0.5)]),
        recipe("iron-ore-normal", "Iron Ore (Normal)", MINERS, 1, [], [("iron-ore", 1)]),
        recipe("iron-ore-pure", "Iron Ore (Pure)", MINERS, 1, [], [("iron-ore", 2)]),
        recipe("iron-ingot", "Iron Ingot", ["smelter"], 2, [("iron-ore", 1)], [("iron-ingot", 1)]),
    ],
}
MINING_SVG = {
    "iron-ore.svg": DEMO_SVG["iron-ore.svg"],
    "iron-ingot.svg": DEMO_SVG["iron-ingot.svg"],
    "smelter.svg": DEMO_SVG["smelter.svg"],
    "miner-mk1.svg": box("#d9a14f", "#9e7230"),
    "miner-mk2.svg": box("#d98a4f", "#9e5c30"),
    "miner-mk3.svg": box("#d9704f", "#9e3f30"),
}

# (game id, game name, version id, version name, [(variant id, variant name, content, revision)], svg icons, png icons)
GAMES = [
    ("demo-game", "Demo game", "1-0", "1.0",
     [("vanilla", "Vanilla", DEMO_VANILLA, 3), ("simple", "Simple", DEMO_SIMPLE, 1)], DEMO_SVG, DEMO_PNG),
    ("tiny-game", "Tiny game", "1-0", "1.0", [("base", "Base", TINY, 2)], TINY_SVG, TINY_PNG),
    ("mining-game", "Mining game", "1-0", "1.0", [("base", "Base", MINING, 1)], MINING_SVG, {}),
    ("probability-game", "Probability game", "1-0", "1.0", [("base", "Base", PROBABILITY, 1)], PROBABILITY_SVG, {}),
    ("loop-game", "Loop game", "1-0", "1.0", [("base", "Base", LOOPS, 1)], LOOPS_SVG, {}),
    ("setup-game", "Setup game", "1-0", "1.0", [("base", "Base", SETUP, 1)], SETUP_SVG, {}),
    ("power-game", "Power game", "1-0", "1.0", [("base", "Base", POWER, 1)], POWER_SVG, {}),
    # Content None: the committed file is kept as is and only indexed. It has no icons.
    ("factorio", "Factorio", "2-1", "2.1", [("vanilla", "Vanilla", None, None)], {}, {}),
]


def write_icons(directory: Path, svgs: dict, pngs: dict) -> None:
    if not svgs and not pngs:
        return
    directory.mkdir(parents=True, exist_ok=True)
    for name, content in svgs.items():
        (directory / name).write_text(content, encoding="utf-8")
    for name, (color, shape) in pngs.items():
        png(directory / name, 48, color, shape)


SAMPLE_EXTRACTOR_VERSION = "0.1.0"


def sample_extractor() -> dict:
    """Builds sample-extractor/SampleExtractor.zip and returns its catalog entry."""
    directory = ROOT / "sample-extractor"
    directory.mkdir(exist_ok=True)
    files = {
        "SampleExtractor/modInfo.json": json.dumps({"name": "Sample Extractor", "version": SAMPLE_EXTRACTOR_VERSION}, indent=2) + "\n",
        "SampleExtractor/readme.txt": "Installed by the Factory Planner dev repository. Safe to delete.\n",
    }
    archive = directory / "SampleExtractor.zip"
    with zipfile.ZipFile(archive, "w", zipfile.ZIP_DEFLATED) as zip_file:
        for name, text in sorted(files.items()):
            entry = zipfile.ZipInfo(name, date_time=(2026, 1, 1, 0, 0, 0))
            entry.compress_type = zipfile.ZIP_DEFLATED
            zip_file.writestr(entry, text)
    return {
        "gameId": "sample",
        "name": "Sample Game",
        "sourceId": "sample-extractor",
        "version": SAMPLE_EXTRACTOR_VERSION,
        "download": "https://example.org/sample-extractor.zip",
        "guide": "https://example.org/sample-extractor",
        "install": [{
            "requires": 1,
            "locate": {"steam": {"appId": 1}},
            "archive": {"url": "sample-extractor/SampleExtractor.zip",
                        "sha256": hashlib.sha256(archive.read_bytes()).hexdigest()},
            "extractTo": "Mods",
        }],
    }


def main() -> None:
    games = []

    for game_id, game_name, version_id, version_name, variants, svgs, pngs in GAMES:
        directory = ROOT / game_id / version_id
        write_icons(directory / "icons", svgs, pngs)
        entries = []

        for variant_id, variant_name, content, revision in variants:
            path = directory / f"{variant_id}.json"
            if content is None:
                data = path.read_bytes()
                revision = json.loads(data)["revision"]
            else:
                document = {"schemaVersion": 1, "revision": revision,
                            "game": {"id": game_id, "version": version_id, "variant": variant_id},
                            "rateUnit": "minute", **content}
                data = (json.dumps(document, indent=2) + "\n").encode("utf-8")
                path.write_bytes(data)
            entries.append({"id": variant_id, "name": variant_name, "definition": {
                "url": f"{game_id}/{version_id}/{variant_id}.json",
                "revision": revision,
                "sha256": hashlib.sha256(data).hexdigest()}})

        games.append({"id": game_id, "name": game_name,
                      "versions": [{"id": version_id, "name": version_name, "variants": entries}]})

    index = {"schemaVersion": 1, "id": "dev", "name": "Local test definitions", "games": games,
             "extractors": [sample_extractor()]}
    (ROOT / "index.json").write_text(json.dumps(index, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
