using System;
using System.Collections.Generic;
using HollowChoir.World;
using UnityEngine;

namespace HollowChoir.Game
{
    /// <summary>
    /// กรอบของภาพยืนใต้ดิน วัดจากกล้องจริงในฉาก: Right คือแกนขวาของจอในแนวราบ
    /// Width คือตัวคูณความกว้าง (1/√2 ที่ yaw 45°) Stretch ชดเชยมุมก้มของกล้อง
    /// </summary>
    public struct Standing
    {
        public bool Enabled;
        public Vector3 Right;
        public float Width;
        public float Stretch;

        /// <summary>ตรงกับที่ UndergroundPlay ใช้วางตัวละครและบันได ถ้า angle ใช้ค่าอื่นภาพจะเอียง</summary>
        public static Standing From(float yawDegrees, float scale, float stretch)
        {
            float radians = yawDegrees * Mathf.Deg2Rad;
            return new Standing
            {
                Enabled = scale > 0f && stretch > 0f,
                Right = new Vector3((float)Math.Cos(radians), 0f, -(float)Math.Sin(radians)),
                Width = scale,
                Stretch = stretch
            };
        }
    }

    /// <summary>
    /// สร้างรูปทรงชั่วคราวของ chunk ใต้ดินและกรอบเป้าหมาย ช่อง (x, y) อยู่ที่ตำแหน่ง x, z ในฉาก และหนึ่งช่องกว้าง 1 หน่วย
    /// กล้องมองจากมุม -x, -z เสมอ จึงสร้างผนังแค่สองด้านที่กล้องเห็น ถ้าวันหนึ่งหมุนกล้องได้ต้องเพิ่มอีกสองด้าน
    /// </summary>
    public static class PlaceholderMeshes
    {
        // ขั้น C1: ตัวเลขการวาดมาจาก view.json (ViewSettings) ไม่มีค่าฝังในโค้ด
        static float DetailLift => ViewSettings.Config.detailLift;
        static float LineHalfWidth => ViewSettings.Config.lineHalfWidth;
        static ViewConfig.Shading Light => ViewSettings.Config.shading;
        const byte CanFade = 255;
        const byte Solid = 0;

        static readonly Color32 Bedrock = new Color32(34, 32, 42, 255);
        static readonly Color32 ShallowWater = new Color32(58, 112, 172, 255);
        static readonly Color32 DeepWater = new Color32(34, 72, 130, 255);
        static readonly Color32 Object = new Color32(214, 178, 72, 255);
        static readonly Color32 Arena = new Color32(178, 48, 54, 255);
        static readonly Color32 Route = new Color32(255, 244, 190, 255);
        static readonly Color32 UnknownBlock = new Color32(255, 0, 255, 255);

        // ตาม id ของ blocks ใน digging.json
        static readonly Dictionary<string, Color32> Blocks = new Dictionary<string, Color32>
        {
            { "stone_wall", new Color32(168, 172, 184, 255) }, { "stone_path", new Color32(120, 116, 112, 255) },
            { "workbench", new Color32(186, 112, 58, 255) }, { "rubble", new Color32(96, 88, 84, 255) }
        };

        /// <summary>สีของของแต่ละชนิด ใช้ทั้งในแถบของและกองของบนพื้น (หัวข้อ 10 ขั้น F) มีค่าเดียวทั้งเกม</summary>
        public static Color32 TintOf(HollowChoir.World.ItemKind kind)
        {
            switch (kind)
            {
                case HollowChoir.World.ItemKind.Tool: return new Color32(148, 173, 204, 255);
                case HollowChoir.World.ItemKind.Placeable: return new Color32(168, 158, 140, 255);
                case HollowChoir.World.ItemKind.Seed: return new Color32(117, 173, 107, 255);
                case HollowChoir.World.ItemKind.Food: return new Color32(209, 163, 92, 255);
                case HollowChoir.World.ItemKind.Fuel: return new Color32(219, 128, 77, 255);
                default: return new Color32(133, 138, 158, 255);
            }
        }

