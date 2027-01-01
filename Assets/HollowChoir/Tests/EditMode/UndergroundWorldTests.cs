using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using HollowChoir.Logging;
using HollowChoir.World;
using NUnit.Framework;
using UnityEngine;

namespace HollowChoir.Tests
{
    public class UndergroundWorldTests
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

        /// <summary>ไทล์ของหลาย chunk ต่อกันเป็นผืนเดียว</summary>
        sealed class Area
        {
            public readonly UndergroundWorld World;
            public readonly int Side;
            public readonly MacroTile[] Macro;
            public readonly ushort[] Tiles;

            public Area(UndergroundWorld world, int firstChunkX, int firstChunkY, int chunks)
            {
                int size = world.Config.chunkSize;
                World = world;
                Side = chunks * size;
                Macro = new MacroTile[Side * Side];
                Tiles = new ushort[Side * Side];
                for (int i = 0; i < chunks * chunks; i++)
                {
                    int cx = i % chunks, cy = i / chunks;
                    UndergroundChunk chunk = world.GenerateChunk(new ChunkCoord(firstChunkX + cx, firstChunkY + cy));
                    for (int row = 0; row < size; row++)
                    {
                        int target = (cy * size + row) * Side + cx * size;
                        Array.Copy(chunk.Macro, row * size, Macro, target, size);
                        Array.Copy(chunk.Tiles, row * size, Tiles, target, size);
                    }
                }
            }

            /// <summary>คู่ที่อยู่ติดกันทั้งหมด direction: 0 = b อยู่เหนือ a, 1 = b อยู่ตะวันออกของ a</summary>
            public IEnumerable<(int a, int b, int direction)> Neighbours()
            {
                for (int i = 0; i < Tiles.Length; i++)
                {
                    if (i % Side < Side - 1) yield return (i, i + 1, 1);
                    if (i + Side < Tiles.Length) yield return (i, i + Side, 0);
                }
            }

            public int BrokenJoints()
            {
                return Neighbours().Count(n => !World.Tiles.Fits(Tiles[n.a], n.direction, Tiles[n.b]));
            }

            public TileVariant Tile(int index)
            {
                return World.Tiles[Tiles[index]];
            }
        }

        const long Seed = 20261223;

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

        static UndergroundConfig Config()
        {
            UndergroundConfig config = UndergroundMapTests.Config();
            config.route = new UndergroundConfig.Route { halfWidth = 1, floorCost = 2, rockCost = 8, waterCost = 12 };
            config.bosses = new[]
            {
                new UndergroundConfig.Boss { id = "slime", zone = "outer", biome = "bells", minDistance = 70, maxDistance = 130, arenaRadius = 8 },
                new UndergroundConfig.Boss { id = "warden", zone = "outer", biome = "roots", minDistance = 90, maxDistance = 160, arenaRadius = 10 },
                new UndergroundConfig.Boss { id = "voice", zone = "outer", biome = "roots", minDistance = 180, maxDistance = 250, arenaRadius = 12 }
            };
            return config;
        }

        static TileSetConfig.Tile Tile(string id, string on, int weight, string edges = null)
        {
            return new TileSetConfig.Tile { id = id, on = on.Split(' '), weight = weight, edges = edges?.Split(' ') };
        }

        static TileSetConfig Tiles()
        {
            TileSetConfig.Tile Fallback(TileSetConfig.Tile tile)
            {
                tile.fallback = true;
                return tile;
            }

            TileSetConfig.Tile Rotated(TileSetConfig.Tile tile)
            {
                tile.rotate = true;
                return tile;
            }

            TileSetConfig.Tile wreck = Tile("wreck", "floor", 2);
            wreck.width = 3;
            wreck.height = 2;
            wreck.biomes = new[] { "roots", "bells" };
            return new TileSetConfig
            {
                maxAttempts = 8,
                joins = new[] { new TileSetConfig.Join { a = "open", b = "shore" }, new TileSetConfig.Join { a = "shore", b = "deep" } },
                tiles = new[]
                {
                    Fallback(Tile("ground", "bedrock floor rock route arena", 60)),
                    Fallback(Tile("shallow", "water", 2, "shore shore shore shore")),
                    Tile("deep", "water", 30, "deep deep deep deep"),
                    Rotated(Tile("root_straight", "floor rock", 8, "root open root open")),
                    Rotated(Tile("root_corner", "floor rock", 2, "root root open open")),
                    Rotated(Tile("root_end", "floor rock", 2, "root open open open")),
                    wreck
                }
            };
        }

