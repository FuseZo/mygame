using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HollowChoir.Logging;
using HollowChoir.Progression;
using HollowChoir.Survival;
using HollowChoir.World;
using NUnit.Framework;
using UnityEngine;

namespace HollowChoir.Tests
{
    /// <summary>ความหิว การกิน และบัฟอิ่มจากอาหาร (หัวข้อ 9 ขั้น B)</summary>
    public class HungerTests
    {
        static readonly ChunkCoord Here = new ChunkCoord(0, 0);

        sealed class MemorySink : ILogSink
        {
            public readonly List<LogEntry> Entries = new List<LogEntry>();

            public void Write(LogEntry entry)
            {
                lock (Entries) Entries.Add(entry);
            }

            public void Dispose()
            {
            }
        }

        MemorySink _log;

        [SetUp]
        public void SetUp()
        {
            GameLog.Shutdown();
            _log = new MemorySink();
            GameLog.Configure(LogSettings.FromFile(new LogSettingsFile(), new List<string>()), _log);
        }

        [TearDown]
        public void TearDown()
        {
            GameLog.Shutdown();
        }

        string Messages(LogLevel level)
        {
            return string.Join(",", _log.Entries.Where(entry => entry.Module == "Survival" && entry.Level == level).Select(entry => entry.Message));
        }

        static SurvivalConfig.Food Food(string item, int hunger, bool fed = false)
        {
            return new SurvivalConfig.Food { item = item, hunger = hunger, fed = fed };
        }

        /// <summary>ค่าที่อ่านง่าย: หิว 2 หน่วยต่อนาที กิน turnip 20 / soup 45 แล้วอิ่ม</summary>
        static SurvivalConfig Rules(float hungerRate = 1, float perMinute = 2)
        {
            var config = new SurvivalConfig
            {
                defaultMode = "normal",
                maxHealth = 100,
                reviveHealth = 40,
                hunger = new SurvivalConfig.HungerRules
                {
                    max = 100,
                    perMinute = perMinute,
                    starveDamagePerSecond = 1,
                    starveBelow = 0.1f,
                    fedMinutes = 5,
                    fedXpBonus = 0.25f,
                    sleepHeal = 25,
                    foods = new[] { Food("turnip", 20), Food("mushroom_soup", 45, true) }
                },
                modes = new[]
                {
                    new SurvivalConfig.Mode { id = "relaxed", name = "relaxed", lethal = false, reviveByFriend = true, hungerRate = 0 },
                    new SurvivalConfig.Mode { id = "normal", name = "normal", lethal = true, reviveByFriend = true, hungerRate = hungerRate }
                }
            };
            Assert.That(config.Validate(), Is.Empty, string.Join(" | ", config.Validate()));
            return config;
        }

        public static Hunger NewHunger(float rate = 1, float perMinute = 2, string mode = "normal")
        {
            SurvivalConfig config = Rules(rate, perMinute);
            var vitals = new Vitals(config);
            Assert.That(vitals.LoadMode(mode), Is.True);
            return new Hunger(config, vitals);
        }

        static Inventory Bag(string item, int count)
        {
            var items = new Inventory();
            items.Add(item, count);
            return items;
        }

        // ---------- เวลา ----------

        [Test]
        public void Hunger_Falls_With_Real_Time()
        {
            Hunger hunger = NewHunger();
            hunger.Advance(0, 60, Here); // หนึ่งนาทีจริง
            Assert.That(hunger.Of(0).Value, Is.EqualTo(98).Within(0.01f), "2 หน่วยต่อนาทีตามไฟล์");
            Assert.That(hunger.Of(0).Fraction, Is.EqualTo(0.98).Within(0.001f));
            Assert.That(hunger.Of(0).Starving, Is.False);
        }

        [Test]
        public void Time_Never_Runs_Backwards()
        {
            Hunger hunger = NewHunger();
            hunger.Advance(0, 30, Here);
            hunger.Advance(0, -10, Here);
            Assert.That(hunger.Of(0).Value, Is.EqualTo(99).Within(0.01f));
        }

        [Test]
        public void Relaxed_Mode_Never_Gets_Hungry()
        {
            Hunger hunger = NewHunger(mode: "relaxed");
            for (int i = 0; i < 60 * 40; i++) hunger.Advance(0, 1, Here);
            Assert.That(hunger.Of(0).Value, Is.EqualTo(100), "hungerRate 0 = ไม่หิวเลย");
        }

