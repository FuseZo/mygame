using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HollowChoir.World;
using UnityEngine;

namespace HollowChoir.EditorTools
{
    /// <summary>วาดแผนที่ใต้ดินเป็นภาพ ทั้งใบหรือระยะใกล้ที่เห็นไทล์ WFC สีใช้ดูใน Editor เท่านั้น ไม่ใช่งานภาพของเกม</summary>
    static class UndergroundPreview
    {
        static readonly Color32 Bedrock = new Color32(14, 13, 18, 255);
        static readonly Color32 Water = new Color32(52, 104, 168, 255);
        static readonly Color32 DeepWater = new Color32(24, 52, 104, 255);
        public static readonly Color32 Route = new Color32(255, 244, 190, 255);
        public static readonly Color32 Arena = new Color32(214, 40, 48, 255);
        static readonly Color32 Line = new Color32(250, 250, 250, 255);
        static readonly Color32 Object = new Color32(255, 210, 40, 255);

        // เรียงตามลำดับใน underground.json ถ้าเพิ่มเกินจำนวนสีจะวนกลับมาใช้สีแรก
        static readonly Color32[] Biomes =
        {
            new Color32(226, 205, 160, 255), new Color32(122, 156, 88, 255), new Color32(168, 150, 116, 255),
            new Color32(150, 140, 178, 255), new Color32(92, 176, 160, 255), new Color32(198, 84, 140, 255)
        };

        static readonly Color32[] Ores =
        {
            new Color32(255, 146, 60, 255), new Color32(235, 238, 245, 255), new Color32(120, 255, 240, 255)
        };

        public static Color32 BiomeColor(int index)
        {
            return Biomes[index % Biomes.Length];
        }

        public static Color32 OreColor(int index)
        {
            return Ores[index % Ores.Length];
        }

        /// <summary>โลกทั้งใบ ภาพใหญ่เท่านั้น ไม่รวมไทล์ WFC</summary>
        /// <param name="size">ความกว้างของภาพเป็นพิกเซล</param>
        /// <param name="summary">สัดส่วนที่วัดได้จริงจากภาพ</param>
        public static Color32[] RenderWorld(UndergroundWorld world, int size, out string summary)
        {
            UndergroundConfig config = world.Config;
            var pixels = new Color32[size * size];
            var terrain = new int[4];
            var biomes = new int[config.biomes.Length];
            var ores = new int[config.ores.Length];

            for (int py = 0; py < size; py++)
            {
                for (int px = 0; px < size; px++)
                {
                    MacroTile tile = world.MacroAt(ToTile(px, size, config.worldRadius), ToTile(py, size, config.worldRadius));
                    pixels[py * size + px] = ColorOf(tile);
                    terrain[(int)tile.Terrain]++;
                    if (tile.Biome != MacroTile.None) biomes[tile.Biome]++;
                    if (tile.Ore != MacroTile.None) ores[tile.Ore]++;
                }
            }

            int inside = pixels.Length - terrain[(int)TerrainKind.Bedrock];
            int rock = terrain[(int)TerrainKind.Rock];
            var lines = new List<string>
            {
                "Rock " + Percent(rock, inside) + "  Floor " + Percent(terrain[(int)TerrainKind.Floor], inside)
                    + "  Water " + Percent(terrain[(int)TerrainKind.Water], inside),
                "Area: " + string.Join("  ", config.biomes.Select((b, i) => b.id + " " + Percent(biomes[i], inside))),
                "Ore in all rock: " + string.Join("  ", config.ores.Select((o, i) => o.id + " " + Percent(ores[i], rock))),
                "Bosses at chunk: " + string.Join("  ", world.BossSites.Select(s => s.BossId + " " + ChunkOf(s, config.chunkSize)))
            };
            summary = string.Join("\n", lines);
            return pixels;
        }

        /// <summary>ระยะใกล้ เส้นขาว = ไทล์ที่เชื่อมกันเป็นแนว (ราก ราง ถนน) กรอบเหลือง = วัตถุหรือของตกแต่ง</summary>
        /// <param name="origin">chunk มุมล่างซ้ายของภาพ</param>
        /// <param name="tilePixels">ขนาดหนึ่งช่องเป็นพิกเซล</param>
        public static Color32[] RenderTiles(UndergroundWorld world, ChunkCoord origin, int size, int tilePixels, out string summary)
        {
            int chunkSize = world.Config.chunkSize, tiles = size / tilePixels;
            var pixels = new Color32[size * size];
            var ids = new ushort[tiles * tiles];
            for (int cy = 0; cy * chunkSize < tiles; cy++)
            {
                for (int cx = 0; cx * chunkSize < tiles; cx++)
                {
                    var coord = new ChunkCoord(origin.X + cx, origin.Y + cy);
                    if (!world.Contains(coord)) continue;

                    UndergroundChunk chunk = world.GenerateChunk(coord);
                    for (int i = 0; i < chunk.Tiles.Length; i++)
                    {
                        int x = cx * chunkSize + i % chunkSize, y = cy * chunkSize + i / chunkSize;
                        if (x >= tiles || y >= tiles) continue;
                        ids[y * tiles + x] = chunk.Tiles[i];
                        DrawTile(pixels, size, x * tilePixels, y * tilePixels, tilePixels, chunk.Macro[i], world.Tiles[chunk.Tiles[i]]);
                    }
                }
            }

            int broken = 0;
            for (int i = 0; i < ids.Length; i++)
            {
                if (i % tiles < tiles - 1 && !world.Tiles.Fits(ids[i], 1, ids[i + 1])) broken++;
                if (i / tiles < tiles - 1 && !world.Tiles.Fits(ids[i], 0, ids[i + tiles])) broken++;
            }

            var counts = ids.GroupBy(id => world.Tiles[id].Id).OrderByDescending(g => g.Count()).Select(g => g.Key + " " + g.Count());
            summary = "Chunk " + origin + ", " + tiles + " x " + tiles + " tiles. Joints that break the rules: " + broken + "\n" + string.Join("  ", counts);
            return pixels;
        }

