#!/usr/bin/env python3
"""Generate draft cardinal Elias sprites as clearly marked placeholders.

The supplied sheet remains the base art. These simple original pixel-art frames
are temporary placeholders for North, East, South, and West until approved art
is available. No third-party Python packages are required.
"""
from __future__ import annotations

import binascii
import struct
import zlib
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
OUTPUT = ROOT / "Assets" / "Resources" / "Art" / "Elias"
WIDTH = 48
HEIGHT = 64
TRANSPARENT = (0, 0, 0, 0)
OUTLINE = (24, 25, 30, 255)
CLOAK_DARK = (48, 52, 58, 255)
CLOAK = (67, 72, 78, 255)
HOOD = (82, 87, 92, 255)
ARMOR = (145, 155, 160, 255)
ARMOR_LIGHT = (190, 198, 200, 255)
LEATHER = (105, 65, 45, 255)
SKIN = (190, 175, 145, 255)
EYE = (25, 25, 30, 255)
LANTERN_FRAME = (70, 45, 25, 255)
LANTERN_GLOW = (255, 180, 60, 255)
LANTERN_CORE = (255, 230, 140, 255)
PLACEHOLDER_MARK = (255, 0, 255, 255)


def rect(pixels: list[list[tuple[int, int, int, int]]], x0: int, y0: int, x1: int, y1: int,
         color: tuple[int, int, int, int]) -> None:
    for y in range(max(0, y0), min(HEIGHT - 1, y1) + 1):
        for x in range(max(0, x0), min(WIDTH - 1, x1) + 1):
            pixels[y][x] = color


def pixel(pixels: list[list[tuple[int, int, int, int]]], x: int, y: int,
          color: tuple[int, int, int, int]) -> None:
    if 0 <= x < WIDTH and 0 <= y < HEIGHT:
        pixels[y][x] = color


def line(pixels: list[list[tuple[int, int, int, int]]], x0: int, y0: int, x1: int, y1: int,
         color: tuple[int, int, int, int]) -> None:
    dx = abs(x1 - x0)
    sx = 1 if x0 < x1 else -1
    dy = -abs(y1 - y0)
    sy = 1 if y0 < y1 else -1
    error = dx + dy
    while True:
        pixel(pixels, x0, y0, color)
        if x0 == x1 and y0 == y1:
            break
        doubled = 2 * error
        if doubled >= dy:
            error += dy
            x0 += sx
        if doubled <= dx:
            error += dx
            y0 += sy


def write_png(path: Path, pixels: list[list[tuple[int, int, int, int]]]) -> None:
    def chunk(kind: bytes, data: bytes) -> bytes:
        checksum = binascii.crc32(kind + data) & 0xFFFFFFFF
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", checksum)

    raw = b"".join(b"\x00" + bytes(channel for pixel_value in row for channel in pixel_value)
                   for row in pixels)
    header = struct.pack(">IIBBBBB", WIDTH, HEIGHT, 8, 6, 0, 0, 0)
    path.write_bytes(
        b"\x89PNG\r\n\x1a\n"
        + chunk(b"IHDR", header)
        + chunk(b"IDAT", zlib.compress(raw, 9))
        + chunk(b"IEND", b"")
    )


