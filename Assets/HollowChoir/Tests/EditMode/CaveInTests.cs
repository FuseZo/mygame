using System;
using System.Collections.Generic;
using System.Linq;
using HollowChoir.Logging;
using HollowChoir.Survival;
using HollowChoir.World;
using NUnit.Framework;

namespace HollowChoir.Tests
{
    /// <summary>โพรงถล่ม หัวข้อ 4 และ 9 ขั้น D</summary>
    public class CaveInTests
    {
        static readonly (int x, int y) Nobody = (9999, 9999);

        SurvivalHarness.MemorySink _log;

        [SetUp]
        public void SetUp()
        {
            _log = SurvivalHarness.StartLog();
        }

        [TearDown]
        public void TearDown()
        {
            GameLog.Shutdown();
        }

        static CaveIn NewCaveIn(float chance = 1f, long seed = 20261223)
        {
            SurvivalConfig config = SurvivalHarness.Config();
            config.caveIn.chance = chance;
            config.caveIn.deepChance = chance;
            Assert.That(config.Validate(), Is.Empty, string.Join(" | ", config.Validate()));
            return new CaveIn(config.caveIn, seed);
        }

        /// <summary>โพรงที่ทุกช่องรอบข้างโล่งหมด = ไม่มีอะไรค้ำ</summary>
        static bool AlwaysOpen(int x, int y)
        {
            return true;
        }

        /// <summary>โล่งเฉพาะด้านบนกับด้านล่าง ซ้ายขวายังเป็นหิน = มีอะไรค้ำสองด้าน</summary>
        static bool TwoSidesOpen(int x, int y)
        {
            return y != 0;
        }

        [Test]
        public void Empty_Around_Counts_The_Open_Neighbours()
        {
            Assert.That(CaveIn.EmptyAround(0, 0, AlwaysOpen), Is.EqualTo(4));
            Assert.That(CaveIn.EmptyAround(0, 0, TwoSidesOpen), Is.EqualTo(2));
            Assert.That(CaveIn.EmptyAround(0, 0, (x, y) => false), Is.EqualTo(0));
            Assert.That(() => CaveIn.EmptyAround(0, 0, null), Throws.TypeOf<ArgumentNullException>());
        }

        [Test]
        public void A_Supported_Hole_Never_Collapses()
        {
            CaveIn caveIn = NewCaveIn();
            for (int x = 0; x < 20; x++)
            {
                CaveIn.Outcome outcome = caveIn.Check(x, 0, 1, TwoSidesOpen, Nobody);
                Assert.That(outcome.Kind, Is.EqualTo(CaveIn.CaveInKind.None), "เหลือผนังค้ำอยู่ 1 ช่องยังไม่เสี่ยง");
                Assert.That(outcome.Empty, Is.EqualTo(2), "มีหินค้ำสองด้าน");
            }

            Assert.That(caveIn.Cracks, Is.EqualTo(0));
        }

        [Test]
        public void The_First_Unsupported_Dig_Only_Cracks()
        {
            CaveIn caveIn = NewCaveIn();
            CaveIn.Outcome outcome = caveIn.Check(4, 4, 1, AlwaysOpen, Nobody);

            Assert.That(outcome.Kind, Is.EqualTo(CaveIn.CaveInKind.Warning), "ต้องได้เสียงร้าวก่อน ไม่ใช่ถล่มทันที");
            Assert.That(outcome.Rubble.Length, Is.EqualTo(0));
            Assert.That(caveIn.Cracks, Is.EqualTo(1));
            Assert.That(SurvivalHarness.Messages(_log, LogLevel.Warn), Does.Contain("You hear cracking above the new hole"));
        }

        [Test]
        public void Digging_Next_To_A_Crack_Buries_The_Tunnel()
        {
            CaveIn caveIn = NewCaveIn();
            caveIn.Check(4, 4, 1, AlwaysOpen, Nobody);

            CaveIn.Outcome again = caveIn.Check(5, 4, 1, AlwaysOpen, Nobody);
            Assert.That(again.Kind, Is.EqualTo(CaveIn.CaveInKind.Collapse));
            Assert.That(again.IsCollapse, Is.True);
            Assert.That(again.At, Is.EqualTo((4, 4)), "ต้องถล่มที่ช่องที่ได้รอยร้าว ไม่ใช่ช่องที่เพิ่งขุด");
            Assert.That(again.Rubble.Length, Is.EqualTo(2), "rubble = 2 ในกติกา");
            Assert.That(caveIn.Cracks, Is.EqualTo(0), "ถล่มแล้วรอยร้าวหายไปแล้ว");
            Assert.That(SurvivalHarness.Messages(_log, LogLevel.Warn), Does.Contain("The ceiling came down"));
        }