        static UndergroundWorld World(long seed = Seed)
        {
            return new UndergroundWorld(Config(), Tiles(), seed);
        }

        [Test]
        public void SameSeed_GivesTheSameTiles_OnEveryMachine()
        {
            // ค่านี้คำนวณบน .NET (Linux) ถ้าใน Unity ได้ค่าอื่น แปลว่าเครื่องคนละแบบจะเห็นแผนที่ไม่ตรงกันใน co-op
            // ถ้าตั้งใจเปลี่ยนวิธีสร้างแผนที่ ให้แก้ค่านี้ และรู้ไว้ว่าโลกในเซฟเดิมจะเปลี่ยนด้วย
            var area = new Area(World(), -4, -4, 8);
            uint hash = 0;
            for (int i = 0; i < area.Tiles.Length; i++)
                hash = StableHash.At(hash, area.Tiles[i], (int)area.Macro[i].Terrain * 16 + (int)area.Macro[i].Area);

            // เปลี่ยนรอบหัวข้อ 13.1: ช่องแร่กลายเป็นพื้นที่มีก้อนแร่ตั้งอยู่
            Assert.That(hash, Is.EqualTo(145167544u));
        }

        [Test]
        public void Chunks_DoNotDependOnLoadOrderThreadOrCacheSize()
        {
            ChunkCoord[] chunks = (from y in Enumerable.Range(-5, 10) from x in Enumerable.Range(-5, 10) select new ChunkCoord(x, y)).ToArray();
            UndergroundWorld inOrder = World();
            UndergroundChunk[] expected = Array.ConvertAll(chunks, inOrder.GenerateChunk);

            var tinyCache = new UndergroundWorld(Config(), Tiles(), Seed, 128); // เล็กพอให้ต้องทิ้งและคำนวณบล็อกใหม่
            var actual = new UndergroundChunk[chunks.Length];
            Parallel.For(0, chunks.Length, i => actual[chunks.Length - 1 - i] = tinyCache.GenerateChunk(chunks[chunks.Length - 1 - i]));

            for (int i = 0; i < chunks.Length; i++)
            {
                Assert.That(actual[i].Tiles, Is.EqualTo(expected[i].Tiles), "tiles of " + chunks[i]);
                Assert.That(actual[i].Macro, Is.EqualTo(expected[i].Macro), "macro of " + chunks[i]);
            }
        }

        [Test]
        public void ChunkTiles_MatchWorldCoordinates_IncludingNegative()
        {
            UndergroundWorld world = World();
            MacroTile[] macro = world.GenerateChunk(new ChunkCoord(-2, 1)).Macro;

            Assert.That(macro.Length, Is.EqualTo(32 * 32));
            for (int i = 0; i < macro.Length; i++) Assert.That(macro[i], Is.EqualTo(world.MacroAt(-64 + i % 32, 32 + i / 32)));
        }

        [Test]
        public void EveryTile_FitsItsNeighboursAndItsGround_AcrossChunks()
        {
            for (long seed = 0; seed < 3; seed++)
            {
                var area = new Area(World(seed), -5, -5, 10);
                Assert.That(area.BrokenJoints(), Is.Zero, "seed " + seed);
                Assert.That(area.Tiles.Where((tile, i) => !area.World.Tiles.CanPlace(tile, area.Macro[i])), Is.Empty, "seed " + seed);
            }
        }

        [Test]
        public void DeepWater_NeverTouchesLand()
        {
            var area = new Area(World(), -5, -5, 10);
            bool IsLand(int i) => area.Macro[i].Terrain != TerrainKind.Water;
            bool IsDeep(int i) => area.Tile(i).Id == "deep";

            Assert.That(Enumerable.Range(0, area.Tiles.Length).Count(IsDeep), Is.GreaterThan(100));
            Assert.That(area.Neighbours().Count(n => IsDeep(n.a) && IsLand(n.b) || IsLand(n.a) && IsDeep(n.b)), Is.Zero);
        }