def draw_frame(direction: str, frame: int) -> list[list[tuple[int, int, int, int]]]:
    pixels = [[TRANSPARENT for _ in range(WIDTH)] for _ in range(HEIGHT)]
    bob = [0, -1, 0, -1, 0, -1][frame]
    stride = [0, 2, 4, 2, 0, -2][frame]

    # Legs and boots are drawn first so the cloak overlaps their upper ends.
    left_x = 18 + stride
    right_x = 28 - stride
    for x in (left_x, right_x):
        rect(pixels, x - 1, 44 + bob, x + 5, 59 + bob, OUTLINE)
        rect(pixels, x, 45 + bob, x + 4, 57 + bob, CLOAK_DARK)
        rect(pixels, x - 1, 57 + bob, x + 6, 61 + bob, OUTLINE)
        rect(pixels, x, 58 + bob, x + 5, 60 + bob, LEATHER)

    # Cloak and body.
    for y in range(22 + bob, 49 + bob):
        half_width = 8 + (y - 22 - bob) // 8
        rect(pixels, 24 - half_width - 1, y, 24 + half_width + 1, y, OUTLINE)
        rect(pixels, 24 - half_width, y, 24 + half_width, y, CLOAK)
    rect(pixels, 16, 38 + bob, 32, 42 + bob, LEATHER)
    rect(pixels, 23, 38 + bob, 25, 42 + bob, ARMOR_LIGHT)

    # Shoulder armor and arms.
    rect(pixels, 12, 24 + bob, 18, 31 + bob, OUTLINE)
    rect(pixels, 13, 24 + bob, 17, 29 + bob, ARMOR)
    rect(pixels, 14, 24 + bob, 16, 25 + bob, ARMOR_LIGHT)
    rect(pixels, 30, 24 + bob, 36, 31 + bob, OUTLINE)
    rect(pixels, 31, 24 + bob, 35, 29 + bob, ARMOR)
    rect(pixels, 32, 24 + bob, 34, 25 + bob, ARMOR_LIGHT)
    rect(pixels, 12, 30 + bob, 16, 42 + bob, CLOAK_DARK)
    rect(pixels, 32, 30 + bob, 36, 42 + bob, CLOAK_DARK)
    rect(pixels, 12, 41 + bob, 16, 44 + bob, SKIN)
    rect(pixels, 32, 41 + bob, 36, 44 + bob, SKIN)

    # Hood and direction-specific face/back/profile.
    rect(pixels, 16, 7 + bob, 32, 25 + bob, OUTLINE)
    rect(pixels, 18, 9 + bob, 30, 23 + bob, HOOD)
    if direction == "north":
        rect(pixels, 20, 11 + bob, 28, 22 + bob, CLOAK_DARK)
        line(pixels, 24, 11 + bob, 24, 21 + bob, HOOD)
    elif direction == "south":
        rect(pixels, 20, 12 + bob, 28, 21 + bob, SKIN)
        pixel(pixels, 22, 15 + bob, EYE)
        pixel(pixels, 26, 15 + bob, EYE)
        rect(pixels, 23, 19 + bob, 25, 19 + bob, LEATHER)
    elif direction == "east":
        rect(pixels, 25, 12 + bob, 30, 21 + bob, SKIN)
        pixel(pixels, 28, 15 + bob, EYE)
        pixel(pixels, 31, 16 + bob, SKIN)
        rect(pixels, 18, 11 + bob, 24, 22 + bob, CLOAK_DARK)
    else:  # west
        rect(pixels, 18, 12 + bob, 23, 21 + bob, SKIN)
        pixel(pixels, 20, 15 + bob, EYE)
        pixel(pixels, 17, 16 + bob, SKIN)
        rect(pixels, 24, 11 + bob, 30, 22 + bob, CLOAK_DARK)

    # Lantern and handle, placed on the side appropriate to the facing direction.
    lantern_x = 36 if direction in {"north", "east"} else 7
    hand_x = 34 if lantern_x > 24 else 14
    line(pixels, hand_x, 41 + bob, lantern_x + 3, 35 + bob, OUTLINE)
    rect(pixels, lantern_x, 34 + bob, lantern_x + 7, 45 + bob, OUTLINE)
    rect(pixels, lantern_x + 1, 36 + bob, lantern_x + 6, 43 + bob, LANTERN_FRAME)
    rect(pixels, lantern_x + 2, 37 + bob, lantern_x + 5, 42 + bob, LANTERN_GLOW)
    rect(pixels, lantern_x + 3, 38 + bob, lantern_x + 4, 41 + bob, LANTERN_CORE)

    # A magenta corner tag makes these draft placeholders unambiguous in-game.
    rect(pixels, 1, 1, 3, 3, PLACEHOLDER_MARK)
    return pixels


def generate() -> int:
    """Write the 24 draft cardinal frames and return the number written."""
    OUTPUT.mkdir(parents=True, exist_ok=True)
    count = 0
    for direction in ("north", "east", "south", "west"):
        for frame in range(6):
            path = OUTPUT / f"elias_{direction}_placeholder_{frame}.png"
            write_png(path, draw_frame(direction, frame))
            count += 1
    return count


def main() -> None:
    count = generate()
    print(f"Generated {count} draft Elias placeholder frames in {OUTPUT}")


if __name__ == "__main__":
    main()