        // วัตถุที่ตั้งอยู่บนพื้น หัวข้อ 13.1: สิ่งที่ทุบได้ต้องมองออกจากระยะว่าคืออะไร
        // ถ้าไอดีไหนตกตาราง จะได้สีวัตถุทั่วไป (ไม่ใช่สีชมพู) แต่เทสต์จะฟ้องว่ายังไม่ได้เลือกสี
        static readonly Dictionary<string, Color32> Objects = new Dictionary<string, Color32>
        {
            { "boulder", new Color32(118, 112, 104, 255) },
            { "copper", new Color32(176, 102, 58, 255) },
            { "iron", new Color32(168, 172, 184, 255) },
            { "echo_crystal", new Color32(110, 200, 220, 255) },
            { "supply_crate", new Color32(186, 132, 74, 255) },
            { "tank_wreck", new Color32(104, 110, 96, 255) },
            { "sunken_bell", new Color32(206, 168, 66, 255) },
            { "choir_statue", new Color32(196, 192, 206, 255) },
            { "giant_mushroom", new Color32(150, 90, 120, 255) },
            { "hanging_house", new Color32(140, 96, 64, 255) },
            { "rift_eye", new Color32(255, 70, 90, 255) }
        };

        /// <summary>มีรูปให้ block นี้หรือยัง เทสต์ใช้ตรวจว่า digging.json กับตารางสีไม่ขาดจากกัน</summary>
        public static bool HasLook(string blockId)
        {
            return blockId != null && Blocks.ContainsKey(blockId);
        }

        /// <summary>
        /// เลือกหน้าตาของวัตถุที่ตั้งบนพื้นไว้หรือยัง ขั้น C1: ภาพยืนจาก atlas หรือสีของกล่องก็ถือว่าเลือกแล้ว
        /// เทสต์ใช้ตรวจไฟล์ไทล์ที่ shipped มาจริง ว่าไม่มีวัตถุที่ตกตารางทั้งสองทาง
        /// </summary>
        public static bool HasObjectLook(string tileId)
        {
            return tileId != null && (Objects.ContainsKey(tileId) || PixelArt.HasUndergroundObject(tileId));
        }

        /// <summary>
        /// ช่องนี้ควรวาดเป็นภาพยืนที่ตั้งบนพื้น แทนการยกกล่องสีขึ้นทั้งก้อนหรือยัง หัวข้อ 13.1 ขั้น C1
        /// </summary>
        public static bool StandsAsSprite(GroundTile ground)
        {
            if (ground.Block != null) return false; // ก้อนที่ผู้เล่นวางกับกำแพงที่ขุดเปิด ยังเป็นกล่องจนกว่าจะถึงขั้น S5
            TileVariant tile = ground.Tile;
            if (tile == null || !tile.IsObject || PlaceholderLook.IsLargeObject(tile)) return false; // วัตถุหลายช่องยังไม่มีภาพ
            return PixelArt.HasUndergroundObject(tile.Id);
        }

        /// <summary>สีของสิ่งก่อสร้าง ที่ไม่มีในตารางจะได้สีไม่รู้จักเสมอ</summary>
        public static Color32 LookOf(string blockId)
        {
            Color32 color;
            return blockId != null && Blocks.TryGetValue(blockId, out color) ? color : UnknownBlock;
        }

        // แนวที่ต่อกันข้ามช่อง ตามชื่อขอบใน underground_tiles.json
        static readonly Dictionary<string, Color32> Lines = new Dictionary<string, Color32>
        {
            { "plank", new Color32(150, 104, 60, 255) }, { "root", new Color32(72, 52, 34, 255) },
            { "rail", new Color32(170, 172, 180, 255) }, { "chain", new Color32(128, 122, 110, 255) },
            { "street", new Color32(206, 200, 224, 255) }, { "mycelium", new Color32(150, 255, 226, 255) },
            { "vein", new Color32(255, 70, 90, 255) }
        };

