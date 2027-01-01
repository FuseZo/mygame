using System;
using System.Collections.Generic;
using System.Linq;
using HollowChoir.Game;
using HollowChoir.Logging;
using HollowChoir.Survival;
using HollowChoir.World;
using NUnit.Framework;
using UnityEngine;

namespace HollowChoir.Tests
{
    /// <summary>
    /// หัวข้อ 12 ที่เจ้าของโปรเจกต์เพิ่มเข้ามา (2026-12-26) และของเดิมที่ต้องปรับตาม
    /// 12.2 ความหิวทำให้อ่อนแรง ไม่ฆ่า + 12.3 สร้างแบบโครงเงาแทนการวางบล็อก (สวิตช์ต้องปิดได้)
    /// ตัวเลขทุกตัวยังอยู่ใน config ทั้งสองไฟล์ ไม่ได้ hardcode ในโค้ด
    /// </summary>
    public class StageG0Tests
    {
        static readonly ChunkCoord Here = new ChunkCoord(0, 0);

        SurvivalHarness.MemorySink _log;

        [SetUp]
        public void SetUp()
        {
            GameLog.Shutdown();
            _log = new SurvivalHarness.MemorySink();
            GameLog.Configure(LogSettings.FromFile(new LogSettingsFile(), new List<string>()), _log);
        }

        [TearDown]
        public void TearDown()
        {
            GameLog.Shutdown();
        }

        /// <summary>ทุกระบบจากไฟล์จริง เพราะค่าอ่อนแรงอยู่ใน survival.json ไม่ใช่ config ในเทสต์</summary>
        static SurvivalState State(string mode)
        {
            var survival = new SurvivalState(SurvivalHarness.Shipped(), 20261223);
            Assert.That(survival.Vitals.LoadMode(mode), Is.True, "no mode " + mode);
            return survival;
        }

        /// <summary>เดินเวลาให้ความหิวตกไปต่ำกว่า weakBelow</summary>
        static void MakeHungry(SurvivalState survival, float hungerLeft)
        {
            float perSecond = survival.Config.hunger.perMinute / 60f * survival.Vitals.Mode.hungerRate;
            Assert.That(perSecond, Is.GreaterThan(0f), "โหมดนี้ไม่หิว จึงทดสอบอ่อนแรงไม่ได้");
            survival.Hunger.Advance(0, (survival.Config.hunger.max - hungerLeft) / perSecond, Here);
        }

        // ---------- 12.2 ความหิว ----------

        [Test]
        public void TheShippedFileMakesHungerLightAndOnlyCallingStillDangerous()
        {
            SurvivalConfig config = SurvivalHarness.Shipped();

            Assert.That(config.Find("relaxed").starveDamages, Is.False, "relaxed ต้องไม่ตายเพราะหิว");
            Assert.That(config.Find("normal").starveDamages, Is.False, "หัวข้อ 12.2: ปกติก็แค่ อ่อนแรง");
            Assert.That(config.Find("calling").starveDamages, Is.True, "โหมดเสียงเรียกยังให้ ความหิวกัดเลือดได้");
            Assert.That(config.hunger.weakBelow, Is.GreaterThan(config.hunger.starveBelow), "ต้องอ่อนแรงก่อนจะถึงขั้นเสียเลือด");
            Assert.That(config.hunger.weakSpeed, Is.LessThan(1f).And.GreaterThan(0.1f));
            Assert.That(config.hunger.weakXp, Is.LessThan(1f).And.GreaterThan(0f));
            Assert.That(config.hunger.weakBurn, Is.GreaterThan(1f), "อ่อนแรงแล้วตะเกียงรั่วเร็วขึ้น");
        }

        [Test]
        public void HungerSlowsThePlayerDownBeforeItDoesAnythingElse()
        {
            SurvivalState survival = State("normal");
            Assert.That(survival.WalkSpeed(0), Is.EqualTo(1f), "อิ่มอยู่ต้องเดินเต็มความเร็ว");
            Assert.That(survival.Hunger.Of(0).Weak, Is.False);

            MakeHungry(survival, survival.Config.hunger.max * survival.Config.hunger.weakBelow - 1f);
            SurvivalConfig.HungerRules rules = survival.Config.hunger;

            Assert.That(survival.Hunger.Of(0).Weak, Is.True);
            Assert.That(survival.WalkSpeed(0), Is.EqualTo(rules.weakSpeed));
            Assert.That(survival.XpBonus(0), Is.EqualTo(rules.weakXp), "หิวแล้วเรียนรู้ช้าลง");
            Assert.That(survival.Config.hunger.weakBurn, Is.GreaterThan(survival.Hunger.Of(0).BurnFactor * 0.99f));
            Assert.That(_log.Entries.Any(entry => entry.Message == "Hunger is slowing the player down"), Is.True, "ต้องบอกผู้เล่นว่าเกิดอะไรขึ้น");
        }

