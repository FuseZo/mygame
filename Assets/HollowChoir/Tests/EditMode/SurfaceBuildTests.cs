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
    /// หัวข้อ 10 ขั้น E ต่อ: สิ่งที่วางบนดินได้ สีของ block ทุกชนิดใน digging.json และกติกาที่ต้องถือสิ่วจริง
    /// เขียนจากอาการที่ผู้เล่นเจอจริงตอนเล่น: หินถล่มเป็นสีชมพู, คลิกขวาบนดินแล้วไม่มีอะไรเกิด, ขุดได้ทั้งที่ยังไม่ถืออะไร
    /// </summary>
    public class SurfaceBuildTests
    {
        const int Seed = 4242;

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

        static DiggingConfig Digging()
        {
            return SurfaceTests.Read<DiggingConfig>("digging.json");
        }

        static ItemRules Rules()
        {
            return InventoryTests.Shipped();
        }

        /// <summary>เครื่องมือจากไฟล์จริง ต้องส่ง digging + farming เข้าไปพร้อมกัน</summary>
        static Crafting Craft()
        {
            return new Crafting(SurfaceTests.Read<CraftingConfig>("crafting.json"), Digging(), SurfaceTests.Read<FarmingConfig>("farming.json"));
        }

        static SurfaceMap Map()
        {
            return new SurfaceMap(SurfaceTests.Read<SurfaceConfig>("surface.json"), SurfaceTests.Read<TileSetConfig>("surface_tiles.json"), Seed);
        }

        /// <summary>ไร่จากไฟล์จริงที่มี digging.json ด้วย ถึงจะวางของบนดินได้</summary>
        static Farm GroundFarm(out SurfaceMap map)
        {
            map = Map();
            return new Farm(map, SurfaceTests.Read<FarmingConfig>("farming.json"), SurfaceTests.Read<CraftingConfig>("crafting.json"), Digging());
        }

        /// <summary>กระเป๋าที่มีของนี้จำนวนหนึ่ง และถือไว้เป็นช่องแรกเสมอ</summary>
        static Inventory BagWith(string item, int count)
        {
            var items = new Inventory(Rules());
            Assert.That(items.Add(item, count), Is.Zero, "ของตั้งต้นต้องใส่กระเป๋าได้");
            items.Select(0);
            Assert.That(items.Held, Is.EqualTo(item));
            return items;
        }

        /// <summary>ช่องแรกของแผนที่ที่เป็นผิวนี้ แผนที่ที่ generate แล้วต้องมีครบทุกผิว ไม่งั้นเทสต์นี้ไร้ความหมาย</summary>
        static Vector2Int Spot(SurfaceMap map, SurfaceKind kind)
        {
            for (int y = 0; y < map.Size; y++)
                for (int x = 0; x < map.Size; x++)
                    if (map.At(x, y).Kind == kind) return new Vector2Int(x, y);
            throw new ArgumentException("the generated surface map has no " + kind + " tile");
        }

        // ---- สีของ block ใน digging.json (อาการหินถล่มเป็นสีชมพู) ----

        [Test]
        public void EveryShippedBlockHasItsOwnColour()
        {
            string[] missing = Array.FindAll(Digging().blocks, block => block != null && !PlaceholderMeshes.HasLook(block.id))
                .Select(block => block.id).ToArray();
            Assert.That(string.Join(", ", missing), Is.Empty, "digging.json มี block ที่ไม่มีสีใน PlaceholderMeshes มันจะขึ้นเป็นสีชมพูทั้งก้อน");
        }

        [Test]
        public void TheRubbleFromACaveInIsNotTheUnknownColour()
        {
            Assert.That(PlaceholderMeshes.HasLook("rubble"), Is.True, "หินถล่มจากขั้น D ต้องมีสีของตัวเอง");
            Assert.That(IsMagenta(PlaceholderMeshes.LookOf("rubble")), Is.False, "rubble ห้ามเป็นสีชมพูของ block ไม่รู้จัก");
        }

        [Test]
        public void ABlockThatIsStillUnknownStaysMagenta()
        {
            Assert.That(PlaceholderMeshes.HasLook("no_such_block"), Is.False);
            Assert.That(IsMagenta(PlaceholderMeshes.LookOf("no_such_block")), Is.True, "ของที่ยังไม่ได้ให้สีต้องเตือนแรงเหมือนเดิม");
        }

        static bool IsMagenta(Color32 color)
        {
            return color.r == (byte)255 && color.g == (byte)0 && color.b == (byte)255;
        }

        // ---- วางของบนดิน ----

        [Test]
        public void AFarmWithoutTheBlockListCannotBuildAnything()
        {
            Farm soil = SurfaceTests.NewFarm();
            Assert.That(soil.Placed, Is.Null, "ไม่ส่ง digging.json เข้าไป ก็ต้องไม่มีอะไรให้วางบนดิน");
            Assert.That(soil.Save().placed, Is.Empty, "เซฟต้องเขียน array ว่าง ไม่ใช่ null");
        }

        [Test]
        public void StoneInHandBecomesAWallOnLandAndAPathOnWater()
        {
            SurfaceMap map;
            Farm farm = GroundFarm(out map);
            Vector2Int land = Spot(map, SurfaceKind.Grass), water = Spot(map, SurfaceKind.Water);

            int wall = farm.Placed.BlockFor("stone", map.At(land.x, land.y));
            int path = farm.Placed.BlockFor("stone", map.At(water.x, water.y));
            Assert.That(wall, Is.GreaterThanOrEqualTo(0), "หินบนพื้นดินต้องวางเป็นกำแพงได้");
            Assert.That(path, Is.GreaterThanOrEqualTo(0), "หินบนน้ำต้องวางเป็นทางเดินได้เหมือนใต้ดิน");
            Assert.That(Digging().blocks[wall].id, Is.EqualTo("stone_wall"));
            Assert.That(Digging().blocks[path].id, Is.EqualTo("stone_path"));

            Assert.That(farm.Placed.BlockFor("copper", map.At(land.x, land.y)), Is.EqualTo(-1), "แร่ไม่วางเป็นกำแพง");
            Assert.That(farm.Placed.BlockFor("rubble", map.At(land.x, land.y)), Is.EqualTo(-1), "หินถล่มไม่ใช่ของให้ผู้เล่นวาง");
            Assert.That(farm.Placed.BlockFor(null, map.At(land.x, land.y)), Is.EqualTo(-1), "มือเปล่าไม่วางอะไร");
        }

        [Test]
        public void PlacingTakesTheStoneAndTakingItBackGivesItBack()
        {
            SurfaceMap map;
            Farm farm = GroundFarm(out map);
            Vector2Int land = Spot(map, SurfaceKind.Grass);
            int x = land.x, y = land.y;
            Inventory items = BagWith("stone", 3);
            string problem;

            Assert.That(farm.Placed.TryPlace(x, y, map.At(x, y), false, null, items, out problem), Is.True, problem);
            Assert.That(problem, Is.Null);
            Assert.That(items.Count("stone"), Is.EqualTo(2), "ใช้หินหนึ่งก้อน");
            Assert.That(farm.Placed.Count, Is.EqualTo(1));
            Assert.That(farm.Placed.IdAt(x, y), Is.EqualTo("stone_wall"));
            Assert.That(farm.Placed.IsSolid(x, y), Is.True, "กำแพงต้องบังทางเดิน");

            Assert.That(farm.Placed.TryRemove(x, y, items, out problem), Is.True, problem);
            Assert.That(items.Count("stone"), Is.EqualTo(3), "รื้อแล้วได้หินคืนหนึ่งก้อน");
            Assert.That(farm.Placed.Count, Is.Zero);
            Assert.That(farm.Placed.IsSolid(x, y), Is.False);
        }

        [Test]
        public void TheGameRefusesToBuildOnTilesThatAreNotOurs()
        {
            SurfaceMap map;
            Farm farm = GroundFarm(out map);
            Inventory items = BagWith("stone", 5);
            string problem;

            // นอกแผนที่คือผิว Outside (SurfaceMap.At คืน Outside ทุกช่องที่เกินขอบ)
            Vector2Int outside = new Vector2Int(-1, map.Size / 2);
            Assert.That(map.At(outside.x, outside.y).Kind, Is.EqualTo(SurfaceKind.Outside));
            Assert.That(farm.Placed.TryPlace(outside.x, outside.y, map.At(outside.x, outside.y), false, null, items, out problem), Is.False,
                "ห้ามวางนอกแผนที่ เพราะไฟล์เซฟจะกลายเป็นของเสีย");
            Assert.That(problem, Does.Contain("outside"));

            Vector2Int house = Spot(map, SurfaceKind.Building);
            Assert.That(farm.Placed.TryPlace(house.x, house.y, map.At(house.x, house.y), false, null, items, out problem), Is.False);
            Assert.That(problem, Does.Contain("building"));

            Vector2Int field = Spot(map, SurfaceKind.Field);
            Assert.That(farm.Placed.TryPlace(field.x, field.y, map.At(field.x, field.y), false, null, items, out problem), Is.False);
            Assert.That(problem, Does.Contain("field"), "วางทับแปลงผักไม่ได้ ไม่งั้นพืชที่ปลูกไว้หาย");
            Assert.That(items.Count("stone"), Is.EqualTo(5), "ช่องที่วางไม่ได้ ต้องไม่หักหิน");
        }

        [Test]
        public void TheGameRefusesTilesThatAreTakenOrMustStayOpen()
        {
            SurfaceMap map;
            Farm farm = GroundFarm(out map);
            Vector2Int land = Spot(map, SurfaceKind.Grass);
            Inventory items = BagWith("stone", 5);
            string problem;

            Assert.That(farm.Placed.TryPlace(land.x, land.y, map.At(land.x, land.y), false, null, items, out problem), Is.True, problem);
            Assert.That(farm.Placed.TryPlace(land.x, land.y, map.At(land.x, land.y), false, null, items, out problem), Is.False);
            Assert.That(problem, Is.EqualTo("something is already built here"));

            Assert.That(farm.Placed.TryPlace(land.x + 3, land.y, map.At(land.x + 3, land.y), true, null, items, out problem), Is.False);
            Assert.That(problem, Is.EqualTo("someone is standing here"), "วางทับหัวตัวเองไม่ได้");

            Assert.That(farm.Placed.TryPlace(land.x + 4, land.y, map.At(land.x + 4, land.y), false, (rx, ry) => rx == land.x + 4 && ry == land.y, items, out problem), Is.False);
            Assert.That(problem, Is.EqualTo("this tile must stay open"), "วางทับประตูทางลงไม่ได้ ไม่งั้นขึ้นมาจากอุโมงค์ไม่ได้");
            Assert.That(items.Count("stone"), Is.EqualTo(4), "ที่วางสำเร็จหนึ่งช่อง หายไปหนึ่งก้อน");
        }

        [Test]
        public void TakingBackABuildNeedsRoomInTheBag()
        {
            SurfaceMap map;
            Farm farm = GroundFarm(out map);
            Vector2Int land = Spot(map, SurfaceKind.Grass);
            farm.Placed.Restore(new[] { new FarmSave.Placed { x = land.x, y = land.y, block = "stone_wall" } });

            var full = new Inventory(Rules());
            for (int i = 0; i < full.SlotCount; i++) Assert.That(full.Add("stone", Rules().StackOf("stone")), Is.Zero);
            Assert.That(full.CanFit("stone", 1), Is.False, "ตั้งต้น: ทุกช่องเต็มด้วยหินที่ซ้อนสุดแล้ว");

            string problem;
            Assert.That(farm.Placed.TryRemove(land.x, land.y, full, out problem), Is.False, "กระเป๋าเต็มคือรื้อไม่ได้");
            Assert.That(problem, Does.Contain("no room"));
            Assert.That(farm.Placed.Count, Is.EqualTo(1), "รื้อไม่สำเร็จ กำแพงต้องยังอยู่ที่เดิม");
        }

        [Test]
        public void APlacedWorkbenchIsFoundFromFarEnough()
        {
            SurfaceMap map;
            Farm farm = GroundFarm(out map);
            Vector2Int land = Spot(map, SurfaceKind.Grass);
            Inventory items = BagWith("workbench", 1);
            string problem;

            Assert.That(farm.Placed.TryPlace(land.x, land.y, map.At(land.x, land.y), false, null, items, out problem), Is.True, problem);
            Assert.That(farm.Placed.IdAt(land.x, land.y), Is.EqualTo("workbench"));
            Assert.That(farm.Placed.IsNear("workbench", land.x, land.y, Digging().reach), Is.True);
            Assert.That(farm.Placed.IsNear("workbench", land.x, land.y + 4, Digging().reach), Is.False, "ไกลเกินเอื้อมคือใช้งานไม่ได้");
            Assert.That(farm.Placed.IsNear("stone_wall", land.x, land.y, Digging().reach), Is.False);
            Assert.That(items.Count("workbench"), Is.Zero, "โต๊ะงานหนึ่งชิ้นถูกใช้ไป");
        }

        [Test]
        public void BuildsSurviveASaveAndRestore()
        {
            SurfaceMap map;
            Farm farm = GroundFarm(out map);
            Vector2Int land = Spot(map, SurfaceKind.Grass), water = Spot(map, SurfaceKind.Water);
            Inventory items = BagWith("stone", 4);
            string problem;

            Assert.That(farm.Placed.TryPlace(land.x, land.y, map.At(land.x, land.y), false, null, items, out problem), Is.True, problem);
            Assert.That(farm.Placed.TryPlace(water.x, water.y, map.At(water.x, water.y), false, null, items, out problem), Is.True, problem);

            FarmSave save = farm.Save();
            Assert.That(save.placed.Length, Is.EqualTo(2));
            Assert.That(save.placed.Select(entry => entry.block).OrderBy(id => id, StringComparer.Ordinal), Is.EqualTo(new[] { "stone_path", "stone_wall" }));
            Assert.That(save.placed.Select(entry => entry.y), Is.EqualTo(save.placed.Select(entry => entry.y).OrderBy(v => v)), "ต้องเรียงตามแถว เซฟสองครั้งต้องได้ไฟล์เหมือนกัน");

            Farm reloaded = GroundFarm(out SurfaceMap again);
            reloaded.Restore(save, 0);
            Assert.That(reloaded.Placed.Count, Is.EqualTo(2));
            Assert.That(reloaded.Placed.IdAt(land.x, land.y), Is.EqualTo("stone_wall"));
            Assert.That(reloaded.Placed.IdAt(water.x, water.y), Is.EqualTo("stone_path"));
        }

        [Test]
        public void ASaveFromBeforeThisUpdateHasNoBuilds()
        {
            Farm farm = GroundFarm(out SurfaceMap map);
            farm.Restore(new FarmSave { crops = new string[0], soil = new FarmSave.Plot[0], picked = new FarmSave.Pick[0] }, 0);
            Assert.That(farm.Placed.Count, Is.Zero, "เซฟเก่าที่ไม่มีฟิลด์ placed ต้องอ่านเป็นไม่ได้วางอะไรไว้ ไม่ใช่พัง");
        }

        [Test]
        public void ABuildWhoseBlockWasDeletedFromFileIsSkipped()
        {
            Farm farm = GroundFarm(out SurfaceMap map);
            farm.Placed.Restore(new[]
            {
                new FarmSave.Placed { x = 3, y = 3, block = "stone_wall" },
                new FarmSave.Placed { x = 4, y = 3, block = "glass_pane" },
                null
            });
            Assert.That(farm.Placed.Count, Is.EqualTo(1), "block ที่ digging.json ไม่มีแล้ว ต้องข้ามไป");
            Assert.That(farm.Placed.IdAt(3, 3), Is.EqualTo("stone_wall"));
        }

        [Test]
        public void TheSaveRejectsBuildsOutsideTheMap()
        {
            Farm farm = GroundFarm(out SurfaceMap map);
            FarmSave save = farm.Save();
            save.placed = new[] { new FarmSave.Placed { x = map.Size, y = 0, block = "stone_wall" } };
            Assert.Throws<FormatException>(() => save.Check(farm), "ตำแหน่งนอกแผนที่ไม่ต้องมีในไฟล์เซฟ");
        }

        [Test]
        public void PlacedBlocksAreDrawnWithTheirSideFacesTowardsTheCamera()
        {
            SurfaceMap map;
            Farm farm = GroundFarm(out map);
            Vector2Int land = Spot(map, SurfaceKind.Grass);
            farm.Placed.Restore(new[] { new FarmSave.Placed { x = land.x, y = land.y, block = "stone_wall" } });

            MeshData mesh = SurfaceView.Builds(farm);
            Assert.That(mesh.Vertices.Count, Is.EqualTo(16), "ก้อนหนึ่งช่อง = ตะกอนพื้น 1 + ผนัง 2 + ฝาบน 1 = สี่แผ่น");
            Assert.That(mesh.Triangles.Count % 6, Is.Zero);

            // ฝาบนต้องอยู่สูงกว่าพื้นจริง ไม่งั้นจะแบนเป็นแผ่น (อาการที่เจ้าของโปรเจกต์เห็น)
            float baseY = mesh.Vertices[0].y, capLowest = Mathf.Min(Mathf.Min(mesh.Vertices[12].y, mesh.Vertices[13].y), Mathf.Min(mesh.Vertices[14].y, mesh.Vertices[15].y));
            Assert.That(capLowest - baseY, Is.GreaterThanOrEqualTo(0.5f), "ฝาบนของก้อนต้องถูกยกขึ้น ไม่ใช่วาดแหมอบกับพื้น");
            Assert.That(Mathf.Max(mesh.Vertices[14].y, mesh.Vertices[15].y) - baseY, Is.GreaterThan(1f), "ก้อนต้องกินที่แนวตั้งมากกว่าความสูงของช่อง iso ตัวเอง");
            for (int corner = 0; corner + 2 < mesh.Triangles.Count; corner += 3)
            {
                Vector3 a = mesh.Vertices[mesh.Triangles[corner]];
                Vector3 b = mesh.Vertices[mesh.Triangles[corner + 1]];
                Vector3 c = mesh.Vertices[mesh.Triangles[corner + 2]];
                double turn = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
                Assert.That(turn < 0, Is.True, "สามเหลี่ยมที่ " + corner + " ไม่ได้เรียงตามเข็มนาฬิกามองจากหน้าจอ Unity จะ cull ทิ้ง ก้อนจะแบน");
            }
        }

        // ---- ต้องถือเครื่องมือจริง (คำถามว่าทำไมขุดได้ทั้งที่ไม่ได้ถืออะไร) ----

        [Test]
        public void NothingIsDiggableWithoutAToolInTheHand()
        {
            Crafting crafting = Craft();
            DiggingConfig digging = Digging();
            DiggingConfig.Dig softest = digging.dig.First(rule => rule.tier == 0);

            // playtest รอบสอง: มือเปล่าขุดอะไรไม่ได้เลย แม้แต่ของ tier 0 แบบ Minecraft และ Terraria
            Assert.That(crafting.DigProblem(softest, new Inventory(Rules())), Does.Contain("no pickaxe"),
                "ไม่มีสิ่วในกระเป๋าต้องบอกให้ไปคราฟต์ ไม่ใช่บอกว่ามือเปล่าขุดได้");
            Assert.That(crafting.DigProblem(softest, BagWith("stone", 4)), Does.Contain("no pickaxe"), "มีแต่หินในกระเป๋า = ไม่มีสิ่ว ต้องบอกให้ไปคราฟต์");
            Assert.That(crafting.DigProblem(softest, BagWith("turnip", 2)), Does.Contain("no pickaxe"));

            // ถือเครื่องมือแล้ว ของ tier 0 คือขุดได้ทันที
            CraftingConfig.Tool weakest = SurfaceTests.Read<CraftingConfig>("crafting.json").tools.OrderBy(tool => tool.tier).First();
            Assert.That(crafting.DigProblem(softest, BagWith(weakest.id, 1)), Is.Null, "ถือสิ่วอ่อนสุดก็ขุดของ tier 0 ได้");
        }

        [Test]
        public void ANewWorldIsLeftHoldingItsPickaxe()
        {
            var items = new Inventory(Rules());
            Assert.That(items.SelectFirstTool(Rules().IsTool), Is.False, "กระเป๋าเปล่าคือการไม่มีอะไรในมือ");

            foreach (KeyValuePair<string, int> grant in Rules().StartingItems()) items.Add(grant.Key, grant.Value);
            Assert.That(items.SelectFirstTool(Rules().IsTool), Is.True);
            Assert.That(Rules().IsTool(items.Held), Is.True, "โลกใหม่ต้องเริ่มด้วยการถือเครื่องมือ ไม่ใช่ช่องแรกที่เป็นหิน");
            Assert.That(new Crafting(SurfaceTests.Read<CraftingConfig>("crafting.json"), Digging(), SurfaceTests.Read<FarmingConfig>("farming.json"))
                .DigProblem(Digging().dig.First(rule => rule.tier == 0), items), Is.Null, "กดขุดครั้งแรกต้องได้ผล");
        }

        [Test]
        public void HoldingTheRightPickaxeLetsThroughAndTheWrongOneDoesNot()
        {
            Crafting crafting = Craft();
            DiggingConfig.Dig needsTool = Digging().dig.OrderByDescending(rule => rule.tier).First();
            CraftingConfig.Tool weakest = crafting.WeakestToolFor(needsTool.tier);
            Assert.That(needsTool.tier, Is.GreaterThan(0), "ต้องมีของที่ต้องใช้สิ่วใน digging.json");
            Assert.That(crafting.DigProblem(needsTool, BagWith(weakest.id, 1)), Is.Null, "ถือสิ่วที่แข็งพอแล้ว ต้องขุดได้");
            Assert.That(crafting.DigProblem(needsTool, new Inventory(Rules())), Does.Contain("no pickaxe"));
            Assert.That(crafting.HasAnyTool(BagWith("stone", 4)), Is.False);
            Assert.That(crafting.HasAnyTool(BagWith("copper_pickaxe", 1)), Is.True);

            // สิ่วที่อ่อนที่สุดใน crafting.json ต้องยังอ่อนเกินสำหรับของชิ้น hardest ถึงจะทดสอบต่อได้
            CraftingConfig.Tool softest = SurfaceTests.Read<CraftingConfig>("crafting.json").tools.OrderBy(tool => tool.tier).First();
            Assert.That(softest.tier < needsTool.tier, Is.True, "สิ่วอ่อนสุดต้องยังขุดของชิ้นนี้ไม่ได้ จึงจะทดสอบต่อได้");
            Assert.That(crafting.DigProblem(needsTool, BagWith(softest.id, 1)), Does.Contain("too soft"));
        }

        [Test]
        public void TheGameTellsYouThatDiggingByHandIsSlow()
        {
            Crafting crafting = Craft();
            Assert.That(crafting.SlowHandsHint(new Inventory(Rules())), Is.Null, "ไม่มีสิ่วในกระเป๋า อย่าเพิ่งชวนถือสิ่ว");
            Assert.That(crafting.SlowHandsHint(BagWith("stone", 4)), Is.Null, "มีแต่หินในกระเป๋า = ไม่มีอะไรให้ถือจริง ๆ");

            Inventory hasPick = BagWith("stone", 4);
            Assert.That(hasPick.Add("copper_pickaxe", 1), Is.Zero);
            Assert.That(crafting.SlowHandsHint(hasPick), Does.Contain("copper_pickaxe").And.Contain("Hands dig nothing"), "มีสิ่วในกระเป๋าแต่ไม่ได้ถือ ต้องเตือน");

            Assert.That(crafting.SlowHandsHint(BagWith("copper_pickaxe", 1)), Is.Null, "ถือสิ่วอยู่แล้ว ไม่ต้องเตือน");
        }

        // ---- ของที่โลกใหม่ให้ ----

        [Test]
        public void ANewWorldStartsWithTheToolTheRulesNowRequire()
        {
            KeyValuePair<string, int>[] kit = Rules().StartingItems().ToArray();
            Assert.That(kit.Length, Is.GreaterThanOrEqualTo(1), "items.json ต้องมี starting ไม่งั้นโลกใหม่ขุดอะไรไม่ได้เลย");
            Assert.That(kit.Any(grant => grant.Key == "copper_pickaxe"), Is.True, "ต้องเริ่มด้วยสิ่ว เพราะเกมไม่เลือกเครื่องมือในกระเป๋าให้อีกแล้ว");
            foreach (KeyValuePair<string, int> grant in kit)
                Assert.That(Rules().IsKnown(grant.Key), Is.True, "starting ต้องอ้างของที่มีจริง: " + grant.Key);
        }

        [Test]
        public void AStartingItemThatDoesNotExistIsAConfigProblem()
        {
            var config = SurfaceTests.Read<ItemConfig>("items.json");
            config.starting = new[] { new ItemConfig.Grant { item = "diamond_pickaxe", count = 1 } };
            string joined = string.Join("; ", new ItemRules(config)
                .CrossProblems(Digging(), SurfaceTests.Read<CraftingConfig>("crafting.json"), SurfaceTests.Read<FarmingConfig>("farming.json"), SurfaceTests.Read<SurvivalConfig>("survival.json")));
            Assert.That(joined, Does.Contain("diamond_pickaxe"), "ของตั้งต้นที่ไม่มีในทะเบียนของต้องฟ้อง");
        }

        [Test]
        public void AStartingCountThatIsRidiculousIsAConfigProblem()
        {
            var config = SurfaceTests.Read<ItemConfig>("items.json");
            config.starting = new[] { new ItemConfig.Grant { item = "copper_pickaxe", count = 5000 } };
            Assert.That(string.Join("; ", ItemRules.ShapeProblems(config)), Does.Contain("starting.copper_pickaxe.count"), "ของตั้งต้นต้องไม่เยอะเกินช่องในกระเป๋า");
        }
    }
}
