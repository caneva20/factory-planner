#!/usr/bin/env python3
"""Regenerates the local test repository: icons, the definition and index.json.

Run from anywhere: python3 dev-repository/generate.py
Bump REVISION whenever the definition content changes.
In the app, add dev-repository/index.json as a repository (a local path works).
"""
import hashlib
import json
import struct
import zlib
from pathlib import Path

ROOT = Path(__file__).resolve().parent
GAME, VERSION, VARIANT = "demo-game", "1-0", "vanilla"
REVISION = 1
DIRECTORY = ROOT / GAME / VERSION
ICONS = DIRECTORY / "icons"


def svg(body: str) -> str:
    return f'<svg xmlns="http://www.w3.org/2000/svg" width="64" height="64" viewBox="0 0 64 64">{body}</svg>\n'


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


def write_icons() -> None:
    ICONS.mkdir(parents=True, exist_ok=True)
    files = {
        "iron-ore.svg": svg('<circle cx="32" cy="32" r="24" fill="#8a6f5a"/><circle cx="24" cy="26" r="6" fill="#b79a82"/>'),
        "iron-ingot.svg": svg('<path d="M10 40 L22 22 H54 L42 40 Z" fill="#9fb3c8"/><rect x="10" y="40" width="32" height="10" fill="#6b7f95"/>'),
        "smelter.svg": svg('<rect x="10" y="12" width="44" height="42" rx="4" fill="#d9534f"/><path d="M32 20 C24 32 24 40 32 46 C40 40 40 32 32 20Z" fill="#ffd166"/>'),
        "constructor.svg": svg('<rect x="8" y="22" width="48" height="30" rx="3" fill="#4f8fd9"/><rect x="26" y="8" width="12" height="16" fill="#2c5f9e"/>'),
        "press-gear.svg": svg('<circle cx="32" cy="32" r="14" fill="none" stroke="#59b36a" stroke-width="8" stroke-dasharray="6 4"/><circle cx="32" cy="32" r="6" fill="#59b36a"/>'),
    }
    for name, content in files.items():
        (ICONS / name).write_text(content, encoding="utf-8")

    png(ICONS / "iron-plate.png", 48, (0x7a, 0xa2, 0xd6), "square")
    png(ICONS / "gear.png", 48, (0x59, 0xb3, 0x6a), "disc")


def definition() -> dict:
    def ingredient(item: str, amount: float) -> dict:
        return {"itemId": item, "amount": amount}

    return {
        "schemaVersion": 1,
        "revision": REVISION,
        "game": {"id": GAME, "version": VERSION, "variant": VARIANT},
        "rateUnit": "minute",
        "items": [
            {"id": "iron-ore", "name": "Iron Ore", "icon": "icons/iron-ore.svg"},
            {"id": "iron-ingot", "name": "Iron Ingot", "icon": "icons/iron-ingot.svg"},
            {"id": "iron-plate", "name": "Iron Plate", "icon": "icons/iron-plate.png"},
            {"id": "gear", "name": "Gear", "icon": "icons/gear.png"},
            {"id": "scrap", "name": "Scrap (no icon)"},
        ],
        "machines": [
            {"id": "smelter", "name": "Smelter", "speed": 1, "icon": "icons/smelter.svg"},
            {"id": "constructor", "name": "Constructor", "speed": 1, "icon": "icons/constructor.svg"},
            {"id": "plain-machine", "name": "Plain machine (no icon)", "speed": 0.5},
        ],
        "recipes": [
            {
                "id": "iron-ingot",
                "name": "Iron Ingot",
                "machineIds": ["smelter"],
                "duration": 2,
                "inputs": [ingredient("iron-ore", 1)],
                "outputs": [ingredient("iron-ingot", 1)],
            },
            {
                "id": "iron-plate",
                "name": "Iron Plate",
                "machineIds": ["constructor"],
                "duration": 6,
                "inputs": [ingredient("iron-ingot", 3)],
                "outputs": [ingredient("iron-plate", 2)],
            },
            {
                "id": "gear",
                "name": "Gear (recipe icon)",
                "icon": "icons/press-gear.svg",
                "machineIds": ["constructor", "plain-machine"],
                "duration": 4,
                "inputs": [ingredient("iron-plate", 2)],
                "outputs": [ingredient("gear", 1)],
            },
            {
                "id": "scrap-melt",
                "name": "Scrap Melting",
                "machineIds": ["smelter"],
                "duration": 3,
                "inputs": [ingredient("scrap", 2)],
                "outputs": [ingredient("iron-ingot", 1)],
            },
        ],
    }


def main() -> None:
    write_icons()
    content = (json.dumps(definition(), indent=2) + "\n").encode("utf-8")
    (DIRECTORY / f"{VARIANT}.json").write_bytes(content)

    index = {
        "schemaVersion": 1,
        "id": "dev",
        "name": "Local test definitions",
        "games": [
            {
                "id": GAME,
                "name": "Demo game",
                "versions": [
                    {
                        "id": VERSION,
                        "name": "1.0",
                        "variants": [
                            {
                                "id": VARIANT,
                                "name": "Vanilla",
                                "definition": {
                                    "url": f"{GAME}/{VERSION}/{VARIANT}.json",
                                    "revision": REVISION,
                                    "sha256": hashlib.sha256(content).hexdigest(),
                                },
                            }
                        ],
                    }
                ],
            }
        ],
    }
    (ROOT / "index.json").write_text(json.dumps(index, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