        [Test]
        public void Rubble_Never_Falls_On_The_Player()
        {
            CaveIn caveIn = NewCaveIn();
            caveIn.Check(4, 4, 1, AlwaysOpen, Nobody);
            CaveIn.Outcome outcome = caveIn.Check(5, 4, 1, AlwaysOpen, (4, 4));

            Assert.That(outcome.Kind, Is.EqualTo(CaveIn.CaveInKind.Collapse));
            Assert.That(outcome.Rubble.Any(tile => tile.x == 4 && tile.y == 4), Is.False, "ถ้าผู้เล่นยืนอยู่ตรงนั้นห้ามทับ");
            Assert.That(outcome.Rubble.All(tile => tile.x != 9999), Is.True);
        }

        [Test]
        public void Deeper_Is_Riskier()
        {
            SurvivalConfig shallow = SurvivalHarness.Config();
            shallow.caveIn.chance = 0.2f;
            shallow.caveIn.deepChance = 1f;
            Assert.That(shallow.Validate(), Is.Empty);

            var near = new CaveIn(shallow.caveIn, 7);
            var far = new CaveIn(shallow.caveIn, 7);
            int atSurface = 0, atBottom = 0;
            for (int x = 1; x <= 120; x++)
            {
                if (near.Check(x, 1, 0, AlwaysOpen, Nobody).Kind == CaveIn.CaveInKind.Warning) atSurface++;
                if (far.Check(x, 2, 1, AlwaysOpen, Nobody).Kind == CaveIn.CaveInKind.Warning) atBottom++;
                near.Forget(x, 1);
                far.Forget(x, 2);
            }

            Assert.That(atSurface, Is.EqualTo(24), "chance 0.2 x 120 ช่อง");
            Assert.That(atBottom, Is.EqualTo(120), "ลึกสุด = ร้าวทุกช่องที่ขุดแบบไม่มีค้ำ");
        }

        [Test]
        public void The_Same_Seed_Cracks_The_Same_Tiles()
        {
            var first = new CaveIn(SurvivalHarness.Config().caveIn, 20261223);
            var second = new CaveIn(SurvivalHarness.Config().caveIn, 20261223);
            for (int x = 1; x <= 60; x++)
                Assert.That(second.Check(x, 9, 0.5f, AlwaysOpen, Nobody).Kind, Is.EqualTo(first.Check(x, 9, 0.5f, AlwaysOpen, Nobody).Kind),
                    "host กับอีกเครื่องต้องเห็นโพรงร้าวช่องเดียวกัน");
        }

        [Test]
        public void Cracks_Are_Remembered_But_Not_Forever()
        {
            CaveIn caveIn = NewCaveIn();
            for (int x = 0; x < 400; x += 5) caveIn.Check(x, 0, 1, AlwaysOpen, Nobody);
            Assert.That(caveIn.Cracks, Is.EqualTo(CaveIn.MaxCracks), "ต้องมีการจำกัดไว้ ไม่เก็บทุกช่องที่เคยขุด");

            caveIn.Check(2000, 0, 1, AlwaysOpen, Nobody);
            Assert.That(caveIn.Cracks, Is.EqualTo(CaveIn.MaxCracks), "รอยใหม่แค่เลื่อนหน้าต่าง oldest ออก");

            caveIn.Forget(2000, 0);
            Assert.That(caveIn.Cracks, Is.EqualTo(CaveIn.MaxCracks - 1), "Forget ใช้ลบรอยที่เตือนแล้วออกได้");
        }

        [Test]
        public void A_Close_Roll_Is_Not_A_Crack()
        {
            CaveIn caveIn = NewCaveIn(chance: 0f);
            for (int x = 0; x < 30; x++)
                Assert.That(caveIn.Check(x, 3, 1, AlwaysOpen, Nobody).Kind, Is.EqualTo(CaveIn.CaveInKind.None), "chance 0 = ปิดโพรงถล่ม");
        }

