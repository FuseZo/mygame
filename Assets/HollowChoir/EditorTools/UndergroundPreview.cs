using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HollowChoir.World;
using UnityEngine;

namespace HollowChoir.EditorTools
{
    /// <summary>วาดแผนที่ใต้ดินทั้งใบเป็นภาพ สีใช้ดูใน Editor เท่านั้น ไม่ใช่งานภาพของเกม</summary>
    static class UndergroundPreview
    {
        static readonly Color32 Bedrock = new Color32(14, 13, 18, 255);
        static readonly Color32 Water = new Color32(52, 104, 168, 255);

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

        /// <param name="size">ความกว้างของภาพเป็นพิกเซล ครอบคลุมโลกทั้งใบ</param>
        /// <param name="summary">สัดส่วนที่วัดได้จริงจากภาพ</param>
        public static Color32[] Render(UndergroundMap map, UndergroundConfig config, int size, out string summary)
        {
            var pixels = new Color32[size * size];
            var terrain = new int[4];
            var biomes = new int[config.biomes.Length];
            var ores = new int[config.ores.Length];

            for (int py = 0; py < size; py++)
            {
                for (int px = 0; px < size; px++)
                {
                    MacroTile tile = map.TileAt(ToTile(px, size, config.worldRadius), ToTile(py, size, config.worldRadius));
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
                "Ore in all rock: " + string.Join("  ", config.ores.Select((o, i) => o.id + " " + Percent(ores[i], rock)))
            };
            summary = string.Join("\n", lines);
            return pixels;
        }

        static int ToTile(int pixel, int size, int worldRadius)
        {
            return (int)((long)pixel * worldRadius * 2 / size) - worldRadius;
        }

        static Color32 ColorOf(MacroTile tile)
        {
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
