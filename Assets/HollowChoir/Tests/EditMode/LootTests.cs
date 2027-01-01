using System;
using System.Collections.Generic;
using System.Linq;
using HollowChoir.Game;
using HollowChoir.Logging;
using HollowChoir.World;
using NUnit.Framework;
using UnityEngine;

namespace HollowChoir.Tests
{
    /// <summary>
    /// หัวข้อ 10 ขั้น F: ตารางของสุ่ม ของที่ตกอยู่บนพื้น และการเซฟของเหล่านั้น
    /// เขียนจากปัญหาเดิมของที่ใส่กระเป๋าไม่ลงจะหายเงียบ ๆ ไปกับการขุด
    /// </summary>
    public class LootTests
    {
        const long Seed = 20261223;
        const int AnyTool = 99;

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

        static LootConfig LootFile()
        {
            return SurfaceTests.Read<LootConfig>("loot.json");
        }

        static LootRules Loot()
        {
            return new LootRules(LootFile());
        }

        static ItemRules Rules()
        {
            return InventoryTests.Shipped();
        }

        /// <summary>กระเป๋าเล็กเท่าที่กำหนด ใช้บังคับให้ของล้นลงพื้น</summary>
        static Inventory TinyBag(int slots, int stack)
        {
            return new Inventory(new ItemRules(new ItemConfig { hotbar = slots, rows = 0, defaultStack = stack }));
        }

        static EditedUnderground Ground(LootRules loot = null)
        {
            return new EditedUnderground(UndergroundPlayTests.ShippedWorld(Seed), SurfaceTests.Read<DiggingConfig>("digging.json"), loot);
        }

        static DiggingConfig.Dig RuleOf(EditedUnderground ground, string id)
        {
            return ground.Config.dig.First(rule => rule.id == id);
        }

        // ---------- ไฟล์จริง ----------

        [Test]
        public void TheShippedLootFile_MatchesDiggingAndItems()
        {
            LootRules loot = Loot();
            DiggingConfig digging = SurfaceTests.Read<DiggingConfig>("digging.json");
            ItemRules rules = Rules();

            string[] withTable = digging.dig.Where(rule => !string.IsNullOrEmpty(rule.loot)).Select(rule => rule.id).ToArray();
            Assert.That(withTable, Is.SupersetOf(new[] { "copper", "iron", "echo_crystal", "supply_crate", "tank_wreck", "sunken_bell", "choir_statue", "boulder" }));

            foreach (DiggingConfig.Dig rule in digging.dig.Where(r => !string.IsNullOrEmpty(r.loot)))
                Assert.That(loot.Has(rule.loot), Is.True, "dig." + rule.id + " อ้างตาราง " + rule.loot + " ที่ไม่มีใน loot.json");

            Assert.That(loot.CrossProblems(rules), Is.Empty, "ของในตารางต้องมีใน items.json ด้วย");
            // ก้อนหินบนพื้นมาเพิ่มในหัวข้อ 13.1 (ทุบได้) จึงมีตารางของ 8 ตาราง
            Assert.That(loot.TableIds.Count(), Is.EqualTo(8));
        }

        [Test]
        public void EveryLootTable_HoldsOnlyItemsThatCanBeUsed()
        {
            LootRules loot = Loot();
            ItemRules rules = Rules();

            foreach (string table in loot.TableIds)
            {
                string[] items = loot.ItemsOf(table).ToArray();
                Assert.That(items, Is.Not.Empty, table + " ต้องมีของอย่างน้อยหนึ่งอย่าง");
                Assert.That(items.All(rules.IsKnown), Is.True, table + " มีของที่ไม่อยู่ใน items.json");
                Assert.That(items.Length, Is.GreaterThan(1), table + " ต้องมีของมากกว่าหนึ่งอย่าง จะได้รู้สึกว่ากล่องไม่ได้อะไรซ้ำเดิม");
            }
        }

        // ---------- กติกาของไฟล์ ----------

