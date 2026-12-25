using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HollowChoir.Logging;
using HollowChoir.Survival;
using HollowChoir.World;
using NUnit.Framework;
using UnityEngine;

namespace HollowChoir.Tests
{
    /// <summary>เลือด ความตาย และโหมดความยากที่เลือกตอนสร้างโลก (หัวข้อ 7.4 และระบบเอาตัวรอด)</summary>
    public class SurvivalTests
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

        /// <summary>ค่าเริ่มต้นของส่วนความหิวที่เทสต์เดิมต้องการ เทสต์ความหิวมีไฟล์ของมันเองใน HungerTests</summary>
        public static SurvivalConfig.HungerRules Foods()
        {
            return new SurvivalConfig.HungerRules
            {
                max = 100,
                perMinute = 0,
                foods = new[] { new SurvivalConfig.Food { item = "turnip", hunger = 20 }, new SurvivalConfig.Food { item = "mushroom_soup", hunger = 45, fed = true } }
            };
        }

        static SurvivalConfig.Mode Mode(string id, bool lethal, bool revive, int lose)
        {
            return new SurvivalConfig.Mode { id = id, name = id, text = id, lethal = lethal, reviveByFriend = revive, loseItemsOnDeath = lose };
        }

        /// <summary>ทุกระบบเอาตัวรอดของโลกทดสอบ ใช้ Tiny config ที่Validate ผ่านอยู่แล้ว</summary>
        public static HollowChoir.Survival.SurvivalState State(string mode = null, long seed = 20261223)
        {
            var survival = new HollowChoir.Survival.SurvivalState(Tiny(), seed);
            if (mode != null) Assert.That(survival.Vitals.LoadMode(mode), Is.True, "no mode " + mode);
            return survival;
        }

        public static SurvivalConfig Tiny()
        {
            var config = new SurvivalConfig
            {
                defaultMode = "normal",
                maxHealth = 100,
                reviveHealth = 40,
                lowHealthFraction = 0.3f,
                modes = new[] { Mode("relaxed", false, true, 0), Mode("normal", true, true, 0), Mode("calling", true, true, 1) },
                hunger = Foods()
            };
            Assert.That(config.Validate(), Is.Empty);
            return config;
        }

        public static Vitals VitalsIn(string modeId)
        {
            var vitals = new Vitals(Tiny());
            Assert.That(vitals.LoadMode(modeId), Is.True);
            return vitals;
        }

        // ---------- เลือด ----------

        [Test]
        public void Everyone_StartsAtFullHealth()
        {
            Vitals vitals = VitalsIn("normal");
            Assert.That(vitals.Of(0).Health, Is.EqualTo(100));
            Assert.That(vitals.Of(0).Down, Is.False);
            Assert.That(vitals.Of(0).IsLow, Is.False);
        }

        [Test]
        public void Damage_TakesHealthAndIsLogged()
        {
            Vitals.PlayerVitals mine = VitalsIn("normal").Of(0);
            mine.Hurt(30, "test key", Here);
            Assert.That(mine.Health, Is.EqualTo(70));
            Assert.That(Messages(LogLevel.Info), Does.Contain("Hurt"));
            Assert.That(_log.Entries.Last().Chunk, Is.EqualTo(Here), "กฎ log ข้อ 4 ต้องมีพิกัด chunk");
        }

        [Test]
        public void Health_IsLowOnlyNearDeath()
        {
            Vitals.PlayerVitals mine = VitalsIn("normal").Of(0);
            mine.Hurt(69, "dark", Here);
            Assert.That(mine.IsLow, Is.False, "31 ของ 100 ยังมากกว่าเกณฑ์ 30%");
            mine.Hurt(1, "dark", Here);
            Assert.That(mine.IsLow, Is.True);
        }

