#!/usr/bin/env python3
"""Dependency-free structural checks for the Perlin + WFC Unity project."""
from __future__ import annotations

import json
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
    expected_counts = {"Tiles": 41, "Decals": 18, "Nodes": 11, "Elias": 48}
    for folder, expected in expected_counts.items():
        actual = len(list((ASSETS / "Resources" / "Art" / folder).glob("*.png")))
        check(actual == expected, f"{folder}: expected {expected} PNGs, found {actual}")

    for path in (ASSETS / "Resources" / "Art" / "Tiles").glob("*.png"):
        check(png_size(path) == (64, 45), f"Tile must be 64x45: {path}")
    elias_folder = ASSETS / "Resources" / "Art" / "Elias"
    for path in elias_folder.glob("*.png"):
        check(png_size(path) == (48, 64), f"Elias frame must be 48x64: {path}")

    altar_sprite = ASSETS / "Resources" / "Art" / "Nodes" / "altar_placeholder.png"
    check(altar_sprite.is_file(), f"Missing draft altar sprite: {altar_sprite}")
    if altar_sprite.is_file():
        check(png_size(altar_sprite) == (64, 80), "Altar draft sprite must be 64x80")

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
    guid_sources: dict[str, Path] = {}
    for meta in ASSETS.rglob("*.meta"):
        match = re.search(r"^guid: ([0-9a-f]{32})$", meta.read_text(encoding="utf-8"), re.M)
        if not match:
            ERRORS.append(f"Missing/invalid GUID: {meta}")
            continue
        guid = match.group(1)
        if guid in metadata_guids:
            ERRORS.append(f"Duplicate GUID {guid}: {guid_sources[guid]} and {meta}")
        metadata_guids.add(guid)
        guid_sources[guid] = meta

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
    check("mapSize: 64" in config, "Config must use the requested 64x64 map")
    check("seed: 1348" in config, "Config must contain its default seed")
    check("wfcAttempts: 12" in config, "Config must contain deterministic WFC retry settings")
    check("playerSpawn: {x: 31.5, y: 31.5}" in config,
          "Config must spawn Elias at the center of the 64x64 map")
    check("tileWidth: 64" in config and "tileHeight: 32" in config,
          "Config must use 64x32 tiles")
    check("placementAttempts" not in config, "Old Poisson-only placement setting must be removed")
    config_refs = re.findall(r"^  - \{fileID: 11400000, guid: [0-9a-f]{32}, type: 2\}$", config, re.M)
    check(len(config_refs) == 4, "Config must reference Tree, Rock, Ore, and Altar definitions")

    expected_nodes = {"Tree": (0, 120), "Rock": (1, 80), "Ore": (2, 40), "Altar": (3, 1)}
    for name, (kind, count) in expected_nodes.items():
        path = ASSETS / "Resources" / "Config" / "Nodes" / f"{name}.asset"
        check(path.is_file(), f"Missing node definition: {path}")
        if not path.is_file():
            continue
        text = path.read_text(encoding="utf-8")
        check(re.search(rf"^  kind: {kind}$", text, re.M) is not None,
              f"{name}: incorrect node kind")
        check(re.search(rf"^  spawnCount: {count}$", text, re.M) is not None,
              f"{name}: expected spawnCount {count}")

    map_source = (ASSETS / "Scripts" / "Map" / "MapGenerator.cs").read_text(encoding="utf-8")
    layout_source = (ASSETS / "Scripts" / "Nodes" / "NodePlacer.cs").read_text(encoding="utf-8")
    game_source = (ASSETS / "Scripts" / "Game" / "Milestone1Game.cs").read_text(encoding="utf-8")
    check("PerlinNoise" in map_source and "new WfcSolver" in map_source,
          "MapGenerator must combine Perlin weights with WFC")
    check("CollapseBest" in layout_source and "ClearAround" in layout_source,
          "NodePlacer must use WFC layout and exclusion zones")
    check("LateUpdate" in game_source and "FollowPlayerCamera" in game_source,
          "Milestone1Game must follow the player camera")

    version_path = ROOT / "ProjectSettings" / "ProjectVersion.txt"
    check(version_path.is_file() and "m_EditorVersion: 6000.3.31f1" in version_path.read_text(encoding="utf-8"),
          "Project must use installed Unity 6000.3.31f1")
    manifest_path = ROOT / "Packages" / "manifest.json"
    try:
        manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
        check("dependencies" in manifest, "Package manifest must contain dependencies")
    except (OSError, ValueError) as error:
        ERRORS.append(f"Invalid package manifest: {error}")

    if ERRORS:
        print("PROJECT VALIDATION FAILED")
        print("\n".join(f"- {error}" for error in ERRORS))
        sys.exit(1)

    print("PROJECT VALIDATION PASSED")
    print("- 41 tiles, 18 decals, 11 node/landmark sprites (10 existing node sprites + 1 altar draft), 48 Elias frames")
    print("- All resource paths and Unity GUID references resolve")
    print("- 64x64 map, 120 trees + 80 rocks + 40 ore + 1 altar confirmed")
    print("- Perlin + WFC, layout exclusion zones, and follow-camera hooks confirmed")
    print("- Script metadata and Unity 6000.3.31f1 confirmed; package manifest parsed")
    print("- Structural checks only; Unity compile/play-test was not run in the sandbox")


if __name__ == "__main__":
    main()
