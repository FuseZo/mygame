using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HollowChoir.Game;
using HollowChoir.Logging;
using HollowChoir.Progression;
using HollowChoir.Survival;
using HollowChoir.World;
using NUnit.Framework;
using UnityEngine;

namespace HollowChoir.Tests
{
    public class DiggingTests
    {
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

        const long Seed = 20261223;
        const int Wall = 0;
        const int Path = 1;
        const int AnyTool = 99;

        // แผนที่ตั้งต้นไม่ถูกแก้โดยการขุด จึงใช้ร่วมกันทุกเทสต์ได้
        static UndergroundWorld _world;

        MemorySink _log;
        string _directory;
        EditedUnderground _ground;
        Inventory _items;
        Farm _farm;
        WorldClock _clock;

        [SetUp]
        public void SetUp()
        {
            GameLog.Shutdown();
            _log = new MemorySink();
            GameLog.Configure(LogSettings.FromFile(new LogSettingsFile(), new List<string>()), _log);
            _directory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "hollow-choir-saves-" + Guid.NewGuid().ToString("N"));
            _ground = Ground();
            _items = new Inventory();
            _farm = SurfaceTests.NewFarm();
            _clock = new WorldClock(10);
        }

        [TearDown]
        public void TearDown()
        {
            GameLog.Shutdown();
            if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
        }

        // ชุดนี้ทดสอบ "กลไก" การทุบ/ขุด จึงเปิด wallsBreakable ไว้โหมดเดิม
        // ค่าจริงใน digging.json เป็น false ตามหัวข้อ 13.1 และมีเทสต์ใน StageS1Tests เฝ้าไว้
        static DiggingConfig Config()
        {
            return GroundConfig(read: true);
        }

        static DiggingConfig GroundConfig(bool read)
        {
            DiggingConfig config = read
                ? JsonUtility.FromJson<DiggingConfig>(File.ReadAllText(System.IO.Path.Combine(Application.streamingAssetsPath, "Config", "digging.json")))
                : new DiggingConfig();
            config.wallsBreakable = true;
            return config;
        }

        internal static EditedUnderground Ground(DiggingConfig config = null)
        {
            _world = _world ?? UndergroundPlayTests.ShippedWorld(Seed);
            return new EditedUnderground(_world, config ?? Config());
        }

        internal static GroundTile TileAt(EditedUnderground ground, int x, int y)
        {
            int size = ground.World.Config.chunkSize;
            ChunkCoord chunk = ChunkCoord.Containing(x, y, size);
            return ground.Apply(ground.World.GenerateChunk(chunk))[(y - chunk.Y * size) * size + x - chunk.X * size];
        }

        /// <summary>ช่องแรกที่ตรงเงื่อนไข ไล่จากกลางแผนที่ออกไป</summary>
        internal static (int x, int y, GroundTile tile) Find(EditedUnderground ground, Func<GroundTile, bool> matches, Func<int, int, bool> where = null)
        {
            int size = ground.World.Config.chunkSize;
            for (int ring = 0; ring < 14; ring++)
            {
                for (int cy = -ring; cy <= ring; cy++)
                {
                    for (int cx = -ring; cx <= ring; cx++)
                    {
                        if (Math.Max(Math.Abs(cx), Math.Abs(cy)) != ring) continue;
                        GroundTile[] tiles = ground.Apply(ground.World.GenerateChunk(new ChunkCoord(cx, cy)));
                        for (int i = 0; i < tiles.Length; i++)
                        {
                            int x = cx * size + i % size, y = cy * size + i / size;
                            if (matches(tiles[i]) && (where == null || where(x, y))) return (x, y, tiles[i]);
                        }
                    }
                }
            }

            throw new InvalidOperationException("The world has no such tile");
        }

        (int x, int y, GroundTile tile) Find(Func<GroundTile, bool> matches, Func<int, int, bool> where = null)
        {
            return Find(_ground, matches, where);
        }