        [Test]
        public void Healing_StopsAtTheMaximumAndDoesNotWakeTheDowned()
        {
            Vitals.PlayerVitals mine = VitalsIn("normal").Of(0);
            mine.Hurt(40, "water", Here);
            mine.Heal(20, "food", Here);
            Assert.That(mine.Health, Is.EqualTo(80));
            mine.Heal(500, "food", Here);
            Assert.That(mine.Health, Is.EqualTo(100));

            mine.Hurt(100, "water", Here);
            mine.Heal(30, "food", Here);
            Assert.That(mine.Health, Is.Zero, "คนที่ล้มแล้วกินเองไม่ได้ ต้องให้เพื่อนปลุกหรือกลับฐาน");
        }

        [Test]
        public void NegativeDamage_IsAnErrorNotAHeal()
        {
            Vitals.PlayerVitals mine = VitalsIn("normal").Of(0);
            Assert.That(() => mine.Hurt(-5, "bug", Here), Throws.TypeOf<ArgumentOutOfRangeException>());
        }

        [Test]
        public void ADownedPlayer_TakesNoFurtherDamage()
        {
            Vitals.PlayerVitals mine = VitalsIn("normal").Of(0);
            mine.Hurt(100, "dark", Here);
            int downs = mine.Downs;
            Vitals.Harm again = mine.Hurt(40, "dark", Here);
            Assert.That(mine.Downs, Is.EqualTo(downs));
            Assert.That(again.Health, Is.Zero);
        }

        // ---------- โหมดความยาก ----------

        [Test]
        public void NormalMode_KillsAndSendsThePlayerToTheBase()
        {
            Vitals vitals = VitalsIn("normal");
            Vitals.Harm harm = vitals.Of(0).Hurt(100, "deep dark", Here);
            Assert.That(harm.Died, Is.True);
            Assert.That(harm.Downed, Is.True);
            Assert.That(vitals.Of(0).Downs, Is.EqualTo(1), "เกมใช้ตัวเลขนี้พาผู้เล่นกลับฐาน");
            Assert.That(Messages(LogLevel.Info), Does.Contain("Player died"));
        }

        [Test]
        public void RelaxedMode_ExhaustsInsteadOfKilling()
        {
            Vitals vitals = VitalsIn("relaxed");
            Vitals.Harm harm = vitals.Of(0).Hurt(1000, "deep dark", Here);
            Assert.That(harm.Died, Is.False, "โหมดผ่อนคลายต้องไม่ฆ่า");
            Assert.That(harm.Downed, Is.True);
            Assert.That(vitals.Of(0).Health, Is.EqualTo(1));
            Assert.That(Messages(LogLevel.Info), Does.Contain("exhausted"));
        }

        [Test]
        public void CallingMode_TakesOneItemBackWhenThePlayerDies()
        {
            var items = new Inventory();
            items.Add("stone", 22);
            items.Add("copper", 7);
            items.Add("echo_crystal", 3);
            Vitals vitals = VitalsIn("calling");
            vitals.Of(0).Hurt(100, "the choir", Here);
            string[] lost = vitals.Of(0).TakeItemsFromDeath(items, Here);

            Assert.That(lost.Length, Is.EqualTo(1));
            Assert.That(lost[0], Is.EqualTo("stone"), "ของชื่อท้ายตาราง alphabet ถูกเลือกเสมอเพื่อให้ทุกเครื่องเสียของเดียวกัน");
            Assert.That(items.Count("stone"), Is.Zero);
            Assert.That(items.Count("copper"), Is.EqualTo(7), "เสียอย่างเดียวตามโหมด");
            Assert.That(Messages(LogLevel.Info), Does.Contain("The whisper took something back"));
        }

        [Test]
        public void TheItemLost_IsTheSameOnEveryMachine()
        {
            // host เป็นผู้คำนวณ (หัวข้อ 7.4) เครื่องเพื่อนต้องเสียชิ้นเดียวกันจากสถานะเดียวกัน
            Inventory first = Stack();
            Inventory second = Stack();
            Vitals a = VitalsIn("calling");
            Vitals b = VitalsIn("calling");
            a.Of(0).Hurt(100, "the choir", Here);
            b.Of(2).Hurt(100, "the choir", Here);
            Assert.That(a.Of(0).TakeItemsFromDeath(first, Here), Is.EquivalentTo(b.Of(2).TakeItemsFromDeath(second, Here)));
        }

