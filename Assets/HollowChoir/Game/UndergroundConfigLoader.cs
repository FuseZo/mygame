using System;
using System.IO;
using HollowChoir.Logging;
using HollowChoir.World;
using UnityEngine;

namespace HollowChoir.Game
{
    /// <summary>อ่านค่าการสร้างแผนที่ใต้ดินจาก StreamingAssets/Config/underground.json</summary>
    public static class UndergroundConfigLoader
    {
        static readonly ModuleLog Log = GameLog.For("WorldGen");

        /// <returns>false = ไฟล์ใช้ไม่ได้ (log แล้ว) ห้ามสร้างโลกต่อด้วยค่าอื่น เพราะจะไม่ตรงกับเซฟเดิม</returns>
        public static bool TryLoad(out UndergroundConfig config)
        {
            string path = Path.Combine(Application.streamingAssetsPath, "Config", "underground.json");
            string json = null;
            config = null;
            try
            {
                json = File.ReadAllText(path);
                Log.Received("underground.json", json);
                config = JsonUtility.FromJson<UndergroundConfig>(json) ?? throw new FormatException("File is empty");
            }
            catch (Exception ex)
            {
                Log.Error("Cannot load underground config", new { path, json }, ex);
                return false;
            }

            var problems = config.Validate();
            if (problems.Count == 0) return true;

            Log.Error("Invalid values in underground config", problems);
            config = null;
            return false;
        }
    }
}
