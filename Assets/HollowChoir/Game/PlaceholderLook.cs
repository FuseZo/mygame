using System.Linq;
using HollowChoir.World;
using UnityEngine;

namespace HollowChoir.Game
{
    /// <summary>หน้าตาชั่วคราวของแผนที่ใต้ดินก่อนมีงานภาพจริง ใช้ทั้งในเกมและหน้าต่าง preview</summary>
    public static class PlaceholderLook
    {
        /// <summary>ขั้น C1: ความสูงมาจาก view.json แล้ว (ค่า default ของ ViewConfig เท่ากับค่าที่เคยเป็น const)</summary>
        public static float RockHeight => ViewSettings.Config.wallHeight;
        public static float ObjectHeight => ViewSettings.Config.objectHeight;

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

        static readonly string[] PlainTiles =
        {
            "bedrock", "floor", "floor_cracked", "rock", "rock_loose", "water_shallow", "water_deep", "path", "path_worn", "arena_floor"
        };

        public static Color32 BiomeColor(int index)
        {
            return Biomes[index % Biomes.Length];
        }

        public static Color32 OreColor(int index)
        {
            return Ores[index % Ores.Length];
        }

        /// <summary>ขอบธรรมดาที่ไม่ต้องวาดแนวต่อกัน</summary>
        public static bool IsPlainEdge(string edge)
        {
            return edge == TileSet.OpenEdge || edge == "shore" || edge == "deep";
        }

        public static bool IsLargeObject(TileVariant tile)
        {
            return tile.Width * tile.Height > 1;
        }

        /// <summary>ของตกแต่งขนาดหนึ่งช่อง</summary>
        public static bool IsProp(TileVariant tile)
        {
            return tile.Edges.All(IsPlainEdge) && !PlainTiles.Contains(tile.Id);
        }

        /// <summary>
        /// ความสูงที่วาดจริงของช่อง ขั้น C1: วัตถุที่มีภาพยืนแล้วพื้นใต้วัตถุยังราบอยู่ จึงไม่ยกกล่องขึ้น
        /// ใช้วางกรอบเป้าหมายกับแถบความคืบหน้า ส่วนการเล็งด้วย ray ยังใช้ HeightOf
        /// </summary>
        public static float DrawnHeightOf(GroundTile ground)
        {
            return ground.Tile != null && PlaceholderMeshes.StandsAsSprite(ground) ? 0f : HeightOf(ground);
        }

        public static float HeightOf(GroundTile ground)
        {
            if (ground.Block != null) return ground.Block.solid ? RockHeight : 0;
            if (ground.Macro.Terrain == TerrainKind.Rock || ground.Macro.Terrain == TerrainKind.Bedrock) return RockHeight;
            return ground.Tile.Solid ? ObjectHeight : 0;
        }
    }
}