        [Test]
        public void TheConfigRejectsTablesThatCouldNotRoll()
        {
            Assert.That(new LootConfig().Validate(), Does.Contain("loot.json needs at least one table"));

            List<string> problems = new LootConfig
            {
                tables = new[]
                {
                    Table("crate", 0, Entry("stone", 1, 0, 0)),
                    Table("crate", 3, Entry("stone", 0, 0, 1)),
                    Table("sand", 2, Entry("stone", 2, 1, 1)),
                    Table("two", 1, Entry(null, 1, 0, 1))
                }
            }.Validate();

            Assert.That(problems, Does.Contain("loot.crate.rolls must be 1 to 12"));
            Assert.That(problems, Does.Contain("loot: table crate is listed twice"));
            Assert.That(problems, Does.Contain("loot.crate.stone.weight must be 1 to 1000"));
            Assert.That(problems, Does.Contain("loot.crate.stone.count must be 1 to 999"));
            Assert.That(problems, Does.Contain("loot.sand.stone.countMax must be 0 or at least count"));
            Assert.That(problems, Does.Contain("loot.two: every entry needs an item"));
            Assert.Throws<ArgumentException>(() => new LootRules(new LootConfig()), "ตารางที่ใช้ไม่ได้ต้องไม่ให้สร้าง LootRules");
        }

        // ---------- ความแน่นอนของการสุ่ม ----------

        [Test]
        public void TheSameSeedAndPlaceGiveTheSameLootOnEveryMachine()
        {
            LootRules mine = Loot(), yours = Loot();
            string[] tables = mine.TableIds.ToArray();

            foreach (string table in tables)
            {
                List<string> first = Enumerable.Range(0, 12).SelectMany(roll => mine.Roll(table, Seed, "tank_wreck:7,-3", roll).Select(pair => pair.Key + "=" + pair.Value)).ToList();
                List<string> second = Enumerable.Range(0, 12).SelectMany(roll => yours.Roll(table, Seed, "tank_wreck:7,-3", roll).Select(pair => pair.Key + "=" + pair.Value)).ToList();
                Assert.That(second, Is.EqualTo(first), table + " สุ่มไม่เท่ากันระหว่างสองเครื่อง");

                List<string> otherWorld = Enumerable.Range(0, 12).SelectMany(roll => mine.Roll(table, Seed + 1, "tank_wreck:7,-3", roll).Select(pair => pair.Key + "=" + pair.Value)).ToList();
                Assert.That(otherWorld, Is.Not.EqualTo(first), "อีกโลกหนึ่งต้องได้ของไม่เหมือนที่เดิม");
            }
        }

        [Test]
        public void OpeningTheSameCrateAgainGivesSomethingElse()
        {
            LootRules loot = Loot();
            var results = new HashSet<string>();
            for (int opening = 0; opening < 40; opening++)
                results.Add(string.Join("+", loot.Roll("crate", Seed, "supply_crate:2,2", opening).Select(pair => pair.Key + pair.Value)));

            Assert.That(results.Count, Is.GreaterThan(4), "เปิดกล่องเดิมซ้ำ ๆ ต้องไม่ใช่ของชุดเดิมทุกครั้ง");
        }

        [Test]
        public void HeavierEntriesShowUpMoreOftenThanRareOnes()
        {
            LootRules loot = Loot();
            var seen = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int opening = 0; opening < 3000; opening++)
                foreach (KeyValuePair<string, int> pair in loot.Roll("wreck", Seed, "tank_wreck:" + opening, 0))
                {
                    int now;
                    seen[pair.Key] = seen.TryGetValue(pair.Key, out now) ? now + 1 : 1;
                }

            Assert.That(seen["scrap"], Is.GreaterThan((int)(seen["iron"] * 1.6f)), "น้ำหนัก 48 เทียบ 26 ต้องเห็นต่างกันชัดในการสุ่มสามพันครั้ง");
            Assert.That(seen["lamp_oil"], Is.LessThan(seen["iron"] * 9 / 10), "ของน้ำหนักน้อยกว่าต้องพบน้อยกว่า");
            Assert.That(seen["hoe"], Is.LessThan(seen["lamp_oil"]), "จอบต้องมีในซากเพียงไม่กี่ครั้ง");
            Assert.That(seen["hoe"], Is.GreaterThan(0), "ของหนักน้อยก็ต้องโผล่มาในการสุ่มยาวพอ");
        }

