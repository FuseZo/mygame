using System;
using System.IO;
using HollowChoir.Logging;
using HollowChoir.World;
using UnityEngine;

namespace HollowChoir.Game
{
    /// <summary>สร้างแผนที่ใต้ดินจาก underground.json และ underground_tiles.json ใน StreamingAssets/Config</summary>
    public static class UndergroundLoader
    {
        static readonly ModuleLog Log = GameLog.For("WorldGen");

        /// <returns>false = ไฟล์ใช้ไม่ได้ (log แล้ว) ห้ามสร้างโลกต่อด้วยค่าอื่น เพราะจะไม่ตรงกับเซฟเดิม</returns>
        public static bool TryCreateWorld(long worldSeed, out UndergroundWorld world)
        {
            world = null;
            if (!TryRead("underground.json", out UndergroundConfig config)) return false;
            if (!TryRead("underground_tiles.json", out TileSetConfig tiles)) return false;

            try
            {
                world = new UndergroundWorld(config, tiles, worldSeed);
                return true;
            }
            catch (Exception ex)
            {
                Log.Error("Cannot create the underground from these files", new { worldSeed, config = JsonUtility.ToJson(config), tiles = JsonUtility.ToJson(tiles) }, ex);
                return false;
            }
        }

        static bool TryRead<T>(string file, out T value) where T : class
        {
            string path = Path.Combine(Application.streamingAssetsPath, "Config", file);
            string json = null;
            value = null;
            try
            {
                json = File.ReadAllText(path);
                Log.Received(file, json);
                value = JsonUtility.FromJson<T>(json) ?? throw new FormatException("File is empty");
                return true;
            }
            catch (Exception ex)
            {
                Log.Error("Cannot load " + file, new { path, json }, ex);
                return false;
            }
        }
    }
}
