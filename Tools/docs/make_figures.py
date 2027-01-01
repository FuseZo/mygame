#!/usr/bin/env python3
"""สร้างภาพประกอบใน docs/ จากข้อมูลที่เกมใช้จริง

ภาพใน docs ไม่ได้วาดมือและไม่ได้มาจาก build เพราะ sandbox รัน Unity ไม่ได้
สคริปต์นี้อ่านค่าเดียวกับที่เกมอ่าน แล้ววาดด้วย projection และสีชุดเดียวกัน
จึงแก้ config หรือตารางสีแล้วรันใหม่ ภาพจะไม่ห่างจากความจริง

    python3 Tools/docs/make_figures.py

ผลลัพธ์
  docs/smash-not-dig.png   ผนังทุบไม่ได้ vs วัตถุบนพื้นและวัตถุติดผนังที่ทุบได้ (หัวข้อ 13.1)
  docs/smash-objects.png   สิ่งที่ทุบได้ตอนนี้ วาดด้วยภาพยืนจริงจาก atlas (ขั้น C1) พร้อม tier จาก digging.json
  ตัวเลขความสูงอ่านจาก view.json ช่องภาพอ่านจากตารางใน PixelArt.cs
"""

import json
import os
import re
from collections import OrderedDict

from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
CONFIG = os.path.join(ROOT, "Assets", "StreamingAssets", "Config")
DOCS = os.path.join(ROOT, "docs")

TILE = 56.0          # ความกว้างครึ่งช่องบนจอ (พิกเซล) ตามสัดส่วนของกล้อง iso
HEIGHT = 46.0        # ความสูง 1 หน่วยในฉากคิดเป็นกี่พิกเซล
PAD = 26

# ตัวคูณแสงเดียวกับ PlaceholderMeshes.Chunk: ฝาบนเต็มซ้ายหม่นขวามืดพื้นที่เข้มสุด
LIGHT_LEFT, LIGHT_RIGHT, LIGHT_FLOOR = 0.72, 0.52, 0.42


def read(path):
    with open(path, encoding="utf-8") as handle:
        return json.load(handle)


def csharp_source(source):
    """ไฟล์ C# ในโปรเจกต์ default อยู่โฟลเดอร์ Game แต่ส่ง path เต็มจาก Core ได้"""
    folder = "Game" if os.sep not in source else os.path.dirname(source)
    return open(os.path.join(ROOT, "Assets", "HollowChoir", folder, os.path.basename(source)), encoding="utf-8").read()


def colors_from(source, dictionary):
    """อ่าน Color32(r, g, b, 255) ที่เป็น { "ชื่อ", new Color32(...) } จากโค้ด C# เพื่อไม่ให้ภาพกับเกมคนละสี"""
    block = csharp_source(source).split(dictionary, 1)[1].split("};", 1)[0]
    pairs = re.findall(r'\{\s*"([^"]+)",\s*new Color32\((\d+),\s*(\d+),\s*(\d+)', block)
    return OrderedDict((name, (int(r), int(g), int(b))) for name, r, g, b in pairs)


def palette_from(source, array_name):
    """อ่านสีลำดับเดิมของ new Color32[...] ใน biome — ใต้ดินใช้สีตามลำดับใน underground.json"""
    block = csharp_source(source).split(array_name, 1)[1].split("};", 1)[0]
    return [(int(r), int(g), int(b)) for r, g, b in re.findall(r"new Color32\((\d+),\s*(\d+),\s*(\d+)", block)]


def numbers_from(source, names):
    text = open(os.path.join(ROOT, "Assets", "HollowChoir", "Game", source), encoding="utf-8").read()
    found = {}
    for name in names:
        match = re.search(name + r"\s*=\s*([0-9.]+)f?", text)
        found[name] = float(match.group(1)) if match else 1.0
    return found


def view_numbers():
    """ขั้น C1: ตัวเลขการวาดย้ายไปอยู่ใน view.json แล้ว ให้อ่านจากไฟล์เดียวกับที่เกมอ่าน"""
    view = read(os.path.join(CONFIG, "view.json"))
    return {"RockHeight": view["wallHeight"], "ObjectHeight": view["objectHeight"]}


