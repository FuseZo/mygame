using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HollowChoir.Logging;
using HollowChoir.World;
using NUnit.Framework;
using UnityEngine;

namespace HollowChoir.Tests
{
    public class CraftingTests
    {
        EditedUnderground _ground;
        Inventory _items;

        [SetUp]
        public void SetUp()
        {
            GameLog.Shutdown();
            GameLog.Configure(LogSettings.FromFile(new LogSettingsFile(), new List<string>()));
            _ground = DiggingTests.Ground();
            _items = new Inventory();
        }

        [TearDown]
        public void TearDown()
        {
            GameLog.Shutdown();
        }

        /// <summary>ชื่อของที่คราฟต์ได้จากไฟล์จริง ใช้ให้ระบบอื่นอ้างถึงของที่ต้องหาได้</summary>
        internal static System.Collections.Generic.HashSet<string> Recipes()
        {
            return new System.Collections.Generic.HashSet<string>(Config().recipes.Select(recipe => recipe.item), StringComparer.Ordinal);
        }

        static CraftingConfig Config()
        {
            return JsonUtility.FromJson<CraftingConfig>(File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "Config", "crafting.json")));
        }

        bool Craft(Crafting crafting, string item, out string problem, bool nearStation = true)
        {
            return crafting.TryCraft(Array.FindIndex(crafting.Config.recipes, recipe => recipe.item == item), station => nearStation && station == "workbench", _items, new ChunkCoord(0, 0), out problem);
        }

        void GiveIngredients(Crafting crafting, string item)
        {
            foreach (CraftingConfig.Ingredient need in crafting.Config.recipes.Single(recipe => recipe.item == item).needs) _items.Add(need.item, need.amount);
        }

        [Test]
        public void EachOre_NeedsTheToolOfTheTierBefore()
        {
            var crafting = new Crafting(Config(), _ground.Config, Crops());
            int TierOf(string id) => _ground.Config.dig.Single(dig => dig.id == id).tier;

            Assert.That(crafting.BestTool(_items).tier, Is.Zero);
            Assert.That(new[] { "rock", "copper" }.Select(TierOf), Is.All.EqualTo(0));
            Assert.That(crafting.WeakestToolFor(TierOf("iron")).id, Is.EqualTo("copper_pickaxe"));
            Assert.That(crafting.WeakestToolFor(TierOf("echo_crystal")).id, Is.EqualTo("iron_pickaxe"));

            // ต้องไม่มีทางลัดได้แร่จากวัตถุที่ขุดง่ายกว่าแร่นั้น
            foreach (string ore in new[] { "copper", "iron", "echo_crystal" })
                Assert.That(_ground.Config.dig.Where(dig => dig.item == ore).Min(dig => dig.tier), Is.EqualTo(TierOf(ore)));
        }

        [Test]
        public void BestTool_IsUsed_WhateverOrderTheyWereMade()
        {
            var crafting = new Crafting(Config(), _ground.Config, Crops());
            _items.Add("iron_pickaxe", 1);
            _items.Add("copper_pickaxe", 1);
            Assert.That(crafting.BestTool(_items).id, Is.EqualTo("iron_pickaxe"));
            Assert.That(crafting.BestTool(_items).speed, Is.GreaterThan(1));
        }

        [Test]
        public void WeakTool_CannotDig_AndNothingChanges()
        {
            (int x, int y, GroundTile iron) = DiggingTests.Find(_ground, tile => tile.Macro.Ore == 1);
            Assert.That(_ground.RuleFor(x, y, iron).tier, Is.EqualTo(1));
            Assert.That(Assert.Throws<InvalidOperationException>(() => _ground.Dig(x, y, iron, 0, _items)).Message, Does.Contain("iron needs a tool of tier 1"));
            Assert.That(_ground.Edits.Version, Is.Zero);
            Assert.That(_items.Items.Count, Is.Zero);

            _ground.Dig(x, y, iron, 1, _items);
            Assert.That(_items.Count("iron"), Is.GreaterThanOrEqualTo(1));
        }

        [Test]
        public void OreNode_KeepsTheTierOfItsOre()
        {
            // หัวข้อ 13.1 + 13.2: ก้อนแร่เป็นวัตถุที่ตั้งบนพื้น และขั้นของวัตถุต้องเท่าขั้นของแร่
            // ทองแดง = tier 0 เหล็ก = tier 1 ผลึกเสียงสะท้อน = tier 2 ตาม digging.json
            // กติกาเทียบเครื่องมือจริงอยู่ใน TierGate_ComparesTheToolTableNotTheOreName
            for (int ore = 0; ore < _ground.World.Config.ores.Length; ore++)
            {
                int expect = ore;
                (int x, int y, GroundTile node) = DiggingTests.Find(_ground, tile => tile.Macro.Ore == ore);
                Assert.That(node.Tile.IsObject, Is.True, "ก้อนแร่ต้องเป็นวัตถุ ไม่ใช่ช่องผนังที่ขุด");
                Assert.That(_ground.RuleFor(x, y, node).tier, Is.EqualTo(expect), "แร่ขั้น " + ore + " ต้องใช้เครื่องมือขั้นนั้น");
            }

            // วัตถุธรรมดาที่ไม่มีแร่ยังใช้เครื่องมือขั้นต่ำสุดได้ เช่นกล่องเสบียง
            (int crateX, int crateY, GroundTile crate) = DiggingTests.Find(_ground, tile => tile.Tile.Id == "supply_crate");
            Assert.That(_ground.RuleFor(crateX, crateY, crate).tier, Is.Zero);
        }

        [Test]
        public void TierGate_ComparesTheToolTableNotTheOreName()
        {
            // กติกาจริงคือ "tier ของสิ่ว >= tier ของวัตถุ" ไม่ใช่ "สิ่วชื่อเดียวกับแร่"
            // ผลที่ตามมาสองข้อนี้ต้องห้ามเพี้ยน เพราะเป็นเงื่อนไขที่ความก้าวหน้าของ V0.1 ยืนอยู่บนนั้น
            var crafting = new Crafting(Config(), _ground.Config, Crops());
            DiggingConfig.Dig Rule(string id) { return _ground.Config.dig.Single(dig => dig.id == id); }

            Assert.That(crafting.DigProblem(Rule("iron"), Bag("copper_pickaxe")), Is.Null,
                "แร่เหล็กต้องทุบได้ด้วยสิ่วที่ได้มาตั้งแต่ต้น มิฉะนั้นความก้าวหน้าจะตัน (สิ่วเหล็กต้องใช้เหล็ก)");
            Assert.That(crafting.DigProblem(Rule("boulder"), Bag("copper_pickaxe")), Is.Null,
                "ก้อนหินบนพื้นคือแหล่งหินของ V0.1 ต้องทุบได้ด้วยสิ่วขั้นแรก");

            string echoWithCopper = crafting.DigProblem(Rule("echo_crystal"), Bag("copper_pickaxe"));
            Assert.That(echoWithCopper, Does.Contain("too soft"), "ผลึกเสียงสะท้อนต้องห้ามทุบด้วยสิ่วทองแดง");
            Assert.That(echoWithCopper, Does.Contain("iron_pickaxe"), "ข้อความต้องบอกชื่อกุญแจที่ขาด ไม่ใช่บอกกว้าง ๆ");
            Assert.That(crafting.DigProblem(Rule("echo_crystal"), Bag("iron_pickaxe")), Is.Null,
                "สิ่วเหล็กคือกุญแจของผลึกเสียงสะท้อนตาม tier ที่อยู่ในไฟล์");
        }

        /// <summary>กระเป๋าที่ถือของชิ้นนั้นอยู่ในมือ (ช่อง 0) เพราะกติกาตัดสินจากของที่ถือ ไม่ใช่ของทั้งกระเป๋า</summary>
        Inventory Bag(string tool)
        {
            var items = new Inventory();
            Assert.That(items.Add(tool, 1), Is.Zero, tool + " ต้องเป็นของใน items.json");
            items.Select(0);
            Assert.That(items.Held, Is.EqualTo(tool));
            return items;
        }

        /// <summary>สูตรใน crafting.json ใช้ผลผลิตจากฟาร์ม จึงต้องส่งกฎฟาร์มไปตรวจด้วย</summary>
        static FarmingConfig Crops()
        {
            return SurfaceTests.Read<FarmingConfig>("farming.json");
        }

        [Test]
        public void Crafting_TakesExactlyWhatTheRecipeSays()
        {
            var crafting = new Crafting(Config(), _ground.Config, Crops());
            GiveIngredients(crafting, "copper_pickaxe");
            _items.Add("copper", 2);

            Assert.That(Craft(crafting, "copper_pickaxe", out string problem), Is.True, problem);
            Assert.That(_items.Items, Is.EquivalentTo(new Dictionary<string, int> { { "copper", 2 }, { "copper_pickaxe", 1 } }));
        }

        [Test]
        public void Crafting_IsRefusedWithAReason_AndTakesNothing()
        {
            var crafting = new Crafting(Config(), _ground.Config, Crops());
            _items.Add("copper", 5);

            string Refused(bool nearStation = true)
            {
                KeyValuePair<string, int>[] before = _items.Items.ToArray();
                Assert.That(Craft(crafting, "copper_pickaxe", out string problem, nearStation), Is.False);
                Assert.That(_items.Items, Is.EqualTo(before));
                return problem;
            }

            Assert.That(Refused(), Is.EqualTo("needs 1 more copper and 4 more stone"));
            GiveIngredients(crafting, "copper_pickaxe");
            Assert.That(Refused(nearStation: false), Is.EqualTo("stand near a workbench"));
            _items.Add("copper_pickaxe", 1);
            Assert.That(Refused(), Is.EqualTo("you already have one"));
        }

        [Test]
        public void InvalidCraftingFile_IsRejectedWithEveryProblemListed()
        {
            CraftingConfig config = Config();
            config.tools[0].tier = 0;
            config.tools[1].speed = 0;
            config.recipes[0].station = "anvil";
            config.recipes[1].needs = new CraftingConfig.Ingredient[0];
            config.recipes[2].amount = 0;

            string error = Assert.Throws<ArgumentException>(() => new Crafting(config, _ground.Config)).Message;
            Assert.That(error, Does.Contain("tools.copper_pickaxe.tier must be 1 to 99"));
            Assert.That(error, Does.Contain("tools.iron_pickaxe.speed must be more than 0"));
            Assert.That(error, Does.Contain("recipes.copper_pickaxe.station: no such block 'anvil'"));
            Assert.That(error, Does.Contain("recipes.iron_pickaxe.needs must list items"));
            Assert.That(error, Does.Contain("recipes.echo_pickaxe.amount must be 1 to 999"));
        }

        [Test]
        public void FilesThatLeaveThePlayerStuck_AreRejected()
        {
            // ที่ขุดทองแดงต้องใช้เหล็ก แต่เหล็กต้องใช้ที่ขุดทองแดง
            CraftingConfig config = Config();
            config.recipes[0].needs[0].item = "iron";
            string error = Assert.Throws<ArgumentException>(() => new Crafting(config, _ground.Config)).Message;
            Assert.That(error, Does.Contain("dig.iron: the player can never get a tool of tier 1"));
            Assert.That(error, Does.Contain("dig.echo_crystal: the player can never get a tool of tier 2"));
            Assert.That(error, Does.Contain("recipes.copper_pickaxe: the player can never get everything it needs"));
            Assert.That(error, Does.Contain("tools.echo_pickaxe: the player can never get it"));

            // โต๊ะงานต้องใช้ของที่ได้หลังมีโต๊ะงานแล้ว
            DiggingConfig digging = _ground.Config;
            digging.blocks.Single(block => block.id == "workbench").item = "iron";
            Assert.That(Assert.Throws<ArgumentException>(() => new Crafting(Config(), digging)).Message, Does.Contain("recipes.copper_pickaxe"));
        }
    }
}
