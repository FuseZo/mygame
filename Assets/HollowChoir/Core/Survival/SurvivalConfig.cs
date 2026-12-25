using System;
using System.Collections.Generic;
using System.Linq;
using HollowChoir.World;

namespace HollowChoir.Survival
{
    /// <summary>
    /// รูปแบบของไฟล์ survival.json ทุกตัวเลขแก้ได้โดยไม่แตะโค้ด (กฎระบบเกมข้อ 3)
    /// โหมดความยากเลือกตอนสร้างโลกแล้วล็อกไว้ในไฟล์เซฟ แบบเดียวกับ Terraria
    /// </summary>
    [Serializable]
    public sealed class SurvivalConfig
    {
        /// <summary>ของกินในกระเป๋าและผลที่ได้ (ชื่อ item ต้องตรงกับที่เกมสร้างได้)</summary>
        [Serializable]
        public sealed class Food
        {
            public string item;
            /// <summary>ความอิ่มที่ได้</summary>
            public int hunger = 20;
/// <summary>true = กินแล้วอิ่ม จึงเก็บ xp ได้เร็วขึ้นช่วงหนึ่ง</summary>
            public bool fed;
        }

        /// <summary>ความหิวตามหัวข้อ 9 ความเข้มกลาง = ลดช้า กินแล้วฟื้นและมีบัฟ</summary>
        [Serializable]
        public sealed class HungerRules
        {
            public int max = 100;
            /// <summary>ความหิวลดกี่หน่วยต่อนาทีจริง</summary>
            public float perMinute = 1.6f;
            /// <summary>หิวจัดแล้วเสียเลือดกี่หน่วยต่อวินาที</summary>
            public float starveDamagePerSecond = 2f;
            /// <summary>ตั้งแต่ต่ำกว่าความหิวระดับนี้จึงเริ่มเสียเลือด (0-1)</summary>
            public float starveBelow = 0.1f;
            /// <summary>หลังกินของดี อิ่มอยู่นานกี่นาทีจริง</summary>
            public float fedMinutes = 5f;
            /// <summary>ขณะอิ่ม เก็บ xp เร็วขึ้นกี่เท่า (0.25 = +25%)</summary>
            public float fedXpBonus = 0.25f;
            /// <summary>นอนหลับหนึ่งคืนฟื้นเลือดกี่หน่วย</summary>
            public int sleepHeal = 25;
            public Food[] foods = new Food[0];
        }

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
            /// <summary>ความหิวเดินเร็วขึ้นกี่เท่า 0 = ไม่หิวเลย</summary>
            public float hungerRate = 1f;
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
        public HungerRules hunger = new HungerRules();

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
            ValidateHunger(problems);
            return problems;
        }
        void ValidateHunger(List<string> problems)
        {
            HungerRules rules = hunger;
            if (rules == null) { problems.Add("hunger is missing"); return; }
            if (rules.max < 1 || rules.max > 1000) problems.Add("hunger.max must be 1 to 1000");
            if (!(rules.perMinute >= 0 && rules.perMinute <= 100)) problems.Add("hunger.perMinute must be 0 to 100");
            if (!(rules.starveDamagePerSecond >= 0 && rules.starveDamagePerSecond <= 100)) problems.Add("hunger.starveDamagePerSecond must be 0 to 100");
            if (!(rules.starveBelow > 0 && rules.starveBelow < 1)) problems.Add("hunger.starveBelow must be between 0 and 1");
            if (!(rules.fedMinutes > 0 && rules.fedMinutes <= 120)) problems.Add("hunger.fedMinutes must be more than 0 and at most 120");
            if (!(rules.fedXpBonus >= 0 && rules.fedXpBonus <= 5)) problems.Add("hunger.fedXpBonus must be 0 to 5");
            if (rules.sleepHeal < 0 || rules.sleepHeal > maxHealth) problems.Add("hunger.sleepHeal must be 0 to maxHealth");
            if (rules.foods == null || rules.foods.Length == 0) problems.Add("hunger.foods: need at least one");
            foreach (Food food in rules.foods ?? new Food[0])
            {
                if (string.IsNullOrWhiteSpace(food?.item)) problems.Add("hunger.foods: every entry needs an item");
                if (food.hunger <= 0) problems.Add("hunger.foods." + food?.item + ".hunger must be more than 0");
            }
            if ((rules.foods ?? new Food[0]).Where(food => food != null).Select(food => food.item).Distinct().Count() != (rules.foods ?? new Food[0]).Length)
                problems.Add("hunger.foods: an item may only be listed once");
            if ((modes ?? new Mode[0]).Any(mode => mode != null && !(mode.hungerRate >= 0 && mode.hungerRate <= 5)))
                problems.Add("modes.hungerRate must be 0 to 5");
        }

        /// <summary>ของที่กินได้ที่ในกระเป๋า เรียงจากทำให้อิ่มมากที่สุด</summary>
        public Food Edible(Inventory items)
        {
            return (hunger?.foods ?? new Food[0])
                .Where(food => food != null && items != null && items.Count(food.item) > 0)
                .OrderByDescending(food => food.hunger)
                .ThenBy(food => food.item, StringComparer.Ordinal)
                .FirstOrDefault();
        }
    }
}
