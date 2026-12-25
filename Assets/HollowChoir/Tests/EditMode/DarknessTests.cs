using System;
using System.Linq;
using HollowChoir.Logging;
using HollowChoir.Survival;
using HollowChoir.World;
using NUnit.Framework;

namespace HollowChoir.Tests
{
    /// <summary>ความมืดทำร้ายร่างกาย และความระแวงจากความลึก หัวข้อ 9 ขั้น D</summary>
    public class DarknessTests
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

        static void Stand(SurvivalState survival, float seconds, float light, float depth = 0.5f, int player = 0)
        {
            survival.Darkness.Advance(player, seconds, light, depth, SurvivalHarness.Here);
        }

        // ---------- ความมืดกับเลือด ----------

        [Test]
        public void Light_Is_Free_Of_Danger()
        {
            SurvivalState survival = SurvivalHarness.State();
            Stand(survival, 300, 1);
            Assert.That(survival.Vitals.Of(0).Health, Is.EqualTo(100));
            Assert.That(survival.Darkness.Of(0).Dread, Is.EqualTo(0), "ที่สว่างไม่สะสมความระแวง");
            Assert.That(survival.Darkness.Of(0).Dark, Is.False);
        }

        [Test]
        public void The_First_Moments_In_The_Dark_Can_Be_Survived()
        {
            SurvivalState survival = SurvivalHarness.State();
            Stand(survival, 20, 0.1f);
            Assert.That(survival.Darkness.Of(0).SecondsInDark, Is.EqualTo(20).Within(0.01f));
            Assert.That(survival.Darkness.Of(0).Damaging, Is.False, "ยังอยู่ใน graceSeconds");
            Assert.That(survival.Vitals.Of(0).Health, Is.EqualTo(100));

            Stand(survival, 10, 0.1f);
            Assert.That(survival.Darkness.Of(0).Damaging, Is.True);
            Assert.That(SurvivalHarness.Messages(_log, LogLevel.Warn), Does.Contain("The dark starts to hurt"));
            Assert.That(SurvivalHarness.Messages(_log, LogLevel.Warn), Does.Contain("The dark closes in"));
        }

        [Test]
        public void Darkness_Damages_In_Whole_Points_Not_Per_Frame()
        {
            var bySeconds = SurvivalHarness.State();
            for (int i = 0; i < 60; i++) Stand(bySeconds, 1, 0.1f);
            Assert.That(bySeconds.Vitals.Of(0).Health, Is.InRange(56, 58), "พ้น 25 วินาทีแรกแล้ว 1.2 หน่วย/วินาที");

            var byFrames = SurvivalHarness.State();
            for (int i = 0; i < 600; i++) Stand(byFrames, 0.1f, 0.1f);
            Assert.That(byFrames.Vitals.Of(0).Health, Is.EqualTo(bySeconds.Vitals.Of(0).Health).Within(1),
                "แบ่งเวลาเล็กลงเป็นสิบเท่า ผลต้องไล่เลี่ยกัน เพราะสะสมเศษไว้แล้วคิดทีละหน่วยเต็ม");
            Assert.That(SurvivalHarness.Count(_log, "Hurt"), Is.LessThan(600), "ต้องไม่เขียน log ทุกครั้งที่เรียก");

            for (int i = 0; i < 60; i++) Stand(bySeconds, 1, 0.1f);
            Assert.That(bySeconds.Vitals.Of(0).Down, Is.True, "มืดจัดนานพอคือล้ม แล้วเกมพากลับฐาน");
            Assert.That(bySeconds.Vitals.Of(0).LastCause, Is.EqualTo("darkness"));
        }

        [Test]
        public void The_Relaxed_Mode_Is_Not_Killed_By_The_Dark()
        {
            SurvivalState survival = SurvivalHarness.State("relaxed");
            Stand(survival, 600, 0.05f, 1);
            Assert.That(survival.Vitals.Of(0).Health, Is.EqualTo(100), "darkRate 0 ในโหมดผ่อนคลาย");
            Assert.That(survival.Darkness.Of(0).Dread, Is.GreaterThan(0), "แต่ยังรู้สึกแย่ได้");
        }

        [Test]
        public void Coming_Out_Of_The_Dark_Stops_The_Damage()
        {
            SurvivalState survival = SurvivalHarness.State();
            Stand(survival, 60, 0.1f);
            int health = survival.Vitals.Of(0).Health;
            Assert.That(health, Is.LessThan(100));

            Stand(survival, 120, 1);
            Assert.That(survival.Vitals.Of(0).Health, Is.EqualTo(health), "ที่สว่างเลือดไม่ลดต่อ");
            Assert.That(survival.Darkness.Of(0).SecondsInDark, Is.EqualTo(0));
            Assert.That(SurvivalHarness.Messages(_log, LogLevel.Info), Does.Contain("Into the light"));
        }

