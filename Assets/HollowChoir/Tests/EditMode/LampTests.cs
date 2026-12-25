using System;
using System.Linq;
using HollowChoir.Logging;
using HollowChoir.Survival;
using HollowChoir.World;
using NUnit.Framework;

namespace HollowChoir.Tests
{
    /// <summary>เชื้อเพลิงตะเกียงและมืดจริง หัวข้อ 9 ขั้น C</summary>
    public class LampTests
    {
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

        static Lamp NewLamp(SurvivalState survival = null)
        {
            return (survival ?? SurvivalHarness.State()).Lamp;
        }

        // ---------- เวลาและการเผา ----------

        [Test]
        public void The_Lamp_Only_Burns_Where_Light_Is_Needed()
        {
            Lamp lamp = NewLamp();
            lamp.Advance(0, 120, false, SurvivalHarness.Here);
            Assert.That(lamp.Of(0).Fuel, Is.EqualTo(100), "กลางวันบนดินตะเกียงไม่เผา");

            lamp.Advance(0, 120, true, SurvivalHarness.Here);
            Assert.That(lamp.Of(0).Fuel, Is.EqualTo(76).Within(0.01f), "สองนาทีที่ 12 หน่วยต่อนาที");
        }

        [Test]
        public void Time_Never_Runs_Backwards()
        {
            Lamp lamp = NewLamp();
            lamp.Advance(0, 60, true, SurvivalHarness.Here);
            lamp.Advance(0, -60, true, SurvivalHarness.Here);
            Assert.That(lamp.Of(0).Fuel, Is.EqualTo(88).Within(0.01f));
        }

        [Test]
        public void The_Lamp_Goes_Out_And_Leaves_No_Light()
        {
            Lamp lamp = NewLamp();
            for (int minute = 0; minute < 9; minute++) lamp.Advance(0, 60, true, SurvivalHarness.Here);

            Assert.That(lamp.Of(0).Lit, Is.False, "เหลือต่ำกว่า lamp.diesAtFraction = ดับเอง");
            Assert.That(lamp.Of(0).Light, Is.EqualTo(0));
            Assert.That(lamp.Of(0).Radius(7), Is.EqualTo(0), "ดับแล้วรัศมี 0 คือมืดจริง");
            Assert.That(SurvivalHarness.Count(_log, "The lamp went out"), Is.EqualTo(1), "ต้องเตือนครั้งเดียว");
        }

        [Test]
        public void Low_Fuel_Is_Warned_And_The_Radius_Shrinks()
        {
            Lamp lamp = NewLamp();
            float full = lamp.Of(0).Radius(7);
            lamp.Advance(0, 300, true, SurvivalHarness.Here); // เหลือ 40

            Assert.That(lamp.Of(0).Low, Is.False, "40% ยังไม่ถือว่าใกล้หมด");
            lamp.Advance(0, 120, true, SurvivalHarness.Here); // เหลือ 24 = ต่ำกว่า 25%

            Assert.That(lamp.Of(0).Low, Is.True);
            Assert.That(SurvivalHarness.Messages(_log, LogLevel.Warn), Does.Contain("The lamp is running low"));
            Assert.That(lamp.Of(0).Radius(7), Is.LessThan(full).And.GreaterThan(0), "แสงริบหรี่ลงแต่ยังไม่ดับ");
            Assert.That(lamp.Of(0).Light, Is.EqualTo(1), "จุดอยู่ยังสว่างที่ตัวผู้เล่น");
        }

        [Test]
        public void Fear_Makes_The_Ring_Of_Light_Smaller()
        {
            SurvivalState survival = SurvivalHarness.State();
            SurvivalHarness.SitInTheDark(survival, 300); // สะสมความระแวง
            Assert.That(survival.Darkness.Of(0).Fraction, Is.GreaterThan(0.3f));

            float calm = survival.Lamp.Of(0).Radius(7, 1);
            float afraid = survival.LanternRadius(0, 7);
            Assert.That(afraid, Is.LessThanOrEqualTo(calm), "ระแวงจัดแล้วแสงต้องแคบลงเท่านั้น ไม่กว้างขึ้น");
        }

