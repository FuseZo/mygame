"""สร้าง Assets/HollowChoir/Game/Resources/HollowChoirAtlas.png

ใช้เมื่ออยากเพิ่มหรือแก้ภาพเท่านั้น เกมไม่ต้องใช้สคริปต์นี้
    pip install pillow numpy
    python Tools/atlas/build_atlas.py

ช่อง 0-114   ไทล์จากชุด "32 x 32 Pixel Isometric Tiles" ของ scrabling (CC BY 4.0)
ช่อง 115-120 น้ำที่มีฟองในด้านที่ชุดเดิมไม่มี ประกอบจากไทล์ 105-108
ช่อง 121-127 ต้นอ่อน และพืชแต่ละชนิดตอนกำลังโตกับตอนสุก
ครึ่งล่าง    บ้าน ต้นไม้ ทางลง บันได และตัวละคร ปั้นเป็นก้อนสามมิติในไฟล์นี้แล้ววาดเป็นพิกเซล
ตำแหน่งของภาพต้องตรงกับ Assets/HollowChoir/Game/PixelArt.cs
พิกเซลที่ alpha เป็น GLOW คือไฟในบ้าน ตอนกลางคืนไม่มืดตาม
"""
import io
import math
import os
import zipfile

import numpy as np
from PIL import Image

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
PACK = os.path.join(ROOT, "isometric tileset.zip")
OUTPUT = os.path.join(ROOT, "Assets", "HollowChoir", "Game", "Resources", "HollowChoirAtlas.png")
SIZE, CELL, COLUMNS, PACK_TILES = 512, 32, 16, 115

# สีจากชุดไทล์ เรียง สว่าง กลาง มืด = ด้านบน ด้านซ้าย ด้านขวา
WOOD = [(192, 148, 115), (173, 119, 87), (122, 72, 65)]
BEAM = [(122, 72, 65), (77, 43, 50), (52, 28, 39)]
PLASTER = [(232, 193, 112), (192, 148, 115), (173, 119, 87)]
STONE = [(168, 181, 178), (129, 151, 150), (87, 114, 119)]
DARK_STONE = [(87, 114, 119), (57, 74, 80), (32, 46, 55)]
GOLD = [(232, 193, 112), (222, 158, 65), (190, 119, 43)]
RED = [(207, 87, 60), (165, 48, 48), (117, 36, 56)]
BLUE = [(79, 143, 186), (60, 94, 139), (37, 58, 94)]
MOSS = [(117, 167, 67), (70, 130, 50), (37, 86, 46)]
SKIN = [(232, 193, 112), (192, 148, 115), (173, 119, 87)]
HAIR = [(77, 43, 50), (52, 28, 39), (36, 21, 39)]
WINDOW = [(232, 193, 112), (222, 158, 65), (222, 158, 65)]
ORANGE = [(222, 158, 65), (207, 87, 60), (165, 48, 48)]
PURPLE = [(198, 81, 151), (162, 62, 140), (122, 54, 123)]
STRAW = [(232, 193, 112), (222, 158, 65), (190, 119, 43)]
VOID = [(21, 29, 40), (16, 20, 31), (16, 20, 31)]
# ขั้น C1: ramp ของแร่ที่เจ้าของยืนยันแล้วใน docs/proposals/object-tiles.md (สว่าง → มืด)
ORE_RAMPS = {82: (64, (255, 168, 86), (126, 58, 20)), 83: (62, (238, 242, 248), (104, 112, 126)), 84: (68, (132, 255, 242), (28, 104, 112))}
LEAVES = [(25, 51, 45), (37, 86, 46), (70, 130, 50), (117, 167, 67), (168, 202, 88)]
PINE = [(23, 32, 56), (25, 51, 45), (37, 86, 46), (70, 130, 50), (117, 167, 67)]
OUTLINE = (23, 32, 56)
GLOW = 200