        [Test]
        public void AmountsStayInsideTheRangeThatTheTableAllows()
        {
            LootConfig file = LootFile();
            LootRules loot = new LootRules(file);
            LootConfig.Table wreck = file.tables.First(table => table.id == "wreck");

            for (int opening = 0; opening < 200; opening++)
            {
                List<KeyValuePair<string, int>> roll = loot.Roll("wreck", Seed, "tile", opening);
                Assert.That(roll.Count, Is.EqualTo(wreck.rolls), "ต้องสุ่มครบตามจำนวนครั้งที่ตารางกำหนด");
                foreach (KeyValuePair<string, int> pair in roll)
                {
                    LootConfig.Entry entry = wreck.entries.First(item => item.item == pair.Key);
                    Assert.That(pair.Value, Is.GreaterThanOrEqualTo(entry.count), entry.item + " ต้องไม่น้อยกว่า count");
                    Assert.That(pair.Value, Is.LessThanOrEqualTo(Mathf.Max(entry.count, entry.countMax)), entry.item + " ต้องไม่เกิน countMax");
                }
            }
        }

        [Test]
        public void AnUnknownTableRollsNothing_AndSaysWhy()
        {
            Assert.That(Loot().Roll("nothing_here", Seed, "somewhere", 0), Is.Empty);
            Assert.That(_log.Entries.Any(entry => entry.Level <= LogLevel.Warn && entry.Message.Contains("nothing_here")), Is.True, "ต้อง log เตือนว่าไม่มีตารางนี้");
        }

        // ---------- ของที่สุ่มได้กับการขุด ----------

        [Test]
        public void DiggingAnOreTileWithATable_UsesTheTableInsteadOfTheFixedAmount()
        {
            LootRules loot = Loot();
            EditedUnderground ground = Ground(loot);
            (int x, int y, GroundTile tile) = DiggingTests.Find(ground, t => t.Tile.IsObject && t.Tile.Id == "supply_crate");

            Inventory bag = TinyBag(4, 99);
            Assert.That(ground.Dig(x, y, tile, AnyTool, bag), Is.Not.Empty, "ขุดโดยไม่ส่งที่รับของลงพื้นก็ต้องยังขุดได้");
            Assert.That(ground.LastGrant.Count, Is.EqualTo(2), "crate สุ่มสองครั้ง: loot field = '" + RuleOf(ground, "supply_crate").loot + "' grants " + string.Join(",", ground.LastGrant.Select(pair => pair.Key + pair.Value)));
            Assert.That(loot.ItemsOf("crate"), Is.SupersetOf(ground.LastGrant.Select(pair => pair.Key)));
            Assert.That(bag.Count("scrap") + bag.Count("lamp_oil") + bag.Count("iron") + bag.Count("wheat_seed"), Is.EqualTo(ground.LastGrant.Sum(pair => pair.Value)));
        }

        [Test]
        public void WithoutALootFile_TheGameStillDigs_UsingTheFixedAmount()
        {
            EditedUnderground ground = Ground();
            (int x, int y, GroundTile tile) = DiggingTests.Find(ground, t => t.Tile.IsObject && t.Tile.Id == "supply_crate");

            var bag = new Inventory(Rules());
            ground.Dig(x, y, tile, AnyTool, bag, new GroundDrops(Rules()));
            Assert.That(ground.LastGrant.Select(pair => pair.Key + " " + pair.Value), Is.EqualTo(new[] { "scrap 1" }), "ไม่มีตารางก็ต้องได้ item x amount ใน digging.json");
            Assert.That(bag.Count("scrap"), Is.EqualTo(1));
        }

        // ---------- ของตกพื้น ----------

        [Test]
        public void WhatDoesNotFitInTheBagLandsOnTheDugTile()
        {
            EditedUnderground ground = Ground();
            (int x, int y, GroundTile tile) = DiggingTests.Find(ground, t => t.Tile.IsObject && t.Tile.Id == "hanging_house");
            Assert.That(RuleOf(ground, "hanging_house").amount, Is.EqualTo(9), "เทสต์นี้อาศัยว่าบ้านจมให้หินเก้าชิ้น");

            Inventory bag = TinyBag(1, 4);
            var drops = new GroundDrops(Rules());
            Assert.That(ground.Dig(x, y, tile, AnyTool, bag, drops), Is.Not.Empty);

            Assert.That(bag.Count("stone"), Is.EqualTo(4), "กระเป๋าใบเดียวเก็บได้แค่เพดานการซ้อน");
            Assert.That(drops.CountAt(false, x, y), Is.EqualTo(5), "ที่เหลือต้องตกอยู่บนช่องที่ขุด ไม่ได้หายไป");
        }

