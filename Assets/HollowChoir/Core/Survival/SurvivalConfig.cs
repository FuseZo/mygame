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
            /// <summary>ตั้งแต่ต่ำกว่าความหิวระดับนี้จึงเริ่มเสียเลือด (0-1) ใช้เฉพาะโหมดที่เปิด starveDamages</summary>
            public float starveBelow = 0.1f;
            /// <summary>ต่ำกว่าความอิ่มระดับนี้ (0-1) แล้วอ่อนแรง หัวข้อ 12.2 บอกว่าความหิวต้องทำให้อ่อนแรง ไม่ใช่ตาย</summary>
            public float weakBelow = 0.4f;
            /// <summary>อ่อนแรงแล้วเดินเหลือกี่เท่าของความเร็วปกติ</summary>
            public float weakSpeed = 0.72f;
            /// <summary>อ่อนแรงแล้วเก็บ xp เหลือกี่เท่า</summary>
            public float weakXp = 0.6f;
            /// <summary>อ่อนแรงแล้วตะเกียงเผาเชื้อเพลิงเร็วขึ้นกี่เท่า มือสั่นจนรั่ว</summary>
            public float weakBurn = 1.25f;
            /// <summary>หลังกินของดี อิ่มอยู่นานกี่นาทีจริง</summary>
            public float fedMinutes = 5f;
            /// <summary>ขณะอิ่ม เก็บ xp เร็วขึ้นกี่เท่า (0.25 = +25%)</summary>
            public float fedXpBonus = 0.25f;
            /// <summary>นอนหลับหนึ่งคืนฟื้นเลือดกี่หน่วย</summary>
            public int sleepHeal = 25;
            public Food[] foods = new Food[0];
        }

        /// <summary>เชื้อเพลิงตะเกียง (หัวข้อ 9 ขั้น C) ตะเกียงเผาเฉพาะตอนที่ต้องมีแสง</summary>
        [Serializable]
        public sealed class LampRules
        {
            public int max = 100;
            /// <summary>จุดทิ้งไว้ในที่มืดลดลงกี่หน่วยต่อนาทีจริง 100 / 12 = ราว 8 นาที</summary>
            public float burnPerMinute = 12f;
            /// <summary>ชื่อของที่เติมลงตะเกียงได้</summary>
            public string oilItem = "lamp_oil";
            /// <summary>เติมหนึ่งครั้งได้เชื้อเพลิงกี่หน่วย</summary>
            public int oilFuel = 45;
            /// <summary>เหลือเชื้อเพลิงเท่านี้ (0-1) แสงจะเริ่มริบหรี่และเตือนผู้เล่น</summary>
            public float lowFraction = 0.25f;
            /// <summary>ต่ำกว่านี้ตะเกียงดับเอง กันการปล่อยแสงทิ้งไว้เรื่อย ๆ โดยไม่เติม</summary>
            public float diesAtFraction = 0.02f;
        }

        /// <summary>ความมืดทำร้ายร่างกาย (หัวข้อ 9 ขั้น D) ค่ากลาง = มืดนาน ๆ จึงแย่ ไม่ใช่เดินสะดุดแล้วตาย</summary>
        [Serializable]
        public sealed class DarknessRules
        {
            /// <summary>แสงรอบตัวตั้งแต่ค่านี้ขึ้นไปถือว่าปลอดภัย (0-1)</summary>
            public float lightSafe = 0.5f;
            /// <summary>ทนอยู่ในความมืดได้กี่วินาทีก่อนเริ่มเสียเลือด</summary>
            public float graceSeconds = 25f;
            /// <summary>เมื่อพ้นเวลาทนแล้ว เสียเลือดกี่หน่วยต่อวินาที</summary>
            public float damagePerSecond = 1.2f;
            /// <summary>ยิ่งลึกแสงแวดล้อมยิ่งลดลง คูณ tint ใน camera.json เท่านี้ที่ก้นของโลก</summary>
            public float deepFactor = 0.25f;
            /// <summary>ตอนไม่มีตะเกียงเหลือแสงเท่านี้ ค่าเดียวกันนี้ใช้ทั้งตัดสินความมืดและวาดภาพ</summary>
            public float blackout = 0.07f;
        }

        /// <summary>
        /// ความระแวงจากความมืดและความลึก (หัวข้อ 9 ขั้น D)
        /// แสดงออกผ่านการรับรู้เท่านั้น ไม่แตะตัวเลขอื่นของการเล่น
        /// เพราะหัวข้อ 4 เขียนไว้ว่าการอยู่รอดต้องไม่กลบดราม่าในหมู่บ้าน
        /// </summary>
        [Serializable]
        public sealed class DreadRules
        {
            public int max = 100;
            /// <summary>อยู่ในที่มืดสะสมความระแวงนาทีละกี่หน่วย คูณความลึก</summary>
            public float perMinute = 9f;
            /// <summary>อยู่ในที่สว่างหรือตื้น ๆ คลายลงนาทีละกี่หน่วย</summary>
            public float calmPerMinute = 14f;
            /// <summary>เท่านี้จึงเริ่มสั่นเทานี้จอสั่น สีเพี้ยน เสียงกระซิบ และแสงริบหรี่ (0-1 ของ max)</summary>
            public float shakeFraction = 0.45f;
            public float whisperFraction = 0.7f;
            public float dimFraction = 0.88f;
            /// <summary>ระแวงจัดเก็บ xp ช้าลงกี่เท่า 0 = ไม่กระทบเลย (ค่าที่ตั้งไว้ตามตกลง)</summary>
            public float xpPenalty = 0f;
        }

        /// <summary>จมน้ำ (หัวข้อ 9 ขั้น D) กลั้นหายใจหมดแล้วเสียเลือด และน้ำพัดกลับขึ้นฝั่งเองเมื่อล้ม</summary>
        [Serializable]
        public sealed class BreathRules
        {
            /// <summary>กลั้นหายใจได้กี่วินาที</summary>
            public float maxSeconds = 18f;
            /// <summary>หมดลมแล้วเสียเลือดกี่หน่วยต่อวินาที</summary>
            public float damagePerSecond = 4f;
            /// <summary>ขึ้นจากน้ำแล้วลมกลับเต็มใช้ในกี่วินาที</summary>
            public float refillSeconds = 2f;
            /// <summary>ว่ายน้ำช้าลงเหลือกี่เท่าของความเร็วเดิน</summary>
            public float swimSpeed = 0.55f;
        }

        /// <summary>โพรงถล่ม (หัวข้อ 4 และ 9 ขั้น D) การขุดช่องที่รอบข้างโล่งหมดคือความเสี่ยง</summary>
        [Serializable]
        public sealed class CaveInRules
        {
            /// <summary>
            /// false = ไม่มีโพรงถล่ม หัวข้อ 13.1 ให้เหตุผลไว้ว่าผนังทุบไม่ได้ จึงไม่มีโพรงที่ผู้เล่นเจาะเอง
            /// ค่า default ยังเป็น true เพื่อให้เทสต์และโลกที่ขุดได้แบบเดิมยังใช้ได้ (หัวข้อ 12 บอกอย่าลบ ให้ปรับผ่าน config)
            /// </summary>
            public bool enabled = true;
            /// <summary>รอบข้างโล่งกี่ช่องจึงถือว่าไม่มีอะไรค้ำ (มากสุด 4)</summary>
            public int unsupportedNeeded = 3;
            /// <summary>โอกาสที่รอยขุดครั้งแรกจะกลายเป็นรอยร้าว เตือนก่อนถล่มจริง</summary>
            public float chance = 0.35f;
            /// <summary>ยิ่งลึกโอกาสเตือนยิ่งเพิ่มถึงเท่านี้</summary>
            public float deepChance = 0.8f;
            /// <summary>เลือดที่เสียเมื่อถล่มทับ</summary>
            public int damage = 12;
            /// <summary>หินพังทลายกี่ช่อง รอบช่องที่ขุด</summary>
            public int rubble = 3;
            /// <summary>อยู่ห่างจากช่องที่ถล่มไม่เกินกี่ช่องจึงโดน</summary>
            public float hitDistance = 1.6f;
            /// <summary>ชื่อสิ่งก่อสร้างใน digging.json ที่ใช้แทนหินถล่ม</summary>
            public string block = "rubble";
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
            /// <summary>ความมืดทำร้ายเร็วขึ้นกี่เท่า 0 = มืดแต่ไม่ตาย</summary>
            public float darkRate = 1f;
            /// <summary>false = หิวแล้วแค่อ่อนแรง ไม่เสียเลือด (หัวข้อ 12.2) true เก็บไว้ให้โหมดเสียงเรียก</summary>
            public bool starveDamages = true;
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
        public LampRules lamp = new LampRules();
        public DarknessRules darkness = new DarknessRules();
        public DreadRules dread = new DreadRules();
        public BreathRules breath = new BreathRules();
        public CaveInRules caveIn = new CaveInRules();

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
            ValidateRates(problems);
            ValidateHunger(problems);
            ValidateLamp(problems);
            ValidateDarkness(problems);
            ValidateDread(problems);
            ValidateBreath(problems);
            ValidateCaveIn(problems);
            return problems;
        }

        void ValidateRates(List<string> problems)
        {
            foreach (Mode mode in modes ?? new Mode[0])
            {
                if (mode == null) continue;
                if (!(mode.hungerRate >= 0 && mode.hungerRate <= 5)) problems.Add("modes." + mode.id + ".hungerRate must be 0 to 5");
                if (!(mode.darkRate >= 0 && mode.darkRate <= 5)) problems.Add("modes." + mode.id + ".darkRate must be 0 to 5");
            }
        }

        void ValidateHunger(List<string> problems)
        {
            HungerRules rules = hunger;
            if (rules == null) { problems.Add("hunger is missing"); return; }
            if (rules.max < 1 || rules.max > 1000) problems.Add("hunger.max must be 1 to 1000");
            if (!(rules.perMinute >= 0 && rules.perMinute <= 100)) problems.Add("hunger.perMinute must be 0 to 100");
            if (!(rules.starveDamagePerSecond >= 0 && rules.starveDamagePerSecond <= 100)) problems.Add("hunger.starveDamagePerSecond must be 0 to 100");
            if (!(rules.starveBelow > 0 && rules.starveBelow < 1)) problems.Add("hunger.starveBelow must be between 0 and 1");
            if (!(rules.weakBelow >= 0 && rules.weakBelow < 1)) problems.Add("hunger.weakBelow must be 0 to below 1");
            if (rules.weakBelow <= rules.starveBelow) problems.Add("hunger.weakBelow must be above starveBelow, weak comes before starving");
            if (!(rules.weakSpeed >= 0.1f && rules.weakSpeed <= 1)) problems.Add("hunger.weakSpeed must be 0.1 to 1");
            if (!(rules.weakXp >= 0 && rules.weakXp <= 1)) problems.Add("hunger.weakXp must be 0 to 1");
            if (!(rules.weakBurn >= 1 && rules.weakBurn <= 5)) problems.Add("hunger.weakBurn must be 1 to 5");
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
        }

        void ValidateLamp(List<string> problems)
        {
            LampRules rules = lamp;
            if (rules == null) { problems.Add("lamp is missing"); return; }
            if (rules.max < 1 || rules.max > 1000) problems.Add("lamp.max must be 1 to 1000");
            if (!(rules.burnPerMinute >= 0 && rules.burnPerMinute <= 200)) problems.Add("lamp.burnPerMinute must be 0 to 200");
            if (string.IsNullOrWhiteSpace(rules.oilItem)) problems.Add("lamp.oilItem must name an item");
            if (rules.oilFuel < 1 || rules.oilFuel > rules.max) problems.Add("lamp.oilFuel must be 1 to lamp.max");
            if (!(rules.lowFraction > 0 && rules.lowFraction < 1)) problems.Add("lamp.lowFraction must be between 0 and 1");
            if (!(rules.diesAtFraction >= 0 && rules.diesAtFraction < rules.lowFraction)) problems.Add("lamp.diesAtFraction must be 0 to lamp.lowFraction");
        }

        void ValidateDarkness(List<string> problems)
        {
            DarknessRules rules = darkness;
            if (rules == null) { problems.Add("darkness is missing"); return; }
            if (!(rules.lightSafe > 0 && rules.lightSafe <= 1)) problems.Add("darkness.lightSafe must be above 0 and at most 1");
            if (!(rules.graceSeconds >= 0 && rules.graceSeconds <= 600)) problems.Add("darkness.graceSeconds must be 0 to 600");
            if (!(rules.damagePerSecond >= 0 && rules.damagePerSecond <= 100)) problems.Add("darkness.damagePerSecond must be 0 to 100");
            if (!(rules.deepFactor >= 0 && rules.deepFactor <= 1)) problems.Add("darkness.deepFactor must be 0 to 1");
            if (!(rules.blackout >= 0 && rules.blackout < rules.lightSafe)) problems.Add("darkness.blackout must be 0 to darkness.lightSafe");
        }

        void ValidateDread(List<string> problems)
        {
            DreadRules rules = dread;
            if (rules == null) { problems.Add("dread is missing"); return; }
            if (rules.max < 1 || rules.max > 1000) problems.Add("dread.max must be 1 to 1000");
            if (!(rules.perMinute >= 0 && rules.perMinute <= 200)) problems.Add("dread.perMinute must be 0 to 200");
            if (!(rules.calmPerMinute >= 0 && rules.calmPerMinute <= 200)) problems.Add("dread.calmPerMinute must be 0 to 200");
            if (!(rules.shakeFraction > 0 && rules.shakeFraction < 1)) problems.Add("dread.shakeFraction must be between 0 and 1");
            if (!(rules.whisperFraction > 0 && rules.whisperFraction < 1)) problems.Add("dread.whisperFraction must be between 0 and 1");
            if (!(rules.dimFraction > 0 && rules.dimFraction < 1)) problems.Add("dread.dimFraction must be between 0 and 1");
            if (!(rules.shakeFraction <= rules.whisperFraction && rules.whisperFraction <= rules.dimFraction))
                problems.Add("dread: shakeFraction must come before whisperFraction and dimFraction");
            if (!(rules.xpPenalty >= 0 && rules.xpPenalty < 1)) problems.Add("dread.xpPenalty must be 0 to just under 1");
        }

        void ValidateBreath(List<string> problems)
        {
            BreathRules rules = breath;
            if (rules == null) { problems.Add("breath is missing"); return; }
            if (!(rules.maxSeconds >= 1 && rules.maxSeconds <= 600)) problems.Add("breath.maxSeconds must be 1 to 600");
            if (!(rules.damagePerSecond >= 0 && rules.damagePerSecond <= 100)) problems.Add("breath.damagePerSecond must be 0 to 100");
            if (!(rules.refillSeconds >= 0.1f && rules.refillSeconds <= 60)) problems.Add("breath.refillSeconds must be 0.1 to 60");
            if (!(rules.swimSpeed > 0 && rules.swimSpeed <= 1)) problems.Add("breath.swimSpeed must be above 0 and at most 1");
        }

        void ValidateCaveIn(List<string> problems)
        {
            CaveInRules rules = caveIn;
            if (rules == null) { problems.Add("caveIn is missing"); return; }
            if (rules.unsupportedNeeded < 1 || rules.unsupportedNeeded > 4) problems.Add("caveIn.unsupportedNeeded must be 1 to 4");
            if (!(rules.chance >= 0 && rules.chance <= 1)) problems.Add("caveIn.chance must be 0 to 1");
            if (!(rules.deepChance >= rules.chance && rules.deepChance <= 1)) problems.Add("caveIn.deepChance must be caveIn.chance to 1");
            if (rules.damage < 0 || rules.damage > maxHealth) problems.Add("caveIn.damage must be 0 to maxHealth");
            if (rules.rubble < 0 || rules.rubble > 4) problems.Add("caveIn.rubble must be 0 to 4");
            if (!(rules.hitDistance > 0 && rules.hitDistance <= 10)) problems.Add("caveIn.hitDistance must be above 0 and at most 10");
            if (string.IsNullOrWhiteSpace(rules.block)) problems.Add("caveIn.block must name a block in digging.json");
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

        /// <summary>มีของเติมตะเกียงอยู่ในกระเป๋าไหม</summary>
        public bool HasOil(Inventory items)
        {
            return items != null && lamp != null && !string.IsNullOrEmpty(lamp.oilItem) && items.Count(lamp.oilItem) > 0;
        }
    }
}
