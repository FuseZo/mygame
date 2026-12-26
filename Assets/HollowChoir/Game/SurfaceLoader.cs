using System;
using HollowChoir.Logging;
using HollowChoir.World;
using UnityEngine;

namespace HollowChoir.Game
{
    /// <summary>สร้างแผนที่บนดินและฟาร์มจากไฟล์ใน StreamingAssets/Config</summary>
    public static class SurfaceLoader
    {
        static readonly ModuleLog Log = GameLog.For("WorldGen");

        /// <summary>แผนที่จาก surface.json และ surface_tiles.json พร้อมกฎจาก farming.json และ digging.json</summary>
        /// <param name="digging">ใช้รู้ว่าวางอะไรบนดินได้บ้าง null = บนดินวางอะไรไม่ได้</param>
        /// <returns>false = ไฟล์ใช้ไม่ได้ (log แล้ว) ห้ามเล่นต่อด้วยค่าอื่น เพราะจะไม่ตรงกับเซฟเดิม</returns>
        public static bool TryCreateFarm(long worldSeed, CraftingConfig crafting, DiggingConfig digging, out Farm farm)
        {
            farm = null;
            if (!UndergroundLoader.TryRead("surface.json", out SurfaceConfig config)) return false;
            if (!UndergroundLoader.TryRead("surface_tiles.json", out TileSetConfig tiles)) return false;
            if (!UndergroundLoader.TryRead("farming.json", out FarmingConfig farming)) return false;

            SurfaceMap map;
            try
            {
                map = new SurfaceMap(config, tiles, worldSeed);
                for (int i = 0; i < map.Tiles.Count; i++)
                    if (!PixelArt.HasTile(map.Tiles[i].Id)) throw new ArgumentException("surface_tiles.json: there is no picture for tile '" + map.Tiles[i].Id + "' in PixelArt.cs");
            }
            catch (Exception ex)
            {
                Log.Error("Cannot create the surface from these files", new { worldSeed, config = JsonUtility.ToJson(config), tiles = JsonUtility.ToJson(tiles) }, ex);
                return false;
            }

            try
            {
                farm = new Farm(map, farming, crafting, digging);
            }
            catch (Exception ex)
            {
                Log.Error("Cannot use farming.json", new { farming = JsonUtility.ToJson(farming) }, ex);
                return false;
            }

            foreach (FarmingConfig.Crop crop in farming.crops)
                if (!PixelArt.HasCrop(crop.id)) Log.Warn("This crop has no picture in PixelArt.cs, it will look like another crop", new { crop.id });
            return true;
        }
    }
}
