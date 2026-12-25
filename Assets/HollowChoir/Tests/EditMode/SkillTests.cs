using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HollowChoir.Logging;
using HollowChoir.Progression;
using HollowChoir.World;
using NUnit.Framework;
using UnityEngine;

namespace HollowChoir.Tests
{
    /// <summary>เลเวลทักษะตามหัวข้อ 4 และกฎระบบเกมข้อ 2-4 (ต้องอยู่ในไฟล์ข้อมูล + log ทุกครั้งที่ได้อ xp เลเวลขึ้น และตรวจเงื่อนไขบอส)</summary>
    public class SkillTests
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

        string Logged()
        {
            return string.Join("\n", _log.Entries.Select(LogFormatter.Format));
        }

        /// <summary>ข้อความที่ Skills log ไว้ในระดับนี้ ใช้ยืนยันตามกฎ log ข้อ 3-4</summary>
        string Messages(LogLevel level)
        {
            return string.Join(",", _log.Entries.Where(entry => entry.Module == "Skills" && entry.Level == level).Select(entry => entry.Message));
        }

        static SkillConfig.Path Sub(string id, string name)
        {
            return new SkillConfig.Path { id = id, name = name };
        }

        static SkillConfig.Award Award(string action, string path, int xp)
        {
            return new SkillConfig.Award { action = action, path = path, xp = xp };
        }

        static SkillConfig.Ability Ability(string id, string path, int level, string effect, float value)
        {
            return new SkillConfig.Ability { id = id, path = path, level = level, name = id, effect = effect, value = value, text = id };
        }

        /// <summary>ไฟล์ที่ใช้จริงในเกมอ่านได้และไม่มีปัญหา</summary>
        static SkillConfig Shipped()
        {
            string file = System.IO.Path.Combine(Application.streamingAssetsPath, "Config", "skills.json");
            Assert.That(File.Exists(file), Is.True, file);
            return JsonUtility.FromJson<SkillConfig>(File.ReadAllText(file));
        }

        /// <summary>ย่อที่สุดแต่ครบเงื่อนไขของ Validate ใช้ตรวจกติกาโดยไม่พึ่งตัวเลขในไฟล์จริง</summary>
        public static SkillConfig Tiny()
        {
            var config = new SkillConfig
            {
                maxLevel = 6,
                choiceEvery = 5,
                xpToLevel = new[] { 10, 20, 30, 40, 50 },
                lines = new[]
                {
                    new SkillConfig.Line { id = "digging", name = "ขุดสำรวจ", paths = new[] { Sub("stone", "หิน"), Sub("ore", "แร่") } },
                    new SkillConfig.Line { id = "farming", name = "ฟาร์ม", paths = new[] { Sub("crops", "เพาะปลูก") } }
                },
                awards = new[]
                {
                    Award("dig:rock", "stone", 5),
                    Award("craft", "ore", 30),
                    Award("craft:hoe", "crops", 7)
                },
                abilities = new[]
                {
                    Ability("sharp_pick", "stone", 5, "dig_speed", 0.2f),
                    Ability("careful_dig", "stone", 5, "extra_item_chance", 0.25f),
                    Ability("vein_sense", "ore", 5, "xp_bonus", 0.5f),
                    Ability("long_reach", "ore", 5, "reach_bonus", 1f)
                },
                bosses = new[]
                {
                    new SkillConfig.BossGate { id = "bell_slime", line = "" },
                    new SkillConfig.BossGate { id = "gate_warden", line = "digging", main = 5, secondary = 3 }
                }
            };
            Assert.That(config.Validate(), Is.Empty);
            return config;
        }

        public static Skills TinySkills()
        {
            return new Skills(Tiny());
        }

        // ---------- ตารางเลเวล ----------

