using System;
using HollowChoir.Logging;
using HollowChoir.Survival;
using HollowChoir.World;
using NUnit.Framework;

namespace HollowChoir.Tests
{
    /// <summary>การจมน้ำ หัวข้อ 9 ขั้น D</summary>
    public class BreathTests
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

        [Test]
        public void Air_Only_Leaves_When_The_Player_Is_In_Water()
        {
            Breath breath = SurvivalHarness.State().Breath;
            breath.Advance(0, 30, false, SurvivalHarness.Here);
            Assert.That(breath.Of(0).Air, Is.EqualTo(20), "ยืนบนบกไม่ต้องกลั้นหายใจ");
            Assert.That(breath.Of(0).InWater, Is.False);

            breath.Advance(0, 5, true, SurvivalHarness.Here);
            Assert.That(breath.Of(0).Air, Is.EqualTo(15).Within(0.01f));
            Assert.That(breath.Of(0).Drowning, Is.False);
            Assert.That(breath.Of(0).Fraction, Is.EqualTo(0.75).Within(0.01f));
            Assert.That(SurvivalHarness.Messages(_log, LogLevel.Info), Does.Contain("Into the water"));
        }

        [Test]
        public void Coming_Out_Refills_The_Lungs_Over_A_Few_Seconds()
        {
            Breath breath = SurvivalHarness.State().Breath;
            breath.Advance(0, 25, true, SurvivalHarness.Here); // หมดลม
            Assert.That(breath.Of(0).Drowning, Is.True);

            breath.Advance(0, 1, false, SurvivalHarness.Here);
            Assert.That(breath.Of(0).Air, Is.EqualTo(10).Within(0.01f), "refillSeconds 2 = เติมเต็มในสองวินาที");
            Assert.That(breath.Of(0).Drowning, Is.False, "พ้นน้ำแล้วไม่จมน้ำต่อ");

            breath.Advance(0, 1, false, SurvivalHarness.Here);
            Assert.That(breath.Of(0).Air, Is.EqualTo(20), "แต่ไม่เกินเพดาน");
        }

        [Test]
        public void Drowning_Takes_Health_In_Whole_Points()
        {
            SurvivalState survival = SurvivalHarness.State();
            Breath breath = survival.Breath;
            for (int i = 0; i < 30; i++) breath.Advance(0, 1, true, SurvivalHarness.Here);

            Assert.That(breath.Of(0).Drowning, Is.True, "ที่ยี่สิบวินาทีคือหมดลม");
            Assert.That(survival.Vitals.Of(0).Health, Is.InRange(77, 81), "สิบวินาทีที่ 2 หน่วย/วินาที");
            Assert.That(survival.Vitals.Of(0).Down, Is.False);
            Assert.That(breath.Of(0).NeedsRescue, Is.False, "ยังไม่ล้ม ยังไม่ต้องพาขึ้นฝั่ง");
        }

        [Test]
        public void Going_Down_Underwater_Calls_For_Rescue()
        {
            SurvivalState survival = SurvivalHarness.State();
            Breath breath = survival.Breath;
            for (int i = 0; i < 90; i++) breath.Advance(0, 1, true, SurvivalHarness.Here); // 20 ลม + 70 วินาทีจมน้ำ

            Assert.That(survival.Vitals.Of(0).Down, Is.True, "หมดลมแล้วในที่สุดก็ล้ม");
            Assert.That(survival.Vitals.Of(0).LastCause, Is.EqualTo("drowning"));
            Assert.That(breath.Of(0).NeedsRescue, Is.True, "ต้องบอกเกมให้พาน้ำพัดขึ้นฝั่ง");
            Assert.That(SurvivalHarness.Messages(_log, LogLevel.Warn), Does.Contain("Underwater and down"));

            breath.Rescued(0, SurvivalHarness.Here);
            Assert.That(breath.Of(0).NeedsRescue, Is.False);
            Assert.That(breath.Of(0).InWater, Is.False);
            Assert.That(breath.Of(0).Air, Is.EqualTo(20), "ขึ้นฝั่งแล้วลมเต็มทันที");
            Assert.That(SurvivalHarness.Messages(_log, LogLevel.Info), Does.Contain("The water pushed them back to the shore"));
        }