        static bool IsPlainRock(GroundTile tile)
        {
            return tile.Macro.Terrain == TerrainKind.Rock && tile.Macro.Ore == MacroTile.None && !tile.Tile.IsObject;
        }

        // ---------- ขุด ----------

        [Test]
        public void DiggingRock_OpensTheTile_AndLeavesTheOriginalMapAlone()
        {
            (int x, int y, GroundTile rock) = Find(IsPlainRock, (tx, ty) => tx < 0 && ty < 0);
            ushort[] before = _world.GenerateChunk(ChunkCoord.Containing(x, y, 32)).Tiles;

            Assert.That(_ground.Dig(x, y, rock, AnyTool, _items), Is.EqualTo(new[] { (x, y) }));

            GroundTile after = TileAt(_ground, x, y);
            Assert.That(after.Walkable, Is.True);
            Assert.That(after.Macro.Biome, Is.EqualTo(rock.Macro.Biome));
            Assert.That(_ground.RuleFor(x, y, after), Is.Null);
            Assert.That(_items.Items, Is.EquivalentTo(new Dictionary<string, int> { { "stone", 1 } }));
            Assert.That(_world.MacroAt(x, y).Terrain, Is.EqualTo(TerrainKind.Rock));
            Assert.That(_world.GenerateChunk(ChunkCoord.Containing(x, y, 32)).Tiles, Is.EqualTo(before));
        }

        [Test]
        public void DiggingOre_GivesThatOre_AndRemovesIt()
        {
            for (int ore = 0; ore < _world.Config.ores.Length; ore++)
            {
                // หัวข้อ 13.1: แร่คือก้อนแร่ที่ตั้งบนพื้นที่หาเจอจาก Macro.Ore เหมือนเดิม
                (int x, int y, GroundTile tile) = Find(t => t.Macro.Ore == ore);
                _ground.Dig(x, y, tile, AnyTool, _items);
                Assert.That(_items.Count(_world.Config.ores[ore].id), Is.GreaterThanOrEqualTo(1), "ตาราง loot ให้ได้มากกว่าหนึ่งชิ้น");
                Assert.That(TileAt(_ground, x, y).Macro.Ore, Is.EqualTo(MacroTile.None));
            }

            Assert.That(_items.Count("stone"), Is.Zero);
        }

        [Test]
        public void DiggingABigObject_RemovesAllOfIt_AlsoAcrossChunkBorders()
        {
            // ซากรถถังที่คร่อมสอง chunk ขุดจากชิ้นที่ไม่ใช่มุมเริ่มต้น
            (int x, int y, GroundTile part) = Find(t => t.Tile.Id == "tank_wreck" && t.Tile.PartX == 2 && t.Tile.PartY == 1, (tx, ty) => (tx & 31) < 2);
            List<(int x, int y)> changed = _ground.Dig(x, y, part, AnyTool, _items);

            Assert.That(changed.Distinct().Count(), Is.EqualTo(6));
            Assert.That(changed.Select(c => ChunkCoord.Containing(c.x, c.y, 32)).Distinct().Count(), Is.GreaterThan(1));
            foreach ((int cx, int cy) in changed)
            {
                Assert.That(_world.Tiles[_world.GenerateChunk(ChunkCoord.Containing(cx, cy, 32)).Tiles[(cy & 31) * 32 + (cx & 31)]].Id, Is.EqualTo("tank_wreck"));
                Assert.That(TileAt(_ground, cx, cy).Walkable, Is.True);
            }

            Assert.That(_items.Count("scrap"), Is.EqualTo(5));
        }

