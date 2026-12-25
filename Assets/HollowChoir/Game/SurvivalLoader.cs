using System;
using HollowChoir.Logging;
using HollowChoir.Survival;
using HollowChoir.World;
using UnityEngine;

namespace HollowChoir.Game
{
    /// <summary>อ่านค่าการเอาตัวรอดจาก StreamingAssets/Config/survival.json</summary>
    public static class SurvivalLoader
    {
        static readonly ModuleLog Log = GameLog.For("Survival");

        /// <returns>false = ไฟล์ใช้ไม่ได้ (log แล้ว) เพราะจะไม่รู้ว่าผู้เล่นตายได้อย่างไร</returns>
        public static bool TryCreateState(long worldSeed, DiggingConfig digging, out SurvivalState survival)
        {
            survival = null;
            if (!UndergroundLoader.TryRead("survival.json", out SurvivalConfig config)) return false;

            try
            {
                survival = new SurvivalState(config, worldSeed);
            }
            catch (ArgumentException ex)
            {
                Log.Error("Cannot use survival.json", new { problem = ex.Message, file = JsonUtility.ToJson(config) });
                survival = null;
                return false;
            }

            string block = config.caveIn.block;
            if (digging != null && Array.Find(digging.blocks, entry => entry.id == block) == null)
            {
                Log.Error("caveIn.block is not in digging.json, the ceiling would have nothing to place",
                    new { block, blocks = System.Array.ConvertAll(digging.blocks, entry => entry.id) });
                survival = null;
                return false;
            }

            return true;
        }
    }
}