        [Test]
        public void Swimming_Is_Slower_Than_Walking()
        {
            Breath breath = SurvivalHarness.State().Breath;
            Assert.That(breath.SpeedOf(0), Is.EqualTo(1), "บนบกเดินได้ตามปกติ");
            breath.Advance(0, 1, true, SurvivalHarness.Here);
            Assert.That(breath.SpeedOf(0), Is.EqualTo(0.5f), "swimSpeed ในไฟล์");
        }

        [Test]
        public void The_Relaxed_Mode_Sends_You_To_Shore_Instead_Of_Killing_You()
        {
            SurvivalState survival = SurvivalHarness.State("relaxed");
            for (int i = 0; i < 200; i++) survival.Breath.Advance(0, 1, true, SurvivalHarness.Here);

            Assert.That(survival.Vitals.Of(0).Health, Is.EqualTo(1), "โหมดผ่อนคลายเลือดไม่หมด");
            Assert.That(survival.Vitals.Of(0).Down, Is.True);
            Assert.That(survival.NeedsRescue(0), Is.True);
        }

        [Test]
        public void Players_Hold_Their_Own_Breath()
        {
            Breath breath = SurvivalHarness.State().Breath;
            breath.Advance(0, 10, true, SurvivalHarness.Here);
            Assert.That(breath.Of(1).Air, Is.EqualTo(20), "เพื่อนอีกคนไม่หมดลมตามเรา");
        }

        [Test]
        public void Bad_Breath_Rules_Are_Rejected()
        {
            SurvivalConfig config = SurvivalHarness.Config();
            config.breath.maxSeconds = 0;
            config.breath.damagePerSecond = 900;
            config.breath.refillSeconds = 0;
            config.breath.swimSpeed = 0;

            var problems = config.Validate();
            Assert.That(problems, Does.Contain("breath.maxSeconds must be 1 to 600"));
            Assert.That(problems, Does.Contain("breath.damagePerSecond must be 0 to 100"));
            Assert.That(problems, Does.Contain("breath.refillSeconds must be 0.1 to 60"));
            Assert.That(problems, Does.Contain("breath.swimSpeed must be above 0 and at most 1"));

            config = SurvivalHarness.Config();
            config.breath = null;
            Assert.That(config.Validate(), Does.Contain("breath is missing"));
        }

        [Test]
        public void Nulls_Are_Refused_At_The_Door()
        {
            SurvivalConfig config = SurvivalHarness.Config();
            var vitals = new Vitals(config);
            Assert.That(() => new Breath(null, vitals), Throws.TypeOf<ArgumentNullException>());
            Assert.That(() => new Breath(config, null), Throws.TypeOf<ArgumentNullException>());

            var breath = new Breath(config, vitals);
            breath.Advance(0, -5, true, SurvivalHarness.Here);
            Assert.That(breath.Of(0).Air, Is.EqualTo(20), "เวลาติดลบต้องไม่เปลี่ยนอะไร");
        }

        [Test]
        public void ShippedFile_Leaves_Time_To_Swim_Back()
        {
            SurvivalConfig config = SurvivalHarness.Shipped();
            Assert.That(config.breath.maxSeconds, Is.GreaterThanOrEqualTo(10), "ต้องว่ายไปหาฝั่งทันในหนึ่งครั้งที่กลั้นหายใจ");
            Assert.That(config.breath.damagePerSecond, Is.LessThanOrEqualTo(5), "จมน้ำต้องไม่น่ากลัวเท่าศัตรูกินคน (หัวข้อ 4)");
            Assert.That(config.breath.swimSpeed, Is.LessThan(1), "ในน้ำต้องช้ากว่าบนบก");
        }
    }
}