class Model:
    """ก้อนสามมิติ x ไปทางขวาบนของจอ, y ไปทางซ้ายบน, z ขึ้น หนึ่งช่องในเกมกว้าง 16 หน่วย"""

    def __init__(self):
        self.voxels = {}

    def box(self, x0, y0, z0, x1, y1, z1, ramp):
        for x in range(x0, x1):
            for y in range(y0, y1):
                for z in range(z0, z1):
                    self.voxels[x, y, z] = ramp

    def swapped(self):
        """สลับแกน x กับ y: หน้าบ้านย้ายจากด้านซ้ายไปด้านขวา โดยแสงยังมาจากทางเดิม"""
        other = Model()
        other.voxels = {(y, x, z): ramp for (x, y, z), ramp in self.voxels.items()}
        return other

    def turned(self, degrees):
        """หมุนรอบแกน z"""
        angle = math.radians(degrees)
        cos, sin = math.cos(angle), math.sin(angle)
        other = Model()
        reach = 1 + max(max(abs(x), abs(y)) for x, y, _ in self.voxels)
        heights = range(min(v[2] for v in self.voxels), 1 + max(v[2] for v in self.voxels))
        for x in range(-2 * reach, 2 * reach):
            for y in range(-2 * reach, 2 * reach):
                u, v = x + 0.5, y + 0.5
                source = math.floor(u * cos + v * sin), math.floor(-u * sin + v * cos)
                for z in heights:
                    if (*source, z) in self.voxels:
                        other.voxels[x, y, z] = self.voxels[(*source, z)]
        return other

    def draw(self, width, height, base_x, base_y):
        """จุด (0, 0, 0) อยู่ที่พิกเซล (base_x, base_y) วาดจากไกลมาใกล้ ก้อนละ 2 x 2 พิกเซล"""
        image = np.zeros((height, width, 4), np.uint8)
        for x, y, z in sorted(self.voxels, key=lambda v: (-(v[0] + v[1]), v[2])):
            top, left, right = self.voxels[x, y, z]
            column, row = base_x + x - y, base_y - 1 - z - (x + y) // 2
            for dx, dy, color in ((-1, 0, top), (0, 0, top), (-1, 1, left), (0, 1, right)):
                if 0 <= column + dx < width and 0 <= row + dy < height:
                    image[row + dy, column + dx] = (*color, GLOW if self.voxels[x, y, z] is WINDOW else 255)
        return image


def noise(*values):
    """สุ่มแบบซ้ำได้ 0 ถึง 1"""
    h = 2166136261
    for value in values:
        h = ((h ^ (value & 0xFFFF)) * 16777619) & 0xFFFFFFFF
        h ^= h >> 13
    return ((h * 2654435761) & 0xFFFFFFFF) / 4294967296