        // ---------- การเติม ----------

        [Test]
        public void A_Refilled_Lamp_Needs_Oil_And_Stops_At_The_Top()
        {
            Lamp lamp = NewLamp();
            lamp.Advance(0, 400, true, SurvivalHarness.Here); // เหลือ 20
            Assert.That(lamp.Of(0).Fuel, Is.EqualTo(20).Within(0.01f));

            string problem;
            Assert.That(lamp.TryRefuel(0, new Inventory(), SurvivalHarness.Here, out _, out problem), Is.False);
            Assert.That(problem, Does.Contain("no lamp_oil in your bag"), "ชื่อของต้องตรงกับ lamp.oilItem");

            Inventory items = SurvivalHarness.Bag("lamp_oil", 3);
            Assert.That(lamp.TryRefuel(0, items, SurvivalHarness.Here, out string used, out problem), Is.True, problem);
            Assert.That(used, Is.EqualTo("lamp_oil"));
            Assert.That(items.Count("lamp_oil"), Is.EqualTo(2), "เติมหนึ่งครั้งกินหนึ่งขวด");
            Assert.That(lamp.Of(0).Fuel, Is.EqualTo(65).Within(0.01f), "oilFuel ในไฟล์คือ 45");

            Assert.That(lamp.TryRefuel(0, items, SurvivalHarness.Here, out _, out problem), Is.True, problem);
            Assert.That(lamp.Of(0).Fuel, Is.EqualTo(100), "เติมเกินเพดานไม่ได้");
            Assert.That(lamp.TryRefuel(0, items, SurvivalHarness.Here, out _, out problem), Is.False);
            Assert.That(problem, Does.Contain("the lamp is already full"));
        }

        [Test]
        public void Refuelling_A_Needle_That_Is_Out_Lights_It_Again()
        {
            SurvivalState survival = SurvivalHarness.State();
            Lamp lamp = survival.Lamp;
            for (int minute = 0; minute < 9; minute++)
                survival.Advance(0, 60, true, survival.LightOf(0, 0.07f), 0.5f, false, SurvivalHarness.Here);
            Assert.That(lamp.Of(0).Out, Is.True, "เก้านาทีคือหมดถัง");
            Assert.That(survival.Darkness.Of(0).Damaging, Is.False, "ยังไม่นับเวลาที่อยู่ในความมืด");

            survival.Advance(0, 60, true, survival.LightOf(0, 0.07f), 0.5f, false, SurvivalHarness.Here);
            Assert.That(survival.Darkness.Of(0).Damaging, Is.True, "ดับตะเกียงแล้วมืดจัด จึงเริ่มเสียเลือด");

            int health = survival.Vitals.Of(0).Health;
            lamp.TryRefuel(0, SurvivalHarness.Bag("lamp_oil", 2), SurvivalHarness.Here, out _, out _);
            Assert.That(lamp.Of(0).Lit, Is.True);

            survival.Advance(0, 60, true, survival.LightOf(0, 0.07f), 0.5f, false, SurvivalHarness.Here);
            Assert.That(survival.Vitals.Of(0).Health, Is.EqualTo(health), "มีแสงแล้วเลือดไม่ลดต่อ");
        }

        // ---------- co-op และเซฟ ----------

        [Test]
        public void Players_Burn_Their_Own_Lamps()
        {
            Lamp lamp = NewLamp();
            lamp.Advance(0, 300, true, SurvivalHarness.Here);
            Assert.That(lamp.Of(1).Fuel, Is.EqualTo(100), "ตะเกียงของเพื่อนไม่ลดตามเรา");
            Assert.That(lamp.Save().Length, Is.EqualTo(2));
        }