        static void DrawTile(Color32[] pixels, int size, int left, int bottom, int tilePixels, MacroTile macro, TileVariant tile)
        {
            Color32 ground = tile.Id == "water_deep" ? DeepWater
                : macro.Area == AreaKind.Wild ? ColorOf(macro)
                : Mix(ColorOf(macro), BiomeColor(macro.Biome));
            // ขอบที่ชื่อไม่ใช่พื้นธรรมดาคือแนวที่ต้องต่อกัน ชื่อที่มี ':' คือรอยต่อภายในวัตถุหลายช่อง
            bool isObject = tile.Edges.Any(e => e.Contains(':'));
            bool isProp = !isObject && tile.Edges.All(IsPlain) && !Plain.Contains(tile.Id);
            int middle = tilePixels / 2;

            for (int y = 0; y < tilePixels; y++)
            {
                for (int x = 0; x < tilePixels; x++)
                {
                    Color32 color = ground;
                    if (isObject)
                    {
                        bool rim = y == tilePixels - 1 && IsPlain(tile.Edges[0]) || x == tilePixels - 1 && IsPlain(tile.Edges[1])
                            || y == 0 && IsPlain(tile.Edges[2]) || x == 0 && IsPlain(tile.Edges[3]);
                        color = rim ? Object : Mix(ground, Object);
                    }
                    else if (isProp)
                    {
                        if (Near(x, middle, 2) && Near(y, middle, 2)) color = Object;
                    }
                    else if (Near(x, middle, 1) && (y >= middle && !IsPlain(tile.Edges[0]) || y <= middle && !IsPlain(tile.Edges[2]))
                        || Near(y, middle, 1) && (x >= middle && !IsPlain(tile.Edges[1]) || x <= middle && !IsPlain(tile.Edges[3])))
                    {
                        color = Line;
                    }

                    pixels[(bottom + y) * size + left + x] = color;
                }
            }
        }

        static readonly string[] Plain =
        {
            "bedrock", "floor", "floor_cracked", "rock", "rock_loose", "water_shallow", "water_deep", "path", "path_worn", "arena_floor"
        };

        static bool IsPlain(string edge)
        {
            return edge == TileSet.OpenEdge || edge == "shore" || edge == "deep";
        }

        static bool Near(int value, int middle, int width)
        {
            return value >= middle - width && value < middle + width;
        }

        static Color32 Mix(Color32 a, Color32 b)
        {
            return new Color32((byte)((a.r + b.r) / 2), (byte)((a.g + b.g) / 2), (byte)((a.b + b.b) / 2), 255);
        }

        static ChunkCoord ChunkOf(BossSite site, int chunkSize)
        {
            return new ChunkCoord(Mathf.FloorToInt((float)site.X / chunkSize), Mathf.FloorToInt((float)site.Y / chunkSize));
        }

        static int ToTile(int pixel, int size, int worldRadius)
        {
            return (int)((long)pixel * worldRadius * 2 / size) - worldRadius;
        }

        static Color32 ColorOf(MacroTile tile)
        {
            if (tile.Area == AreaKind.Route) return Route;
            if (tile.Area == AreaKind.Arena) return Arena;
            switch (tile.Terrain)
            {
                case TerrainKind.Bedrock: return Bedrock;
                case TerrainKind.Water: return Water;
                case TerrainKind.Floor: return BiomeColor(tile.Biome);
                default: return tile.Ore == MacroTile.None ? Darken(BiomeColor(tile.Biome)) : OreColor(tile.Ore);
            }
        }

        static Color32 Darken(Color32 color)
        {
            return new Color32((byte)(color.r * 2 / 5), (byte)(color.g * 2 / 5), (byte)(color.b * 2 / 5), 255);
        }

        static string Percent(int part, int whole)
        {
            return (whole == 0 ? 0 : 100.0 * part / whole).ToString("0.0", CultureInfo.InvariantCulture) + "%";
        }
    }
}