        [Test]
        public void DiggingAnObject_KeepsWhatWasAlreadyDugOrBuiltUnderIt()
        {
            // เซฟเก่าที่แผนที่เปลี่ยนไป: วัตถุโผล่มาทับช่องที่ผู้เล่นเคยขุดและสร้างกำแพงไว้
            (int x, int y, GroundTile part) = Find(t => t.Tile.Id == "tank_wreck" && t.Tile.PartX == 0 && t.Tile.PartY == 0);
            _ground.Edits.Set(x + 1, y, new TileEdit(false, Wall + 1));
            _ground.Edits.Set(x + 2, y, new TileEdit(true, Wall + 1));

            Assert.That(_ground.Dig(x, y, part, AnyTool, _items).Count, Is.EqualTo(5));
            Assert.That(TileAt(_ground, x + 1, y).Block, Is.SameAs(_ground.Config.blocks[Wall]));
            Assert.That(TileAt(_ground, x + 2, y).Block, Is.SameAs(_ground.Config.blocks[Wall]));
        }

        [Test]
        public void TheOreNode_IsTheObjectThatHoldsTheOre()
        {
            // หัวข้อ 13.1: แต่ก่อนแร่ซ่อนอยู่ในผนังใต้วัตถุ ตอนนี้ก้อนแร่คือวัตถุนั้นเอง
            // กติกาที่ต้อง stays เหมือนเดิม: กฎของช่องคือกฎของแร่นั้น ได้แร่ตอนทุบ และเหลือพื้นที่เดินได้
            (int x, int y, GroundTile node) = Find(t => t.Macro.Ore != MacroTile.None && t.Tile.IsObject);
            string ore = _world.Config.ores[node.Macro.Ore].id;
            DiggingConfig.Dig rule = _ground.RuleFor(x, y, node);

            Assert.That(rule.id, Is.EqualTo(ore), "ก้อนแร่ต้องตัดสินด้วยกฎของแร่ชนิดนั้น ไม่ใช่กฎหิน");
            Assert.That(_ground.Dig(x, y, node, AnyTool, _items).Count, Is.EqualTo(1));
            Assert.That(_items.Count(ore), Is.GreaterThanOrEqualTo(1));

            GroundTile after = TileAt(_ground, x, y);
            Assert.That(after.Walkable, Is.True, "ทุบก้อนแร่แล้วต้องเดินผ่านช่องนั้นได้");
            Assert.That(after.Macro.Ore, Is.EqualTo(MacroTile.None));
        }

        [Test]
        public void FloorWaterAndBedrock_CannotBeDug()
        {
            var nothing = new[]
            {
                Find(t => t.Macro.Terrain == TerrainKind.Floor && !t.Tile.IsObject), Find(t => t.Macro.Terrain == TerrainKind.Water),
                (x: 600, y: 0, tile: _ground.SurfaceAt(600, 0))
            };
            Assert.That(nothing[2].tile.Macro.Terrain, Is.EqualTo(TerrainKind.Bedrock));
            foreach ((int x, int y, GroundTile tile) in nothing)
            {
                Assert.That(_ground.RuleFor(x, y, tile), Is.Null);
                Assert.Throws<InvalidOperationException>(() => _ground.Dig(x, y, tile, AnyTool, _items));
            }

            Assert.That(_ground.Edits.Version, Is.Zero);
        }

        // ---------- สร้าง ----------

        [Test]
        public void AWall_CostsStone_BlocksTheWay_AndGivesTheStoneBackWhenDug()
        {
            (int x, int y, GroundTile rail) = Find(t => t.Tile.Id == "rail_straight");
            _items.Add("stone", 1);

            Assert.That(_ground.TryBuild(x, y, rail, Wall, false, _items, out string problem), Is.True, problem);
            GroundTile wall = TileAt(_ground, x, y);
            Assert.That(wall.Walkable, Is.False);
            Assert.That(_items.Count("stone"), Is.Zero);

            _ground.Dig(x, y, wall, AnyTool, _items);
            GroundTile after = TileAt(_ground, x, y);
            Assert.That(after.Walkable, Is.True);
            Assert.That(after.Tile, Is.SameAs(rail.Tile)); // รางที่อยู่ข้างใต้ต้องกลับมา
            Assert.That(_items.Count("stone"), Is.EqualTo(1));
        }