        [Test]
        public void Bad_Cave_In_Rules_Are_Rejected()
        {
            var rules = new SurvivalConfig.CaveInRules { unsupportedNeeded = 0 };
            Assert.That(() => new CaveIn(rules, 1), Throws.TypeOf<ArgumentException>());
            Assert.That(() => new CaveIn(new SurvivalConfig.CaveInRules { block = "" }, 1), Throws.TypeOf<ArgumentException>());
            Assert.That(() => new CaveIn(null, 1), Throws.TypeOf<ArgumentNullException>());

            SurvivalConfig config = SurvivalHarness.Config();
            config.caveIn.unsupportedNeeded = 9;
            config.caveIn.chance = 2;
            config.caveIn.deepChance = 0.1f;
            config.caveIn.damage = 5000;
            config.caveIn.rubble = 9;
            config.caveIn.hitDistance = 0;
            var problems = config.Validate();
            Assert.That(problems, Does.Contain("caveIn.unsupportedNeeded must be 1 to 4"));
            Assert.That(problems, Does.Contain("caveIn.chance must be 0 to 1"));
            Assert.That(problems, Does.Contain("caveIn.deepChance must be caveIn.chance to 1"));
            Assert.That(problems, Does.Contain("caveIn.damage must be 0 to maxHealth"));
            Assert.That(problems, Does.Contain("caveIn.rubble must be 0 to 4"));
            Assert.That(problems, Does.Contain("caveIn.hitDistance must be above 0 and at most 10"));
        }

        // ---------- ของจริงในแผนที่ ----------

        [Test]
        public void Collapsing_Places_Rubble_That_Can_Be_Dug_Out_Again()
        {
            EditedUnderground ground = DiggingTests.Ground();
            var items = new Inventory();
            items.Add("stone", 40);

            (int x, int y) hole = FindRock(ground);
            List<(int x, int y)> changed = ground.Dig(hole.x, hole.y, ground.SurfaceAt(hole.x, hole.y), 3, items);
            Assert.That(changed.Count, Is.GreaterThan(0));
            Assert.That(ground.SurfaceAt(hole.x, hole.y).Walkable, Is.True);

            List<(int x, int y)> rubble = ground.Collapse(new[] { hole, (0, 0), (1, 1) }, "rubble", items);
            Assert.That(rubble.Contains(hole), Is.True);
            Assert.That(rubble.Contains((0, 0)), Is.False, "จุดเกิดและทางขึ้นหมู่บ้านต้องเปิดเสมอ");
            Assert.That(ground.SurfaceAt(hole.x, hole.y).Walkable, Is.False, "หินถล่มต้องปิดทาง");
            Assert.That(ground.SurfaceAt(hole.x, hole.y).Block.id, Is.EqualTo("rubble"));

            DiggingConfig.Dig rule = ground.RuleFor(hole.x, hole.y, ground.SurfaceAt(hole.x, hole.y));
            Assert.That(rule, Is.Not.Null, "หินถล่มต้องขุดออกได้ ไม่งั้นอุโมงค์จะปิดถาวร");
            Assert.That(rule.item, Is.EqualTo("stone"));

            Assert.That(ground.Collapse(new[] { hole }, "no_such_block", items).Count, Is.EqualTo(0), "block ที่ไม่มีในไฟล์ต้องไม่ทำอะไรมั่ว");
        }

        /// <summary>หาช่องหินที่ไม่ใช่จุดกลางแผนที่ เพื่อใช้ขุดทดลอง</summary>
        static (int x, int y) FindRock(EditedUnderground ground)
        {
            for (int radius = 3; radius < 40; radius++)
                for (int y = -radius; y <= radius; y++)
                    for (int x = -radius; x <= radius; x++)
                    {
                        if (x == 0 && y == 0) continue;
                        GroundTile tile = ground.SurfaceAt(x, y);
                        if (tile.Macro.Terrain == TerrainKind.Rock && !tile.Tile.IsObject && ground.RuleFor(x, y, tile) != null) return (x, y);
                    }

            throw new InvalidOperationException("no rock to dig");
        }

        [Test]
        public void ShippedFile_Uses_A_Block_The_World_Knows()
        {
            SurvivalConfig survival = SurvivalHarness.Shipped();
            var digging = SurfaceTests.Read<DiggingConfig>("digging.json");
            Assert.That(digging.blocks.Any(block => block.id == survival.caveIn.block), Is.True,
                "survival.json ตั้ง caveIn.block = '" + survival.caveIn.block + "' แต่ไม่มีใน digging.json");

            DiggingConfig.Block rubble = digging.blocks.First(block => block.id == survival.caveIn.block);
            Assert.That(rubble.buildable, Is.False, "หินถล่มต้องวางได้เฉพาะโพรงที่ถล่ม ไม่ใช่ของที่ผู้เล่นสร้างเอง");
            Assert.That(rubble.solid, Is.True);
            Assert.That(survival.caveIn.damage, Is.LessThanOrEqualTo(survival.maxHealth));
        }
    }
}