        [Test]
        public void Levels_FollowTheTableInTheFile()
        {
            Skills skills = TinySkills();
            Skills.PlayerSkills mine = skills.Of(0);

            Assert.That(mine.Level("stone"), Is.EqualTo(1));
            mine.Award("dig:rock", Here); // 5 xp
            Assert.That(mine.Level("stone"), Is.EqualTo(1));
            mine.Award("dig:rock", Here); // 10 xp = เลเวล 2 พอดี
            Assert.That(mine.Level("stone"), Is.EqualTo(2));
            Assert.That(mine.Xp("stone"), Is.EqualTo(10));

            mine.Award("dig:rock", Here); // 15
            (int have, int need) = mine.Progress("stone");
            Assert.That(have, Is.EqualTo(5), "xp of the current level");
            Assert.That(need, Is.EqualTo(20), "xp needed for the next level");
        }

        [Test]
        public void Levels_StopAtTheMaximumFromTheFile()
        {
            Skills skills = TinySkills();
            Skills.PlayerSkills mine = skills.Of(0);
            for (int i = 0; i < 200; i++) mine.Award("dig:rock", Here);
            Assert.That(mine.Level("stone"), Is.EqualTo(6));
            Assert.That(mine.Progress("stone").need, Is.Zero, "no bar when already max");
            Assert.That(mine.Xp("stone"), Is.GreaterThan(0));
        }

        [Test]
        public void UnknownAction_GivesNoXpAndSaysSoInDebugLog()
        {
            Skills.PlayerSkills mine = TinySkills().Of(0);
            Skills.XpResult result = mine.Award("dig:air", Here);
            Assert.That(result.Known, Is.False);
            Assert.That(mine.Xp("stone"), Is.Zero);
            Assert.That(Messages(LogLevel.Debug), Does.Contain("No xp for this action"));
        }

        [Test]
        public void ASpecificAction_WinsOverTheWholeCategory()
        {
            Skills.PlayerSkills mine = TinySkills().Of(0);
            Assert.That(mine.Award("craft:hoe", Here).Path, Is.EqualTo("crops"), "the exact row is used first");
            Assert.That(mine.Xp("crops"), Is.EqualTo(7));
            Assert.That(mine.Award("craft:hammer", Here).Path, Is.EqualTo("ore"), "unknown item falls back to the category row");
            Assert.That(mine.Xp("ore"), Is.EqualTo(30));
        }

        // ---------- log ตามกฎระบบเกมข้อ 4 ----------

        [Test]
        public void Xp_AndLevelUp_AreLoggedWithPlayerPathAndChunk()
        {
            Skills.PlayerSkills mine = TinySkills().Of(0);
            mine.Award("dig:rock", Here);
            mine.Award("dig:rock", Here);

            Assert.That(Messages(LogLevel.Info), Does.Contain("xp"));
            Assert.That(Messages(LogLevel.Info), Does.Contain("Level up"));
            Assert.That(Logged(), Does.Contain("stone"));
        }

        [Test]
        public void TimeSpent_InEachPath_IsLoggedForTuning()
        {
            Skills.PlayerSkills mine = TinySkills().Of(0);
            for (int i = 0; i < 40; i++) mine.Spend("stone", 1f, Here);
            Assert.That(mine.TimeIn("stone"), Is.EqualTo(40f).Within(0.001f));
            Assert.That(Messages(LogLevel.Info), Does.Contain("Time spent in a skill path"));
        }

        [Test]
        public void TheBossCondition_IsLoggedEveryTimeItIsChecked()
        {
            Skills.PlayerSkills mine = TinySkills().Of(0);
            string problem;
            mine.CanFight("gate_warden", Here, out problem);
            Assert.That(Logged(), Does.Contain("Boss condition").And.Contains("gate_warden"));
            Assert.That(problem, Is.Not.Null);
            Assert.That(problem, Does.Contain("digging level 5"));
        }

        // ---------- การเลือกความสามารถ หัวข้อ 4 ----------

