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
    /// <summary>หัวข้อ 10 ขั้น E: แถบของ ช่อง การซ้อน ของที่ถือ และการตรวจ items.json</summary>
    public class InventoryTests
    {
        [SetUp]
        public void SetUp()
        {
            GameLog.Shutdown();
            GameLog.Configure(LogSettings.FromFile(new LogSettingsFile(), new List<string>()));
        }

        [TearDown]
        public void TearDown()
        {
            GameLog.Shutdown();
        }

        /// <summary>ทะเบียนของจากไฟล์จริง พร้อมชนิดที่ derive จาก config ของทุกระบบ</summary>
        internal static ItemRules Shipped()
        {
            return new ItemRules(SurfaceTests.Read<ItemConfig>("items.json"))
                .Classified(ShippedDigging(), SurfaceTests.Read<CraftingConfig>("crafting.json"), SurfaceTests.Read<FarmingConfig>("farming.json"), SurfaceTests.Read<SurvivalConfig>("survival.json"));
        }

        static SurvivalConfig ShippedSurvival()
        {
            return SurfaceTests.Read<SurvivalConfig>("survival.json");
        }

        static DiggingConfig ShippedDigging()
        {
            return SurfaceTests.Read<DiggingConfig>("digging.json");
        }

        static Inventory Bag()
        {
            return new Inventory(Shipped());
        }

        [Test]
        public void TheBag_HasAHeldSlotAndNoItemsAtFirst()
        {
            Inventory items = Bag();
            Assert.That(items.SlotCount, Is.EqualTo(Shipped().TotalSlots));
            Assert.That(items.HotbarSlots, Is.EqualTo(Shipped().HotbarSlots));
            Assert.That(items.Selected, Is.Zero);
            Assert.That(items.Held, Is.Null, "เริ่มเกมคือมือเปล่า");
            Assert.That(items.FreeSlots, Is.EqualTo(items.SlotCount));
            Assert.That(items.Items, Is.Empty);
        }

        [Test]
        public void Items_StackToTheirLimit_ThenOpenTheNextSlot()
        {
            Inventory items = Bag();
            Assert.That(items.Add("stone", 120), Is.Zero, "เก็บครบ ไม่มีของล้น");

            Assert.That(items.ItemAt(0), Is.EqualTo("stone"));
            Assert.That(items.CountAt(0), Is.EqualTo(99), "stone ซ้อนได้ 99 ตาม items.json");
            Assert.That(items.ItemAt(1), Is.EqualTo("stone"));
            Assert.That(items.CountAt(1), Is.EqualTo(21));
            Assert.That(items.Count("stone"), Is.EqualTo(120));
            Assert.That(items.Items["stone"], Is.EqualTo(120), "มุมมองแบบเดิมยังนับรวมทุกช่อง");
        }

        [Test]
        public void Tools_NeverStack_AndEachOneGetsItsOwnSlot()
        {
            Inventory items = Bag();
            Assert.That(items.Rules.StackOf("iron_pickaxe"), Is.EqualTo(1), "เครื่องมือหนึ่งชิ้นหนึ่งช่อง");
            Assert.That(items.Add("iron_pickaxe", 2), Is.Zero);

            Assert.That(items.ItemAt(0), Is.EqualTo("iron_pickaxe"));
            Assert.That(items.ItemAt(1), Is.EqualTo("iron_pickaxe"));
            Assert.That(items.CountAt(1), Is.EqualTo(1));
            Assert.That(items.Count("iron_pickaxe"), Is.EqualTo(2));
        }

        [Test]
        public void AFullBag_ReportsWhatDidNotFit()
        {
            var small = new Inventory(new ItemRules(new ItemConfig { hotbar = 2, rows = 0, defaultStack = 10 }));
            Assert.That(small.SlotCount, Is.EqualTo(2));
            Assert.That(small.SpaceFor("stone"), Is.EqualTo(20));

            Assert.That(small.Add("stone", 14), Is.Zero);
            Assert.That(small.CountAt(0), Is.EqualTo(10));
            Assert.That(small.CountAt(1), Is.EqualTo(4));
            Assert.That(small.Add("copper", 9), Is.EqualTo(9), "สองช่องมีหินแล้ว ทองแดงจึงเก็บไม่ได้เลย");
            Assert.That(small.CanFit("copper", 1), Is.False);
            Assert.That(small.SpaceFor("stone"), Is.EqualTo(6), "ของชนิดเดียวกันยังซ้อนต่อได้");

            int stored;
            Assert.That(small.TryAdd("iron", 1, out stored), Is.False, "TryAdd ไม่เก็บแค่บางส่วน");
            Assert.That(stored, Is.Zero);
            Assert.That(small.Count("iron"), Is.Zero);

            Assert.That(small.TryTakeFrom(1, 4), Is.True);
            Assert.That(small.Add("copper", 9), Is.Zero, "เหลือช่องแล้วจึงใส่ได้");
        }

        [Test]
        public void Digits_And_The_Mouse_Wheel_Change_What_Is_Held()
        {
            Inventory items = Bag();
            items.Add("stone", 5);
            items.Add("hoe", 1);

            Assert.That(items.Select(1), Is.True);
            Assert.That(items.Held, Is.EqualTo("hoe"), "กด 2 คือถือเสียม");
            Assert.That(items.HeldCount, Is.EqualTo(1));
            Assert.That(items.Select(items.SlotCount), Is.False, "ไม่มีช่องนั้นจริง");
            Assert.That(items.Held, Is.EqualTo("hoe"), "เลือกพลาดต้องไม่เปลี่ยนอะไร");

            items.ScrollHotbar(1);
            Assert.That(items.Selected, Is.EqualTo(2), "ล้อเมาส์เลื่อนไปช่องถัดไป");
            items.ScrollHotbar(-2);
            Assert.That(items.Selected, Is.Zero, "เลื่อนกลับเลยต้นทางคือหมุนวนในแถบ");
            Assert.That(items.IsHotbar(9), Is.True);
            Assert.That(items.IsHotbar(10), Is.False, "ช่องที่ 11 เป็นของกระเป๋า");
        }

        [Test]
        public void MoveOrSwap_StacksSameItem_AndSwapsDifferentOnes()
        {
            Inventory items = Bag();
            items.Add("stone", 30);
            items.Add("copper", 4);

            Assert.That(items.MoveOrSwap(0, 1), Is.True);
            Assert.That(items.ItemAt(0), Is.EqualTo("copper"), "ของต่างกันคือสลับช่อง");
            Assert.That(items.CountAt(0), Is.EqualTo(4));
            Assert.That(items.ItemAt(1), Is.EqualTo("stone"));

            items.Add("stone", 20);
            Assert.That(items.CountAt(1), Is.EqualTo(50), "ใส่เพิ่มต้องซ้อนในช่องเดิมก่อน");
            Assert.That(items.MoveOrSwap(1, 2), Is.True, "ช่องว่างคือย้าย");
            Assert.That(items.ItemAt(1), Is.Null);
            Assert.That(items.CountAt(2), Is.EqualTo(50));
            Assert.That(items.MoveOrSwap(7, 7), Is.True, "ช่องเดียวกันคือไม่ทำอะไร");
            Assert.That(items.MoveOrSwap(-1, 2), Is.False);
        }

        [Test]
        public void MoveOrSwap_RefusesToBreakTheStackLimit()
        {
            Inventory items = Bag();
            items.Add("stone", 108);

            Assert.That(items.CountAt(0), Is.EqualTo(99));
            Assert.That(items.CountAt(1), Is.EqualTo(9));
            Assert.That(items.MoveOrSwap(1, 0), Is.False, "9 + 99 เกินช่องเดียว");
            Assert.That(items.Count("stone"), Is.EqualTo(108), "ย้ายพลาดต้องไม่เสียของ");
            Assert.That(items.MoveOrSwap(0, items.SlotCount), Is.False);
        }

        [Test]
        public void Taking_RemovesTheFrontStacks_First()
        {
            Inventory items = Bag();
            items.Add("stone", 120);

            Assert.That(items.TryTake("stone", 100), Is.True);
            Assert.That(items.ItemAt(0), Is.Null, "หักช่องหน้าสุดก่อน");
            Assert.That(items.ItemAt(1), Is.EqualTo("stone"));
            Assert.That(items.CountAt(1), Is.EqualTo(20));

            Assert.That(items.TryTake("stone", 21), Is.False, "มีไม่พอคือไม่หักอะไรเลย");
            Assert.That(items.Count("stone"), Is.EqualTo(20));
            Assert.That(items.TryTakeFrom(0, 1), Is.False, "ช่องว่างไม่มีอะไรให้หัก");
            Assert.That(items.TryTakeFrom(1, 20), Is.True);
            Assert.That(items.Items, Is.Empty);
        }

        [Test]
        public void TheHeldTool_IsTheOneThatDigs()
        {
            var crafting = new Crafting(SurfaceTests.Read<CraftingConfig>("crafting.json"), ShippedDigging(), SurfaceTests.Read<FarmingConfig>("farming.json"));
            Inventory items = Bag();
            items.Add("mushroom_soup", 1);
            items.Add("iron_pickaxe", 1);

            Assert.That(items.Held, Is.EqualTo("mushroom_soup"));
            Assert.That(crafting.BestTool(items).id, Is.EqualTo("iron_pickaxe"), "ของเดิม: มีในกระเป๋านับว่าพร้อมใช้");
            Assert.That(crafting.ToolInHand(items), Is.Null, "แต่ช่องที่เลือกคือซุป ไม่ใช่เครื่องมือ");
            Assert.That(crafting.ToolOrHands(items).tier, Is.Zero, "ถือของกินจึงขุดได้แค่มือเปล่า");
            Assert.That(crafting.IsTool("iron_pickaxe"), Is.True);
            Assert.That(crafting.IsTool("mushroom_soup"), Is.False);

            items.Select(1);
            Assert.That(crafting.ToolOrHands(items).id, Is.EqualTo("iron_pickaxe"), "สลับมาถือเสียมจึงขุดแร่ได้");
        }

        [Test]
        public void Crafting_RefusesWhenThereIsNoRoomForTheResult()
        {
            var crafting = new Crafting(SurfaceTests.Read<CraftingConfig>("crafting.json"), ShippedDigging(), SurfaceTests.Read<FarmingConfig>("farming.json"));
            var tight = new Inventory(new ItemRules(new ItemConfig { hotbar = 2, rows = 0, defaultStack = 99 }));
            tight.Add("stone", 6);
            tight.Add("copper", 6);

            string problem;
            Assert.That(crafting.TryCraft(0, station => true, tight, SurvivalHarness.Here, out problem), Is.False);
            Assert.That(problem, Does.Contain("no room for copper_pickaxe"));
            Assert.That(tight.Count("stone"), Is.EqualTo(6), "ทำไม่ได้ต้องไม่กินวัสดุ");
            Assert.That(tight.Count("copper"), Is.EqualTo(6));
        }

        [Test]
        public void FarmWork_NeedsTheToolInTheHand()
        {
            Farm fields = SurfaceTests.NewFarm();
            Inventory items = Bag();
            items.Add("hoe", 1);
            int x = fields.Map.FieldX + 2, y = fields.Map.FieldY + 3;
            Assert.That(fields.JobAt(x, y).Kind, Is.EqualTo(FarmJobKind.Till), "ช่องนี้เป็นดินที่ต้องพรวน");

            Assert.That(Assert.Throws<InvalidOperationException>(() => fields.Do(x, y, items, "")).Message, Does.Contain("needs the hoe in your hand"));
            Assert.That(items.Count("hoe"), Is.EqualTo(1), "ยังไม่ได้พรวน ต้องไม่เสียอะไร");

            Assert.That(items.Held, Is.EqualTo("hoe"));
            Assert.That(fields.Do(x, y, items, items.Held), Is.EqualTo("Tilled"));

            string legacy = fields.Do(x, y + 1, items);
            Assert.That(legacy, Is.EqualTo("Tilled"), "ไม่บอกมือที่ถือ = ใช้ของในกระเป๋าเหมือนเดิม");
        }

        [Test]
        public void Kinds_AreDerivedFromTheConfigsThatUseThem()
        {
            ItemRules rules = Shipped();
            Assert.That(rules.KindOf("iron_pickaxe"), Is.EqualTo(ItemKind.Tool));
            Assert.That(rules.KindOf("hoe"), Is.EqualTo(ItemKind.Tool), "เครื่องมือทำไร่มาจาก farming.json");
            Assert.That(rules.KindOf("turnip_seed"), Is.EqualTo(ItemKind.Seed));
            Assert.That(rules.KindOf("mushroom_soup"), Is.EqualTo(ItemKind.Food), "ของกินมาจาก survival.json");
            Assert.That(rules.KindOf("lamp_oil"), Is.EqualTo(ItemKind.Fuel));
            Assert.That(rules.KindOf("stone"), Is.EqualTo(ItemKind.Placeable));
            Assert.That(rules.KindOf("workbench"), Is.EqualTo(ItemKind.Placeable));
            Assert.That(rules.KindOf("scrap"), Is.EqualTo(ItemKind.Material));
            Assert.That(rules.VerbOf("turnip_seed"), Is.EqualTo("plant"));
            Assert.That(rules.VerbOf("iron_pickaxe"), Is.EqualTo("work"));
            Assert.That(rules.VerbOf("scrap"), Is.Null);
            Assert.That(rules.LabelOf("echo_crystal"), Is.EqualTo("Echo crystal"));
            Assert.That(rules.LabelOf("not_in_the_list"), Is.EqualTo("not in the list"), "ของที่ไม่รู้จักยังพิมพ์ชื่อได้");
        }

        [Test]
        public void ShippedFiles_TalkAboutItemsThatExist()
        {
            ItemRules rules = Shipped();
            Assert.That(ItemRules.ShapeProblems(SurfaceTests.Read<ItemConfig>("items.json")), Is.Empty);
            Assert.That(rules.CrossProblems(ShippedDigging(), SurfaceTests.Read<CraftingConfig>("crafting.json"), SurfaceTests.Read<FarmingConfig>("farming.json"), SurvivalHarness.Config()), Is.Empty);
            Assert.That(rules.TotalSlots, Is.GreaterThanOrEqualTo(30));
            Assert.That(rules.StackOf("nothing_here"), Is.EqualTo(SurfaceTests.Read<ItemConfig>("items.json").defaultStack));
            Assert.That(rules.IsKnown("stone"), Is.True);
            Assert.That(rules.IsKnown(null), Is.False);
        }

        [Test]
        public void AnItemNothingMakes_CannotBePlaced()
        {
            DiggingConfig digging = ShippedDigging();
            var crafting = SurfaceTests.Read<CraftingConfig>("crafting.json");
            Assert.That(ItemRules.ObtainableProblems(digging, crafting), Is.Empty);

            digging.blocks[0].item = "gold";
            Assert.That(ItemRules.ObtainableProblems(digging, crafting), Does.Contain("nothing makes gold, so stone_wall could never be placed"));

            var recipes = crafting.recipes.ToList();
            recipes.Add(new CraftingConfig.Recipe { item = "gold", amount = 1, needs = new[] { new CraftingConfig.Ingredient { item = "stone", amount = 1 } } });
            crafting.recipes = recipes.ToArray();
            Assert.That(ItemRules.ObtainableProblems(digging, crafting), Is.Empty, "คราฟต์ได้ก็วางได้");
        }

        [Test]
        public void AnUnknownItemInTheWorld_IsRejected()
        {
            var broken = SurfaceTests.Read<ItemConfig>("items.json");
            broken.items = broken.items.Where(entry => entry.id != "lamp_oil").ToArray();

            Assert.That(Assert.Throws<ArgumentException>(() => new ItemRules(broken).Classified(ShippedDigging(), SurfaceTests.Read<CraftingConfig>("crafting.json"), SurfaceTests.Read<FarmingConfig>("farming.json"), SurfaceTests.Read<SurvivalConfig>("survival.json"))).Message,
                Does.Contain("items.json is missing lamp_oil"));
        }

        [Test]
        public void ABadItemList_IsRejectedWithEveryProblem()
        {
            var broken = new ItemConfig { hotbar = 20, rows = 99, defaultStack = 0 };
            broken.items = new[]
            {
                new ItemConfig.Entry { id = "stone", stack = 0 },
                new ItemConfig.Entry { id = "stone", stack = 5 },
                new ItemConfig.Entry { id = "", stack = 5 }
            };

            List<string> problems = ItemRules.ShapeProblems(broken);
            Assert.That(problems, Does.Contain("hotbar must be 1 to 12"));
            Assert.That(problems, Does.Contain("rows must be 0 to 9"));
            Assert.That(problems, Does.Contain("defaultStack must be 1 to 999"));
            string all = string.Join(" ; ", problems);
            Assert.That(all, Does.Contain("stone is listed twice"));
            Assert.That(all, Does.Contain("stone stack must be 1 to 999"));
            Assert.That(all, Does.Contain("every entry needs an id"));
            Assert.That(Assert.Throws<ArgumentException>(() => new ItemRules(broken)).Message, Does.Contain("Invalid item config"));
        }

        [Test]
        public void TheHeldItem_SaysWhatRightClickPlaces()
        {
            EditedUnderground ground = DiggingTests.Ground();
            int wall = Array.FindIndex(ground.Config.blocks, block => block.id == "stone_wall");
            int path = Array.FindIndex(ground.Config.blocks, block => block.id == "stone_path");
            int bench = Array.FindIndex(ground.Config.blocks, block => block.id == "workbench");

            (int x, int y, GroundTile dry) = DiggingTests.Find(ground, tile => tile.Walkable && tile.Macro.Terrain == TerrainKind.Floor && !tile.Tile.IsObject && tile.Block == null);
            Assert.That(ground.BlockFor("stone", dry), Is.EqualTo(wall), "หินบนพื้นคือกำแพง");
            Assert.That(ground.BlockFor("workbench", dry), Is.EqualTo(bench), "โต๊ะงานเป็นของมันเอง ไม่งั้นหินจะเลือกไม่ถูก");
            Assert.That(ground.BlockFor(null, dry), Is.EqualTo(-1), "มือเปล่าวางอะไรไม่ได้");
            Assert.That(ground.BlockFor("mushroom", dry), Is.EqualTo(-1), "เห็ดวางไม่ได้");

            (int wx, int wy, GroundTile wet) = DiggingTests.Find(ground, tile => tile.Macro.Terrain == TerrainKind.Water);
            Assert.That(ground.BlockFor("stone", wet), Is.EqualTo(path), "หินบนน้ำคือทางเดิน");
            Assert.That(ground.BlockFor("workbench", wet), Is.EqualTo(-1), "โต๊ะงานวางบนน้ำไม่ได้");
        }

        [Test]
        public void TheSave_KeepsEverySlot_AndWhatWasHeld()
        {
            Inventory items = Bag();
            items.Add("stone", 120);
            items.Add("hoe", 1);
            items.Select(2);

            WorldSave save = WorldSave.Create(DiggingTests.Ground(), "test", SurfaceTests.NewFarm(), new WorldClock(10), items, true, 1.5f, 2.5f);
            Assert.That(save.version, Is.EqualTo(WorldSave.CurrentVersion));
            Assert.That(save.items.Length, Is.EqualTo(3), "หนึ่งรายการต่อหนึ่งช่องที่ไม่ว่าง");
            Assert.That(save.items[0].slot, Is.EqualTo(1), "หมายเลขช่องในไฟล์บวกหนึ่ง");
            Assert.That(save.selected, Is.EqualTo(3));

            var restored = Bag();
            save.Restore(DiggingTests.Ground(), SurfaceTests.NewFarm(), new WorldClock(10), restored);
            Assert.That(restored.Selected, Is.EqualTo(2), "เปิดเซฟมาแล้วต้องถือของชิ้นเดิม");
            Assert.That(restored.Held, Is.EqualTo("hoe"));
            Assert.That(restored.CountAt(0), Is.EqualTo(99));
            Assert.That(restored.Count("stone"), Is.EqualTo(120));
        }

        [Test]
        public void ASaveFromBeforeTheHotbar_StillOpens()
        {
            Inventory items = Bag();
            items.Add("copper", 7);
            items.Add("stone", 3);
            WorldSave save = WorldSave.Create(DiggingTests.Ground(), "test", SurfaceTests.NewFarm(), new WorldClock(10), items, true, 1.5f, 2.5f);

            // ทำตัวเป็นไฟล์รุ่นที่ 6: ไม่มีหมายเลขช่อง ไม่มีช่องที่เลือก
            save.version = WorldSave.BeforeHotbar;
            save.selected = 0;
            foreach (WorldSave.Item entry in save.items) entry.slot = 0;

            var restored = Bag();
            save.Restore(DiggingTests.Ground(), SurfaceTests.NewFarm(), new WorldClock(10), restored);
            Assert.That(restored.Selected, Is.Zero, "เลือกช่องแรกให้แทน");
            Assert.That(restored.Count("copper"), Is.EqualTo(7));
            Assert.That(restored.Count("stone"), Is.EqualTo(3));
            Assert.That(restored.ItemAt(0), Is.EqualTo("copper"), "ของถูกเรียงลงช่องตามลำดับในไฟล์");
        }

        [Test]
        public void TwoItemsClaimingOneSlot_IsADamagedSave()
        {
            Inventory items = Bag();
            items.Add("stone", 5);
            WorldSave save = WorldSave.Create(DiggingTests.Ground(), "test", SurfaceTests.NewFarm(), new WorldClock(10), items, true, 1.5f, 2.5f);
            save.items = new[] { save.items[0], new WorldSave.Item { id = "copper", count = 2, slot = 1 } };

            Assert.That(Assert.Throws<FormatException>(() => save.Restore(DiggingTests.Ground(), SurfaceTests.NewFarm(), new WorldClock(10), Bag())).Message,
                Does.Contain("two items claim the same slot"));
        }
    }
}
