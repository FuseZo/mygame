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
    public class UndergroundMapTests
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

        [SetUp]
        public void SetUp()
        {
            GameLog.Shutdown();
        }

        [TearDown]
        public void TearDown()
        {
            GameLog.Shutdown();
        }

        /// <summary>ค่าคงที่ในเทสต์ ไม่ใช้ไฟล์จริง เพื่อให้ปรับสมดุลในไฟล์ได้โดยเทสต์ไม่พัง</summary>
        static UndergroundConfig Config()
        {
            return new UndergroundConfig
            {
                worldRadius = 300,
                chunkSize = 32,
                safeRadius = 6,
                borderWobble = 20,
                borderNoise = new UndergroundConfig.Noise { scale = 80, octaves = 3 },
                rockNoise = new UndergroundConfig.Noise { scale = 12, octaves = 3 },
                waterNoise = new UndergroundConfig.Noise { scale = 16, octaves = 2 },
                biomeNoise = new UndergroundConfig.Noise { scale = 50, octaves = 2 },
                zones = new[]
                {
                    new UndergroundConfig.Zone { id = "center", outerRadius = 60, biomes = new[] { "shelter" } },
                    new UndergroundConfig.Zone { id = "outer", outerRadius = 300, biomes = new[] { "roots", "bells" } }
                },
                biomes = new[]
                {
                    new UndergroundConfig.Biome { id = "shelter", rock = 0.5, water = 0 },
                    new UndergroundConfig.Biome { id = "roots", rock = 0.7, water = 0.1 },
                    new UndergroundConfig.Biome { id = "bells", rock = 0.4, water = 0.2 }
                },
                ores = new[]
                {
                    new UndergroundConfig.Ore { id = "copper", zones = new[] { "center", "outer" }, scale = 6, amount = 0.1 },
                    new UndergroundConfig.Ore { id = "iron", zones = new[] { "outer" }, scale = 6, amount = 0.05 }
                }
            };
        }

        static IEnumerable<(int x, int y, MacroTile tile)> AllTiles(UndergroundMap map, int radius)
        {
            for (int y = -radius; y < radius; y++)
                for (int x = -radius; x < radius; x++)
                    yield return (x, y, map.TileAt(x, y));
        }

        static uint Fingerprint(UndergroundMap map, int radius)
        {
            unchecked
            {
                uint hash = 2166136261u;
                foreach (var (_, _, t) in AllTiles(map, radius))
                    foreach (byte value in new[] { (byte)t.Terrain, t.Zone, t.Biome, t.Ore })
                        hash = (hash ^ value) * 16777619u;
                return hash;
            }
        }

        [Test]
        public void Noise_StaysInRangeAndIsSmoothAndCentered()
        {
            var noise = new PerlinNoise(7, 20, 4);
            double sum = 0, min = 0, max = 0, biggestStep = 0;
            const int count = 200000;
            for (int i = 0; i < count; i++)
            {
                double x = i * 1.37 - 100000, y = i * 0.61 - 50000;
                double value = noise.Sample(x, y);
                sum += value;
                min = Math.Min(min, value);
                max = Math.Max(max, value);
                biggestStep = Math.Max(biggestStep, Math.Abs(noise.Sample(x + 0.001, y) - value));
            }

            Assert.That(min, Is.GreaterThanOrEqualTo(-1).And.LessThan(-0.5));
            Assert.That(max, Is.LessThanOrEqualTo(1).And.GreaterThan(0.5));
            Assert.That(sum / count, Is.EqualTo(0).Within(0.01));
            Assert.That(biggestStep, Is.LessThan(0.001));
        }

        [Test]
        public void Noise_IsNotMirroredAroundTheCenter()
        {
            var noise = new PerlinNoise(7, 20, 1);
            int same = Enumerable.Range(1, 1000).Count(i => Math.Abs(noise.Sample(i, 3) - noise.Sample(-i, 3)) < 0.001);
            Assert.That(same, Is.LessThan(50));
        }

        [TestCase(0.05)]
        [TestCase(0.5)]
        [TestCase(0.9)]
        public void ThresholdFor_GivesTheRequestedShareOfArea(double share)
        {
            var noise = new PerlinNoise(99, 10, 3);
            double threshold = noise.ThresholdFor(share);

            int above = 0;
            for (int y = 0; y < 1000; y++)
                for (int x = 0; x < 1000; x++)
                    if (noise.Sample(x, y) > threshold) above++;

            Assert.That(above / 1000000.0, Is.EqualTo(share).Within(0.02));
        }

        [Test]
        public void SameSeed_GivesTheSameWorld_OnEveryMachine()
        {
            // ค่านี้คำนวณบน .NET (Linux) ถ้าใน Unity ได้ค่าอื่น แปลว่าเครื่องคนละแบบจะเห็นแผนที่ไม่ตรงกันใน co-op
            // ถ้าตั้งใจเปลี่ยนวิธีสร้างแผนที่ ให้แก้ค่านี้ และรู้ไว้ว่าโลกในเซฟเดิมจะเปลี่ยนด้วย
            Assert.That(Fingerprint(new UndergroundMap(Config(), Seed), 300), Is.EqualTo(1664330827u));
        }

        [Test]
        public void DifferentSeed_GivesADifferentWorld()
        {
            uint first = Fingerprint(new UndergroundMap(Config(), Seed), 100);
            Assert.That(Fingerprint(new UndergroundMap(Config(), Seed + 1), 100), Is.Not.EqualTo(first));
            Assert.That(Fingerprint(new UndergroundMap(Config(), Seed + (1L << 32)), 100), Is.Not.EqualTo(first));
        }

        [Test]
        public void Chunks_DoNotDependOnLoadOrderOrThread()
        {
            var chunks = (from y in Enumerable.Range(-10, 20) from x in Enumerable.Range(-10, 20) select new ChunkCoord(x, y)).ToArray();
            var map = new UndergroundMap(Config(), Seed);
            var parallel = new MacroTile[chunks.Length][];
            Parallel.For(0, chunks.Length, i => parallel[chunks.Length - 1 - i] = map.GenerateChunk(chunks[chunks.Length - 1 - i]));

            var fresh = new UndergroundMap(Config(), Seed);
            for (int i = 0; i < chunks.Length; i++) Assert.That(parallel[i], Is.EqualTo(fresh.GenerateChunk(chunks[i])));
        }

        [Test]
        public void ChunkTiles_MatchWorldTiles_IncludingNegativeCoordinates()
        {
            var map = new UndergroundMap(Config(), Seed);
            MacroTile[] tiles = map.GenerateChunk(new ChunkCoord(-2, 1));

            Assert.That(tiles.Length, Is.EqualTo(32 * 32));
            Assert.That(tiles[0], Is.EqualTo(map.TileAt(-64, 32)));
            Assert.That(tiles[5 * 32 + 31], Is.EqualTo(map.TileAt(-33, 37)));
        }

        [Test]
        public void World_IsClosedByBedrock_AndStartIsOpenFloor()
        {
            for (long seed = 0; seed < 3; seed++)
            {
                int openEdge = 0, closedInside = 0, blockedStart = 0;
                foreach (var (x, y, tile) in AllTiles(new UndergroundMap(Config(), seed), 310))
                {
                    double distance = Math.Sqrt(x * x + y * y);
                    bool bedrock = tile.Terrain == TerrainKind.Bedrock;
                    if (distance >= 300 && !bedrock) openEdge++;
                    if (distance < 280 && bedrock) closedInside++;
                    if (distance <= 6 && tile.Terrain != TerrainKind.Floor) blockedStart++;
                }

                Assert.That(new[] { openEdge, closedInside, blockedStart }, Is.All.Zero, "seed " + seed);
            }
        }

        [Test]
        public void Zones_FollowDistanceFromTheCenter()
        {
            int wrongInner = 0, wrongOuter = 0;
            foreach (var (x, y, tile) in AllTiles(new UndergroundMap(Config(), Seed), 270))
            {
                double distance = Math.Sqrt(x * x + y * y);
                if (distance < 40 && tile.Zone != 0) wrongInner++;
                if (distance > 80 && distance < 270 && tile.Zone != 1) wrongOuter++;
            }

            Assert.That(new[] { wrongInner, wrongOuter }, Is.All.Zero);
        }

        [Test]
        public void RockWaterAndBiomes_MatchTheConfiguredShares()
        {
            UndergroundConfig config = Config();
            // เฉลี่ยหลาย seed เพราะโลกใบเดียวมีลวดลายใหญ่ไม่กี่ก้อน ค่าจึงแกว่ง
            var tiles = Enumerable.Range(0, 8)
                .SelectMany(seed => AllTiles(new UndergroundMap(config, seed), 150).Select(t => t.tile))
                .Where(t => t.Zone == 1).ToArray();

            for (byte b = 1; b <= 2; b++)
            {
                MacroTile[] biome = tiles.Where(t => t.Biome == b).ToArray();
                double water = Share(biome, t => t.Terrain == TerrainKind.Water);
                double rock = Share(biome.Where(t => t.Terrain != TerrainKind.Water).ToArray(), t => t.Terrain == TerrainKind.Rock);

                Assert.That((double)biome.Length / tiles.Length, Is.EqualTo(0.5).Within(0.1));
                Assert.That(water, Is.EqualTo(config.biomes[b].water).Within(0.03));
                Assert.That(rock, Is.EqualTo(config.biomes[b].rock).Within(0.03));
            }
        }

        static double Share(MacroTile[] tiles, Func<MacroTile, bool> match)
        {
            return (double)tiles.Count(match) / tiles.Length;
        }

        [Test]
        public void Ore_IsOnlyInsideRockAndOnlyInItsZones()
        {
            var tiles = AllTiles(new UndergroundMap(Config(), Seed), 300).Select(t => t.tile).ToArray();
            MacroTile[] withOre = tiles.Where(t => t.Ore != MacroTile.None).ToArray();

            Assert.That(withOre.All(t => t.Terrain == TerrainKind.Rock));
            Assert.That(withOre.Where(t => t.Ore == 1).All(t => t.Zone == 1));
            Assert.That(withOre.Any(t => t.Ore == 0 && t.Zone == 0) && withOre.Any(t => t.Ore == 1));
        }

        [Test]
        public void ChunkOutsideTheWorld_LogsErrorWithSeedAndChunk()
        {
            var sink = new MemorySink();
            GameLog.Configure(LogSettings.FromFile(new LogSettingsFile(), new List<string>()), sink);
            GameLog.SetWorldSeed(Seed);
            var map = new UndergroundMap(Config(), Seed);

            Assert.Throws<ArgumentOutOfRangeException>(() => map.GenerateChunk(new ChunkCoord(10, 0)));

            LogEntry error = sink.Entries.Single(e => e.Level == LogLevel.Error);
            Assert.That(LogFormatter.Format(error), Does.Contain("seed=20261223 | chunk=(10,0)").And.Contain("outside the world"));
            Assert.That(map.Contains(new ChunkCoord(9, -10)), Is.True);
            Assert.That(map.Contains(new ChunkCoord(0, -11)), Is.False);
        }

        [Test]
        public void InvalidConfig_IsRejectedWithEveryProblemListed()
        {
            UndergroundConfig config = Config();
            config.zones[1].biomes = new[] { "roots", "typo" };
            config.biomes[1].rock = 1.5;
            config.ores[0].scale = 0;

            var error = Assert.Throws<ArgumentException>(() => new UndergroundMap(config, Seed));

            Assert.That(error.Message, Does.Contain("'typo' does not exist").And.Contain("biomes.roots.rock").And.Contain("ores.copper.scale"));
            Assert.That(new UndergroundConfig().Validate(), Is.Not.Empty);
        }

        [Test]
        public void ShippedConfigFile_IsValidAndUsesEveryBiome()
        {
            string json = File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "Config", "underground.json"));
            var config = JsonUtility.FromJson<UndergroundConfig>(json);

            Assert.That(config.Validate(), Is.Empty);
            Assert.That(config.zones.SelectMany(z => z.biomes).Distinct().Count(), Is.EqualTo(config.biomes.Length));
        }
    }
}