        [Test]
        public void AWall_OnDugGround_LeavesDugGroundWhenRemoved()
        {
            (int x, int y, GroundTile rock) = Find(IsPlainRock);
            _ground.Dig(x, y, rock, AnyTool, _items);
            Assert.That(_ground.TryBuild(x, y, TileAt(_ground, x, y), Wall, false, _items, out _), Is.True);
            _ground.Dig(x, y, TileAt(_ground, x, y), AnyTool, _items);
            Assert.That(TileAt(_ground, x, y).Walkable, Is.True);
            Assert.That(_items.Count("stone"), Is.EqualTo(1)); // ขุดได้ 1 ใช้ 1 ได้คืน 1
        }

        [Test]
        public void APath_MakesWaterWalkable_UntilItIsDug()
        {
            (int x, int y, GroundTile water) = Find(t => t.Macro.Terrain == TerrainKind.Water);
            Assert.That(water.Walkable, Is.False);
            _items.Add("stone", 1);
            Assert.That(_ground.TryBuild(x, y, water, Path, true, _items, out string problem), Is.True, problem);
            Assert.That(TileAt(_ground, x, y).Walkable, Is.True);
            _ground.Dig(x, y, TileAt(_ground, x, y), AnyTool, _items);
            Assert.That(TileAt(_ground, x, y).Walkable, Is.False);
        }

        [Test]
        public void Building_IsRefusedWithAReason_AndTakesNothing()
        {
            (int x, int y, GroundTile tile) floor = Find(t => t.Walkable, (x, y) => x > 3);
            (int x, int y, GroundTile tile) rock = Find(IsPlainRock);
            (int x, int y, GroundTile tile) water = Find(t => t.Macro.Terrain == TerrainKind.Water);
            (int x, int y, GroundTile tile) crate = Find(t => t.Tile.Id == "supply_crate");

            string Refused((int x, int y, GroundTile tile) at, int block, bool occupied = false)
            {
                int version = _ground.Edits.Version;
                int stone = _items.Count("stone");
                Assert.That(_ground.TryBuild(at.x, at.y, at.tile, block, occupied, _items, out string problem), Is.False);
                Assert.That(_ground.Edits.Version, Is.EqualTo(version));
                Assert.That(_items.Count("stone"), Is.EqualTo(stone));
                return problem;
            }

            Assert.That(Refused(floor, Wall), Is.EqualTo("needs 1 stone"));
            _items.Add("stone", 5);
            Assert.That(Refused(rock, Wall), Is.EqualTo("can only be placed on floor"));
            Assert.That(Refused(water, Wall), Is.EqualTo("can only be placed on floor"));
            Assert.That(Refused(crate, Wall), Is.EqualTo("can only be placed on floor"));
            Assert.That(Refused(floor, Path), Is.EqualTo("can only be placed on water"));
            Assert.That(Refused(floor, Wall, true), Is.EqualTo("someone is standing here"));
            Assert.That(Refused((0, 0, TileAt(_ground, 0, 0)), Wall), Is.EqualTo("the start tile must stay open"));

            Assert.That(_ground.TryBuild(floor.x, floor.y, floor.tile, Wall, false, _items, out _), Is.True);
            floor.tile = TileAt(_ground, floor.x, floor.y);
            Assert.That(Refused(floor, Wall), Is.EqualTo("something is already built here"));
        }

        [Test]
        public void Edits_NeverChangeAnArrayThatAnotherThreadMayBeReading()
        {
            _ground.Edits.Set(-1, -1, new TileEdit(true, 0));
            TileEdit[] seen = _ground.Edits.Chunks.Single().Value;
            _ground.Edits.Set(-1, -2, new TileEdit(true, 1));
            Assert.That(seen.Count(e => !e.IsEmpty), Is.EqualTo(1));
            Assert.That(_ground.Edits.At(-1, -2).Block, Is.EqualTo(1));
            Assert.That(_ground.Edits.At(-1, -1).Cleared, Is.True);
            Assert.That(_ground.Edits.Version, Is.EqualTo(2));
        }