        static Inventory Stack()
        {
            var items = new Inventory();
            items.Add("scrap", 4);
            items.Add("mushroom", 2);
            items.Add("iron", 9);
            return items;
        }

        [Test]
        public void Modes_ComeFromTheFile_AndAnUnknownNameIsRefused()
        {
            Vitals vitals = VitalsIn("normal");
            string problem;
            Assert.That(vitals.UseMode("no_such_mode", out problem), Is.False);
            Assert.That(problem, Does.Contain("no_such_mode"));
            Assert.That(vitals.Mode.id, Is.EqualTo("normal"), "ของเดิมยังใช้อยู่");
            Assert.That(Messages(LogLevel.Warn), Does.Contain("Unknown difficulty mode"));
        }

        [Test]
        public void ASaveThatNamesAModeWhichWasDeleted_KeepsPlayingWithAWarn()
        {
            // พี่ลบโหมดออกจากไฟล์ทีหลัง ผู้เล่นที่เซฟไว้แล้วต้องยังกลับเข้าเกมได้
            Vitals vitals = VitalsIn("normal");
            Assert.That(vitals.LoadMode("no_such_mode"), Is.False);
            Assert.That(vitals.Mode.id, Is.EqualTo("normal"));
            Assert.That(Messages(LogLevel.Warn), Does.Contain("no longer exists"));

            Assert.That(VitalsIn("calling").LoadMode(null), Is.True, "เซฟเก่าไม่มีโหมด ใช้ defaultMode");
        }

        [Test]
        public void Reviving_WakesThePlayerWithPartialHealth()
        {
            Vitals vitals = VitalsIn("normal");
            vitals.Of(0).Hurt(100, "dark", Here);
            string problem;
            Assert.That(vitals.TryRevive(0, Here, out problem), Is.True, problem);
            Assert.That(vitals.Of(0).Health, Is.EqualTo(40));
            Assert.That(vitals.Of(0).Down, Is.False);
            Assert.That(Messages(LogLevel.Info), Does.Contain("Revived"));

            Assert.That(vitals.TryRevive(0, Here, out problem), Is.False);
            Assert.That(problem, Does.Contain("not down"));
        }

        [Test]
        public void AModeWithoutReviving_SaysSoInsteadOfSilentlyFailing()
        {
            var config = Tiny();
            config.modes = new[] { Mode("lonely", true, false, 0) };
            config.defaultMode = "lonely";
            Vitals vitals = new Vitals(config);
            vitals.Of(0).Hurt(100, "dark", Here);
            string problem;
            Assert.That(vitals.TryRevive(0, Here, out problem), Is.False);
            Assert.That(problem, Does.Contain("nobody can be revived"));
        }

        [Test]
        public void ReachingTheBase_FillsHealthAndStandsThePlayerUp()
        {
            Vitals vitals = VitalsIn("calling");
            vitals.Of(0).Hurt(100, "dark", Here);
            vitals.Of(0).Recover(Here, "at home");
            Assert.That(vitals.Of(0).Health, Is.EqualTo(100));
            Assert.That(vitals.Of(0).Down, Is.False);
        }

        // ---------- เซฟ ----------

        [Test]
        public void Health_SurvivesTheSaveFile()
        {
            Vitals vitals = VitalsIn("normal");
            vitals.Of(0).Hurt(80, "dark", Here);
            VitalsSave[] save = vitals.Save();
            Assert.That(save.Length, Is.EqualTo(1));

            Vitals after = VitalsIn("normal");
            after.Restore(0, save[0]);
            Assert.That(after.Of(0).Health, Is.EqualTo(20));
            Assert.That(after.Of(0).IsLow, Is.True);
        }

        [Test]
        public void ADownedPlayer_StaysDownedAfterLoading()
        {
            Vitals vitals = VitalsIn("normal");
            vitals.Of(0).Hurt(100, "dark", Here);
            Vitals after = VitalsIn("normal");
            after.Restore(0, vitals.Save()[0]);
            Assert.That(after.Of(0).Down, Is.True);
            Assert.That(after.Of(0).Health, Is.Zero);
        }