def house(roof):
    """กว้าง 4 x 4 ช่อง ประตูอยู่ด้านซ้ายของจอ จั่วอยู่ด้านขวา"""
    m, a, b, walls, slope = Model(), 5, 59, 27, 0.62
    middle = (a + b) // 2
    m.box(a, a, 0, b, b, 4, STONE)
    for x in range(a, b):
        for y in range(a, b):
            if a + 1 < x < b - 2 and a + 1 < y < b - 2:
                continue
            top = walls + int((min(x - a, b - 1 - x) + 4) * slope) if y in (a, a + 1) else walls
            for z in range(4, top):
                along = y if x < a + 2 else x
                beam = min(along - a, b - 1 - along) < 3 or z in (walls - 2, walls - 1) or z == 4
                m.voxels[x, y, z] = BEAM if beam else (PLASTER if z % 6 else WOOD)
    # ประตูและหน้าต่างด้านซ้าย
    m.box(a - 1, middle - 7, 0, a, middle + 7, 21, BEAM)
    m.box(a - 1, middle - 5, 0, a, middle + 5, 19, WOOD)
    m.box(a - 1, middle - 1, 0, a, middle, 19, BEAM)
    m.box(a - 2, middle - 4, 9, a, middle - 3, 11, GOLD)
    m.box(a - 4, middle - 6, 0, a - 1, middle + 6, 2, STONE)
    for y in (a + 6, b - 15):
        m.box(a - 1, y, 10, a, y + 9, 19, BEAM)
        m.box(a - 1, y + 1, 11, a, y + 8, 18, WINDOW)
        m.box(a - 1, y + 4, 11, a, y + 5, 18, BEAM)
    # หน้าต่างด้านขวา
    for x in (a + 9, b - 19):
        m.box(x, a - 1, 10, x + 10, a, 20, BEAM)
        m.box(x + 1, a - 1, 11, x + 9, a, 19, WINDOW)
        m.box(x + 4, a - 1, 11, x + 6, a, 19, BEAM)
        m.box(x + 1, a - 1, 14, x + 9, a, 15, BEAM)
    m.box(middle - 4, a - 1, 32, middle + 4, a, 39, BEAM)
    m.box(middle - 3, a - 1, 33, middle + 3, a, 38, WINDOW)
    # หลังคา สันอยู่ตามแนว y
    left, right = a - 4, b + 4
    for x in range(left, right):
        step = min(x - left, right - 1 - x)
        base = walls - 2 + int(step * slope)
        for y in range(a - 4, b + 4):
            worn = noise(x // 5, (y + (x // 5 % 2) * 4) // 8, 7)
            ramp = roof if step % 5 else [roof[1], roof[2], roof[2]]
            if worn > 0.86:
                ramp = [roof[1], roof[1], roof[2]]
            if step >= (right - left) // 2 - 2:
                ramp = BEAM
            for z in range(base, base + 4):
                m.voxels[x, y, z] = ramp
    m.box(40, 42, 40, 48, 50, 58, STONE)
    m.box(41, 43, 58, 47, 49, 59, VOID)
    return m


def tree():
    """พุ่มกลมหลายก้อนบนลำต้น แต่ละก้อนไล่แสงเอง"""
    m = Model()
    for z in range(20):
        r = 2.6 if z > 3 else 4.2 - z * 0.4
        for x in range(-5, 5):
            for y in range(-5, 5):
                if (x + 0.5) ** 2 + (y + 0.5) ** 2 < r * r:
                    m.voxels[x, y, z] = BEAM if noise(x, y, z // 3) > 0.35 else WOOD
    clumps = [(0, 0, 30, 11), (-6, -5, 25, 8), (6, -6, 26, 8), (-6, 6, 27, 8), (5, 6, 29, 8), (0, -1, 39, 8)]
    foliage(m, clumps, LEAVES, 1)
    return m


def pine():
    m = Model()
    m.box(-2, -2, 0, 2, 2, 12, BEAM)
    for z in range(9, 50):
        layer = (z - 9) % 11
        r = (12.5 - (z - 9) * 0.2) * (1 - layer / 17)
        for x in range(-14, 14):
            for y in range(-14, 14):
                distance = math.hypot(x + 0.5, y + 0.5)
                if distance < r - noise(x, y, z // 2) * 1.6:
                    level = 1.0 + layer * 0.16 - (x + y) * 0.05 + noise(x, y, z) * 1.3 - 0.5
                    m.voxels[x, y, z] = [PINE[max(0, min(4, int(level)))]] * 3
    return m


def foliage(m, clumps, ramp, salt):
    for cx, cy, cz, r in clumps:
        for x in range(cx - r - 1, cx + r + 1):
            for y in range(cy - r - 1, cy + r + 1):
                for z in range(cz - r, cz + r):
                    dx, dy, dz = x + 0.5 - cx, y + 0.5 - cy, (z + 0.5 - cz) * 1.15
                    distance = math.sqrt(dx * dx + dy * dy + dz * dz)
                    if distance > r - noise(x // 2, y // 2, z // 2, salt) * 1.8:
                        continue
                    light = (dz * 0.8 - dx * 0.55 - dy * 0.2) / r
                    level = 1.9 + light * 2.1 + noise(x // 2, y // 2, z // 2, salt + 1) * 1.1 - 0.5
                    m.voxels[x, y, z] = [ramp[max(0, min(4, int(level)))]] * 3


def way_down():
    """ปล่องหินกว้าง 2 x 2 ช่อง มีบันไดลงและระฆังแขวน"""
    m, depth = Model(), 22
    for x in range(1, 31):
        for y in range(1, 31):
            if x < 6 or y < 6 or x >= 26 or y >= 26:
                m.box(x, y, -depth, x + 1, y + 1, 4 + int(noise(x // 5, y // 5) * 3), STONE if noise(x // 5, y // 5, 3) > 0.3 else DARK_STONE)
            else:
                m.box(x, y, -depth, x + 1, y + 1, -depth + 1, VOID)
                stair = (25 - y) // 4 * 4 + 2
                if stair < depth:
                    m.box(x, y, -depth, x + 1, y + 1, -stair, STONE if stair < 8 else DARK_STONE)
    for x in (3, 27):
        m.box(x, 26, 4, x + 3, 29, 36, BEAM)
    m.box(0, 26, 34, 33, 29, 38, WOOD)
    m.box(15, 27, 30, 17, 28, 34, BEAM)
    for z, r in ((22, 5), (23, 5), (24, 4), (25, 4), (26, 4), (27, 3), (28, 3), (29, 2)):
        for x in range(16 - r, 16 + r):
            for y in range(27 - r, 27 + r):
                if math.hypot(x + 0.5 - 16, y + 0.5 - 27) < r:
                    m.voxels[x, y, z] = GOLD
    m.box(15, 26, 20, 17, 28, 22, BEAM)
    return m


def crop(name, ripe):
    """พืชหนึ่งช่อง จุด (0, 0, 0) อยู่กลางช่อง"""
    m = Model()
    if name == "seedling":
        for x, y in ((-3, -3), (3, -2), (-2, 3), (3, 4)):
            m.box(x, y, 0, x + 1, y + 1, 3, MOSS)
            m.box(x - 1, y, 3, x + 2, y + 1, 4, MOSS)
    elif name == "turnip":
        for x, y in ((-5, -4), (3, -5), (-4, 4), (4, 3)):
            if ripe:
                m.box(x - 2, y - 2, 0, x + 2, y + 2, 3, PURPLE)
                m.box(x - 1, y - 1, 3, x + 1, y + 1, 4, PLASTER)
            height = 9 if ripe else 6
            m.box(x - 1, y - 1, 4 if ripe else 0, x, y, height, MOSS)
            m.box(x, y, 4 if ripe else 0, x + 1, y + 1, height - 1, MOSS)
            m.box(x - 2, y, height - 2, x + 2, y + 1, height - 1, MOSS)
    elif name == "wheat":
        for x in range(-6, 7, 3):
            for y in range(-6, 7, 3):
                height = (12 if ripe else 6) + int(noise(x, y, 5) * 3)
                m.box(x, y, 0, x + 1, y + 1, height, STRAW if ripe else MOSS)
                if ripe:
                    m.box(x - 1, y, height - 4, x + 2, y + 1, height - 1, PLASTER if noise(x, y) > 0.5 else STRAW)
    else:
        for x, y in ((-6, 2), (5, -4), (0, 6), (-2, -7)):
            m.box(x - 2, y - 2, 1, x + 2, y + 2, 3, MOSS)
        if ripe:
            for z, r in ((0, 4), (1, 5), (2, 6), (3, 6), (4, 6), (5, 5), (6, 4)):
                for x in range(-r, r):
                    for y in range(-r, r):
                        if math.hypot(x + 0.5, y + 0.5) < r:
                            m.voxels[x, y, z] = ORANGE if (x - y) % 4 else [ORANGE[1], ORANGE[2], ORANGE[2]]
            m.box(-1, -1, 7, 1, 1, 10, MOSS)
        else:
            m.box(-2, -2, 0, 2, 2, 4, MOSS)
            m.box(-1, -1, 4, 1, 1, 6, GOLD)
    return m


def diamond(color, solid):
    """กรอบหรือแผ่นรูปช่องบนพื้น"""
    image = np.zeros((16, 32, 4), np.uint8)
    for row in range(16):
        half = 2 * (row + 1 if row < 8 else 16 - row)
        image[row, 16 - half:16 + half] = (*color, 255)
        if not solid and 0 < row < 15:
            image[row, 16 - half + 2:16 + half - 2] = 0
    return image


def ladder():
    """ทางขึ้นหมู่บ้าน: บันไดไม้ในลำแสงจากปากปล่อง"""
    m = Model()
    for y in (-6, 5):
        m.box(5, y, 0, 7, y + 2, 58, WOOD)
    for z in range(5, 56, 7):
        m.box(5, -5, z, 6, 6, z + 2, PLASTER)
    return m


def soldier(step):
    """หันไปทาง -x (ซ้ายล่างของจอ) step: 0 = ยืน, 1 และ -1 = ก้าว"""
    m = Model()
    for side, y in ((1, -4), (-1, 1)):
        lift = step * side
        x = -2 - lift * 2
        m.box(x, y, 0, x + 4, y + 3, 2, HAIR)
        m.box(-1 - lift, y, 2, 2 - lift, y + 3, 7, BLUE[1:] + [OUTLINE])
        m.box(-2 + lift * 2, -6 if side > 0 else 4, 8, 1 + lift * 2, -4 if side > 0 else 6, 14, MOSS)
        m.box(-2 + lift * 2, -6 if side > 0 else 4, 6, 1 + lift * 2, -4 if side > 0 else 6, 8, SKIN)
    m.box(-2, -4, 6, 3, 4, 15, MOSS)
    m.box(-3, -4, 8, 3, 4, 9, BEAM)
    m.box(3, -3, 8, 5, 3, 14, WOOD)
    m.box(-3, -4, 14, 3, 4, 16, RED)
    m.box(-3, -3, 16, 3, 3, 22, SKIN)
    m.box(-4, -2, 18, -3, -1, 20, HAIR)
    m.box(-4, 1, 18, -3, 2, 20, HAIR)
    m.box(-2, -4, 18, 4, 4, 23, HAIR)
    m.box(-4, -4, 21, 4, 4, 24, DARK_STONE)
    m.box(-3, -3, 24, 3, 3, 25, DARK_STONE)
    return m


def outlined(image):
    solid = image[..., 3] > 0
    grown = solid.copy()
    grown[1:] |= solid[:-1]
    grown[:-1] |= solid[1:]
    grown[:, 1:] |= solid[:, :-1]
    grown[:, :-1] |= solid[:, 1:]
    image[grown & ~solid] = (*OUTLINE, 255)
    return image


def cut_below_ground(image, base_x, base_y, tiles):
    """ลบส่วนที่อยู่ใต้ดินซึ่งโผล่พ้นขอบหน้าของฐาน"""
    for column in range(image.shape[1]):
        edge = base_y - abs(column + 0.5 - base_x) / 2
        if abs(column + 0.5 - base_x) > tiles * 16:
            edge = 0
        image[math.ceil(edge):, column] = 0
    return image


def recolour(image, bright, dark, steps=5):
    """เปลี่ยนไทล์ของแพ็กทั้งอันเป็น ramp ใหม่ คงรูปไว้ตามความสว่างเดิม (alpha ไม่แตะ)"""
    ramp = [tuple(int(round(bright[i] + (dark[i] - bright[i]) * k / (steps - 1))) for i in range(3)) for k in range(steps)]
    solid = image[..., 3] > 0
    value = (image[..., :3].astype(np.int32) * np.array((299, 587, 114), np.int32)) // 1000
    value = value.sum(axis=-1)
    brightest, darkest = int(value[solid].max()), int(value[solid].min())
    step = np.clip((value - darkest) * (steps - 1) // max(brightest - darkest, 1), 0, steps - 1).astype(np.int32)
    out = np.zeros_like(image)
    for k in range(steps):
        out[solid & (step == k)] = (*ramp[steps - 1 - k], 255)
    return out


def foam_tiles(tiles):
    """ลำดับทิศ: เหนือ (ซ้ายบนของจอ) ตะวันออก (ขวาบน) ใต้ (ขวาล่าง) ตะวันตก (ซ้ายล่าง)"""
    plain, foam = tiles[104], (164, 221, 219, 255)
    single = [tiles[106], tiles[105], tiles[107], tiles[108]]
    for sides in ((0, 2), (1, 3), (0, 1, 2), (1, 2, 3), (0, 2, 3), (0, 1, 3)):
        image = plain.copy()
        for side in sides:
            mask = np.all(single[side] == foam, axis=-1)
            image[mask] = foam
        yield image


def main():
    with zipfile.ZipFile(PACK) as pack:
        tiles = [np.array(Image.open(io.BytesIO(pack.read("isometric tileset/separated images/tile_%03d.png" % i))).convert("RGBA")) for i in range(PACK_TILES)]
    tiles += foam_tiles(tiles)
    # ช่อง 82-84 เคยว่าง (ไทล์ของแพ็กหมายเลขนั้นจางเกินกว่าจะใช้ได้) จึงเก็บแร่ที่ recolor แล้วของขั้น C1
    for cell, (source, bright, dark) in sorted(ORE_RAMPS.items()):
        tiles[cell] = recolour(tiles[source], bright, dark)

    atlas = np.zeros((SIZE, SIZE, 4), np.uint8)

    def place(image, x, y):
        area = atlas[y:y + image.shape[0], x:x + image.shape[1]]
        if area.shape != image.shape or area[..., 3].any():
            raise SystemExit("ภาพที่ (%d, %d) ล้นหรือทับภาพอื่น" % (x, y))
        area[:] = image

    tiles.append(crop("seedling", False).draw(CELL, CELL, 16, 24))
    tiles += [crop(name, ripe).draw(CELL, CELL, 16, 24) for name in ("turnip", "wheat", "pumpkin") for ripe in (False, True)]
    for i, tile in enumerate(tiles):
        place(tile, i % COLUMNS * CELL, i // COLUMNS * CELL)

    for i, roof in enumerate((RED, DARK_STONE, MOSS)):
        model = house(roof)
        place(model.draw(128, 120, 64, 118), i * 128, 256)
        place(model.swapped().draw(128, 120, 64, 118), i * 128, 376)
    place(tree().draw(48, 64, 24, 63), 384, 256)
    place(pine().draw(48, 64, 24, 63), 432, 256)
    place(cut_below_ground(way_down().draw(64, 72, 32, 70), 32, 70, 2), 384, 320)
    place(ladder().draw(32, 72, 16, 71), 448, 320)
    place(diamond((255, 255, 255), False), 480, 320)
    place(diamond((129, 151, 150), False), 480, 336)
    place(diamond((36, 21, 39), True), 480, 352)
    for i in range(24):
        sprite = outlined(soldier((0, 1, -1)[i % 3]).turned(-45 * (i // 3)).draw(20, 30, 10, 27))
        place(sprite, 384 + i % 6 * 21, 392 + i // 6 * 30)

    Image.fromarray(atlas).save(OUTPUT, optimize=True)
    print(os.path.normpath(OUTPUT), os.path.getsize(OUTPUT), "bytes")


if __name__ == "__main__":
    main()