        // ---------- ความระแวง ----------

        [Test]
        public void Deeper_Darkness_Builds_Fear_Faster()
        {
            SurvivalState shallow = SurvivalHarness.State();
            SurvivalState deep = SurvivalHarness.State();
            Stand(shallow, 120, 0.1f, 0);
            Stand(deep, 120, 0.1f, 1);
            Assert.That(deep.Darkness.Of(0).Dread, Is.GreaterThan(shallow.Darkness.Of(0).Dread), "perMinute คูณความลึก");
        }

        [Test]
        public void Light_Calms_Fear_Again()
        {
            SurvivalState survival = SurvivalHarness.State();
            Stand(survival, 300, 0.1f);
            float afraid = survival.Darkness.Of(0).Dread;
            Assert.That(afraid, Is.GreaterThan(0));

            Stand(survival, 60, 1);
            Assert.That(survival.Darkness.Of(0).Dread, Is.EqualTo(afraid - 30).Within(0.01f), "calmPerMinute 30");
        }

        [Test]
        public void Fear_Changes_Perception_Not_Numbers()
        {
            SurvivalState survival = SurvivalHarness.State();
            survival.Config.darkness.damagePerSecond = 0; // โฟกัสที่การรับรู้เท่านั้น
            Darkness darkness = survival.Darkness;
            Assert.That(darkness.Of(0).Shakes, Is.False);

            Stand(survival, 300, 0.1f, 1); // 5 นาทีที่ 12 หน่วย/นาที x (0.5 + 0.5 x ลึก 1) = 60
            Assert.That(darkness.Of(0).Fraction, Is.EqualTo(0.6).Within(0.01f));
            Assert.That(darkness.Of(0).Shakes, Is.True);
            Assert.That(darkness.Of(0).Whispers, Is.False);
            Assert.That(darkness.Of(0).Dim, Is.EqualTo(1), "ยังไม่ถึง dimFraction แสงต้องเท่าเดิม");
            Assert.That(darkness.XpBonus(0), Is.EqualTo(1f), "xpPenalty 0 = ไม่แตะ xp ตามที่ตกลงไว้");

            Stand(survival, 300, 0.1f, 1);
            Assert.That(darkness.Of(0).Whispers, Is.True);
            Assert.That(darkness.Of(0).Dims, Is.True);
            Assert.That(darkness.Of(0).Dim, Is.EqualTo(0.7f).And.LessThan(1), "ระแวงจัดเห็นใกล้ตัวขึ้น");
            Assert.That(darkness.Of(0).Shake, Is.GreaterThan(0).And.LessThanOrEqualTo(1));
        }

        [Test]
        public void Fear_Can_Be_Made_To_Cost_Xp_By_The_File()
        {
            SurvivalState survival = SurvivalHarness.State();
            survival.Config.darkness.damagePerSecond = 0;
            survival.Config.dread.xpPenalty = 0.5f;
            Stand(survival, 150, 0.1f, 1); // 2.5 นาที = ระแวง 30 จาก 100
            Assert.That(survival.Darkness.XpBonus(0), Is.EqualTo(0.85f).Within(0.01f), "หายไปครึ่งหนึ่งของ 30%");
            Assert.That(survival.XpBonus(0), Is.EqualTo(0.85f).Within(0.01f), "คูณรวมกับบัฟท้องอิ่มแล้ว");
        }

        [Test]
        public void Each_Threshold_Is_Only_Reported_Once()
        {
            SurvivalState survival = SurvivalHarness.State();
            survival.Config.darkness.damagePerSecond = 0;
            Stand(survival, 600, 0.1f, 1);
            Assert.That(SurvivalHarness.Count(_log, "The view begins to shake"), Is.EqualTo(1));
            Assert.That(SurvivalHarness.Count(_log, "Whispers start"), Is.EqualTo(1));
            Assert.That(SurvivalHarness.Count(_log, "The lantern feels small"), Is.EqualTo(1));

            survival.Darkness.Advance(0, 600, 1, 0, SurvivalHarness.Here);
            Assert.That(SurvivalHarness.Count(_log, "The view begins to shake"), Is.EqualTo(1), "คลายแล้วไม่ต้องเขียนซ้ำถ้ายังไม่ข้ามเกณฑ์");
        }

        // ---------- เซฟ ----------