        // ---------- เซฟ ----------

        /// <summary>โลกที่มีทั้งการขุด กำแพง และทางบนน้ำ กระจายหลาย chunk</summary>
        void PlayALittle()
        {
            var random = new System.Random(11);
            for (int i = 0; i < 400; i++)
            {
                int x = random.Next(-130, 60), y = random.Next(-130, 60);
                GroundTile tile = TileAt(_ground, x, y);
                if (_ground.RuleFor(x, y, tile) != null) _ground.Dig(x, y, tile, AnyTool, _items);
                else _ground.TryBuild(x, y, tile, tile.Macro.Terrain == TerrainKind.Water ? Path : Wall, false, _items, out _);
            }

            Assert.That(_ground.Edits.Chunks.SelectMany(c => c.Value).Select(e => e.Block).Distinct().Count(), Is.EqualTo(3));
        }

        [Test]
        public void SaveAndLoad_GiveTheSameWorld_EvenIfBlocksAreReordered()
        {
            PlayALittle();
            var saves = new WorldSaves(_directory);
            Assert.That(saves.TryWrite(WorldSave.Create(_ground, "abc", _farm, _clock, _items, false, -12.25f, 3.5f)), Is.True);

            DiggingConfig reordered = Config();
            Array.Reverse(reordered.blocks);
            EditedUnderground loaded = Ground(reordered);
            var items = new Inventory();
            Assert.That(saves.TryRead(Seed, out WorldSave save), Is.True);
            save.Restore(loaded, SurfaceTests.NewFarm(), new WorldClock(10), items);

            Assert.That((save.playerX, save.playerY, save.mapVersion), Is.EqualTo((-12.25f, 3.5f, "abc")));
            Assert.That(items.Items, Is.EqualTo(_items.Items));
            int different = 0;
            for (int i = 0; i < 36; i++)
            {
                UndergroundChunk chunk = _world.GenerateChunk(new ChunkCoord(i % 6 - 4, i / 6 - 4));
                GroundTile[] before = _ground.Apply(chunk), after = loaded.Apply(chunk);
                for (int t = 0; t < before.Length; t++)
                    if (before[t].Block?.id != after[t].Block?.id || before[t].Tile != after[t].Tile || before[t].Macro.Terrain != after[t].Macro.Terrain) different++;
            }

            Assert.That(different, Is.Zero);
        }

        [Test]
        public void DamagedSave_IsRejected_WithoutChangingAnything()
        {
            PlayALittle();
            string good = JsonUtility.ToJson(WorldSave.Create(_ground, "abc", _farm, _clock, _items, false, 0, 0));

            string Problem(Action<WorldSave> damage)
            {
                var save = JsonUtility.FromJson<WorldSave>(good);
                damage(save);
                EditedUnderground fresh = Ground();
                var items = new Inventory();
                string message = Assert.Throws<FormatException>(() => save.Restore(fresh, SurfaceTests.NewFarm(), new WorldClock(10), items)).Message;
                Assert.That(fresh.Edits.Version, Is.Zero);
                Assert.That(items.Items.Count, Is.Zero);
                return message;
            }

            Assert.That(Problem(s => s.version = WorldSave.CurrentVersion + 1), Does.Contain("version " + (WorldSave.CurrentVersion + 1) + " is not supported"));
            Assert.That(Problem(s => s.worldSeed = 5), Does.Contain("belongs to world seed 5"));
            Assert.That(Problem(s => s.items[0].count = -1), Does.Contain("items are damaged"));
            Assert.That(Problem(s => s.chunks.Last().tiles[0] = 1024), Does.Contain("is damaged"));
            Assert.That(Problem(s => s.chunks.Last().edits[0] = 99), Does.Contain("is damaged"));
            Assert.That(Problem(s => s.chunks.Last().edits = new int[0]), Does.Contain("is damaged"));
            Assert.That(Problem(s => s.chunks.Last().x = 999), Does.Contain("chunk (999,"));
            Assert.That(Problem(s => s.blocks[0] = "old_wall"), Does.Contain("no longer has block 'old_wall'"));
        }

