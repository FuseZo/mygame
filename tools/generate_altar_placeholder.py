#!/usr/bin/env python3
"""Generate the original draft altar/landmark sprite without dependencies.

The magenta corner tag marks this as temporary art. It is deliberately a
visual landmark asset; the sprite does not imply a fuel or refill system.
"""
from __future__ import annotations

import binascii
import struct
import zlib
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
OUTPUT = ROOT / "Assets" / "Resources" / "Art" / "Nodes" / "altar_placeholder.png"
WIDTH = 64
HEIGHT = 80
TRANSPARENT = (0, 0, 0, 0)
OUTLINE = (20, 22, 27, 255)
STONE_DARK = (60, 63, 68, 255)
STONE = (103, 105, 108, 255)
STONE_LIGHT = (151, 150, 143, 255)
GOLD_DARK = (126, 82, 30, 255)
GOLD = (201, 151, 60, 255)
GOLD_LIGHT = (244, 211, 123, 255)
PLACEHOLDER_MARK = (255, 0, 255, 255)


def rect(
    pixels: list[list[tuple[int, int, int, int]]],
    x0: int,
    y0: int,
    x1: int,
    y1: int,
    color: tuple[int, int, int, int],
) -> None:
    for y in range(max(0, y0), min(HEIGHT - 1, y1) + 1):
        for x in range(max(0, x0), min(WIDTH - 1, x1) + 1):
            pixels[y][x] = color


def write_png(path: Path, pixels: list[list[tuple[int, int, int, int]]]) -> None:
    def chunk(kind: bytes, data: bytes) -> bytes:
        checksum = binascii.crc32(kind + data) & 0xFFFFFFFF
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", checksum)

    raw = b"".join(
        b"\x00" + bytes(channel for pixel in row for channel in pixel)
        for row in pixels
    )
    header = struct.pack(">IIBBBBB", WIDTH, HEIGHT, 8, 6, 0, 0, 0)
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(
        b"\x89PNG\r\n\x1a\n"
        + chunk(b"IHDR", header)
        + chunk(b"IDAT", zlib.compress(raw, 9))
        + chunk(b"IEND", b"")
    )


def draw_altar() -> list[list[tuple[int, int, int, int]]]:
    pixels = [[TRANSPARENT for _ in range(WIDTH)] for _ in range(HEIGHT)]

    # Broad stepped base and a tall stone pedestal make the landmark readable
    # at the same isometric scale as the supplied trees and rocks.
    rect(pixels, 7, 71, 56, 78, OUTLINE)
    rect(pixels, 10, 69, 53, 75, STONE_DARK)
    rect(pixels, 14, 65, 49, 71, OUTLINE)
    rect(pixels, 17, 64, 46, 68, STONE)
    rect(pixels, 19, 59, 44, 65, OUTLINE)
    rect(pixels, 22, 58, 41, 62, STONE_LIGHT)

    rect(pixels, 20, 34, 43, 61, OUTLINE)
    rect(pixels, 23, 37, 40, 59, STONE_DARK)
    rect(pixels, 26, 38, 37, 58, STONE)
    rect(pixels, 28, 39, 31, 56, STONE_LIGHT)

    # Top slab and a simple gold rune; there is no flame or fuel indicator.
    rect(pixels, 9, 26, 54, 36, OUTLINE)
    rect(pixels, 12, 28, 51, 33, STONE_LIGHT)
    rect(pixels, 15, 29, 48, 31, STONE)
    rect(pixels, 29, 39, 34, 55, GOLD_DARK)
    rect(pixels, 26, 42, 37, 46, GOLD)
    rect(pixels, 30, 46, 33, 53, GOLD_LIGHT)
    rect(pixels, 27, 52, 36, 55, GOLD)

    # A few deterministic chips keep the draft in the pixel-art style.
    rect(pixels, 18, 67, 21, 68, STONE_LIGHT)
    rect(pixels, 42, 60, 44, 61, STONE_DARK)
    rect(pixels, 14, 30, 17, 31, STONE_DARK)

    # Temporary-art marker, matching the existing draft Elias frames.
    rect(pixels, 1, 1, 3, 3, PLACEHOLDER_MARK)
    return pixels


def main() -> None:
    write_png(OUTPUT, draw_altar())
    print(f"Generated draft altar sprite: {OUTPUT.relative_to(ROOT)}")


if __name__ == "__main__":
    main()