        [Test]
        public void Fear_Survives_The_Save_File()
        {
            SurvivalState survival = SurvivalHarness.State();
            Stand(survival, 150, 0.1f, 1);
            DarknessSave[] save = survival.Darkness.Save();
            Assert.That(save[0].dread, Is.EqualTo(30), "2.5 นาทีที่ 12 หน่วย/นาที x 1 = 30");

            SurvivalState after = SurvivalHarness.State();
            after.Darkness.Restore(0, save[0]);
            Assert.That(after.Darkness.Of(0).Dread, Is.EqualTo(30));
            Assert.That(() => after.Darkness.Restore(0, new DarknessSave { player = 0, dread = 140 }), Throws.TypeOf<FormatException>());
            Assert.That(() => after.Darkness.Restore(0, new DarknessSave { player = 0, dread = -1 }), Throws.TypeOf<FormatException>());
        }

        // ---------- กติกาและไฟล์ ----------

        [Test]
        public void Bad_Darkness_And_Dread_Rules_Are_Rejected()
        {
            SurvivalConfig config = SurvivalHarness.Config();
            config.darkness.lightSafe = 0;
            config.darkness.graceSeconds = 6000;
            config.darkness.damagePerSecond = -1;
            config.darkness.deepFactor = 4;
            config.darkness.blackout = 0.9f;
            config.dread.perMinute = 900;
            config.dread.calmPerMinute = -2;
            config.dread.shakeFraction = 0.9f;
            config.dread.xpPenalty = 1;

            var problems = config.Validate();
            Assert.That(problems, Does.Contain("darkness.lightSafe must be above 0 and at most 1"));
            Assert.That(problems, Does.Contain("darkness.graceSeconds must be 0 to 600"));
            Assert.That(problems, Does.Contain("darkness.damagePerSecond must be 0 to 100"));
            Assert.That(problems, Does.Contain("darkness.deepFactor must be 0 to 1"));
            Assert.That(problems, Does.Contain("darkness.blackout must be 0 to darkness.lightSafe"));
            Assert.That(problems, Does.Contain("dread.perMinute must be 0 to 200"));
            Assert.That(problems, Does.Contain("dread.calmPerMinute must be 0 to 200"));
            Assert.That(problems, Does.Contain("dread: shakeFraction must come before whisperFraction and dimFraction"));
            Assert.That(problems, Does.Contain("dread.xpPenalty must be 0 to just under 1"));

            config = SurvivalHarness.Config();
            config.darkness = null;
            config.dread = null;
            Assert.That(config.Validate(), Does.Contain("darkness is missing"));
            Assert.That(config.Validate(), Does.Contain("dread is missing"));
        }

        [Test]
        public void Nulls_Are_Refused_At_The_Door()
        {
            SurvivalConfig config = SurvivalHarness.Config();
            var vitals = new Vitals(config);
            Assert.That(() => new Darkness(null, vitals), Throws.TypeOf<ArgumentNullException>());
            Assert.That(() => new Darkness(config, null), Throws.TypeOf<ArgumentNullException>());

            var darkness = new Darkness(config, vitals);
            darkness.Advance(0, 0, 0.2f, 0, SurvivalHarness.Here);
            darkness.Advance(0, -5, 0.2f, 0, SurvivalHarness.Here);
            Assert.That(darkness.Of(0).SecondsInDark, Is.EqualTo(0), "เวลา 0 หรือลบ ไม่ต้องเดินอะไรเลย");
        }

        [Test]
        public void ShippedFile_Gives_Time_To_Escape_The_Dark()
        {
            SurvivalConfig config = SurvivalHarness.Shipped();
            Assert.That(config.darkness.graceSeconds, Is.GreaterThanOrEqualTo(10), "ต้องยังมีเวลาหาไฟหรือขึ้นบันได");
            Assert.That(config.darkness.damagePerSecond, Is.LessThanOrEqualTo(3), "ความมืดต้องไม่น่ากลัวเท่าศัตรูกินคน (หัวข้อ 4)");
            Assert.That(config.darkness.blackout, Is.LessThan(config.darkness.lightSafe));
            Assert.That(config.dread.xpPenalty, Is.EqualTo(0), "ความระแวงต้องไม่แตะตัวเลขการเล่น ตามที่ตกลงไว้");
            Assert.That(config.dread.shakeFraction, Is.LessThan(config.dread.whisperFraction));
            Assert.That(config.Find("relaxed").darkRate, Is.EqualTo(0));
            Assert.That(config.Find("calling").darkRate, Is.GreaterThan(1));
        }
    }
}