        [Test]
        public void Skills_SurviveTheSaveFile_AndAnOlderSaveStillLoads()
        {
            PlayALittle();
            Skills progress = SkillTests.TinySkills();
            Skills.PlayerSkills mine = progress.Of(0);
            for (int i = 0; i < 26; i++) mine.Award("dig:rock", new ChunkCoord(0, 0));
            string problem;
            mine.TryChoose("sharp_pick", new ChunkCoord(0, 0), out problem);

            string json = JsonUtility.ToJson(WorldSave.Create(_ground, "abc", _farm, _clock, _items, false, 0, 0, progress));

            var reloaded = JsonUtility.FromJson<WorldSave>(json);
            Assert.That(reloaded.skills.Length, Is.EqualTo(1), "ทักษะเก็บแยกต่อผู้เล่นหนึ่งคน");
            Skills after = SkillTests.TinySkills();
            reloaded.Restore(Ground(), SurfaceTests.NewFarm(), new WorldClock(10), new Inventory(), after);
            Assert.That(after.Of(0).Level("stone"), Is.EqualTo(5));
            Assert.That(after.Of(0).Chosen, Does.Contain("sharp_pick"));

            // เซฟที่เก็บก่อนมีระบบเลเวลต้องเปิดต่อได้ ทุกคนเริ่มเลเวล 1
            var older = JsonUtility.FromJson<WorldSave>(json);
            older.version = WorldSave.BeforeSkills;
            older.skills = null;
            Skills late = SkillTests.TinySkills();
            older.Restore(Ground(), SurfaceTests.NewFarm(), new WorldClock(10), new Inventory(), late);
            Assert.That(late.Of(0).Level("stone"), Is.EqualTo(1));
        }

        [Test]
        public void ShippedFile_HasRubbleThatThePlayerCannotBuild()
        {
            DiggingConfig digging = Config();
            DiggingConfig.Block rubble = digging.blocks.FirstOrDefault(block => block.id == "rubble");
            Assert.That(rubble, Is.Not.Null, "โพรงถล่มต้องมีหินถล่มอยู่ใน digging.json");
            Assert.That(rubble.buildable, Is.False, "คนเล่นต้องวางหินถล่มเองไม่ได้");
            Assert.That(rubble.solid, Is.True);
            Assert.That(digging.blocks.Count(block => block.buildable), Is.EqualTo(3), "ปุ่ม 1, 2, 3 ต้องยังเป็นของเดิม");

            var broken = Config();
            foreach (DiggingConfig.Block block in broken.blocks) block.buildable = false;
            Assert.That(broken.Validate(Ground().World), Does.Contain("blocks: at least one must be buildable"));
        }