def object_cells():
    """อ่านตารางภาพยืนของวัตถุใต้ดินจาก PixelArt.cs ภาพใน docs จึงไม่ห่างจากโค้ดจริง"""
    block = csharp_source("PixelArt.cs").split("UndergroundObjects = new Dictionary<string, int>", 1)[1].split("};", 1)[0]
    return dict((name, int(cell)) for name, cell in re.findall(r'\{\s*"([^"]+)",\s*(\d+)\s*\}', block))


def atlas():
    path = os.path.join(ROOT, "Assets", "HollowChoir", "Game", "Resources", "HollowChoirAtlas.png")
    return Image.open(path).convert("RGBA") if os.path.exists(path) else None


def standing_sprite(image, sheet, cell, origin, gx, gy, scale=None):
    """วางภาพยืนของวัตถุตรงกลางช่อง เหมือน PlaceholderMeshes.Standing (จุดอ้างอิงอยู่กลางฐานของก้อน)"""
    if sheet is None or cell is None:
        return False
    x, y = cell % 16 * 32, cell // 16 * 32
    if scale is None:
        scale = TILE / 16.0                 # หนึ่งช่องกว้าง TILE*2 พิกเซลบนจอ ไทล์ใน atlas กว้าง 32 พิกเซล
    piece = sheet.crop((x, y, x + 32, y + 32)).resize((int(32 * scale), int(32 * scale)), Image.NEAREST)
    cx, cy = to_px(origin, gx + 0.5, gy + 0.5)
    image.paste(piece, (int(cx - piece.width / 2), int(cy - 24 * scale)), piece)
    return True


def shade(color, light):
    return tuple(int(channel * light) for channel in color)


def font(size, bold=False):
    name = "DejaVuSans-Bold.ttf" if bold else "DejaVuSans.ttf"
    for folder in ("/usr/share/fonts/truetype/dejavu", "/usr/share/fonts"):
        path = os.path.join(folder, name)
        if os.path.exists(path):
            return ImageFont.truetype(path, size)
    return ImageFont.load_default()


def scene(x, y):
    """Projection เดียวกับ SurfaceView.ToScene: แกน x ไปทางขวา-ลง y ไปทางซ้าย-ลง"""
    return (x - y) / 2.0, (x + y) / 4.0


def to_px(origin, x, y, height=0.0):
    sx, sy = scene(x, y)
    return (origin[0] + sx * TILE * 2, origin[1] + sy * TILE * 2 - height * HEIGHT)


def iso_box(draw, origin, gx, gy, width, depth, height, color, outline=(20, 18, 26)):
    """วาดกล่อง iso หนึ่งก้อน ฝาบนยกตาม height เรียงด้านที่กล้องเห็นสองด้านเหมือนในเกม"""
    x1, y1 = gx + width, gy + depth
    cap = [to_px(origin, gx, gy, height), to_px(origin, x1, gy, height),
           to_px(origin, x1, y1, height), to_px(origin, gx, y1, height)]
    left = [to_px(origin, gx, y1, height), to_px(origin, x1, y1, height),
            to_px(origin, x1, y1, 0), to_px(origin, gx, y1, 0)]
    right = [to_px(origin, x1, gy, height), to_px(origin, x1, y1, height),
             to_px(origin, x1, y1, 0), to_px(origin, x1, gy, 0)]
    draw.polygon(left, fill=shade(color, LIGHT_LEFT), outline=outline)
    draw.polygon(right, fill=shade(color, LIGHT_RIGHT), outline=outline)
    draw.polygon(cap, fill=shade(color, 1.0), outline=outline)


def iso_floor(draw, origin, gx, gy, color):
    quad = [to_px(origin, gx, gy), to_px(origin, gx + 1, gy),
            to_px(origin, gx + 1, gy + 1), to_px(origin, gx, gy + 1)]
    draw.polygon(quad, fill=color, outline=(20, 18, 26))


def cross(draw, center, size, color):
    draw.line([(center[0] - size, center[1] - size), (center[0] + size, center[1] + size)], fill=color, width=7)
    draw.line([(center[0] - size, center[1] + size), (center[0] + size, center[1] - size)], fill=color, width=7)


def tick(draw, center, size, color):
    draw.line([(center[0] - size, center[1]), (center[0] - size / 5, center[1] + size * 0.8),
               (center[0] + size, center[1] - size * 0.8)], fill=color, width=7)