        /// <summary>ไม่แตะ object ของ Unity จึงเรียกจาก thread อื่นได้ จุดอ้างอิงคือมุมล่างซ้ายของ chunk</summary>
        /// <param name="tiles">ผลของ EditedUnderground.Apply</param>
        public static MeshData Chunk(EditedUnderground ground, ChunkCoord coord, GroundTile[] tiles)
        {
            var mesh = new MeshData();
            int size = ground.World.Config.chunkSize, originX = coord.X * size, originY = coord.Y * size;

            // ช่องที่อยู่นอก chunk รู้แค่ภาพใหญ่ ถ้าตรงนั้นเป็นวัตถุ จะมีผนังเกินมาหนึ่งแผ่นซ่อนอยู่ข้างในวัตถุ มองไม่เห็น
            float HeightAt(int x, int y)
            {
                // ใช้ความสูงที่ *วาด* จริง: ช่องที่มีภาพยืนแล้วราบติดพื้น ผนังข้างมันต้องลงมาถึงพื้น ไม่ใช่หยุดที่ 0.6
                return PlaceholderLook.DrawnHeightOf(x < 0 || y < 0 ? ground.SurfaceAt(originX + x, originY + y) : tiles[y * size + x]);
            }

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    GroundTile here = tiles[y * size + x];
                    // ขั้น C1: วัตถุที่มีภาพยืนแล้วไม่ถูกยกเป็นก้อนอีก ช่องนั้นเหลือแค่พื้นราบหนึ่งแผ่น
                    bool standing = StandsAsSprite(here);
                    float height = standing ? 0f : HeightAt(x, y);
                    byte fade = height > 0 ? CanFade : Solid;
                    // ลายตารางใช้กับพื้นเท่านั้น ผิวที่ยกขึ้นต้องเรียบเป็นผืนเดียว ไม่งั้นกำแพงอ่านเป็นก้อนสี่เหลี่ยมเรียงกัน
                    float pattern = height > 0 ? 1f : ((originX + x + originY + y) & 1) == 0 ? 1f : Light.checker;
                    Color32 top = Shade(standing ? FloorColor(here) : TopColor(here), pattern, fade);
                    Color32 left = Shade(top, Light.left, fade), right = Shade(top, Light.right, fade);

                    mesh.Flat(x, y, x + 1, y + 1, height, top);
                    float behindX = HeightAt(x - 1, y), behindZ = HeightAt(x, y - 1);
                    if (behindX < height) mesh.SideX(x, y, y + 1, behindX, height, left);
                    if (behindZ < height) mesh.SideZ(y, x, x + 1, behindZ, height, right);
                    if (height > 0) mesh.Flat(x, y, x + 1, y + 1, 0, Shade(top, Light.wallShadow, Solid)); // พื้นใต้กำแพง เห็นตอนกำแพงโปร่ง

                    if (standing || here.Block != null) continue;
                    if (here.Macro.Ore != MacroTile.None) AddOre(mesh, x, y, height, behindX < height, behindZ < height, PlaceholderLook.OreColor(here.Macro.Ore));
                    AddDetails(mesh, x, y, height + DetailLift, here.Tile, fade);
                }
            }