        [Test]
        public void WalkingOverADrop_TakesWhatFitsAndLeavesTheRest()
        {
            var drops = new GroundDrops(Rules());
            Inventory bag = TinyBag(2, 4);
            bag.Add("stone", 4);
            drops.Drop(false, 2, 2, "stone", 6);

            Assert.That(drops.Pickup(false, 5, 2, bag), Is.Empty, "อยู่อีกช่องหนึ่งต้องยังเก็บไม่ได้");
            List<KeyValuePair<string, int>> taken = drops.Pickup(false, 2, 2, bag);

            Assert.That(taken.Sum(pair => pair.Value), Is.EqualTo(4), "ช่องว่างหนึ่งช่องซ้อนได้สี่ชิ้น");
            Assert.That(bag.Count("stone"), Is.EqualTo(8));
            Assert.That(drops.CountAt(false, 2, 2), Is.EqualTo(2), "ของที่เหลือต้องยังนอนอยู่ที่เดิม");
            Assert.That(drops.Pickup(false, 2, 2, bag), Is.Empty, "กระเป๋าเต็มแล้วต้องไม่ดูดของทิ้ง");
        }

        [Test]
        public void MoreThanOneStackLimitMakesSeveralPilesOnTheSameTile()
        {
            var drops = new GroundDrops(new ItemRules(new ItemConfig { hotbar = 1, rows = 0, defaultStack = 4, items = new[] { new ItemConfig.Entry { id = "stone", stack = 4 } } }));

            drops.Drop(false, 3, -2, "stone", 10);
            Assert.That(drops.Count, Is.EqualTo(3), "เพดานซ้อนสี่ชิ้น สิบชิ้นจึงเป็นสามกอง");
            Assert.That(drops.TotalOnGround, Is.EqualTo(10));
            Assert.That(drops.Stacks.Select(stack => stack.count), Is.EqualTo(new[] { 4, 4, 2 }));

            int version = drops.Version;
            drops.Drop(false, 3, -2, "stone", 0);
            drops.Drop(false, 3, -2, null, 5);
            Assert.That(drops.Version, Is.EqualTo(version), "ของว่างหรือจำนวนศูนย์ต้องไม่ทำให้ภาพวาดใหม่");
            Assert.That(drops.TotalOnGround, Is.EqualTo(10));
        }

        [Test]
        public void GroundDropsSurviveTheSaveFile()
        {
            EditedUnderground ground = Ground();
            var drops = new GroundDrops(Rules());
            drops.Drop(true, 5, 7, "copper", 3);
            drops.Drop(false, -2, -4, "lamp_oil", 1);

            Farm farm = SurfaceTests.NewFarm();
            WorldSave save = WorldSave.Create(ground, "v1", farm, new WorldClock(10), TinyBag(2, 99), true, 5.5f, 7.5f, null, null, drops);
            Assert.That(save.version, Is.EqualTo(WorldSave.CurrentVersion));
            Assert.That(save.drops.Length, Is.EqualTo(2));

            var readBack = new GroundDrops(Rules());
            new WorldSave { version = WorldSave.CurrentVersion, worldSeed = ground.World.WorldSeed, drops = save.drops }.Restore(Ground(), SurfaceTests.NewFarm(), new WorldClock(10), TinyBag(2, 99), null, null, readBack);
            Assert.That(readBack.TotalOnGround, Is.EqualTo(4));
            string[] On(GroundDrops list)
            {
                return list.Stacks.Select(stack => stack.item + stack.x + "," + stack.y + (stack.onSurface ? "S" : "U")).OrderBy(text => text, StringComparer.Ordinal).ToArray();
            }

            Assert.That(On(readBack), Is.EqualTo(new[] { "copper5,7S", "lamp_oil-2,-4U" }));
        }