        [Test]
        public void The_Calling_Mode_Gets_Hungry_Faster()
        {
            var config = Rules();
            config.modes = new[] { new SurvivalConfig.Mode { id = "normal", name = "normal", lethal = true, hungerRate = 1f }, new SurvivalConfig.Mode { id = "calling", name = "calling", lethal = true, hungerRate = 1.6f } };
            var vitals = new Vitals(config);
            Assert.That(vitals.LoadMode("calling"), Is.True);
            var hunger = new Hunger(config, vitals);

            var slow = new Vitals(Rules());
            var slowHunger = new Hunger(slow.Config, slow);
            for (int i = 0; i < 60; i++) { hunger.Advance(0, 1, Here); slowHunger.Advance(0, 1, Here); }
            Assert.That(hunger.Of(0).Value, Is.EqualTo(96.8).Within(0.05f));
            Assert.That(slowHunger.Of(0).Value, Is.EqualTo(98).Within(0.05f));
        }

        [Test]
        public void Starving_Takes_Health_One_Whole_Point_Per_Tick()
        {
            Hunger hunger = NewHunger(perMinute: 60); // หมดในหนึ่งนาที
            for (int second = 0; second < 100; second++) hunger.Advance(0, 1, Here);

            Assert.That(hunger.Of(0).Starving, Is.True);
            Assert.That(Messages(LogLevel.Warn), Does.Contain("The player is starving"));

            int hurts = _log.Entries.Count(entry => entry.Message == "Hurt");
            Assert.That(hurts, Is.GreaterThan(0).And.LessThanOrEqualTo(20), "คิดเป็นวินาทีเต็ม ไม่ใช่ทุกเฟรม");
            Assert.That(hunger.Vitals.Of(0).Health, Is.EqualTo(100 - hurts), "แต่ละครั้งลดทีละหน่วยเต็ม");
        }

        [Test]
        public void Eating_Stops_The_Starving()
        {
            Hunger hunger = NewHunger(perMinute: 60);
            hunger.Advance(0, 95, Here);
            Assert.That(hunger.Of(0).Starving, Is.True);

            string problem;
            SurvivalConfig.Food ate;
            Assert.That(hunger.TryEat(0, Bag("turnip", 3), Here, out ate, out problem), Is.True, problem);
            Assert.That(hunger.Of(0).Starving, Is.False);

            int health = hunger.Vitals.Of(0).Health;
            hunger.Advance(0, 1, Here);
            Assert.That(hunger.Vitals.Of(0).Health, Is.EqualTo(health), "อิ่มแล้วเลือดไม่ลดต่อ");
        }

        // ---------- การกิน ----------

        [Test]
        public void The_Game_Eats_Whatever_Fills_You_Most()
        {
            Hunger hunger = NewHunger();
            var items = new Inventory();
            items.Add("turnip", 4);
            items.Add("mushroom_soup", 1);
            string problem;
            SurvivalConfig.Food ate;
            hunger.Advance(0, 90, Here); // ให้ท้องว่างก่อน

            Assert.That(hunger.TryEat(0, items, Here, out ate, out problem), Is.True, problem);
            Assert.That(ate.item, Is.EqualTo("mushroom_soup"), "ของที่ทำสุกให้อิ่มกว่าจึงถูกเลือกก่อน");
            Assert.That(items.Count("mushroom_soup"), Is.Zero, "กินแล้วหายไปหนึ่งชิ้น");
            Assert.That(items.Count("turnip"), Is.EqualTo(4), "ของอื่นไม่แตะ");
            Assert.That(hunger.Of(0).Value, Is.EqualTo(100), "อิ่มแล้วค่าไม่เลยเพดาน");
        }

        [Test]
        public void A_Fed_Meal_Temporarily_Raises_Xp()
        {
            Hunger hunger = NewHunger(perMinute: 60);
            string problem;
            SurvivalConfig.Food ate;
            Assert.That(hunger.Of(0).Fed, Is.False);

            hunger.Advance(0, 30, Here); // เหลือ 70 จึงกินได้
            hunger.TryEat(0, Bag("turnip", 2), Here, out ate, out problem);
            Assert.That(ate.fed, Is.False, "ของดิบไม่มีบัฟ");
            Assert.That(hunger.XpBonus(0), Is.EqualTo(1f), "กินพืชเปล่า ๆ ไม่เก่งขึ้น");

            hunger.Advance(0, 60, Here); // เหลือ 40
            hunger.TryEat(0, Bag("mushroom_soup", 2), Here, out ate, out problem);
            Assert.That(hunger.Of(0).Fed, Is.True);
            Assert.That(hunger.XpBonus(0), Is.EqualTo(1.25f).Within(0.001f));

            for (int i = 0; i < 5 * 60 + 1; i++) hunger.Advance(0, 1, Here);
            // หัวข้อ 12.2: พอบัฟอิ่มหมด เกมไม่กลับไป 1 ตรง ๆ เพราะท้องว่างจัดจนอ่อนแรงแล้ว
            Assert.That(hunger.Of(0).Weak, Is.True, "เวลาขนาดนี้ต้องหิวจนอ่อนแรง");
            Assert.That(hunger.XpBonus(0), Is.EqualTo(hunger.Config.hunger.weakXp), "บัฟหมดตาม fedMinutes ในไฟล์ เหลือแค่ผลของความหิว");
            Assert.That(Messages(LogLevel.Info), Does.Contain("The meal wore off"));
        }

