using System;
using System.Collections.Generic;
using System.Linq;
using HollowChoir.Logging;

namespace HollowChoir.World
{
    /// <summary>
    /// ภาพใหญ่ของแผนที่ใต้ดิน: เขต ไบโอม หิน น้ำ แร่ และขอบโลก
    /// ทุกช่องคำนวณจาก config + world seed + พิกัดเท่านั้น จึงไม่ขึ้นกับลำดับที่โหลด chunk และเรียกจากหลาย thread ได้
    /// ช่อง (0,0) คือศูนย์กลาง
    /// </summary>
    public sealed class UndergroundMap
    {
        sealed class BiomeLayer
        {
            public PerlinNoise Noise;
            public double RockThreshold;
            public double WaterThreshold;
        }

        sealed class OreLayer
        {
            public PerlinNoise Noise;
            public double Threshold;
            public bool[] InZone;
        }

        static readonly ModuleLog Log = GameLog.For("WorldGen");

        readonly UndergroundConfig _config;
        readonly PerlinNoise _border;
        readonly PerlinNoise _rock;
        readonly PerlinNoise _water;
        readonly BiomeLayer[] _biomes;
        readonly byte[][] _zoneBiomes;
        readonly OreLayer[] _ores;

        public long WorldSeed { get; }

        /// <exception cref="ArgumentException">config ใช้ไม่ได้ จะไม่ใช้ค่าเริ่มต้นแทน เพราะจะได้โลกคนละใบโดยไม่มีใครรู้</exception>
        public UndergroundMap(UndergroundConfig config, long worldSeed)
        {
            Log.Received("new underground map", new { worldSeed, config?.worldRadius, config?.chunkSize });
            if (config == null) throw new ArgumentNullException(nameof(config));

            List<string> problems = config.Validate();
            if (problems.Count > 0) throw new ArgumentException("Invalid underground config: " + string.Join("; ", problems), nameof(config));

            _config = config;
            WorldSeed = worldSeed;
            _border = CreateNoise("border", config.borderNoise);
            _rock = CreateNoise("rock", config.rockNoise);
            _water = CreateNoise("water", config.waterNoise);

            _biomes = Array.ConvertAll(config.biomes, biome => new BiomeLayer
            {
                Noise = CreateNoise("biome:" + biome.id, config.biomeNoise),
                RockThreshold = _rock.ThresholdFor(biome.rock),
                WaterThreshold = _water.ThresholdFor(biome.water)
            });
            _zoneBiomes = Array.ConvertAll(config.zones, zone =>
                Array.ConvertAll(zone.biomes, id => (byte)Array.FindIndex(config.biomes, b => b.id == id)));
            _ores = Array.ConvertAll(config.ores, ore =>
            {
                var noise = new PerlinNoise(StableHash.Seed(worldSeed, "ore:" + ore.id), ore.scale, 2);
                return new OreLayer
                {
                    Noise = noise,
                    Threshold = noise.ThresholdFor(ore.amount),
                    InZone = Array.ConvertAll(config.zones, zone => ore.zones.Contains(zone.id))
                };
            });
        }

        public MacroTile TileAt(int x, int y)
        {
            double distance = Math.Sqrt((double)x * x + (double)y * y);
            double wobble = _border.Sample(x, y) * _config.borderWobble;

            // ขอบโลกเบี้ยวเข้าด้านในอย่างเดียว โลกจึงไม่มีทางเกิน worldRadius
            if (distance + Math.Abs(wobble) >= _config.worldRadius)
                return new MacroTile(TerrainKind.Bedrock, MacroTile.None, MacroTile.None, MacroTile.None);

            byte zone = 0;
            while (zone < _config.zones.Length - 1 && distance + wobble >= _config.zones[zone].outerRadius) zone++;

            byte biomeIndex = BiomeAt(zone, x, y);
            BiomeLayer biome = _biomes[biomeIndex];

            if (distance <= _config.safeRadius)
                return new MacroTile(TerrainKind.Floor, zone, biomeIndex, MacroTile.None);
            if (_water.Sample(x, y) > biome.WaterThreshold)
                return new MacroTile(TerrainKind.Water, zone, biomeIndex, MacroTile.None);
            if (_rock.Sample(x, y) > biome.RockThreshold)
                return new MacroTile(TerrainKind.Rock, zone, biomeIndex, OreAt(zone, x, y));
            return new MacroTile(TerrainKind.Floor, zone, biomeIndex, MacroTile.None);
        }

        /// <summary>chunk นี้มีส่วนที่อยู่ในกรอบสี่เหลี่ยมของโลกหรือไม่</summary>
        public bool Contains(ChunkCoord chunk)
        {
            return Overlaps(chunk.X) && Overlaps(chunk.Y);
        }

        /// <returns>ช่องเรียงตามแถว ช่อง (x, y) ภายใน chunk อยู่ที่ index y * chunkSize + x</returns>
        public MacroTile[] GenerateChunk(ChunkCoord chunk)
        {
            Log.Received("generate chunk", chunk, chunk);
            if (!Contains(chunk))
            {
                var error = new ArgumentOutOfRangeException(nameof(chunk), chunk.ToString(), "Chunk is outside the world");
                Log.Error("Cannot generate chunk", new { chunk, _config.worldRadius, _config.chunkSize, WorldSeed }, error, chunk);
                throw error;
            }

            int size = _config.chunkSize;
            int originX = chunk.X * size, originY = chunk.Y * size;
            var tiles = new MacroTile[size * size];
            var counts = new int[4];
            int ore = 0;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    MacroTile tile = TileAt(originX + x, originY + y);
                    tiles[y * size + x] = tile;
                    counts[(int)tile.Terrain]++;
                    if (tile.Ore != MacroTile.None) ore++;
                }
            }

            Log.Debug("Chunk generated", new
            {
                rock = counts[(int)TerrainKind.Rock],
                floor = counts[(int)TerrainKind.Floor],
                water = counts[(int)TerrainKind.Water],
                bedrock = counts[(int)TerrainKind.Bedrock],
                ore
            }, chunk);
            return tiles;
        }

        PerlinNoise CreateNoise(string name, UndergroundConfig.Noise noise)
        {
            return new PerlinNoise(StableHash.Seed(WorldSeed, name), noise.scale, noise.octaves);
        }

        /// <summary>ไบโอมที่ noise สูงสุดในเขตนั้นเป็นเจ้าของช่อง เพิ่มไบโอมในไฟล์ได้โดยไม่แก้โค้ด</summary>
        byte BiomeAt(byte zone, int x, int y)
        {
            byte[] candidates = _zoneBiomes[zone];
            byte best = candidates[0];
            if (candidates.Length == 1) return best;

            double bestValue = double.NegativeInfinity;
            foreach (byte candidate in candidates)
            {
                double value = _biomes[candidate].Noise.Sample(x, y);
                if (value > bestValue)
                {
                    bestValue = value;
                    best = candidate;
                }
            }

            return best;
        }

        /// <summary>ถ้าแร่ซ้อนกัน แร่ที่อยู่ท้ายไฟล์ (หายากกว่า) ชนะ</summary>
        byte OreAt(byte zone, int x, int y)
        {
            for (int i = _ores.Length - 1; i >= 0; i--)
            {
                if (_ores[i].InZone[zone] && _ores[i].Noise.Sample(x, y) > _ores[i].Threshold) return (byte)i;
            }

            return MacroTile.None;
        }

        bool Overlaps(int chunk)
        {
            long start = (long)chunk * _config.chunkSize;
            return start < _config.worldRadius && start + _config.chunkSize > -_config.worldRadius;
        }
    }
}
