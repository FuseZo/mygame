#!/usr/bin/env python3
"""Extract supplied preview sheets and generate draft cardinal Elias frames.

The source sheets have opaque preview backgrounds. Only those known preview
colors are keyed out; the supplied artwork itself is not redrawn. ImageMagick
is used for extraction, and the companion generator writes clearly marked
placeholder frames for the four cardinal Elias directions.
"""
from __future__ import annotations

import subprocess
from pathlib import Path

if __package__:
    from .generate_elias_placeholders import generate as generate_elias_placeholders
else:
    from generate_elias_placeholders import generate as generate_elias_placeholders

ROOT = Path(__file__).resolve().parents[1]
ART = ROOT / "Assets" / "Resources" / "Art"
TILE_SOURCE = ROOT / "batch_a_v3_sheet_2x.png"
NODE_SOURCE = ROOT / "batch_b_sheet_2x.png"
ROCK_SOURCE = ROOT / "batch_b_rocks_ore_sheet_2x.png"
ELIAS_SOURCE = ROOT / "elias_idle_walk_48x64_preview.png"
PREVIEW_BG = "#1C1E22"
ELIAS_BGS = ("#24262C", "#30323A")

# Tile rectangles are the actual 128x90 components in the 2x sheet, not the
# surrounding preview cells.  The names describe how the renderer uses them.
TILES = {
    "ash_00": (6, 6),
    "ash_01": (140, 6),
    "ash_02": (274, 6),
    "ash_03": (6, 104),
    "ash_04": (140, 104),
    "ash_05": (274, 104),
    "ash_06": (6, 398),
    "ash_07": (140, 398),
    "ash_08": (274, 398),
    "grass_00": (408, 6),
    "grass_01": (542, 6),
    "grass_02": (676, 6),
    "grass_03": (944, 202),
    "grass_04": (408, 300),
    "grass_05": (676, 300),
    "grass_06": (810, 300),
    "grass_07": (944, 300),
    "rock_00": (408, 104),
    "rock_01": (944, 594),
    "rock_02": (944, 692),
    "rock_03": (676, 594),
    "ash_grass_00": (140, 202),
    "ash_grass_01": (274, 202),
    "ash_grass_02": (542, 202),
    "ash_grass_03": (6, 300),
    "ash_grass_04": (140, 300),
    "ash_grass_05": (274, 300),
    "grass_ash_00": (408, 202),
    "grass_ash_01": (676, 202),
    "grass_ash_02": (810, 202),
    "grass_ash_03": (542, 300),
    "ash_rock_00": (140, 594),
    "ash_rock_01": (274, 594),
    "ash_rock_02": (542, 594),
    "rock_ash_00": (408, 594),
    "rock_ash_01": (676, 692),
    "rock_ash_02": (810, 692),
    "grass_rock_00": (408, 692),
    "grass_rock_01": (542, 692),
    "rock_grass_00": (140, 692),
    "rock_grass_01": (274, 692),
}

# Object bounds are measured from non-background connected components in the
# supplied 2x sheets.  A small transparent padding prevents edge clipping.
NODES = {
    "tree_00": (NODE_SOURCE, (26, 26, 119, 197)),
    "tree_01": (NODE_SOURCE, (164, 30, 257, 197)),
    "tree_02": (NODE_SOURCE, (302, 38, 395, 197)),
    "rock_00": (ROCK_SOURCE, (42, 36, 109, 93)),
    "rock_01": (ROCK_SOURCE, (174, 46, 243, 93)),
    "rock_02": (ROCK_SOURCE, (312, 42, 375, 93)),
    "ore_amber": (ROCK_SOURCE, (32, 132, 105, 197)),
    "ore_blue": (ROCK_SOURCE, (304, 132, 377, 197)),
    "rubble_00": (ROCK_SOURCE, (176, 172, 241, 199)),
    "rubble_01": (ROCK_SOURCE, (448, 172, 513, 199)),
}