        [Test]
        public void AnAbilityChoice_PendsEveryFiveLevels_AndOffersTwo()
        {
            Skills.PlayerSkills mine = TinySkills().Of(0);
            Assert.That(mine.PendingChoice(out string path, out int level).Length, Is.Zero, "level 1 has nothing to choose");

            for (int i = 0; i < 26; i++) mine.Award("dig:rock", Here); // 130 xp = เลเวล 5 (10+20+30+40 = 100)
            Assert.That(mine.Level("stone"), Is.EqualTo(5));

            SkillConfig.Ability[] choices = mine.PendingChoice(out path, out level);
            Assert.That(choices.Length, Is.EqualTo(2), "every choice must offer exactly 2");
            Assert.That(path, Is.EqualTo("stone"));
            Assert.That(level, Is.EqualTo(5));
            Assert.That(choices.Select(choice => choice.id), Is.EquivalentTo(new[] { "sharp_pick", "careful_dig" }));
        }

        [Test]
        public void ChoosingOneAbility_TakesTheChoiceAwayAndLogsIt()
        {
            Skills.PlayerSkills mine = TinySkills().Of(0);
            for (int i = 0; i < 26; i++) mine.Award("dig:rock", Here);

            string problem;
            Assert.That(mine.TryChoose("sharp_pick", Here, out problem), Is.True, problem);
            Assert.That(mine.PendingChoice(out _, out _).Length, Is.Zero);

            Assert.That(mine.TryChoose("careful_dig", Here, out problem), Is.False, "the other half of the same choice is gone");
            Assert.That(problem, Does.Contain("nothing to choose"), "choosing one ability closes the pair");
            Assert.That(Logged(), Does.Contain("Chosen an ability").And.Contains("sharp_pick"));
        }

        [Test]
        public void Choosing_IsRejectedWhenItIsNotThatAbilitySTurn()
        {
            Skills.PlayerSkills mine = TinySkills().Of(0);
            string problem;
            Assert.That(mine.TryChoose("vein_sense", Here, out problem), Is.False);
            Assert.That(problem, Does.Contain("nothing to choose"));

            for (int i = 0; i < 26; i++) mine.Award("dig:rock", Here);
            Assert.That(mine.TryChoose("vein_sense", Here, out problem), Is.False, "ore is not the path that is asking");
            Assert.That(problem, Does.Contain("stone level 5"), "ore is not the path that is asking");

            Assert.That(mine.TryChoose("no_such_ability", Here, out problem), Is.False);
            Assert.That(problem, Does.Contain("no such ability"));
        }

        [Test]
        public void AnAbility_ChangesTheNumbersTheGameUses()
        {
            Skills.PlayerSkills mine = TinySkills().Of(0);
            Assert.That(mine.DigSpeed(), Is.EqualTo(1f), "no ability = nothing changes");

            string problem;
            for (int i = 0; i < 26; i++) mine.Award("dig:rock", Here);
            mine.TryChoose("sharp_pick", Here, out problem);
            Assert.That(mine.DigSpeed(), Is.EqualTo(1.2f).Within(0.0001f));
            Assert.That(mine.ReachBonus(), Is.Zero, "a digging ability must not reach the mining path");

            for (int i = 0; i < 4; i++) mine.Award("craft:pickaxe", Here); // สายแร่ 120 = เลเวล 5
            Assert.That(mine.Level("ore"), Is.EqualTo(5));
            mine.TryChoose("long_reach", Here, out problem);
            Assert.That(mine.ReachBonus(), Is.EqualTo(1f));
            Assert.That(mine.XpBonus("ore"), Is.EqualTo(1f), "xp_bonus of ore was not chosen");
        }

        [Test]
        public void AnXpBonus_MakesThatPathGrowFasterOnly()
        {
            Skills skills = TinySkills();
            Skills.PlayerSkills mine = skills.Of(0);
            for (int i = 0; i < 20; i++) mine.Award("craft:pickaxe", Here);
            string problem;
            mine.TryChoose("vein_sense", Here, out problem);

            Skills.XpResult result = mine.Award("craft:pickaxe", Here);
            Assert.That(result.Xp, Is.EqualTo(45), "30 xp plus the 50% bonus of this path");
            Assert.That(mine.Award("dig:rock", Here).Xp, Is.EqualTo(5), "other paths are untouched");
        }