        [Test]
        public void ImpossibleSavedHealth_IsRejected()
        {
            Vitals vitals = VitalsIn("normal");
            Assert.That(() => vitals.Restore(0, new VitalsSave { player = 0, health = 140 }), Throws.TypeOf<FormatException>());
            Assert.That(() => vitals.Restore(0, new VitalsSave { player = 0, health = -1 }), Throws.TypeOf<FormatException>());
        }

        [Test]
        public void Players_HaveTheirOwnHealth()
        {
            Vitals vitals = VitalsIn("normal");
            vitals.Of(0).Hurt(50, "dark", Here);
            Assert.That(vitals.Of(1).Health, Is.EqualTo(100), "co-op ทุกคนล้มเอง คนละคนกัน");
            Assert.That(vitals.Save().Length, Is.EqualTo(2));
        }

        // ---------- ไฟล์ที่ shipping ----------

        [Test]
        public void ShippedFile_IsUsable()
        {
            Assert.That(Shipped().Validate(), Is.Empty);
        }

        [Test]
        public void ShippedFile_HasTheThreeModesWeAgreed()
        {
            SurvivalConfig config = Shipped();
            Assert.That(config.modes.Select(mode => mode.id), Is.EquivalentTo(new[] { "relaxed", "normal", "calling" }));
            Assert.That(config.defaultMode, Is.EqualTo("normal"));
            Assert.That(config.maxHealth, Is.EqualTo(100));
            Assert.That(config.Find("relaxed").lethal, Is.False);
            Assert.That(config.Find("normal").loseItemsOnDeath, Is.Zero);
            Assert.That(config.Find("calling").loseItemsOnDeath, Is.EqualTo(1));
            Assert.That(config.Find("relaxed").hungerRate, Is.Zero, "โหมดผ่อนคลายต้องไม่หิว");
            Assert.That(config.hunger.foods.Select(food => food.item), Is.SupersetOf(new[] { "turnip", "mushroom_soup", "roast_veg" }));
            foreach (SurvivalConfig.Mode mode in config.modes) Assert.That(mode.name, Is.Not.Empty, mode.id + " needs a Thai name for the UI");
        }

        static SurvivalConfig Shipped()
        {
            string file = System.IO.Path.Combine(Application.streamingAssetsPath, "Config", "survival.json");
            Assert.That(File.Exists(file), Is.True, file);
            SurvivalConfig config = JsonUtility.FromJson<SurvivalConfig>(File.ReadAllText(file));
            Assert.That(config, Is.Not.Null);
            return config;
        }

        [Test]
        public void AFileThatDoesNotMakeSense_IsRejectedWithReadableProblems()
        {
            var config = Tiny();
            config.maxHealth = 0;
            config.reviveHealth = 500;
            config.lowHealthFraction = 3;
            config.modes = new[] { Mode("normal", true, true, -1), Mode("normal", true, true, 0) };
            config.defaultMode = "hardcore";

            var problems = config.Validate();
            Assert.That(problems, Does.Contain("maxHealth must be 1 to 10000"));
            Assert.That(problems, Does.Contain("reviveHealth must be 1 to maxHealth"));
            Assert.That(problems, Does.Contain("lowHealthFraction must be between 0 and 1"));
            Assert.That(problems.Any(problem => problem.Contains("loseItemsOnDeath must be 0 or more")), Is.True);
            Assert.That(problems, Does.Contain("modes: ids must be unique"));
            Assert.That(problems.Any(problem => problem.Contains("defaultMode: no such mode 'hardcore'")), Is.True);
        }

        [Test]
        public void BuildingVitalsWithABadFile_ThrowsInsteadOfGuessing()
        {
            var broken = new SurvivalConfig { modes = new SurvivalConfig.Mode[0] };
            ArgumentException error = Assert.Throws<ArgumentException>(() => new Vitals(broken));
            Assert.That(error.Message, Does.Contain("Invalid survival config"));
        }
    }
}
