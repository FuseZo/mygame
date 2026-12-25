using System;
using HollowChoir.Logging;
using HollowChoir.Progression;
using UnityEngine;

namespace HollowChoir.Game
{
    /// <summary>อ่านค่าเลเวลทักษะจาก StreamingAssets/Config/skills.json</summary>
    public static class SkillLoader
    {
        static readonly ModuleLog Log = GameLog.For("Skills");

        /// <returns>false = ไฟล์ใช้ไม่ได้ (log แล้ว) เพราะเงื่อนไขเปิดบอสจะคำนวณไม่ได้</returns>
        public static bool TryCreateSkills(out Skills skills)
        {
            skills = null;
            if (!UndergroundLoader.TryRead("skills.json", out SkillConfig config)) return false;

            try
            {
                skills = new Skills(config);
            }
            catch (ArgumentException ex)
            {
                Log.Error("Cannot use skills.json", new { problem = ex.Message, file = JsonUtility.ToJson(config) });
                return false;
            }
            return true;
        }
    }
}
