using System;
using System.Collections.Generic;
using System.Linq;
using HollowChoir.Logging;
using HollowChoir.Survival;
using HollowChoir.World;
using NUnit.Framework;
using UnityEngine;

namespace HollowChoir.Tests
{
    /// <summary>
    /// ของที่ใช้ร่วมกันของเทสต์หัวข้อ 9 ขั้น C+D: config ที่Validate ผ่านและ log ที่อ่านได้
    /// ตัวเลขทุกชุดต่ำกว่าในไฟล์จริงเพื่อให้ทดสอบเร็ว แต่ต้องอยู่ในช่วงที่Validate รับ
    /// </summary>
    internal static class SurvivalHarness
    {
        internal static readonly ChunkCoord Here = new ChunkCoord(0, 0);

        /// <summary>ค่ากลาง: ตะเกียง 12 หน่วย/นาที มืดจัดหลัง 25 วินาที หมดลมใน 20 วินาที โพรงถล่มที่ 3 ช่องโล่ง</summary>
        internal static SurvivalConfig Config()
        {
            var config = new SurvivalConfig
            {
                defaultMode = "normal",
                maxHealth = 100,
                reviveHealth = 40,
                hunger = new SurvivalConfig.HungerRules
                {
                    max = 100,
                    perMinute = 0,
                    starveDamagePerSecond = 2,
                    starveBelow = 0.1f,
                    fedMinutes = 5,
                    fedXpBonus = 0.25f,
                    sleepHeal = 25,
                    foods = new[] { Food("turnip", 20) }
                },
                lamp = new SurvivalConfig.LampRules
                {
                    max = 100,
                    burnPerMinute = 12,
                    oilItem = "lamp_oil",
                    oilFuel = 45,
                    lowFraction = 0.25f,
                    diesAtFraction = 0.02f
                },
                darkness = new SurvivalConfig.DarknessRules
                {
                    lightSafe = 0.5f,
                    graceSeconds = 25,
                    damagePerSecond = 1.2f,
                    deepFactor = 0.25f,
                    blackout = 0.07f
                },
                dread = new SurvivalConfig.DreadRules
                {
                    max = 100,
                    perMinute = 12,
                    calmPerMinute = 30,
                    shakeFraction = 0.45f,
                    whisperFraction = 0.7f,
                    dimFraction = 0.88f,
                    xpPenalty = 0
                },
                breath = new SurvivalConfig.BreathRules
                {
                    maxSeconds = 20,
                    damagePerSecond = 2,
                    refillSeconds = 2,
                    swimSpeed = 0.5f
                },
                caveIn = new SurvivalConfig.CaveInRules
                {
                    unsupportedNeeded = 3,
                    chance = 0.5f,
                    deepChance = 0.5f,
                    damage = 10,
                    rubble = 2,
                    hitDistance = 1.6f,
                    block = "rubble"
                },
                modes = new[]
                {
                    new SurvivalConfig.Mode { id = "relaxed", name = "relaxed", lethal = false, reviveByFriend = true, hungerRate = 0, darkRate = 0 },
                    new SurvivalConfig.Mode { id = "normal", name = "normal", lethal = true, reviveByFriend = true, hungerRate = 1, darkRate = 1 }
                }
            };

            List<string> problems = config.Validate();
            Assert.That(problems, Is.Empty, string.Join(" | ", problems));
            return config;
        }

        internal static SurvivalConfig.Food Food(string item, int hunger, bool fed = false)
        {
            return new SurvivalConfig.Food { item = item, hunger = hunger, fed = fed };
        }

        /// <summary>ทุกระบบในโหมดหนึ่ง ใช้ร่วมกันทั้งขั้น C และ D</summary>
        internal static SurvivalState State(string mode = "normal")
        {
            var config = Config();
            var survival = new SurvivalState(config, 20261223);
            Assert.That(survival.Vitals.LoadMode(mode), Is.True, "no mode " + mode);
            return survival;
        }

        /// <summary>โลกที่มืดสนิทและอยู่ลึกครึ่งทาง เหลือแค่ตะเกียงกับลมหายใจ</summary>
        internal static void SitInTheDark(SurvivalState survival, float seconds, int player = 0, float depth = 0.5f)
        {
            survival.Advance(player, seconds, true, survival.Config.darkness.blackout, depth, false, Here);
        }

        internal static Inventory Bag(string item, int count = 1)
        {
            var items = new Inventory();
            items.Add(item, count);
            return items;
        }

        /// <summary>ไฟล์ที่มากับเกมจริง พร้อมใช้แล้ว ต้องValidate ผ่านเสมอ</summary>
        internal static SurvivalConfig Shipped()
        {
            string path = System.IO.Path.Combine(Application.streamingAssetsPath, "Config", "survival.json");
            SurvivalConfig config = JsonUtility.FromJson<SurvivalConfig>(System.IO.File.ReadAllText(path));
            List<string> problems = config.Validate();
            Assert.That(problems, Is.Empty, string.Join(" | ", problems));
            return config;
        }

        /// <summary>เก็บ log ไว้ในหน่วยความจำ ใช้ตรวจว่าระบบเขียนอะไรออกมาก่อนบ้าง</summary>
        internal sealed class MemorySink : ILogSink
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

        /// <summary>เริ่มเก็บ log ใหม่สำหรับเทสต์หนึ่งรายการ</summary>
        internal static MemorySink StartLog()
        {
            GameLog.Shutdown();
            var sink = new MemorySink();
            GameLog.Configure(LogSettings.FromFile(new LogSettingsFile(), new List<string>()), sink);
            return sink;
        }

        internal static int Count(MemorySink sink, string message)
        {
            return sink.Entries.Count(entry => entry.Message == message);
        }

        /// <summary>log ของระบบ Survival ในระดับที่กำหนด รวมเป็นข้อความเดียว</summary>
        internal static string Messages(MemorySink sink, LogLevel level)
        {
            return Messages(sink.Entries, level);
        }

        internal static string Messages(List<LogEntry> entries, LogLevel level)
        {
            return string.Join(",", entries.Where(entry => entry.Module == "Survival" && entry.Level == level).Select(entry => entry.Message));
        }
    }
}
