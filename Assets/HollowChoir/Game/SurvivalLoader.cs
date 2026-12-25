using System;
using HollowChoir.Logging;
using HollowChoir.Survival;
using UnityEngine;

namespace HollowChoir.Game
{
    /// <summary>อ่านค่าการเอาตัวรอดจาก StreamingAssets/Config/survival.json</summary>
    public static class SurvivalLoader
    {
        static readonly ModuleLog Log = GameLog.For("Survival");

        /// <returns>false = ไฟล์ใช้ไม่ได้ (log แล้ว) เพราะจะไม่รู้ว่าผู้เล่นตายได้อย่างไร</returns>
        public static bool TryCreateVitals(out Vitals vitals)
        {
            vitals = null;
            if (!UndergroundLoader.TryRead("survival.json", out SurvivalConfig config)) return false;

            try
            {
                vitals = new Vitals(config);
            }
            catch (ArgumentException ex)
            {
                Log.Error("Cannot use survival.json", new { problem = ex.Message, file = JsonUtility.ToJson(config) });
                return false;
            }
            return true;
        }
    }
}