        [Test]
        public void TheDifficultyAndHealth_AreStoredInTheSave_AndAnOlderSaveStillOpens()
        {
            PlayALittle();
            var before = SurvivalTests.State("calling");
            before.Vitals.Of(0).Hurt(70, "deep dark", new ChunkCoord(0, 0));
            string json = JsonUtility.ToJson(WorldSave.Create(_ground, "abc", _farm, _clock, _items, false, 0, 0, null, before));
            Assert.That(json, Does.Contain("calling"));

            var reloaded = JsonUtility.FromJson<WorldSave>(json);
            Assert.That(reloaded.version, Is.EqualTo(WorldSave.CurrentVersion));
            var after = SurvivalTests.State();
            reloaded.Restore(Ground(), SurfaceTests.NewFarm(), new WorldClock(10), new Inventory(), null, after);
            Assert.That(after.Vitals.Mode.id, Is.EqualTo("calling"), "โหมดต้องมาจากไฟล์เซฟเสมอ");
            Assert.That(after.Vitals.Of(0).Health, Is.EqualTo(30));

            // เซฟรุ่นก่อนมีการเอาตัวรอดยังเปิดต่อได้ ใช้ defaultMode และเลือดเต็ม
            var older = JsonUtility.FromJson<WorldSave>(json);
            older.version = WorldSave.BeforeSurvival;
            older.vitals = null;
            older.mode = null;
            var late = SurvivalTests.State();
            older.Restore(Ground(), SurfaceTests.NewFarm(), new WorldClock(10), new Inventory(), null, late);
            Assert.That(late.Vitals.Mode.id, Is.EqualTo("normal"));
            Assert.That(late.Vitals.Of(0).Health, Is.EqualTo(100));
        }

        [Test]
        public void HungerLampAndDread_AreStoredInTheSaveFile_AndOlderSavesStillOpen()
        {
            PlayALittle();
            var here = new ChunkCoord(0, 0);
            var before = SurvivalTests.State("normal");
            before.Advance(0, 300, true, 0.2f, 0.6f, false, here); // ห้านาทีในโพรงมืด
            Assert.That(before.Lamp.Of(0).Fuel, Is.EqualTo(40), "ตะเกียงเผาตาม lamp.burnPerMinute ในไฟล์");
            Assert.That(before.Darkness.Of(0).Dread, Is.EqualTo(36), "ความระแวงสะสมตาม dread.perMinute คูณความลึก");
            Assert.That(before.Vitals.Of(0).Down, Is.True, "มืดจัดเกิน darkness.graceSeconds คือล้ม หัวข้อ 9 ขั้น D");
            Assert.That(before.Vitals.Of(0).LastCause, Is.EqualTo("darkness"));

            string json = JsonUtility.ToJson(WorldSave.Create(_ground, "abc", _farm, _clock, _items, false, 0, 0, null, before));
            Assert.That(json, Does.Contain("\"lamp\""), "ต้องมีเชื้อเพลิงตะเกียงในไฟล์เซฟ");
            Assert.That(json, Does.Contain("\"dread\""));

            var reloaded = JsonUtility.FromJson<WorldSave>(json);
            Assert.That(reloaded.version, Is.EqualTo(WorldSave.CurrentVersion));
            var after = SurvivalTests.State("normal");
            reloaded.Restore(Ground(), SurfaceTests.NewFarm(), new WorldClock(10), new Inventory(), null, after);
            Assert.That(after.Lamp.Of(0).Fuel, Is.EqualTo(40), "เชื้อเพลิงต้องติดไปกับเซฟ");
            Assert.That(after.Darkness.Of(0).Dread, Is.EqualTo(36));
            Assert.That(after.Vitals.Of(0).Down, Is.True, "ที่ล้มอยู่ต้องเก็บด้วย");
            Assert.That(after.Breath.Of(0).Air, Is.EqualTo(after.Config.breath.maxSeconds), "ลมหายใจไม่เก็บ ขึ้นมาถึงก็เต็มเสมอ");

            // เซฟรุ่นก่อนมีตะเกียงเปิดต่อได้ ตะเกียงเต็มและไม่วิตก
            var older = JsonUtility.FromJson<WorldSave>(json);
            older.version = WorldSave.BeforeLamp;
            older.lamp = null;
            older.dread = null;
            var late = SurvivalTests.State("normal");
            older.Restore(Ground(), SurfaceTests.NewFarm(), new WorldClock(10), new Inventory(), null, late);
            Assert.That(late.Lamp.Of(0).Fuel, Is.EqualTo(late.Config.lamp.max));
            Assert.That(late.Darkness.Of(0).Dread, Is.EqualTo(0));
            Assert.That(late.Hunger.Of(0).Value, Is.EqualTo(late.Config.hunger.max), "ความหิวรุ่นที่ 4 ยังอ่านได้");
        }