        [Test]
        public void BigObjects_AreNeverCutInHalf()
        {
            var area = new Area(World(), -5, -5, 10);
            int whole = 0, cut = 0;
            for (int i = 0; i < area.Tiles.Length; i++)
            {
                TileVariant tile = area.Tile(i);
                int x = i % area.Side - tile.PartX, y = i / area.Side - tile.PartY;
                if (tile.Id != "wreck" || x < 0 || y < 0 || x + 3 > area.Side || y + 2 > area.Side) continue;

                bool complete = Enumerable.Range(0, 6).All(part =>
                {
                    TileVariant other = area.Tile((y + part / 3) * area.Side + x + part % 3);
                    return other.Id == "wreck" && other.PartX == part % 3 && other.PartY == part / 3;
                });
                if (complete) whole++;
                else cut++;
            }

            Assert.That(cut, Is.Zero);
            Assert.That(whole, Is.GreaterThan(6 * 20));
        }

        [Test]
        public void ChunkBorders_AreNotVisible()
        {
            var area = new Area(World(), -5, -5, 10);
            var positions = new int[32 * 32];
            var columns = new int[32];
            var rows = new int[32];
            for (int i = 0; i < area.Tiles.Length; i++)
            {
                if (!area.Tile(i).Edges.Contains("root")) continue;
                int x = i % area.Side % 32, y = i / area.Side % 32;
                positions[y * 32 + x]++;
                columns[x]++;
                rows[y]++;
            }

            // ถ้าขาดชั้นใดชั้นหนึ่ง จะมีตำแหน่งในทุก chunk (เส้นขอบหรือจุดมุม) ที่เป็นไทล์สำรองเสมอ
            Assert.That(positions.Min(), Is.GreaterThan(0));
            Assert.That(columns.Min(), Is.GreaterThan(columns.Max() * 0.6));
            Assert.That(rows.Min(), Is.GreaterThan(rows.Max() * 0.6));
        }

        [Test]
        public void Contradiction_KeepsTheOldTilesAndLogsAWarning()
        {
            // มีแต่มุม ไม่มีทางตรงและปลาย WFC จึงเดินเข้าทางตันบ่อย
            TileSetConfig tiles = Tiles();
            tiles.maxAttempts = 1;
            tiles.tiles = tiles.tiles.Where(t => t.id != "root_straight" && t.id != "root_end").ToArray();
            tiles.tiles.Single(t => t.id == "root_corner").weight = 60;
            GameLog.SetWorldSeed(Seed);

            var area = new Area(new UndergroundWorld(Config(), tiles, Seed), -3, -3, 6);

            LogEntry warning = _log.Entries.First(e => e.Level == LogLevel.Warn);
            Assert.That(LogFormatter.Format(warning), Does.Contain("WFC found no solution").And.Contain("seed=20261223 | chunk=("));
            Assert.That(area.BrokenJoints(), Is.Zero);
        }

        [Test]
        public void EveryBoss_CanBeReachedOnFoot_WithoutCrossingAnotherArena()
        {
            for (long seed = 0; seed < 8; seed++)
            {
                UndergroundWorld world = World(seed);
                foreach (BossSite boss in world.BossSites) Assert.That(CanWalkTo(world, boss), "seed " + seed + ", " + boss.BossId);
            }
        }