        [Test]
        public void The_Fuel_Survives_The_Save_File()
        {
            Lamp lamp = NewLamp();
            lamp.Advance(0, 300, true, SurvivalHarness.Here);
            LampSave[] save = lamp.Save();
            Assert.That(save[0].fuel, Is.EqualTo(40), "ปัดเป็นจำนวนเต็ม ไฟล์เซฟจึงไม่ขยับทุกเฟรม");

            Lamp after = NewLamp();
            after.Restore(0, save[0]);
            Assert.That(after.Of(0).Fuel, Is.EqualTo(40));
            Assert.That(() => after.Restore(0, new LampSave { player = 0, fuel = 140 }), Throws.TypeOf<FormatException>());
            Assert.That(() => after.Restore(0, new LampSave { player = 0, fuel = -1 }), Throws.TypeOf<FormatException>());
        }

        // ---------- กติกาและไฟล์ ----------

        [Test]
        public void A_Full_Lamp_Lights_About_Eight_Minutes_Of_Play()
        {
            SurvivalConfig config = SurvivalHarness.Config();
            Lamp lamp = new Lamp(config, new Vitals(config));
            Assert.That(lamp.MinutesFull, Is.EqualTo(8.33).Within(0.01), "100 หน่วยที่ 12 ต่อนาที");

            config.lamp.burnPerMinute = 0;
            Assert.That(double.IsPositiveInfinity(new Lamp(config, new Vitals(config)).MinutesFull), Is.True, "ปิดการเผา = ไม่หมด");
        }

        [Test]
        public void Bad_Lamp_Rules_Are_Rejected()
        {
            SurvivalConfig config = SurvivalHarness.Config();
            config.lamp.oilFuel = 0;
            config.lamp.oilItem = "";
            config.lamp.lowFraction = 2;
            config.lamp.burnPerMinute = 900;

            var problems = config.Validate();
            Assert.That(problems, Does.Contain("lamp.oilFuel must be 1 to lamp.max"));
            Assert.That(problems, Does.Contain("lamp.oilItem must name an item"));
            Assert.That(problems, Does.Contain("lamp.lowFraction must be between 0 and 1"));
            Assert.That(problems, Does.Contain("lamp.burnPerMinute must be 0 to 200"));

            config = SurvivalHarness.Config();
            config.lamp.diesAtFraction = 0.9f;
            Assert.That(config.Validate(), Does.Contain("lamp.diesAtFraction must be 0 to lamp.lowFraction"));

            config = SurvivalHarness.Config();
            config.lamp = null;
            Assert.That(config.Validate(), Does.Contain("lamp is missing"));
        }

        [Test]
        public void Nulls_Are_Refused_At_The_Door()
        {
            SurvivalConfig config = SurvivalHarness.Config();
            var vitals = new Vitals(config);
            Assert.That(() => new Lamp(null, vitals), Throws.TypeOf<ArgumentNullException>());
            Assert.That(() => new Lamp(config, null), Throws.TypeOf<ArgumentNullException>());
            Assert.That(() => new Lamp(SurvivalHarness.State("normal").Config, new Vitals(Broken())), Throws.TypeOf<ArgumentException>());
        }

        static SurvivalConfig Broken()
        {
            var config = SurvivalHarness.Config();
            config.lamp.oilFuel = 0;
            return config;
        }

        [Test]
        public void ShippedFile_Oil_Is_Something_The_Game_Can_Craft()
        {
            SurvivalConfig config = SurvivalHarness.Shipped();
            var craftable = CraftingTests.Recipes();
            Assert.That(craftable.Contains(config.lamp.oilItem), Is.True,
                "survival.json ให้ตะเกียงเติมด้วย '" + config.lamp.oilItem + "' แต่ไม่มีสูตรคราฟต์ของชื่อนี้");

            double minutes = config.lamp.max / (double)config.lamp.burnPerMinute;
            Assert.That(minutes, Is.GreaterThanOrEqualTo(5), "ตะเกียงหนึ่งถังต้องอยู่ได้อย่างน้อยห้านาทีจริง");
            Assert.That(config.lamp.oilFuel, Is.LessThan(config.lamp.max), "หนึ่งขวดต้องเติมได้ไม่ถึงเต็มถัง เพื่อให้อีกขวดมีความหมาย");
            Assert.That(config.Find("relaxed").darkRate, Is.EqualTo(0), "โหมดผ่อนคลายความมืดต้องไม่ทำร้าย");
        }
    }
}
