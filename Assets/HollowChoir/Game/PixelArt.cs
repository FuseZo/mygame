using System;
using System.Collections.Generic;
using HollowChoir.World;
using UnityEngine;

namespace HollowChoir.Game
{
    /// <summary>ภาพหนึ่งภาพใน atlas หน่วยเป็นพิกเซล นับจากมุมบนซ้าย</summary>
    public readonly struct PixelSprite
    {
        public readonly int X;
        public readonly int Y;
        public readonly int Width;
        public readonly int Height;
        /// <summary>จุดในภาพที่วางตรงกับตำแหน่งในฉาก</summary>
        public readonly int AnchorX;
        public readonly int AnchorY;

        public PixelSprite(int x, int y, int width, int height, int anchorX, int anchorY)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
            AnchorX = anchorX;
            AnchorY = anchorY;
        }
    }

    /// <summary>ภาพทั้งหมดของแผนที่บนดินและตัวละคร ตำแหน่งต้องตรงกับ Tools/atlas/build_atlas.py</summary>
    public static class PixelArt
    {
        /// <summary>ภาพของไทล์หนึ่งแบบ</summary>
        readonly struct Look
        {
            /// <summary>ช่องใน atlas ของพื้น</summary>
            public readonly int Ground;
            /// <summary>ช่องใน atlas ของสิ่งที่วางบนพื้น หนึ่งช่องต่อหนึ่งส่วนของวัตถุ ว่าง = ไม่มี</summary>
            public readonly int[] Tops;
            public readonly PixelSprite? Tall;

            public Look(int ground, params int[] tops)
            {
                Ground = ground;
                Tops = tops;
                Tall = null;
            }

            public Look(int ground, PixelSprite tall)
            {
                Ground = ground;
                Tops = Array.Empty<int>();
                Tall = tall;
            }
        }

        public const string AtlasName = "HollowChoirAtlas";
        public const int AtlasSize = 512;
        /// <summary>ความกว้างครึ่งช่องบนจอ หนึ่งหน่วยในฉากเท่ากับเท่านี้</summary>
        public const int PixelsPerUnit = 16;
        public const int PlayerDirections = 8;
        public const int PlayerFrames = 3;

        const int Cell = 32;
        const int Columns = 16;
        const int DrySoil = 15;
        const int WetSoil = 25;
        const int Seedling = 121;
        const int UnknownCrop = 122;

        static readonly PixelSprite Tree = new PixelSprite(384, 256, 48, 64, 24, 63);
        static readonly PixelSprite Pine = new PixelSprite(432, 256, 48, 64, 24, 63);

        public static readonly PixelSprite Ladder = new PixelSprite(448, 320, 32, 72, 16, 71);
        /// <summary>จุดอ้างอิงคือกลางช่อง</summary>
        public static readonly PixelSprite OutlineNear = new PixelSprite(480, 320, 32, 16, 16, 8);
        public static readonly PixelSprite OutlineFar = new PixelSprite(480, 336, 32, 16, 16, 8);
        public static readonly PixelSprite Progress = new PixelSprite(480, 352, 32, 16, 16, 8);

        // ตาม id ใน surface_tiles.json
        static readonly Dictionary<string, Look> Tiles = new Dictionary<string, Look>
        {
            { "tree", new Look(40, Tree) }, { "pine", new Look(40, Pine) },
            { "forest_floor", new Look(40) }, { "fern", new Look(40, 43) }, { "shrub", new Look(40, 30) },
            { "log", new Look(40, 51) }, { "stump", new Look(40, 52) },
            { "grass", new Look(24) }, { "grass_tuft", new Look(23) }, { "grass_bush", new Look(24, 45) },
            { "lone_tree", new Look(24, Tree) }, { "stone", new Look(24, 62) }, { "outcrop", new Look(24, 67, 65, 64, 68) },
            { "woodpile", new Look(24, 49) },
            { "flowers", new Look(24, 41) }, { "flowers_side", new Look(24, 46) }, { "flowers_corner", new Look(24, 47) },
            { "flowers_strip", new Look(24, 42) }, { "flowers_end", new Look(24, 42) },
            { "wild_turnip", new Look(24, 44) }, { "wild_wheat", new Look(24, 125) }, { "wild_pumpkin", new Look(24, 126) },
            { "path", new Look(9) }, { "path_worn", new Look(4) }, { "path_stony", new Look(12) },
            { "field", new Look(21) }, { "field_weeds", new Look(19) }, { "building", new Look(3) },
            { "water_unshaped", new Look(104) }, { "water", new Look(104) },
            { "water_e", new Look(105) }, { "water_n", new Look(106) }, { "water_s", new Look(107) }, { "water_w", new Look(108) },
            { "water_ne", new Look(109) }, { "water_sw", new Look(110) }, { "water_nw", new Look(111) }, { "water_es", new Look(112) },
            { "water_nesw", new Look(113) }, { "water_ns", new Look(115) }, { "water_ew", new Look(116) },
            { "water_nes", new Look(117) }, { "water_esw", new Look(118) }, { "water_nsw", new Look(119) }, { "water_new", new Look(120) }
        };

        // ขั้น C1 หัวข้อ 13.1: วัตถุที่ตั้งบนพื้นใต้ดินเป็นภาพยืน ไม่ใช่ก้อนสี เลขช่องตามตารางที่เจ้าของยืนยันใน docs/proposals/object-tiles.md
        // ช่อง 82-84 คือไทล์ 64, 62, 68 ของแพ็กที่ recolor เป็น ramp แร่ใน Tools/atlas/build_atlas.py ส่วน 65 ใช้สีเดิมของแพ็ก
        // วัตถุหลายช่อง (tank_wreck, sunken_bell, giant_mushroom, rift_eye, hanging_house) ยังไม่มีภาพ จึงยังคงเป็นกล่องสีจนกว่าจะปั้นเสร็จ
        static readonly Dictionary<string, int> UndergroundObjects = new Dictionary<string, int>
        {
            { "boulder", 65 }, { "copper", 82 }, { "iron", 83 }, { "echo_crystal", 84 }
        };

        // ช่องของต้นที่กำลังโต ช่องถัดไปคือต้นที่สุกแล้ว ตาม id ของ crops ใน farming.json
        static readonly Dictionary<string, int> Crops = new Dictionary<string, int> { { "turnip", 122 }, { "wheat", 124 }, { "pumpkin", 126 } };

        /// <summary>มีภาพของไทล์นี้หรือไม่</summary>
        public static bool HasTile(string id)
        {
            return Tiles.ContainsKey(id);
        }

        public static bool HasCrop(string id)
        {
            return Crops.ContainsKey(id);
        }

        /// <summary>พื้นของช่อง จุดอ้างอิงคือมุมที่ใกล้จอที่สุดของช่อง</summary>
        public static PixelSprite Ground(TileVariant tile, Soil soil)
        {
            int cell = soil.Tilled ? soil.Watered ? WetSoil : DrySoil : Tiles[tile.Id].Ground;
            return AtCell(cell, 24);
        }

        /// <summary>สิ่งที่วางบนพื้น จุดอ้างอิงคือมุมที่ใกล้จอที่สุดของช่อง null = ไม่มี</summary>
        public static PixelSprite? Top(TileVariant tile)
        {
            int[] tops = Tiles[tile.Id].Tops;
            return tops.Length == 0 ? (PixelSprite?)null : AtCell(tops[(tile.PartY * tile.Width + tile.PartX) % tops.Length], Cell);
        }

        /// <summary>ต้นไม้ จุดอ้างอิงคือกลางช่อง null = ไม่ใช่ต้นไม้</summary>
        public static PixelSprite? Tall(TileVariant tile)
        {
            return Tiles[tile.Id].Tall;
        }

        /// <summary>
        /// ภาพยืนของวัตถุใต้ดินหนึ่งช่อง null = ยังไม่มีภาพ ให้คงใช้กล่องสีไว้
        /// จุดอ้างอิงคือกลางฐานของก้อน ภาพจึงตั้งอยู่บนช่องของตัวเอง
        /// </summary>
        public static PixelSprite? UndergroundObject(string id)
        {
            return id != null && UndergroundObjects.TryGetValue(id, out int cell) ? AtCell(cell, StandingAnchor) : (PixelSprite?)null;
        }

        /// <summary>เลือกภาพยืนไว้แล้วหรือยัง เทสต์ใช้ตรวจว่าตารางกับไฟล์ไทล์ไม่ขาดจากกัน</summary>
        public static bool HasUndergroundObject(string id)
        {
            return id != null && UndergroundObjects.ContainsKey(id);
        }

        /// <summary>จุดอ้างอิงคือกลางฐานของก้อน</summary>
        const int StandingAnchor = 24;

        /// <summary>จุดอ้างอิงคือมุมที่ใกล้จอที่สุดของช่อง</summary>
        public static PixelSprite Crop(FarmingConfig.Crop crop, int growth)
        {
            int growing = Crops.TryGetValue(crop.id, out int cell) ? cell : UnknownCrop;
            return AtCell(growth >= crop.days ? growing + 1 : growth == 0 ? Seedling : growing, Cell);
        }

        /// <summary>จุดอ้างอิงคือมุมที่ใกล้จอที่สุดของสิ่งก่อสร้าง</summary>
        public static PixelSprite Building(SurfaceBuilding building)
        {
            return building.Kind == BuildingKind.WayDown
                ? new PixelSprite(384, 320, 64, 72, 32, 70)
                : new PixelSprite(building.Style * 128, building.FacesWest ? 256 : 376, 128, 120, 64, 118);
        }

        /// <param name="frame">0 = ยืน, 1 และ 2 = ก้าว</param>
        public static PixelSprite Player(int direction, int frame)
        {
            int index = direction * PlayerFrames + frame;
            return new PixelSprite(384 + index % 6 * 21, 392 + index / 6 * 30, 20, 30, 10, 27);
        }

        /// <summary>ภาพ 0 หันไปทาง -x ภาพถัดไปหมุนตามเข็มนาฬิกาทีละ 45 องศา</summary>
        public static int PlayerDirection(int x, int y)
        {
            double turns = (Math.PI - Math.Atan2(y, x)) / (Math.PI / 4);
            return (int)Math.Round(turns) % PlayerDirections;
        }

        static PixelSprite AtCell(int cell, int anchorY)
        {
            return new PixelSprite(cell % Columns * Cell, cell / Columns * Cell, Cell, Cell, Cell / 2, anchorY);
        }
    }
}