def wrap(text, limit):
    words, lines, line = text.split(), [], ""
    for word in words:
        if len(line) + len(word) + 1 > limit:
            lines.append(line.strip())
            line = word
        else:
            line += " " + word
    lines.append(line.strip())
    return lines


def wrap(text, limit):
    lines, line = [], ""
    for word in text.split():
        if len(line) + len(word) + 1 > limit:
            lines.append(line.strip())
            line = word
        else:
            line += (" " if line else "") + word
    lines.append(line.strip())
    return lines


def figure_smash_not_dig(objects, heights, biome, rules, art=None, sheet=None):
    width, height, panel, gap = 1380, 520, 440, 14
    image = Image.new("RGB", (width, height), (24, 22, 30))
    draw = ImageDraw.Draw(image)
    title_font, text_font, label_font = font(21, True), font(17), font(16)
    good, bad, ink, dim = (96, 214, 130), (244, 84, 96), (176, 170, 192), (130, 124, 148)

    panels = [
        ("A", "WALL = SOLID ROCK", bad,
         "not breakable in V0.1 (wallsBreakable is false)",
         'clicking it answers: "%s"' % rules.get("wall_message", "")),
        ("B", "NODES ON THE FLOOR", good,
         "breakable, and they block walking until smashed",
         "after the smash the tile is walkable floor again"),
        ("C", "OBJECT ON A WALL", good,
         "the object breaks, the bare wall next to it does not",
         "hanging_house and rift_eye sit on rock like this"),
    ]

    for index, (letter, title, mark, sub, note) in enumerate(panels):
        left = 20 + index * (panel + gap)
        draw.rectangle([left, 16, left + panel, height - 16], fill=(32, 30, 40), outline=(58, 54, 68))
        draw.text((left + 18, 28), letter + "  " + title, font=title_font, fill=(236, 232, 244))

        y = 60
        for line in wrap(sub, 46):
            draw.text((left + 18, y), line, font=text_font, fill=ink)
            y += 20
        y += 4
        for line in wrap(note, 46):
            draw.text((left + 18, y), line, font=text_font, fill=dim)
            y += 20

        origin = (left + panel // 2, y + 150)
        mark_at = (left + panel - 40, height - 46)
        if mark is bad:
            cross(draw, mark_at, 18, bad)
        else:
            tick(draw, mark_at, 20, good)

        order = sorted([(x, y) for y in range(3) for x in range(3)], key=lambda t: -(t[0] + t[1]))

        def label(gx, gy, text, color, height_used):
            sx, sy = scene(gx + 0.5, gy + 0.5)
            draw.text((origin[0] + sx * TILE * 2 - 34, origin[1] + sy * TILE * 2 + 16), text, font=label_font, fill=color)

        if index == 0:
            for gx, gy in order:
                iso_box(draw, origin, gx, gy, 1, 1, heights["RockHeight"], biome)

        if index == 1:
            for gx, gy in [(x, y) for y in range(3) for x in range(3)]:
                iso_floor(draw, origin, gx, gy, shade(biome, LIGHT_FLOOR))
            nodes = [((0, 2), "copper", 0), ((1, 1), "boulder", 0), ((2, 0), "iron", 1)]
            for (gx, gy), name, tier in sorted(nodes, key=lambda n: -(n[0][0] + n[0][1])):
                # ขั้น C1: วัตถุที่ทุบได้เป็นภาพที่ยืนบนพื้น ไม่ใช่กล่องที่ยกขึ้น
                if not standing_sprite(image, sheet, art.get(name), origin, gx, gy):
                    iso_box(draw, origin, gx, gy, 1, 1, heights["ObjectHeight"], objects[name])
                label(gx, gy, "%s t%d" % (name, tier), objects[name], heights["ObjectHeight"])

        if index == 2:
            for gx, gy in order:
                if gy == 2:
                    iso_box(draw, origin, gx, gy, 1, 1, heights["RockHeight"], biome)
                else:
                    iso_floor(draw, origin, gx, gy, shade(biome, LIGHT_FLOOR))
            gx, gy = 1, 1
            mounted = heights["RockHeight"] * 0.55
            iso_box(draw, origin, gx, gy, 1, 1, mounted, objects["hanging_house"])
            label(gx, gy, "hanging_house", objects["hanging_house"], mounted)
            cross(draw, (origin[0] - TILE * 1.15, origin[1] - TILE * 0.15), 14, bad)

    image.save(os.path.join(DOCS, "smash-not-dig.png"))
    return "docs/smash-not-dig.png"


def figure_smash_objects(digging, tiles, world, objects, art=None, sheet=None):
    rules = OrderedDict((rule["id"], rule) for rule in digging["dig"])
    tile_of = OrderedDict((tile["id"], tile) for tile in tiles["tiles"])
    zone_of_biome = OrderedDict()
    for zone in world["zones"]:
        for biome in zone["biomes"]:
            zone_of_biome[biome] = zone["id"]
    ore_zones = OrderedDict((ore["id"], ", ".join(ore["zones"])) for ore in world["ores"])

    rows = []
    for rule_id, rule in rules.items():
        tile = tile_of.get(rule_id)
        if tile is None or rule_id == "rock":
            continue
        foot = "%dx%d" % (max(1, tile.get("width", 1)), max(1, tile.get("height", 1)))
        biomes = tile.get("biomes") or [zone["id"] for zone in world["zones"]]
        where = ", ".join(zone_of_biome.get(b, b) for b in biomes) if tile.get("biomes") else "any zone"
        if rule_id in ore_zones:
            where = ore_zones[rule_id]
        rows.append((rule_id, rule, foot, where))

    row_h, width, piece = 80, 1120, TILE / 30.0   # ภาพในรายการนี้เล็กลงกว่าบนจอจริง จะได้ไม่ล้นบรรทัด
    height = PAD * 2 + 46 + row_h * (len(rows) + 1)
    image = Image.new("RGB", (width, height), (24, 22, 30))
    draw = ImageDraw.Draw(image)
    big, small = font(23, True), font(19)

    draw.text((PAD, PAD), "breakable objects  (art = atlas cells named in PixelArt.cs, tiers = digging.json)", font=big, fill=(236, 232, 244))
    y = PAD + 46

    iso_box(draw, (PAD + 34, y + 30), 0, 0, 1, 1, view_numbers()["RockHeight"], (110, 104, 118))
    draw.text((PAD + 92, y + 8), "rock  (wall - wallsBreakable is false, cannot be clicked)", font=small, fill=(150, 144, 164))
    cross(draw, (PAD + 60, y + 22), 15, (244, 84, 96))
    y += row_h

    for rule_id, rule, foot, where in rows:
        color = objects.get(rule_id, (214, 178, 72))
        if not standing_sprite(image, sheet, (art or {}).get(rule_id), (PAD + 40, y + 22), 0, 0, piece):
            iso_box(draw, (PAD + 40, y + 50), 0, 0, 1, 1, 0.6, color)  # ยังไม่มีภาพ จึงวาดกล่องสีแทน
        label = "%s %s  t%d  %ss  ->  %s x%d  [%s]  %s" % (
            rule_id, foot, rule.get("tier", 0), rule["seconds"], rule["item"], rule["amount"],
            rule.get("loot") or "fixed amount", where)
        draw.text((PAD + 88, y + 30), label, font=small, fill=(224, 220, 234))
        y += row_h

    image.save(os.path.join(DOCS, "smash-objects.png"))
    return "docs/smash-objects.png"


def main():
    digging = read(os.path.join(CONFIG, "digging.json"))
    tiles = read(os.path.join(CONFIG, "underground_tiles.json"))
    world = read(os.path.join(CONFIG, "underground.json"))
    objects = colors_from("PlaceholderMeshes.cs", "Objects = new Dictionary<string, Color32>")
    heights = view_numbers()
    art = object_cells()
    sheet = atlas()
    biomes = palette_from("PlaceholderLook.cs", "Biomes =")
    biome = biomes[1] if len(biomes) > 1 else (122, 156, 88)  # ตัวอย่างใช้สี biome ลำดับสอง (รากไม้)

    rules = {"wall_message": "the walls here are solid rock, break things that stand on the floor"}
    live = re.search(r'WallsIntact = "([^"]+)"', csharp_source(os.path.join("Core", "World", "DiggingConfig.cs")))
    if live:
        rules["wall_message"] = live.group(1)
    print(figure_smash_not_dig(objects, heights, biome, rules, art, sheet))
    print(figure_smash_objects(digging, tiles, world, objects, art, sheet))


if __name__ == "__main__":
    main()