        [Test]
        public void The_Fed_Bonus_Goes_Into_The_Xp_The_Player_Gets()
        {
            Skills skills = SkillTests.TinySkills();
            Hunger hunger = NewHunger(perMinute: 60);
            hunger.Advance(0, 60, Here); // เหลือ 40
            string problem;
            SurvivalConfig.Food ate;
            hunger.TryEat(0, Bag("mushroom_soup", 1), Here, out ate, out problem);
            Assert.That(hunger.Of(0).Fed, Is.True);

            Skills.XpResult fed = skills.Of(0).Award("dig:rock", Here, hunger.XpBonus(0));
            Assert.That(fed.Xp, Is.EqualTo(6), "5 xp ของสายหินบวก 25% = 6.25 ปัดเป็น 6");

            Skills.XpResult plain = SkillTests.TinySkills().Of(0).Award("dig:rock", Here);
            Assert.That(plain.Xp, Is.EqualTo(5), "ไม่มีบัฟ = ตามตาราง");
        }

        [Test]
        public void A_Refused_Meal_Says_Why()
        {
            Hunger hunger = NewHunger();
            string problem;
            SurvivalConfig.Food ate;

            Assert.That(hunger.TryEat(0, new Inventory(), Here, out ate, out problem), Is.False);
            Assert.That(problem, Does.Contain("nothing to eat"));

            Assert.That(hunger.TryEat(0, Bag("stone", 9), Here, out ate, out problem), Is.False);
            Assert.That(problem, Does.Contain("nothing to eat"), "หินไม่ใช่ของกิน");

            hunger.Advance(0, 60, Here);
            Assert.That(hunger.TryEat(0, Bag("turnip", 2), Here, out ate, out problem), Is.True, problem);
            Assert.That(hunger.Of(0).Value, Is.EqualTo(100));
            Assert.That(hunger.TryEat(0, Bag("turnip", 2), Here, out ate, out problem), Is.False);
            Assert.That(problem, Does.Contain("you are not hungry"));
            Assert.That(Messages(LogLevel.Info), Is.Not.Empty);
            Assert.That(_log.Entries.Count(entry => entry.Message.StartsWith("Cannot eat: ")), Is.EqualTo(3), "ทุกครั้งที่ปฏิเสธต้องมี log");
            Assert.That(Messages(LogLevel.Info), Does.Contain("Cannot eat: you are not hungry"));
        }

        [Test]
        public void An_Item_That_No_Longer_Fills_Anything_Is_Not_Food()
        {
            SurvivalConfig config = Rules();
            config.hunger.foods = new[] { Food("turnip", 20) };
            var vitals = new Vitals(config);
            var hunger = new Hunger(config, vitals);

            string problem;
            SurvivalConfig.Food ate;
            Assert.That(hunger.TryEat(0, Bag("bread", 3), Here, out ate, out problem), Is.False);
            Assert.That(BagItems(Bag("bread", 3)), Does.Contain("bread"), "ของที่ไม่อยู่ในรายการต้องไม่หาย");
        }

        static List<string> BagItems(Inventory items)
        {
            return items.Items.Select(item => item.Key).ToList();
        }

        // ---------- co-op และเซฟ ----------

        [Test]
        public void Players_Go_Hungry_On_Their_Own()
        {
            Hunger hunger = NewHunger();
            hunger.Advance(0, 120, Here);
            Assert.That(hunger.Of(1).Value, Is.EqualTo(100), "เพื่อนอีกคนไม่หิวตามเรา");
            Assert.That(hunger.Save().Length, Is.EqualTo(2));
        }

        [Test]
        public void Hunger_Survives_The_Save_File()
        {
            Hunger hunger = NewHunger();
            hunger.Advance(0, 300, Here);
            HungerSave[] save = hunger.Save();
            Assert.That(save[0].hunger, Is.EqualTo(90), "เก็บเป็นจำนวนเต็ม ไฟล์เซฟจึงไม่ขยับทุกเฟรม");

            Hunger after = NewHunger();
            after.Restore(0, save[0]);
            Assert.That(after.Of(0).Value, Is.EqualTo(90).Within(0.01f));
        }

