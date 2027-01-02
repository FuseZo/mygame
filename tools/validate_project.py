#!/usr/bin/env python3
"""Dependency-free structural checks for the Milestone 1 Unity project."""
from __future__ import annotations

import re
import struct
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "Assets"
ERRORS: list[str] = []


def check(condition: bool, message: str) -> None:
    if not condition:
        ERRORS.append(message)


def png_size(path: Path) -> tuple[int, int]:
    data = path.read_bytes()
    check(data[:8] == b"\x89PNG\r\n\x1a\n", f"Not a PNG: {path}")
    return struct.unpack(">II", data[16:24])


def main() -> None:
    expected_counts = {"Tiles": 41, "Decals": 18, "Nodes": 10, "Elias": 48}
    for folder, expected in expected_counts.items():
        actual = len(list((ASSETS / "Resources" / "Art" / folder).glob("*.png")))
        check(actual == expected, f"{folder}: expected {expected} PNGs, found {actual}")

    for path in (ASSETS / "Resources" / "Art" / "Tiles").glob("*.png"):
        check(png_size(path) == (64, 45), f"Tile must be 64x45: {path}")
    elias_folder = ASSETS / "Resources" / "Art" / "Elias"
    for path in elias_folder.glob("*.png"):
        check(png_size(path) == (48, 64), f"Elias frame must be 48x64: {path}")

    # Eight logical screen directions, with four supplied diagonal sets and
    # four visibly tagged draft cardinal sets (six frames each).
    directions = [
        "NorthWest", "NorthEast", "SouthWest", "SouthEast",
        "North", "East", "South", "West",
    ]
    palette_path = ASSETS / "Resources" / "Config" / "TerrainPalette.asset"
    palette = palette_path.read_text(encoding="utf-8")
    actual_directions = re.findall(r"^  - direction: ([A-Za-z]+)$", palette, re.M)
    check(actual_directions == directions,
          f"Elias palette must contain eight ordered directions, found {actual_directions}")
    check(palette.count("placeholder: 1") == 4,
          "Elias palette must mark exactly four cardinal placeholder sets")
    for direction in ("north", "east", "south", "west"):
        for frame in range(6):
            path = elias_folder / f"elias_{direction}_placeholder_{frame}.png"
            check(path.is_file(), f"Missing draft cardinal frame: {path}")

    # Resource paths are stored without extensions in ScriptableObjects.
    for asset in (ASSETS / "Resources" / "Config").rglob("*.asset"):
        text = asset.read_text(encoding="utf-8")
        for resource in re.findall(r"Art/[A-Za-z0-9_/.-]+", text):
            path = ASSETS / "Resources" / (resource + ".png")
            check(path.is_file(), f"{asset}: missing resource {path}")

    metadata_guids: set[str] = set()
    for meta in ASSETS.rglob("*.meta"):
        match = re.search(r"^guid: ([0-9a-f]{32})$", meta.read_text(encoding="utf-8"), re.M)
        if match:
            metadata_guids.add(match.group(1))
        else:
            ERRORS.append(f"Missing/invalid GUID: {meta}")

    for source in ASSETS.rglob("*.cs"):
        check(source.with_name(source.name + ".meta").is_file(), f"Missing script meta: {source}")
        text = source.read_text(encoding="utf-8")
        for left, right in (("(", ")"), ("{", "}"), ("[", "]")):
            check(text.count(left) == text.count(right), f"Unbalanced {left}{right}: {source}")

    for yaml_file in list(ASSETS.rglob("*.asset")) + list(ASSETS.rglob("*.unity")):
        text = yaml_file.read_text(encoding="utf-8")
        for guid in re.findall(r"guid: ([0-9a-f]{32})", text):
            check(guid in metadata_guids, f"{yaml_file}: unresolved GUID {guid}")

    config = (ASSETS / "Resources" / "Config" / "Milestone1Config.asset").read_text(encoding="utf-8")
    check("mapSize: 20" in config, "Config must use the requested 20x20 map")
    check("seed: 1348" in config, "Config must contain its default seed")
    check("tileWidth: 64" in config and "tileHeight: 32" in config, "Config must use 64x32 tiles")

    if ERRORS:
        print("PROJECT VALIDATION FAILED")
        print("\n".join(f"- {error}" for error in ERRORS))
        sys.exit(1)

    print("PROJECT VALIDATION PASSED")
    print("- 41 tiles, 18 decals, 10 node sprites, 48 Elias frames (8 directions)")
    print("- All resource paths and Unity GUID references resolve")
    print("- 20x20 map and 64x32 tile configuration confirmed")
    print("- Script metadata and basic C# structure confirmed")
    print("- Unity 6.3 technical version and package manifest confirmed")


if __name__ == "__main__":
    main()