        [Test]
        public void AnOldSave_WithoutGroundItems_StartsWithAnEmptyFloor()
        {
            var drops = new GroundDrops(Rules());
            drops.Drop(true, 1, 1, "stone", 2);
            drops.Restore(null, Seed);

            Assert.That(drops.Count, Is.Zero);
            Assert.That(drops.Version, Is.GreaterThan(0), "รายการเปลี่ยนจึงต้องวาดใหม่");
        }

        [Test]
        public void ItemsThatLeftItemsJson_AreNotRestoredFromTheFloor()
        {
            var drops = new GroundDrops(Rules());
            drops.Restore(new[]
            {
                new WorldSave.Drop { x = 2, y = 3, item = "stone", count = 4 },
                new WorldSave.Drop { x = 2, y = 3, item = "glow_jelly", count = 1 },
                new WorldSave.Drop { x = 0, y = 0, item = "iron", count = 0 }
            }, Seed);

            Assert.That(drops.Stacks.Select(stack => stack.item), Is.EqualTo(new[] { "stone" }));
            Assert.That(_log.Entries.Any(entry => entry.Message.Contains("glow_jelly")), Is.True, "ต้อง log ว่าของในเซฟหายไปจากไฟล์แล้ว");
        }

        // ---------- บนดิน ----------

        /// <summary>ไร่ที่รู้จัก digging.json จึงวางของบนดินได้</summary>
        static Farm GroundFarm()
        {
            return new Farm(new SurfaceMap(SurfaceTests.Read<SurfaceConfig>("surface.json"), SurfaceTests.Read<TileSetConfig>("surface_tiles.json"), 4242),
                SurfaceTests.Read<FarmingConfig>("farming.json"), SurfaceTests.Read<CraftingConfig>("crafting.json"), SurfaceTests.Read<DiggingConfig>("digging.json"));
        }

        [Test]
        public void TakingDownABlockWithAFullBag_DropsItOnTheGround()
        {
            Farm farm = GroundFarm();
            Vector2Int spot = new Vector2Int(2, 2);
            farm.Placed.Restore(new[] { new FarmSave.Placed { x = spot.x, y = spot.y, block = "stone_wall" } });

            Inventory bag = TinyBag(1, 1);
            bag.Add("copper", 1);
            var drops = new GroundDrops(Rules());

            Assert.That(farm.Placed.TryRemove(spot.x, spot.y, bag, out string problem, drops), Is.True, problem);
            Assert.That(problem, Is.Null);
            Assert.That(farm.Placed.IdAt(spot.x, spot.y), Is.Null, "กำแพงต้องหายไปแม้เก็บเข้ากระเป๋าไม่ได้");
            Assert.That(drops.CountAt(true, spot.x, spot.y), Is.EqualTo(1), "หินต้องตกอยู่ตรงช่องนั้น");
            Assert.That(bag.Count("stone"), Is.Zero);
        }

        [Test]
        public void TakingDownStillRefusesWhenNothingCanCatchTheItem()
        {
            Farm farm = GroundFarm();
            farm.Placed.Restore(new[] { new FarmSave.Placed { x = 4, y = 4, block = "stone_wall" } });

            Inventory bag = TinyBag(1, 1);
            bag.Add("copper", 1);
            Assert.That(farm.Placed.TryRemove(4, 4, bag, out string problem), Is.False);
            Assert.That(problem, Is.EqualTo("your bag has no room for stone"));
            Assert.That(farm.Placed.IdAt(4, 4), Is.EqualTo("stone_wall"), "ไม่มีพื้นรับของก็ต้องไม่รื้อ");
        }