        [Test]
        public void Impossible_Saved_Hunger_Is_Rejected()
        {
            Hunger hunger = NewHunger();
            Assert.That(() => hunger.Restore(0, new HungerSave { player = 0, hunger = 140 }), Throws.TypeOf<FormatException>());
            Assert.That(() => hunger.Restore(0, new HungerSave { player = 0, hunger = -1 }), Throws.TypeOf<FormatException>());
            Assert.That(() => hunger.Restore(0, new HungerSave { player = 0, hunger = 50, fedSeconds = -5 }), Throws.TypeOf<FormatException>());
        }

        // ---------- ไฟล์และกติกา ----------

        [Test]
        public void ShippedFile_Lists_Food_The_Game_Can_Actually_Produce()
        {
            SurvivalConfig config = Shipped();
            var obtainable = new HashSet<string>(
                SurfaceTests.Read<FarmingConfig>("farming.json").crops.Select(crop => crop.id)
                    .Concat(SurfaceTests.Read<DiggingConfig>("digging.json").dig.Select(dig => dig.item))
                    .Concat(SurfaceTests.Read<CraftingConfig>("crafting.json").recipes.Select(recipe => recipe.item)),
                StringComparer.Ordinal);

            foreach (SurvivalConfig.Food food in config.hunger.foods)
                Assert.That(obtainable.Contains(food.item), Is.True, "survival.json ลิสของกิน '" + food.item + "' ที่เกมสร้างไม่ได้");

            Assert.That(config.hunger.foods.Count(food => food.fed), Is.GreaterThanOrEqualTo(2), "ต้องมีอาหารปรุงสุกอย่างน้อยสองอย่าง");
            Assert.That(config.hunger.sleepHeal, Is.GreaterThan(0), "การนอนที่ฐานต้องฟื้นเลือด");
        }

        [Test]
        public void ShippedFile_Hunger_Is_Slow_Enough_To_Play_Around()
        {
            SurvivalConfig config = Shipped();
            float minutes = config.hunger.max / config.hunger.perMinute;
            Assert.That(minutes, Is.GreaterThanOrEqualTo(40), "โหมดปกติควรอยู่ได้ราวหนึ่งวันในเกมโดยยังไม่กิน");
            Assert.That(config.Find("relaxed").hungerRate, Is.Zero);
            Assert.That(config.Find("normal").hungerRate, Is.EqualTo(1));
            Assert.That(config.Find("calling").hungerRate, Is.GreaterThan(1));
        }

        static SurvivalConfig Shipped()
        {
            string file = System.IO.Path.Combine(Application.streamingAssetsPath, "Config", "survival.json");
            SurvivalConfig config = JsonUtility.FromJson<SurvivalConfig>(File.ReadAllText(file));
            Assert.That(config.Validate(), Is.Empty);
            return config;
        }

        [Test]
        public void Bad_Hunger_Rules_Are_Rejected()
        {
            SurvivalConfig config = Rules();
            config.hunger.perMinute = -1;
            config.hunger.fedMinutes = 0;
            config.hunger.sleepHeal = 500;
            config.hunger.foods = new[] { Food("", 20), Food("turnip", 0), Food("turnip", 5) };
            config.modes = new[] { new SurvivalConfig.Mode { id = "normal", name = "normal", hungerRate = 9 } };

            var problems = config.Validate();
            Assert.That(problems, Does.Contain("hunger.perMinute must be 0 to 100"));
            Assert.That(problems, Does.Contain("hunger.fedMinutes must be more than 0 and at most 120"));
            Assert.That(problems, Does.Contain("hunger.sleepHeal must be 0 to maxHealth"));
            Assert.That(problems, Does.Contain("hunger.foods: every entry needs an item"));
            Assert.That(problems.Any(problem => problem.Contains("turnip.hunger must be more than 0")), Is.True);
            Assert.That(problems, Does.Contain("hunger.foods: an item may only be listed once"));
            Assert.That(problems, Does.Contain("modes.normal.hungerRate must be 0 to 5"));
        }

        [Test]
        public void A_Missing_Hunger_Section_Is_Reported_Instead_Of_Crashing()
        {
            var config = Rules();
            config.hunger = null;
            Assert.That(config.Validate(), Does.Contain("hunger is missing"));

            var vitals = new Vitals(Rules());
            Assert.That(() => new Hunger(null, vitals), Throws.TypeOf<ArgumentNullException>());
            Assert.That(() => new Hunger(Rules(), null), Throws.TypeOf<ArgumentNullException>());
        }
    }
}