        [Test]
        public void ExtraItemChance_IsCountedPerPathAndCapped()
        {
            var config = Tiny();
            config.abilities = new[]
            {
                Ability("first", "stone", 5, "extra_item_chance", 0.6f),
                Ability("second", "stone", 5, "extra_item_chance", 0.6f),
                Ability("other_one", "ore", 5, "extra_item_chance", 0.1f),
                Ability("other_two", "ore", 5, "extra_item_chance", 0.1f)
            };
            Skills.PlayerSkills mine = new Skills(config).Of(0);
            for (int i = 0; i < 26; i++) mine.Award("dig:rock", Here);

            string problem;
            mine.TryChoose("first", Here, out problem);
            Assert.That(mine.ExtraItemChance("stone"), Is.EqualTo(0.6f).Within(0.0001f));
            Assert.That(mine.ExtraItemChance("ore"), Is.Zero, "another path does not add its bonus to digging rock");

            mine.TryChoose("other_one", Here, out problem); // สายแร่เลเวล 5 ต้องได้ xp จาก craft ก่อน
            Assert.That(mine.ExtraItemChance("stone"), Is.EqualTo(0.6f).Within(0.0001f));

            var capped = Tiny();
            capped.abilities = new[]
            {
                Ability("big", "stone", 5, "extra_item_chance", 1.5f),
                Ability("big_two", "stone", 5, "extra_item_chance", 0.9f),
                Ability("reach_a", "ore", 5, "reach_bonus", 2f),
                Ability("reach_b", "ore", 5, "reach_bonus", 2f)
            };
            Skills.PlayerSkills strong = new Skills(capped).Of(0);
            for (int i = 0; i < 26; i++) strong.Award("dig:rock", Here);
            strong.TryChoose("big", Here, out problem);
            Assert.That(strong.ExtraItemChance("stone"), Is.EqualTo(0.9f), "the chance must stay below always getting one");

            for (int i = 0; i < 4; i++) strong.Award("craft:pickaxe", Here);
            strong.TryChoose("reach_a", Here, out problem);
            Assert.That(strong.ReachBonus(), Is.EqualTo(2f), "one ability of two is enough to use it");
        }

        [Test]
        public void BonusRolls_AreTheSameOnEveryMachine()
        {
            // host คำนวณแล้วส่งผลให้ co-op ทั้งสองฝั่งต้องได้ลำดับเดียวกันเมื่อเริ่มจากค่าเดิม
            var first = TinySkills().Of(0); // เครื่องเรา
            var second = TinySkills().Of(0); // เครื่องเพื่อนที่รับค่าต่อจาก host
            var got = new List<bool>();
            for (int i = 0; i < 40; i++) got.Add(first.Rolls(0.4f));
            for (int i = 0; i < 40; i++) Assert.That(second.Rolls(0.4f), Is.EqualTo(got[i]), "roll " + i);
            Assert.That(got.Count(hit => hit), Is.InRange(4, 36), "the rolls must look random, not always the same");
        }

        [Test]
        public void BonusRolls_ContinueFromTheSavedState()
        {
            Skills skills = TinySkills();
            Skills.PlayerSkills mine = skills.Of(0);
            mine.Rolls(0.5f);
            mine.Rolls(0.5f);
            SkillsSave save = skills.Save().First();

            Skills after = TinySkills();
            after.Restore(0, save);
            Assert.That(after.Of(0).Rolls(0.5f), Is.EqualTo(skills.Of(0).Rolls(0.5f)));
        }

        // ---------- co-op และเซฟ ----------

        [Test]
        public void Players_HaveTheirOwnLevels()
        {
            // co-op ทุกคนเป็นทหารคนละคน เสียความทรงจำคนละส่วน จึงเก่งคนละอย่าง
            Skills skills = TinySkills();
            skills.Of(0).Award("dig:rock", Here);
            Assert.That(skills.Of(1).Xp("stone"), Is.Zero);
            Assert.That(skills.Save().Length, Is.EqualTo(2));
        }

