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
    /// หัวข้อ 13.1 (ใหม่สุด ชนะทุกหัวข้อ): ไม่มีการขุดบล็อก
    /// หินและแร่เป็นวัตถุที่ตั้งบนพื้น ทุบแล้วของตก ผนังทุบไม่ได้ทั้งบนดินและใต้ดิน
    /// ระบบเดิมไม่ได้ถูกลบ แต่ปิดผ่าน digging.json และ survival.json ตามที่เจ้าของโปรเจกต์เลือกไว้
    /// </summary>
    public class StageS1Tests
    {
        const long Seed = 20261223;
        const int AnyTool = 99;

        sealed class Sink : ILogSink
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

        [SetUp]
        public void SetUp()
        {
            GameLog.Shutdown();
            GameLog.Configure(LogSettings.FromFile(new LogSettingsFile(), new List<string>()), new Sink());
        }

        [TearDown]
        public void TearDown()
        {
            GameLog.Shutdown();
        }

        /// <summary>โลกจริงจากไฟล์จริง ในโหมดจริงของหัวข้อ 13 (wallsBreakable เป็น false ในไฟล์)</summary>
        static EditedUnderground ShippedGround()
        {
            return DiggingTests.Ground(SurfaceTests.Read<DiggingConfig>("digging.json"));
        }

        // ---------- ค่าที่ shipped ----------

        [Test]
        public void TheShippedFilesSayWallsCannotBeBrokenAndNothingCollapses()
        {
            DiggingConfig digging = SurfaceTests.Read<DiggingConfig>("digging.json");
            Assert.That(digging.wallsBreakable, Is.False, "หัวข้อ 13.1: ผนังทุบไม่ได้");

            HollowChoir.Survival.SurvivalConfig survival = SurvivalHarness.Shipped();
            Assert.That(survival.caveIn.enabled, Is.False, "ไม่มีโพรงที่ผู้เล่นเจาะเอง จึงไม่มีโพรงถล่มใน V0.1");
            Assert.That(new HollowChoir.Survival.SurvivalConfig.CaveInRules().enabled, Is.True, "ระบบเดิมยังไม่ลบ ตั้งค่า default ไว้ที่เดิม");
        }

        [Test]
        public void EveryOreHasAnObjectTileStandingOnTheFloor()
        {
            UndergroundConfig world = SurfaceTests.Read<UndergroundConfig>("underground.json");
            TileSetConfig tiles = SurfaceTests.Read<TileSetConfig>("underground_tiles.json");
            DiggingConfig digging = SurfaceTests.Read<DiggingConfig>("digging.json");

            foreach (UndergroundConfig.Ore ore in world.ores)
            {
                TileSetConfig.Tile node = tiles.tiles.FirstOrDefault(t => t.id == ore.id);
                Assert.That(node, Is.Not.Null, "แร่ " + ore.id + " ต้องมีไทล์ก้อนแร่เป็นของตัวเอง");
                Assert.That(node.on, Does.Contain("ore_" + ore.id), "ก้อนแร่ต้องวางบนช่องแร่ของแร่นั้น");
                Assert.That(node.solid, Is.True, "ก้อนแร่ต้องเดินผ่านไม่ได้ จนกว่าจะทุบ");

                TileSetConfig.Tile boulder = tiles.tiles.FirstOrDefault(t => t.id == "boulder");
                Assert.That(boulder.on, Does.Contain("floor"), "หินธรรมดาตั้งบนพื้นที่เดินได้");
                Assert.That(digging.dig.Any(rule => rule.id == "boulder" && !string.IsNullOrEmpty(rule.loot)), Is.True, "หินต้องให้ของผ่านตาราง loot");
            }
        }

        [Test]
        public void EveryObjectInTheShippedTileSetHasItsOwnColour()
        {
            // หัวข้อ 13.1 ทำให้ "ทุบอะไรได้บ้าง" ต้องมองออกที่หน้าจอ ไม่ใช่ลองคลิกสุ่ม
            TileSetConfig tiles = SurfaceTests.Read<TileSetConfig>("underground_tiles.json");
            string[] objects = tiles.tiles
                .Where(t => t.solid || Math.Max(1, t.width) * Math.Max(1, t.height) > 1)
                .Select(t => t.id).ToArray();

            Assert.That(objects, Does.Contain("boulder").And.Contain("copper").And.Contain("iron").And.Contain("echo_crystal"));
            foreach (string id in objects)
                Assert.That(PlaceholderMeshes.HasObjectLook(id), Is.True, "วัตถุ " + id + " ยังไม่ได้เลือกสี จึงจะกลายเป็นสีวัตถุทั่วไป");
        }

        // ---------- กติกาใหม่ ----------

        [Test]
        public void SolidRockRefusesAndTellsThePlayerWhatToDoInstead()
        {
            EditedUnderground ground = ShippedGround();
            (int x, int y, GroundTile rock) = DiggingTests.Find(ground, t => t.Macro.Terrain == TerrainKind.Rock && !t.Tile.IsObject);
            int before = ground.Edits.Version;

            Assert.That(ground.Breakable(rock), Is.False);
            Assert.That(ground.BreakProblem(rock), Is.EqualTo(DiggingConfig.WallsIntact));
            Assert.That(Assert.Throws<InvalidOperationException>(() => ground.Dig(x, y, rock, AnyTool, new Inventory())).Message,
                Is.EqualTo(DiggingConfig.WallsIntact));
            Assert.That(ground.Edits.Version, Is.EqualTo(before), "ถูกปฏิเสธต้องไม่แก้โลกเลย");
        }

        [Test]
        public void TheEdgeOfTheWorldHasItsOwnRefusal()
        {
            EditedUnderground ground = ShippedGround();
            GroundTile edge = ground.SurfaceAt(600, 0);

            Assert.That(edge.Macro.Terrain, Is.EqualTo(TerrainKind.Bedrock));
            Assert.That(ground.BreakProblem(edge), Is.Not.EqualTo(DiggingConfig.WallsIntact), "ขอบโลกไม่ใช่ว่านำไปทุบต่อได้ ต้องบอกคนละเหตุผล");
        }

        [Test]
        public void AnOreNodeBlocksTheWayUntilItIsSmashed()
        {
            EditedUnderground ground = ShippedGround();
            var bag = new Inventory();
            (int x, int y, GroundTile node) = DiggingTests.Find(ground, t => t.Macro.Ore != MacroTile.None);
            string ore = ground.World.Config.ores[node.Macro.Ore].id;

            Assert.That(node.Walkable, Is.False, "ก้อนแร่ตั้งอยู่ เดินผ่านไม่ได้");
            Assert.That(ground.BreakProblem(node), Is.Null, "ก้อนแร่คือสิ่งที่ทุบได้");

            Assert.That(ground.Dig(x, y, node, AnyTool, bag), Is.EqualTo(new[] { (x, y) }));
            Assert.That(bag.Count(ore), Is.GreaterThanOrEqualTo(1));
            Assert.That(DiggingTests.TileAt(ground, x, y).Walkable, Is.True, "ทุบแล้วต้องเดินผ่านช่องนั้นได้");
        }

        [Test]
        public void ABoulderIsTheNewSourceOfStone()
        {
            EditedUnderground ground = ShippedGround();
            var bag = new Inventory();
            (int x, int y, GroundTile boulder) = DiggingTests.Find(ground, t => t.Tile.Id == "boulder");

            Assert.That(boulder.Walkable, Is.False);
            Assert.That(ground.Dig(x, y, boulder, AnyTool, bag), Is.EqualTo(new[] { (x, y) }));
            Assert.That(bag.Count("stone"), Is.GreaterThanOrEqualTo(1), "หินบนพื้นคือแหล่งหินของ V0.1 แทนการขุดผนัง");
            Assert.That(DiggingTests.TileAt(ground, x, y).Walkable, Is.True);
        }

        [Test]
        public void TheOldModeStillWorksWhenTheFileOpensTheWallsAgain()
        {
            // ระบบเดิมไม่ได้ถูกลบ (หัวข้อ 12) บทหน้าที่ให้ผนังทุบได้เปิดกลับได้ด้วยการแก้ไฟล์ไฟล์เดียว
            DiggingConfig config = SurfaceTests.Read<DiggingConfig>("digging.json");
            config.wallsBreakable = true;
            EditedUnderground ground = DiggingTests.Ground(config);
            var bag = new Inventory();
            (int x, int y, GroundTile rock) = DiggingTests.Find(ground, t => t.Macro.Terrain == TerrainKind.Rock && !t.Tile.IsObject);

            Assert.That(ground.BreakProblem(rock), Is.Null);
            Assert.That(ground.Dig(x, y, rock, AnyTool, bag), Is.EqualTo(new[] { (x, y) }));
            Assert.That(bag.Count("stone"), Is.EqualTo(1));
        }

        [Test]
        public void AWorldWhereNothingCanBeBroken_IsRejected()
        {
            DiggingConfig config = SurfaceTests.Read<DiggingConfig>("digging.json");
            config.dig = config.dig.Where(rule => rule.id == DiggingConfig.Rock).ToArray();

            List<string> problems = config.Validate(UndergroundPlayTests.ShippedWorld(Seed));
            Assert.That(problems, Does.Contain("wallsBreakable is off, so dig needs at least one object tile entry"));
        }

        // ---------- ผลต่อการเล่นจริง ----------

        [Test]
        public void StoneAndOreAreReachableOnFootFromTheVillageStairs()
        {
            // หัวข้อ 13.1 ตัดทางลัดที่ผู้เล่นขุดเองทิ้ง ของทุกอย่างต้องเดินถึงไม่งั้นโลกจะไร้ความหมาย
            EditedUnderground ground = ShippedGround();
            int chunks = 5, size = ground.World.Config.chunkSize, side = chunks * size, half = side / 2;
            var walkable = new bool[side, side];
            var node = new bool[side, side];
            var boulder = new bool[side, side];

            for (int cy = -chunks / 2; cy <= chunks / 2; cy++)
            {
                for (int cx = -chunks / 2; cx <= chunks / 2; cx++)
                {
                    ChunkCoord coord = new ChunkCoord(cx, cy);
                    GroundTile[] tiles = ground.Apply(ground.World.GenerateChunk(coord));
                    for (int y = 0; y < size; y++)
                    {
                        for (int x = 0; x < size; x++)
                        {
                            int gx = (cx + chunks / 2) * size + x, gy = (cy + chunks / 2) * size + y;
                            GroundTile here = tiles[y * size + x];
                            walkable[gx, gy] = here.Walkable;
                            node[gx, gy] = here.Macro.Ore != MacroTile.None;
                            boulder[gx, gy] = here.Tile.Id == "boulder";
                        }
                    }
                }
            }

            var seen = new bool[side, side];
            var queue = new Queue<(int x, int y)>();
            queue.Enqueue((half, half)); // ช่อง 0,0 ลานบันไดบ้าน
            seen[half, half] = true;
            int ore = 0, stones = 0;

            while (queue.Count > 0)
            {
                (int x, int y) = queue.Dequeue();
                for (int d = 0; d < 4; d++)
                {
                    int nx = x + (d == 0 ? 1 : d == 1 ? -1 : 0), ny = y + (d == 2 ? 1 : d == 3 ? -1 : 0);
                    if (nx < 0 || ny < 0 || nx >= side || ny >= side || seen[nx, ny]) continue;

                    if (walkable[nx, ny])
                    {
                        seen[nx, ny] = true;
                        queue.Enqueue((nx, ny));
                        continue;
                    }

                    if (node[nx, ny] || boulder[nx, ny])
                    {
                        seen[nx, ny] = true;
                        if (node[nx, ny]) ore++;
                        else stones++;
                        queue.Enqueue((nx, ny)); // ทุบแล้วเดินต่อได้ จึงนับเป็นทางที่ไปต่อได้
                    }
                }
            }

            Assert.That(ore, Is.GreaterThanOrEqualTo(8), "รอบบ้านต้องมีก้อนแร่ให้ทุบอย่างน้อย " + 8 + " จุด เดินถึงโดยไม่ต้องขุด");
            Assert.That(stones, Is.GreaterThanOrEqualTo(6), "ต้องมีหินให้ทุบเอาหินภายในระยะที่เดินถึงจากบันได");
        }

        [Test]
        public void TheOnScreenHelpUsesTheSameVerbAsTheRefusal()
        {
            string help = PlayText.UndergroundHelp.ToLower();
            Assert.That(help, Does.Contain("smash"), "ข้อความช่วยบนจอสอนกริยาไม่ตรงกับที่เกมตอบตอนปฏิเสธ");
            Assert.That(help, Does.Contain("floor"), "ต้องบอกว่าอะไรคือสิ่งที่ทุบได้ (ของที่ตั้งบนพื้น)");
            Assert.That(help.Contains("dig"), Is.False, "ห้ามสอนให้ขุดอีก หัวข้อ 13.1");
            Assert.That(PlayText.SurfaceHelp.ToLower().Contains("dig"), Is.False, "บนดินก็ไม่มีอะไรให้ขุดแล้ว");
        }
    }
}