        [Test]
        public void StarvingInNormalModeOnlyWeakensAndNeverKills()
        {
            SurvivalState survival = State("normal");
            int before = survival.Vitals.Of(0).Health;

            MakeHungry(survival, 0f);

            Assert.That(survival.Hunger.Of(0).Starving, Is.True, "หิวจนหมดแล้ว");
            Assert.That(survival.Vitals.Of(0).Health, Is.EqualTo(before), "หัวข้อ 12.2: ความหิวไม่ทำให้ตาย");
            Assert.That(_log.Entries.Count(entry => entry.Message == "Hurt"), Is.Zero);
        }

        [Test]
        public void CallingModeStillPaysHealthForAnEmptyStomach()
        {
            SurvivalState survival = State("calling");
            int before = survival.Vitals.Of(0).Health;

            MakeHungry(survival, survival.Config.hunger.max * survival.Config.hunger.starveBelow - 1f);
            survival.Hunger.Advance(0, 20f, Here);

            Assert.That(survival.Vitals.Of(0).Health, Is.LessThan(before), "โหมดเสียงเรียกยังโหดกว่า ตามหัวข้อ 9");
        }

        [Test]
        public void AWeakHandBurnsLampOilFaster()
        {
            float seconds = 60f;
            SurvivalState strong = State("normal");
            SurvivalState weak = State("normal");
            MakeHungry(weak, 10f);

            for (int tick = 0; tick < 6; tick++)
            {
                strong.Advance(0, seconds / 6f, true, strong.Config.darkness.blackout, 0.5f, false, Here);
                weak.Advance(0, seconds / 6f, true, weak.Config.darkness.blackout, 0.5f, false, Here);
            }

            Assert.That(weak.Lamp.Of(0).Fuel, Is.LessThan(strong.Lamp.Of(0).Fuel), "มือสั่นเติมน้ำมันไม่ติด ตะเกียงจึงเผาเร็วกว่า");
        }

        [Test]
        public void TheWeaknessNumbersAreCheckedLikeEveryOtherNumber()
        {
            SurvivalConfig config = SurvivalHarness.Config();
            config.hunger.weakBelow = 0.05f; // ต่ำกว่า starveBelow = ไม่มีช่วงอ่อนแรง
            Assert.That(config.Validate(), Does.Contain("hunger.weakBelow must be above starveBelow, weak comes before starving"));

            config = SurvivalHarness.Config();
            config.hunger.weakSpeed = 0f;
            Assert.That(config.Validate(), Does.Contain("hunger.weakSpeed must be 0.1 to 1"));

            config = SurvivalHarness.Config();
            config.hunger.weakXp = 2f;
            Assert.That(config.Validate(), Does.Contain("hunger.weakXp must be 0 to 1"));

            config = SurvivalHarness.Config();
            config.hunger.weakBurn = 0.5f;
            Assert.That(config.Validate(), Does.Contain("hunger.weakBurn must be 1 to 5"));

            config = SurvivalHarness.Config();
            config.hunger.weakBelow = 1f;
            Assert.That(config.Validate(), Does.Contain("hunger.weakBelow must be 0 to below 1"));
        }

        // ---------- 12.3 การวางบล็อก ----------

        static DiggingConfig Digging(bool freePlacement)
        {
            DiggingConfig config = SurfaceTests.Read<DiggingConfig>("digging.json");
            config.freePlacement = freePlacement;
            // เทสต์นี้พูดเรื่องการวางบล็อกเท่านั้น การทุบผนังเปิดไว้ตามโหมดเดิม (หัวข้อ 13.1 มีเทสต์ของมันเอง)
            config.wallsBreakable = true;
            return config;
        }