        [Test]
        public void GroundPilesAreDrawnInTheSameMeshAsPlacedBlocks()
        {
            Farm farm = SurfaceTests.NewFarm();
            var drops = new GroundDrops(Rules());
            MeshData empty = SurfaceView.Builds(farm, drops, Rules());
            Assert.That(empty.Vertices.Count, Is.Zero, "พื้นโล่งต้องไม่มีจุดใหม่");

            drops.Drop(true, 6, 3, "stone", 7);
            drops.Drop(true, 6, 3, "copper", 1);
            MeshData mesh = SurfaceView.Builds(farm, drops, Rules());

            Assert.That(mesh.Vertices.Count, Is.EqualTo(32), "กองของหนึ่งกอง = กล่องสี่แผ่น = สิบหกจุด");
            Assert.That(GroundDropArt.CountOf(drops.Stacks), Is.EqualTo(2));
            Assert.That(GroundDropArt.WidthOf(1), Is.LessThan(GroundDropArt.WidthOf(40)), "กองใหญ่กว่าต้องกว้างกว่า");
            Assert.That(GroundDropArt.WidthOf(40), Is.LessThanOrEqualTo(0.5f), "กองของห้ามเต็มช่อง เพราะยังต้องเห็นขอบทางเดิน");

            for (int corner = 0; corner + 2 < mesh.Triangles.Count; corner += 3)
            {
                Vector3 a = mesh.Vertices[mesh.Triangles[corner]], b = mesh.Vertices[mesh.Triangles[corner + 1]], c = mesh.Vertices[mesh.Triangles[corner + 2]];
                Assert.That((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x) < 0, Is.True, "สามเหลี่ยมที่ " + corner + " กลับด้าน Unity จะ cull ทิ้ง");
            }
        }

        [Test]
        public void UndergroundPilesAreDrawnOnTheirOwnTileAndNotFloating()
        {
            var mesh = new MeshData();
            GroundDropArt.Under(mesh, 4, -2, PlaceholderMeshes.TintOf(ItemKind.Material), 3);

            Assert.That(mesh.Vertices.Count, Is.EqualTo(12), "ฝาล่างหนึ่งแผ่น ผนังสองด้าน = สิบสองจุด");
            Assert.That(mesh.Vertices.Count(vertex => vertex.y > 0.9f), Is.Zero, "กองของต้องเตี้ยกว่า block ที่วางไว้");
            Assert.That(mesh.Vertices.All(vertex => vertex.y >= 0 && vertex.y <= GroundDropArt.Height), Is.True, "ทุกจุดต้องอยู่ระหว่างพื้นกับความสูงของกองของ");
            float width = GroundDropArt.WidthOf(3) * 2;
            Assert.That(mesh.Vertices.Max(vertex => vertex.x) - mesh.Vertices.Min(vertex => vertex.x), Is.EqualTo(width).Within(0.001f));
            Assert.That((mesh.Vertices.Max(vertex => vertex.x) + mesh.Vertices.Min(vertex => vertex.x)) / 2f, Is.EqualTo(4.5f).Within(0.001f), "กองของต้องอยู่กลางช่อง");
            Assert.That((mesh.Vertices.Max(vertex => vertex.z) + mesh.Vertices.Min(vertex => vertex.z)) / 2f, Is.EqualTo(-1.5f).Within(0.001f));
        }

        [Test]
        public void TheItemTintHasNoUnknownColour()
        {
            ItemRules rules = Rules();
            var colours = new HashSet<string>();
            foreach (ItemKind kind in (ItemKind[])Enum.GetValues(typeof(ItemKind)))
            {
                Color32 tint = PlaceholderMeshes.TintOf(kind);
                Assert.That(tint.g, Is.GreaterThan((byte)0), kind + " ต้องไม่เป็นสีชมพูของไม่รู้จัก (magenta มีสีเขียวเป็นศูนย์)");
                colours.Add(tint.r + "," + tint.g + "," + tint.b);
            }

            Assert.That(colours.Count, Is.EqualTo(((ItemKind[])Enum.GetValues(typeof(ItemKind))).Length), "แต่ละชนิดต้องมีสีต่างกัน ไม่งั้นแยกของบนพื้นไม่ออก");

            foreach (string id in rules.KnownIds)
                Assert.That(GroundDropArt.TintOf(rules, id).g, Is.GreaterThan((byte)0), id + " ต้องมีสีบนพื้น");

            Assert.That(GroundDropArt.TintOf(null, "whatever").g, Is.GreaterThan((byte)0), "ยังไม่มีทะเบียนของก็ต้องมีสี default");
        }

        // ---------- ช่วยในเทสต์ ----------

        static LootConfig.Table Table(string id, int rolls, params LootConfig.Entry[] entries)
        {
            return new LootConfig.Table { id = id, rolls = rolls, entries = entries };
        }

        static LootConfig.Entry Entry(string item, int count, int countMax, int weight)
        {
            return new LootConfig.Entry { item = item, count = count, countMax = countMax, weight = weight };
        }

    }
}