def run_convert(arguments: list[str]) -> None:
    subprocess.run(["convert", *arguments], check=True)


def extract_rect(source: Path, rect: tuple[int, int, int, int], destination: Path,
                 background: tuple[str, ...], resize: str, padding: int = 0) -> None:
    x0, y0, x1, y1 = rect
    x0 = max(0, x0 - padding)
    y0 = max(0, y0 - padding)
    x1 += padding
    y1 += padding
    width, height = x1 - x0 + 1, y1 - y0 + 1
    destination.parent.mkdir(parents=True, exist_ok=True)
    arguments = [
        str(source), "-crop", f"{width}x{height}+{x0}+{y0}", "+repage",
        "-alpha", "on",
    ]
    for color in background:
        arguments += ["-transparent", color]
    arguments += ["-filter", "point", "-resize", resize, str(destination)]
    run_convert(arguments)


def component_bounds(source: Path, region: tuple[int, int, int, int]) -> list[tuple[int, int, int, int]]:
    """Find separated non-background components in one preview-sheet region."""
    width, height = map(int, subprocess.check_output(
        ["identify", "-format", "%w %h", str(source)]).split())
    raw = subprocess.check_output(["convert", str(source), "rgb:-"])
    pixels = [tuple(raw[i:i + 3]) for i in range(0, len(raw), 3)]
    background = (28, 30, 34)
    rx0, ry0, rx1, ry1 = region
    foreground = {
        (x, y)
        for y in range(ry0, ry1 + 1)
        for x in range(rx0, rx1 + 1)
        if pixels[y * width + x] != background
    }
    remaining = set(foreground)
    bounds: list[tuple[int, int, int, int]] = []
    while remaining:
        seed = remaining.pop()
        stack = [seed]
        component = {seed}
        while stack:
            x, y = stack.pop()
            for dy in (-1, 0, 1):
                for dx in (-1, 0, 1):
                    if not (dx or dy):
                        continue
                    neighbor = (x + dx, y + dy)
                    if neighbor in remaining:
                        remaining.remove(neighbor)
                        component.add(neighbor)
                        stack.append(neighbor)
        if len(component) >= 8:
            xs = [p[0] for p in component]
            ys = [p[1] for p in component]
            bounds.append((min(xs), min(ys), max(xs), max(ys)))
    return sorted(bounds, key=lambda b: (b[0], b[1]))


def main() -> None:
    for name, (x, y) in TILES.items():
        extract_rect(TILE_SOURCE, (x, y, x + 127, y + 89),
                     ART / "Tiles" / f"{name}.png", (PREVIEW_BG,), "50%")

    # The second tile row also contains the supplied ground-decal previews.
    decals = component_bounds(TILE_SOURCE, (542, 104, 1071, 193))
    for index, bounds in enumerate(decals):
        extract_rect(TILE_SOURCE, bounds, ART / "Decals" / f"decal_{index:02d}.png",
                     (PREVIEW_BG,), "50%", padding=1)

    for name, (source, bounds) in NODES.items():
        extract_rect(source, bounds, ART / "Nodes" / f"{name}.png",
                     (PREVIEW_BG,), "50%", padding=2)

    # Elias preview cells are 192x256: exactly 4x the supplied 48x64 frames.
    # Keep these 24 supplied frames as the four diagonal direction sets.
    for row in range(6):
        for column in range(4):
            extract_rect(ELIAS_SOURCE,
                         (column * 192, row * 256, column * 192 + 191, row * 256 + 255),
                         ART / "Elias" / f"elias_{column}_{row}.png",
                         ELIAS_BGS, "25%")

    # Add 24 original, visibly tagged draft frames for North/East/South/West.
    placeholder_count = generate_elias_placeholders()
    print(f"Extracted {len(TILES)} tiles, {len(decals)} decals, "
          f"{len(NODES)} node sprites, and {24 + placeholder_count} Elias frames "
          f"(24 supplied + {placeholder_count} draft placeholders) into {ART}")


if __name__ == "__main__":
    main()
