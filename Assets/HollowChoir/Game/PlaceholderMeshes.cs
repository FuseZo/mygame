using System.Collections.Generic;
using HollowChoir.World;
using UnityEngine;

namespace HollowChoir.Game
{
    /// <summary>
    /// สร้างรูปทรงชั่วคราวของ chunk ตัวละคร และกรอบเป้าหมาย ช่อง (x, y) อยู่ที่ตำแหน่ง x, z ในฉาก และหนึ่งช่องกว้าง 1 หน่วย
    /// กล้องมองจากมุม -x, -z เสมอ จึงสร้างผนังแค่สองด้านที่กล้องเห็น ถ้าวันหนึ่งหมุนกล้องได้ต้องเพิ่มอีกสองด้าน
    /// </summary>
    public static class PlaceholderMeshes
    {
        const float DetailLift = 0.01f;
        const float LineHalfWidth = 0.09f;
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
            { "workbench", new Color32(186, 112, 58, 255) }
        };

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
                return PlaceholderLook.HeightOf(x < 0 || y < 0 ? ground.SurfaceAt(originX + x, originY + y) : tiles[y * size + x]);
            }

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    GroundTile here = tiles[y * size + x];
                    float height = HeightAt(x, y);
                    byte fade = height > 0 ? CanFade : Solid;
                    Color32 top = Shade(TopColor(here), ((originX + x + originY + y) & 1) == 0 ? 1f : 0.94f, fade);
                    Color32 left = Shade(top, 0.72f, fade), right = Shade(top, 0.52f, fade);

                    mesh.Flat(x, y, x + 1, y + 1, height, top);
                    float behindX = HeightAt(x - 1, y), behindZ = HeightAt(x, y - 1);
                    if (behindX < height) mesh.SideX(x, y, y + 1, behindX, height, left);
                    if (behindZ < height) mesh.SideZ(y, x, x + 1, behindZ, height, right);
                    if (height > 0) mesh.Flat(x, y, x + 1, y + 1, 0, Shade(top, 0.35f, Solid)); // พื้นใต้กำแพง เห็นตอนกำแพงโปร่ง

                    if (here.Block != null) continue;
                    if (here.Macro.Ore != MacroTile.None) AddOre(mesh, x, y, height, behindX < height, behindZ < height, PlaceholderLook.OreColor(here.Macro.Ore));
                    AddDetails(mesh, x, y, height + DetailLift, here.Tile, fade);
                }
            }

            return mesh;
        }

        /// <summary>กล่องคนแทนตัวละคร จุดอ้างอิงอยู่ที่เท้า หันหน้าไปทาง +z</summary>
        public static MeshData Player()
        {
            var mesh = new MeshData();
            Box(mesh, -0.24f, 0, -0.16f, 0.24f, 0.62f, 0.16f, new Color32(120, 176, 232, 255));
            Box(mesh, -0.16f, 0.62f, -0.15f, 0.16f, 0.94f, 0.15f, new Color32(232, 190, 150, 255));
            Box(mesh, -0.1f, 0.7f, 0.15f, 0.1f, 0.8f, 0.21f, new Color32(40, 30, 30, 255));
            return mesh;
        }

        /// <summary>กรอบของช่องเป้าหมาย จุดอ้างอิงคือมุมล่างซ้ายของช่องที่ผิวด้านบน</summary>
        /// <param name="inReach">false = สีหม่น อยู่ไกลเกินเอื้อม</param>
        public static MeshData TargetOutline(bool inReach)
        {
            const float width = 0.08f;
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
            var mesh = new MeshData();
            mesh.Flat(-0.42f, -0.42f, 0.42f, 0.42f, 0.03f, new Color32(24, 20, 26, Solid));
            return mesh;
        }

        static Color32 TopColor(GroundTile ground)
        {
            MacroTile macro = ground.Macro;
            TileVariant tile = ground.Tile;
            if (ground.Block != null) return Blocks.TryGetValue(ground.Block.id, out Color32 block) ? block : UnknownBlock;
            if (macro.Terrain == TerrainKind.Bedrock) return Bedrock;
            if (macro.Terrain == TerrainKind.Water) return tile.Id == "water_deep" ? DeepWater : ShallowWater;

            Color32 biome = PlaceholderLook.BiomeColor(macro.Biome);
            if (macro.Terrain == TerrainKind.Rock) return PlaceholderLook.IsLargeObject(tile) ? Color32.Lerp(biome, Object, 0.4f) : biome;
            if (tile.Solid) return Object;

            Color32 floor = Shade(biome, 0.42f, Solid);
            if (macro.Area == AreaKind.Arena) return Color32.Lerp(floor, Arena, 0.45f);
            return macro.Area == AreaKind.Route ? Color32.Lerp(floor, Route, 0.18f) : floor;
        }

        /// <summary>แร่อยู่เหนือแนวราก ถ้าสูงเท่ากันภาพจะกระพริบ</summary>
        static void AddOre(MeshData mesh, float x, float y, float height, bool left, bool right, Color32 ore)
        {
            mesh.Flat(x + 0.25f, y + 0.25f, x + 0.75f, y + 0.75f, height + DetailLift * 2, Shade(ore, 1f, CanFade));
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

        static void Box(MeshData mesh, float x0, float y0, float z0, float x1, float y1, float z1, Color32 color)
        {
            Color32 left = Shade(color, 0.8f, Solid), right = Shade(color, 0.65f, Solid);
            mesh.Flat(x0, z0, x1, z1, y1, Shade(color, 1f, Solid));
            mesh.SideX(x0, z0, z1, y0, y1, left);
            mesh.SideZ(z0, x0, x1, y0, y1, right);
            mesh.Quad(new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), new Vector3(x1, y0, z1), left);
            mesh.Quad(new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), new Vector3(x0, y0, z1), right);
        }

        static Color32 Shade(Color32 color, float light, byte alpha)
        {
            return new Color32((byte)(color.r * light), (byte)(color.g * light), (byte)(color.b * light), alpha);
        }
    }
}