        [Test]
        public void TheShippedGameStillAllowsFreePlacementForNow()
        {
            // สวิตช์มีไว้ให้ปิดได้ตั้งแต่วันนี้ แต่ค่าจริงยังเป็น true จนกว่าระบบโครงเงาจะมา (ตกลงไว้ 2026-12-26)
            Assert.That(SurfaceTests.Read<DiggingConfig>("digging.json").freePlacement, Is.True);
        }

        [Test]
        public void FreePlacementOffRefusesBothMapsAndSaysTheSameThing()
        {
            string expected = DiggingConfig.FreePlacementOff;
            EditedUnderground ground = DiggingTests.Ground(Digging(false));
            (int x, int y, GroundTile tile) floor = DiggingTests.Find(ground, t => t.Walkable && !t.Tile.IsObject, (tx, ty) => tx > 3 && ty > 3);

            var bag = new Inventory(InventoryTests.Shipped());
            bag.Add("stone", 40);

            int wall = ground.BlockFor("stone", floor.tile);
            Assert.That(wall, Is.GreaterThanOrEqualTo(0), "ต้องหาก้อนที่วางด้วยหินเจอ");
            Assert.That(ground.TryBuild(floor.x, floor.y, floor.tile, wall, false, bag, out string problem), Is.False);
            Assert.That(problem, Is.EqualTo(expected));
            Assert.That(bag.Count("stone"), Is.EqualTo(40), "วางไม่ได้ต้องไม่หักหิน");

            Farm farm = GroundFarm(Digging(false));
            SurfaceTile grass = farm.Map.At(6, 6);
            Assert.That(farm.Placed.TryPlace(6, 6, grass, false, null, bag, out problem), Is.False);
            Assert.That(problem, Is.EqualTo(expected), "บนดินต้องตอบข้อความเดียวกัน ไม่ใช่ปล่อยให้คลิกแล้วเงียบ");
            Assert.That(farm.Placed.IdAt(6, 6), Is.Null);
        }

        [Test]
        public void FreePlacementOffStillLetsThePlayerDigAndStillDropsRubbleOnThem()
        {
            EditedUnderground ground = DiggingTests.Ground(Digging(false));
            (int x, int y, GroundTile rock) = DiggingTests.Find(ground, t => t.Macro.Terrain == TerrainKind.Rock && !t.Tile.IsObject, (tx, ty) => tx < -3 && ty < -3);
            var bag = new Inventory(InventoryTests.Shipped());

            Assert.That(ground.Dig(x, y, rock, 99, bag), Is.Not.Empty, "การขุดยังอยู่ ตามหัวข้อ 12.3");

            (int cx, int cy, GroundTile hole) = DiggingTests.Find(ground, t => t.Walkable && !t.Tile.IsObject, (tx, ty) => tx > 6 && ty > 6);
            Assert.That(ground.Collapse(new[] { (cx, cy) }, "rubble", bag).Count, Is.EqualTo(1), "หินถล่มต้องยังกลบทางได้แม้ผู้เล่นวางบล็อกเองไม่ได้");
            Assert.That(DiggingTests.TileAt(ground, cx, cy).Block?.id, Is.EqualTo("rubble"));
        }

        [Test]
        public void TheOldWayOfPlacingStillWorksWhileTheSwitchIsOn()
        {
            EditedUnderground ground = DiggingTests.Ground(Digging(true));
            (int x, int y, GroundTile tile) floor = DiggingTests.Find(ground, t => t.Walkable && !t.Tile.IsObject, (tx, ty) => tx > 3 && ty > 3);
            var bag = new Inventory(InventoryTests.Shipped());
            bag.Add("stone", 40);

            Assert.That(ground.TryBuild(floor.x, floor.y, floor.tile, ground.BlockFor("stone", floor.tile), false, bag, out string problem), Is.True, problem);
            Assert.That(DiggingTests.TileAt(ground, floor.x, floor.y).Block?.id, Is.EqualTo("stone_wall"));
        }

        /// <summary>ไร่ที่ใช้ digging.json ที่ส่งเข้ามา ถึงจะทดสอบสวิตช์ได้</summary>
        static Farm GroundFarm(DiggingConfig digging)
        {
            return new Farm(new SurfaceMap(SurfaceTests.Read<SurfaceConfig>("surface.json"), SurfaceTests.Read<TileSetConfig>("surface_tiles.json"), 4242),
                SurfaceTests.Read<FarmingConfig>("farming.json"), SurfaceTests.Read<CraftingConfig>("crafting.json"), digging);
        }
    }
}