        [Test]
        public void ASave_RestoresLevelsAndAbilities()
        {
            Skills skills = TinySkills();
            Skills.PlayerSkills mine = skills.Of(0);
            for (int i = 0; i < 26; i++) mine.Award("dig:rock", Here);
            string problem;
            mine.TryChoose("sharp_pick", Here, out problem);
            mine.Spend("stone", 61f, Here);

            SkillsSave[] save = skills.Save();
            Assert.That(save[0].paths, Does.Contain("stone"));

            Skills after = TinySkills();
            after.Restore(0, save[0]);
            Assert.That(after.Of(0).Level("stone"), Is.EqualTo(5));
            Assert.That(after.Of(0).Chosen, Does.Contain("sharp_pick"));
            Assert.That(after.Of(0).DigSpeed(), Is.EqualTo(1.2f).Within(0.0001f));
            Assert.That(after.Of(0).PendingChoice(out _, out _).Length, Is.Zero, "an ability that was taken is not offered again");
        }

        [Test]
        public void ABrokenSave_IsRejectedInsteadOfHalfApplied()
        {
            Skills skills = TinySkills();
            Assert.That(() => skills.Restore(0, new SkillsSave { player = 0, paths = new[] { "stone" }, xp = new[] { 10, 20 } }),
                Throws.TypeOf<FormatException>());
            Assert.That(() => skills.Restore(0, new SkillsSave { player = 0, paths = new[] { "mining" }, xp = new[] { 10 } }),
                Throws.TypeOf<FormatException>());
            Assert.That(() => skills.Restore(0, new SkillsSave { player = 0, paths = new[] { "stone" }, xp = new[] { -5 } }),
                Throws.TypeOf<FormatException>());
            Assert.That(() => skills.Restore(0, new SkillsSave { player = 0, paths = new[] { "stone" }, xp = new[] { 10 }, abilities = new[] { "fly" } }),
                Throws.TypeOf<FormatException>());
        }

        [Test]
        public void ASavedAbilityAboveItsLevelIsIgnoredWithAWarning()
        {
            // ถ้ามีการแก้ xpToLevel ในไฟล์ให้โตช้าลง เซฟเก่าต้องเล่นได้ต่อโดยไม่ได้อะไรฟรี
            Skills skills = TinySkills();
            skills.Restore(0, new SkillsSave { player = 0, paths = new[] { "stone" }, xp = new[] { 10 }, abilities = new[] { "sharp_pick" } });
            Assert.That(skills.Of(0).Level("stone"), Is.EqualTo(2));
            Assert.That(skills.Of(0).DigSpeed(), Is.EqualTo(1f));
            Assert.That(Logged(), Does.Contain("above its path level"));
        }

        // ---------- เงื่อนไขบอส หัวข้อ 4 ----------

        [Test]
        public void TheOpeningBoss_HasNoCondition()
        {
            Skills.PlayerSkills mine = TinySkills().Of(0);
            string problem;
            Assert.That(mine.CanFight("bell_slime", Here, out problem), Is.True);
            Assert.That(problem, Is.Null);
        }

        [Test]
        public void ABossNeedsTheMainLineAndAnySecondLine_AtTheExactLevels()
        {
            Skills.PlayerSkills mine = TinySkills().Of(0);
            string problem;

            // เลเวล 5 ต้องได้ 100 xp (10+20+30+40) สายละ 19 ช่องจึงหยุดที่เลเวล 4
            for (int i = 0; i < 19; i++) mine.Award("dig:rock", Here); // stone 95 = เลเวล 4
            Assert.That(mine.Level("stone"), Is.EqualTo(4));

            for (int i = 0; i < 5; i++) mine.Award("craft:hoe", Here); // crops 35 = เลเวล 3
            Assert.That(mine.Level("crops"), Is.EqualTo(3));
            Assert.That(mine.HighestInLine("farming"), Is.EqualTo(3));

            Assert.That(mine.CanFight("gate_warden", Here, out problem), Is.False, "the main line is still level 4");
            Assert.That(problem, Does.Contain("มี 4"));

            mine.Award("dig:rock", Here); // stone 100 = เลเวล 5
            Assert.That(mine.Level("stone"), Is.EqualTo(5));
            Assert.That(mine.CanFight("gate_warden", Here, out problem), Is.True, problem);
            Assert.That(mine.HighestOutside("digging"), Is.EqualTo(3));
        }