        /// <summary>เดินสี่ทิศจาก (0,0) เฉพาะช่องที่เปิดไว้ให้ ไม่พึ่งถ้ำที่บังเอิญเชื่อมกัน</summary>
        static bool CanWalkTo(UndergroundWorld world, BossSite boss)
        {
            var seen = new HashSet<(int, int)> { (0, 0) };
            var next = new Queue<(int x, int y)>(new[] { (0, 0) });
            while (next.Count > 0)
            {
                (int x, int y) = next.Dequeue();
                if (x == boss.X && y == boss.Y) return true;
                foreach ((int x, int y) step in new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) })
                {
                    MacroTile tile = world.MacroAt(step.x, step.y);
                    if (tile.Area == AreaKind.Wild || tile.Terrain != TerrainKind.Floor) continue;
                    if (world.BossSites.Any(other => other != boss && other.Covers(step.x, step.y, 0))) continue;
                    if (seen.Add(step)) next.Enqueue(step);
                }
            }

            return false;
        }

        [Test]
        public void BossArenas_AreInTheirZoneAndApart()
        {
            for (long seed = 0; seed < 8; seed++)
            {
                UndergroundWorld world = World(seed);
                Assert.That(world.BossSites.Select(s => s.BossId), Is.EqualTo(new[] { "slime", "warden", "voice" }));
                for (int i = 0; i < 3; i++)
                {
                    BossSite site = world.BossSites[i];
                    UndergroundConfig.Boss boss = world.Config.bosses[i];
                    Assert.That(Math.Sqrt(site.X * site.X + site.Y * site.Y), Is.InRange(boss.minDistance, boss.maxDistance));

                    for (int d = -boss.arenaRadius; d <= boss.arenaRadius; d++)
                    {
                        MacroTile tile = world.MacroAt(site.X + d, site.Y);
                        Assert.That((tile.Area, tile.Terrain, world.Config.biomes[tile.Biome].id), Is.EqualTo((AreaKind.Arena, TerrainKind.Floor, boss.biome)));
                    }

                    foreach (BossSite other in world.BossSites.Where(o => o != site))
                        Assert.That(site.Covers(other.X, other.Y, other.Radius), Is.False);
                }
            }
        }

        [Test]
        public void ChunkOutsideTheWorld_LogsErrorWithSeedAndChunk()
        {
            GameLog.SetWorldSeed(Seed);
            UndergroundWorld world = World();

            Assert.Throws<ArgumentOutOfRangeException>(() => world.GenerateChunk(new ChunkCoord(10, 0)));

            LogEntry error = _log.Entries.Single(e => e.Level == LogLevel.Error);
            Assert.That(LogFormatter.Format(error), Does.Contain("seed=20261223 | chunk=(10,0)").And.Contain("outside the world"));
            Assert.That(world.Contains(new ChunkCoord(9, -10)), Is.True);
            Assert.That(world.Contains(new ChunkCoord(0, -11)), Is.False);
        }

        [Test]
        public void InvalidBoss_IsRejectedWithEveryProblemListed()
        {
            UndergroundConfig config = Config();
            config.bosses[0].biome = "shelter";
            config.bosses[1].zone = "typo";
            config.bosses[2].maxDistance = 290;

            string problems = string.Join("\n", config.Validate());

            Assert.That(problems, Does.Contain("bosses.slime.biome").And.Contain("bosses.warden.zone").And.Contain("bosses.voice.maxDistance"));
        }

        [Test]
        public void InvalidTiles_AreRejectedWithEveryProblemListed()
        {
            TileSetConfig tiles = Tiles();
            tiles.tiles[2].on = new[] { "lava" };
            tiles.tiles[3].edges = new[] { "root", "open" };
            tiles.tiles[4].weight = 0;
            tiles.tiles[6].biomes = new[] { "typo" };
            Assert.That(ErrorOf(tiles), Does.Contain("tiles.deep.on").And.Contain("tiles.root_straight.edges")
                .And.Contain("tiles.root_corner.weight").And.Contain("tiles.wreck.biomes"));

            tiles = Tiles();
            tiles.tiles[1].fallback = false;
            Assert.That(ErrorOf(tiles), Does.Contain("water in bells: needs exactly 1 fallback tile but has 0"));

            tiles = Tiles();
            tiles.joins = new[] { new TileSetConfig.Join { a = "shore", b = "deep" } };
            Assert.That(ErrorOf(tiles), Does.Contain("fallback tiles 'ground' and 'shallow' must fit on every side"));
        }

        static string ErrorOf(TileSetConfig tiles)
        {
            return Assert.Throws<ArgumentException>(() => new UndergroundWorld(Config(), tiles, Seed)).Message;
        }

        [Test]
        public void ShippedFiles_BuildAWorldWithoutWarnings()
        {
            string folder = Path.Combine(Application.streamingAssetsPath, "Config");
            var config = JsonUtility.FromJson<UndergroundConfig>(File.ReadAllText(Path.Combine(folder, "underground.json")));
            var tiles = JsonUtility.FromJson<TileSetConfig>(File.ReadAllText(Path.Combine(folder, "underground_tiles.json")));
            Assert.That(config.zones.SelectMany(z => z.biomes).Distinct().Count(), Is.EqualTo(config.biomes.Length));

            var world = new UndergroundWorld(config, tiles, Seed);
            Assert.That(world.BossSites.Count, Is.EqualTo(4));
            foreach (BossSite boss in world.BossSites)
            {
                Assert.That(CanWalkTo(world, boss), boss.BossId);
                Assert.That(new Area(world, boss.X / config.chunkSize - 1, boss.Y / config.chunkSize - 1, 3).BrokenJoints(), Is.Zero, boss.BossId);
            }

            Assert.That(_log.Entries.Where(e => e.Level >= LogLevel.Warn).Select(LogFormatter.Format), Is.Empty);
        }
    }
}
