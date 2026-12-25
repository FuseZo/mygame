using System;
using System.Collections.Generic;
using System.Linq;

namespace HollowChoir.Survival
{
    /// <summary>
    /// รูปแบบของไฟล์ survival.json ทุกตัวเลขแก้ได้โดยไม่แตะโค้ด (กฎระบบเกมข้อ 3)
    /// โหมดความยากเลือกตอนสร้างโลกแล้วล็อกไว้ในไฟล์เซฟ แบบเดียวกับ Terraria
    /// </summary>
    [Serializable]
    public sealed class SurvivalConfig
    {
        [Serializable]
        public sealed class Mode
        {
            public string id;
            public string name;
            /// <summary>คำอธิบายที่โชว์ตอนเลือกโหมด</summary>
            public string text;
            /// <summary>false = เลือดหมดแล้วไม่ตาย แค่หมดแรงแล้วกลับฐาน</summary>
            public bool lethal = true;
            /// <summary>เพื่อนปลุกได้ไหม (co-op หัวข้อ 7.4)</summary>
            public bool reviveByFriend = true;
            /// <summary>ตายแล้วเสียของจากกระเป๋า กี่อย่าง เสียงจะเอาคืนเท่านี้</summary>
            public int loseItemsOnDeath = 0;
        }

        /// <summary>โหมดที่ใช้เมื่อเซฟเก่าหรือยังไม่ได้เลือกไว้ใน Inspector</summary>
        public string defaultMode = "normal";
        /// <summary>เลือดเต็มของทุกโหมด หน่วยเดียวกันกับที่ UI แสดง</summary>
        public int maxHealth = 100;
        /// <summary>เลือดที่เหลือตอนเพื่อนปลุกให้ลุกขึ้น</summary>
        public int reviveHealth = 40;
        /// <summary>เลือดต่ำเท่าไรแล้วต้องเตือนผู้เล่น (ตัวเลข 0-1 เทียบกับเลือดเต็ม)</summary>
        public float lowHealthFraction = 0.3f;
        public Mode[] modes = new Mode[0];

        public Mode Find(string id)
        {
            return (modes ?? new Mode[0]).FirstOrDefault(mode => mode != null && mode.id == id);
        }

        public List<string> Validate()
        {
            var problems = new List<string>();
            if (maxHealth < 1 || maxHealth > 10000) problems.Add("maxHealth must be 1 to 10000");
            if (!(reviveHealth > 0 && reviveHealth <= maxHealth)) problems.Add("reviveHealth must be 1 to maxHealth");
            if (!(lowHealthFraction > 0 && lowHealthFraction < 1)) problems.Add("lowHealthFraction must be between 0 and 1");

            if (modes == null || modes.Length == 0) problems.Add("modes: need at least one");
            foreach (Mode mode in modes ?? new Mode[0])
            {
                if (string.IsNullOrWhiteSpace(mode?.id)) problems.Add("modes: every entry needs an id");
                if (mode.loseItemsOnDeath < 0) problems.Add("modes." + mode?.id + ".loseItemsOnDeath must be 0 or more");
            }
            if ((modes ?? new Mode[0]).Where(mode => mode != null).Select(mode => mode.id).Distinct().Count() != (modes ?? new Mode[0]).Length)
                problems.Add("modes: ids must be unique");
            if (Find(defaultMode) == null) problems.Add("defaultMode: no such mode '" + defaultMode + "'");
            return problems;
        }
    }
}