        [Test]
        public void AnUnknownBoss_SaysSoInsteadOfLettingThePlayerFight()
        {
            Skills.PlayerSkills mine = TinySkills().Of(0);
            string problem;
            Assert.That(mine.CanFight("no_such_boss", Here, out problem), Is.False);
            Assert.That(problem, Does.Contain("no_such_boss"));
            Assert.That(Logged(), Does.Contain("Cannot check the boss condition"));
        }

        // ---------- ไฟล์ที่ shipping ----------

        [Test]
        public void ShippedFile_IsUsable()
        {
            Assert.That(Shipped().Validate(), Is.Empty);
        }

        [Test]
        public void ShippedFile_MatchesTheDesignDocument()
        {
            SkillConfig config = Shipped();
            Assert.That(config.lines.Select(line => line.id), Is.EquivalentTo(new[] { "combat", "digging", "farming", "crafting" }));
            Assert.That(config.AllPaths().Length, Is.EqualTo(12), "หัวข้อ 4 has four lines of three sub-paths");
            Assert.That(config.maxLevel, Is.EqualTo(20));
            Assert.That(config.choiceEvery, Is.EqualTo(5));
            Assert.That(config.xpToLevel.Length, Is.EqualTo(19), "levels 1 to 20 need 19 steps");

            // เงื่อนไขเปิดบอส: บอสเปิดเกมไม่มีเงื่อนไข รากไม้ 5/3 โบสถ์กลวง 10/6 ปากเสียง 15/10
            Assert.That(config.bosses.Select(gate => gate.id), Is.EquivalentTo(new[] { "bell_slime", "gate_warden", "choir_conductor", "the_answer" }));
            Assert.That(config.bosses.First(gate => gate.id == "bell_slime").line, Is.Empty);
            Assert.That(config.bosses.First(gate => gate.id == "gate_warden").main, Is.EqualTo(5));
            Assert.That(config.bosses.First(gate => gate.id == "gate_warden").secondary, Is.EqualTo(3));
            Assert.That(config.bosses.First(gate => gate.id == "choir_conductor").main, Is.EqualTo(10));
            Assert.That(config.bosses.First(gate => gate.id == "choir_conductor").secondary, Is.EqualTo(6));
            Assert.That(config.bosses.First(gate => gate.id == "the_answer").main, Is.EqualTo(15));
            Assert.That(config.bosses.First(gate => gate.id == "the_answer").secondary, Is.EqualTo(10));
        }

        [Test]
        public void ShippedFile_RewardsEveryActionTheGameCanEmit()
        {
            SkillConfig config = Shipped();
            var actions = new HashSet<string>(config.awards.Select(award => award.action), StringComparer.Ordinal);
            foreach (string dig in new[] { "rock", "copper", "iron", "echo_crystal", "tank_wreck", "sunken_bell", "rift_eye" })
                Assert.That(actions.Contains("dig:" + dig), Is.True, "digging " + dig + " must give xp");
            foreach (string job in new[] { "till", "plant", "water", "harvest", "wild" })
                Assert.That(actions.Contains("farm:" + job), Is.True, "farm:" + job);
            foreach (string block in new[] { "stone_wall", "stone_path", "workbench" })
                Assert.That(actions.Contains("build:" + block), Is.True, "build:" + block);
            Assert.That(actions.Contains("craft"), Is.True, "the crafting category needs a fallback row for items added later");
        }