            return mesh;
        }

        /// <summary>กรอบของช่องเป้าหมาย จุดอ้างอิงคือมุมล่างซ้ายของช่องที่ผิวด้านบน</summary>
        /// <param name="inReach">false = สีหม่น อยู่ไกลเกินเอื้อม</param>
        public static MeshData TargetOutline(bool inReach)
        {
            float width = ViewSettings.Config.outlineWidth;
            var mesh = new MeshData();
            Color32 color = inReach ? new Color32(255, 255, 255, Solid) : new Color32(120, 120, 128, Solid);
            mesh.Flat(0, 0, 1, width, 0.02f, color);
            mesh.Flat(0, 1 - width, 1, 1, 0.02f, color);
            mesh.Flat(0, width, width, 1 - width, 0.02f, color);
            mesh.Flat(1 - width, width, 1, 1 - width, 0.02f, color);
            return mesh;
        }

        /// <summary>แผ่นสีเข้มที่ขยายจากกลางช่องตามความคืบหน้าของการขุด จุดอ้างอิงอยู่กลางช่อง</summary>
        public static MeshData DigProgress()
        {
            float radius = ViewSettings.Config.progressRadius;
            var mesh = new MeshData();
            mesh.Flat(-radius, -radius, radius, radius, ViewSettings.Config.detailLift * 3, new Color32(24, 20, 26, Solid));
            return mesh;
        }

        /// <summary>สีพื้นใต้วัตถุที่เป็นภาพยืน ใช้สีของหินพื้นหรือทางเดิน ไม่ใช้สีของวัตถุ</summary>
        static Color32 FloorColor(GroundTile ground)
        {
            MacroTile macro = ground.Macro;
            Color32 floor = Shade(PlaceholderLook.BiomeColor(macro.Biome), Light.floor, Solid);
            if (macro.Area == AreaKind.Arena) return Color32.Lerp(floor, Arena, 0.45f);
            return macro.Area == AreaKind.Route ? Color32.Lerp(floor, Route, 0.18f) : floor;
        }

        /// <summary>
        /// ภาพยืนของวัตถุทั้ง chunk ห้ามปนกับแผ่นที่ไม่มีภาพ จึงเป็น mesh แยกและใช้ material ของภาพ
        /// เรียงจากช่องไกลไปช่องใกล้ กล้อง iso อยู่ทาง -x, -z ช่องที่ x+y มากกว่าจึงอยู่หลังกว่า
        /// </summary>
        public static MeshData Standing(GroundTile[] tiles, int size, Standing frame)
        {
            var mesh = new MeshData();
            if (!frame.Enabled || tiles == null) return mesh;
            for (int diagonal = 2 * (size - 1); diagonal >= 0; diagonal--)
            {
                for (int x = Mathf.Max(0, diagonal - size + 1); x <= Mathf.Min(size - 1, diagonal); x++)
                {
                    GroundTile here = tiles[(diagonal - x) * size + x];
                    if (!StandsAsSprite(here)) continue;
                    PixelSprite sprite = PixelArt.UndergroundObject(here.Tile.Id).Value;
                    mesh.Billboard(sprite, new Vector3(x + 0.5f, 0f, (diagonal - x) + 0.5f), frame.Right,
                        sprite.Width / (float)PixelArt.PixelsPerUnit * frame.Width, sprite.Height / (float)PixelArt.PixelsPerUnit * frame.Width * frame.Stretch, true);
                }
            }

            return mesh;
        }

        static Color32 TopColor(GroundTile ground)
        {
            MacroTile macro = ground.Macro;
            TileVariant tile = ground.Tile;
            if (ground.Block != null) return Blocks.TryGetValue(ground.Block.id, out Color32 block) ? block : UnknownBlock;
            if (macro.Terrain == TerrainKind.Bedrock) return Bedrock;
            if (macro.Terrain == TerrainKind.Water) return tile.Id == "water_deep" ? DeepWater : ShallowWater;

            // หัวข้อ 13.1: วัตถุที่ตั้งบนพื้นมีสีของมันเอง แร่แต่ละขั้นต้องแยกออกจากกันได้ที่หน้าจอ
            Color32 standing;
            if (tile != null && tile.IsObject && Objects.TryGetValue(tile.Id, out standing)) return standing;

            Color32 biome = PlaceholderLook.BiomeColor(macro.Biome);
            if (macro.Terrain == TerrainKind.Rock) return PlaceholderLook.IsLargeObject(tile) ? Color32.Lerp(biome, Object, 0.4f) : biome;
            if (tile.Solid) return Object;

            Color32 floor = Shade(biome, Light.floor, Solid);
            if (macro.Area == AreaKind.Arena) return Color32.Lerp(floor, Arena, 0.45f);
            return macro.Area == AreaKind.Route ? Color32.Lerp(floor, Route, 0.18f) : floor;
        }

        /// <summary>แร่อยู่เหนือแนวราก ถ้าสูงเท่ากันภาพจะกระพริบ</summary>
        static void AddOre(MeshData mesh, float x, float y, float height, bool left, bool right, Color32 ore)
        {
            float inset = 0.5f - ViewSettings.Config.progressRadius / 2f;
            mesh.Flat(x + inset, y + inset, x + 1 - inset, y + 1 - inset, height + DetailLift * 2, Shade(ore, 1f, CanFade));
            if (left) mesh.SideX(x - DetailLift, y + 0.3f, y + 0.7f, height * 0.35f, height * 0.7f, Shade(ore, 0.8f, CanFade));
            if (right) mesh.SideZ(y - DetailLift, x + 0.3f, x + 0.7f, height * 0.35f, height * 0.7f, Shade(ore, 0.6f, CanFade));
        }

        static void AddDetails(MeshData mesh, float x, float y, float height, TileVariant tile, byte fade)
        {
            if (PlaceholderLook.IsLargeObject(tile)) return;
            if (PlaceholderLook.IsProp(tile))
            {
                if (!tile.Solid) mesh.Flat(x + 0.32f, y + 0.32f, x + 0.68f, y + 0.68f, height, Shade(Object, 1f, fade));
                return;
            }

            float middleX = x + 0.5f, middleY = y + 0.5f;
            for (int direction = 0; direction < 4; direction++)
            {
                string edge = tile.Edges[direction];
                if (PlaceholderLook.IsPlainEdge(edge)) continue;

                Color32 color = Shade(Lines.TryGetValue(edge, out Color32 known) ? known : Object, 1f, fade);
                switch (direction)
                {
                    case 0: mesh.Flat(middleX - LineHalfWidth, middleY - LineHalfWidth, middleX + LineHalfWidth, y + 1, height, color); break;
                    case 1: mesh.Flat(middleX - LineHalfWidth, middleY - LineHalfWidth, x + 1, middleY + LineHalfWidth, height, color); break;
                    case 2: mesh.Flat(middleX - LineHalfWidth, y, middleX + LineHalfWidth, middleY + LineHalfWidth, height, color); break;
                    default: mesh.Flat(x, middleY - LineHalfWidth, middleX + LineHalfWidth, middleY + LineHalfWidth, height, color); break;
                }
            }
        }

        static Color32 Shade(Color32 color, float light, byte alpha)
        {
            return new Color32((byte)(color.r * light), (byte)(color.g * light), (byte)(color.b * light), alpha);
        }
    }
}