        static Inventory Bag(string item)
        {
            var items = new Inventory();
            items.Add(item, 2);
            return items;
        }

        [Test]
        public void SaveFile_KeepsABackup_AndABrokenFileIsNeverOverwritten()
        {
            var saves = new WorldSaves(_directory);
            string path = saves.PathFor(Seed);
            Assert.That(saves.TryRead(Seed, out WorldSave save), Is.True);
            Assert.That(save, Is.Null);

            Assert.That(saves.TryWrite(WorldSave.Create(_ground, "first", _farm, _clock, _items, false, 1, 1)), Is.True);
            Assert.That(saves.TryWrite(WorldSave.Create(_ground, "second", _farm, _clock, _items, false, 2, 2)), Is.True);
            Assert.That(saves.TryWrite(WorldSave.Create(_ground, "third", _farm, _clock, _items, false, 3, 3)), Is.True);
            Assert.That(File.ReadAllText(path), Does.Contain("third"));
            Assert.That(File.ReadAllText(path + ".bak"), Does.Contain("second"));
            Assert.That(File.Exists(path + ".tmp"), Is.False);
            Assert.That(_log.Entries.Any(e => e.Level == LogLevel.Error), Is.False);

            foreach (string broken in new[] { "", "{ \"version\": 1, \"chunks\": [" })
            {
                _log.Entries.Clear();
                File.WriteAllText(path, broken);
                Assert.That(saves.TryRead(Seed, out _), Is.False);
                Assert.That(File.ReadAllText(path), Is.EqualTo(broken));
                string error = LogFormatter.Format(_log.Entries.Single(e => e.Level == LogLevel.Error));
                Assert.That(error, Does.Contain("Cannot use the save file"));
                Assert.That(error, Does.Contain("Restore the .bak file"));
            }
        }

        [Test]
        public void SaveThatCannotBeWritten_IsLogged()
        {
            File.WriteAllText(_directory, "a file where the folder should be");
            try
            {
                Assert.That(new WorldSaves(_directory).TryWrite(WorldSave.Create(_ground, "abc", _farm, _clock, _items, false, 0, 0)), Is.False);
                Assert.That(LogFormatter.Format(_log.Entries.Single(e => e.Level == LogLevel.Error)), Does.Contain("Cannot write the save file"));
            }
            finally
            {
                File.Delete(_directory);
            }
        }

        // ---------- digging.json ----------

        [Test]
        public void InvalidDiggingFile_IsRejectedWithEveryProblemListed()
        {
            DiggingConfig config = Config();
            config.reach = 0;
            config.dig[0].id = "rook";
            config.dig[1].seconds = 0;
            config.dig[2].amount = 0;
            config.dig[3].tier = -1;
            config.blocks[0].on = new[] { "lava" };
            config.blocks[1].item = "gold";

            // reach เป็นปัญหาพื้นฐาน จะรายงานก่อนตรวจส่วนที่เหลือ
            Assert.That(Assert.Throws<ArgumentException>(() => Ground(config)).Message, Does.Contain("reach must be 0.5 to 10"));
            config.reach = 2;
            string error = Assert.Throws<ArgumentException>(() => Ground(config)).Message;
            Assert.That(error, Does.Contain("dig: 'rock' is on the map but has no entry"));
            Assert.That(error, Does.Contain("dig.rook: no such ore or object"));
            Assert.That(error, Does.Contain("dig.copper.seconds must be more than 0"));
            Assert.That(error, Does.Contain("dig.iron.amount must be 1 to 999"));
            Assert.That(error, Does.Contain("dig.echo_crystal.tier must not be negative"));
            Assert.That(error, Does.Contain("blocks.stone_wall.on must be floor, water or both"));
        }
    }
}