        [Test]
        public void ShippedFile_OffersTwoChoicesAtFiveLevels_ForEveryPathThatHasASystemYet()
        {
            SkillConfig config = Shipped();
            foreach (string path in new[] { "stone", "ore", "salvage", "crops", "smith", "building", "brew" })
                foreach (int level in new[] { 5, 10 })
                {
                    int offered = config.abilities.Count(ability => ability.path == path && ability.level == level);
                    Assert.That(offered, Is.EqualTo(2), path + " level " + level);
                }

            // สายที่ยังไม่มีระบบ (ต่อสู้ สัตว์ พืชกระซิบ ปรุงยา) ปล่อยไว้ว่าง ๆ ได้ แต่ห้ามมีตัวเลือกข้างเดียว
            foreach (string path in new[] { "melee", "ranged", "sound", "animals", "whisper_plants" })
                Assert.That(config.abilities.Count(ability => ability.path == path), Is.Zero, path + " has no system yet");
        }

        // ---------- ไฟล์ใช้ไม่ได้ ----------

        [Test]
        public void AFileThatDoesNotMakeSense_IsRejectedWithReadableProblems()
        {
            SkillConfig config = Tiny();
            config.maxLevel = 20; // ตารางไม่พอ
            config.lines[1].paths = new SkillConfig.Path[0];
            config.awards = new[] { Award("", "stone", 0), Award("dig:rock", "no_such_path", 5) };
            config.abilities = new[] { Ability("only_one", "stone", 4, "flying", 0.2f) };
            config.bosses = new[] { new SkillConfig.BossGate { id = "gate_warden", line = "no_such_line", main = 0, secondary = 99 } };

            var problems = config.Validate();
            Assert.That(problems, Does.Contain("xpToLevel must have 19 values, it has 5"));
            Assert.That(problems, Does.Contain("lines.farming: needs at least one path"));
            Assert.That(problems, Does.Contain("awards: every entry needs an action"));
            Assert.That(problems.Any(problem => problem.Contains("no such path 'no_such_path'")), Is.True, string.Join(" | ", problems));
            Assert.That(problems.Any(problem => problem.Contains("abilities.only_one.level")), Is.True);
            Assert.That(problems.Any(problem => problem.Contains("abilities.only_one.effect")), Is.True);
            Assert.That(problems.Any(problem => problem.Contains("must offer exactly 2")), Is.True);
            Assert.That(problems.Any(problem => problem.Contains("bosses.gate_warden.line")), Is.True);
        }

        [Test]
        public void DuplicatedIds_AreRejected()
        {
            SkillConfig config = Tiny();
            config.lines[1].paths = new[] { Sub("stone", "หินซ้ำ") }; // id ช้ำกันคนละสาย
            Assert.That(config.Validate(), Does.Contain("path ids must be unique across all lines"));

            config = Tiny();
            config.awards = new[] { Award("dig:rock", "stone", 5), Award("dig:rock", "ore", 6) };
            Assert.That(config.Validate(), Does.Contain("awards: an action may only appear once"));

            config = Tiny();
            config.abilities = new[] { Ability("sharp_pick", "stone", 5, "dig_speed", 0.2f), Ability("sharp_pick", "ore", 5, "dig_speed", 0.2f) };
            Assert.That(config.Validate(), Does.Contain("abilities: ids must be unique"));
        }

        [Test]
        public void TheLevelTable_MustNotGetCheaperAsLevelsRise()
        {
            SkillConfig config = Tiny();
            config.xpToLevel = new[] { 50, 40, 30, 20, 10 };
            Assert.That(config.Validate(), Does.Contain("xpToLevel must not go down as levels rise"));
        }

        [Test]
        public void BuildingSkillsWithABadFile_ThrowsInsteadOfGuessing()
        {
            var broken = new SkillConfig { maxLevel = 1, xpToLevel = new int[0] };
            ArgumentException error = Assert.Throws<ArgumentException>(() => new Skills(broken));
            Assert.That(error.Message, Does.Contain("Invalid skill config").And.Contains("maxLevel"));
        }

    }
}
