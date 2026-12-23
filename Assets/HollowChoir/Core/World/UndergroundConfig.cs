using System;
using System.Collections.Generic;
using System.Linq;

namespace HollowChoir.World
{
    /// <summary>รูปแบบของไฟล์ underground.json (ชื่อ field ต้องตรงกับ key ใน JSON) ระยะทั้งหมดมีหน่วยเป็นช่อง</summary>
    [Serializable]
    public sealed class UndergroundConfig
    {
        [Serializable]
        public sealed class Noise
        {
            public double scale;
            public int octaves;
        }

        /// <summary>เขตรูปวงแหวนรอบศูนย์กลาง</summary>
        [Serializable]
        public sealed class Zone
        {
            public string id;
            public int outerRadius;
            public string[] biomes;
        }

        [Serializable]
        public sealed class Biome
        {
            public string id;
            /// <summary>สัดส่วนพื้นที่ที่เป็นหิน 0 ถึง 1 (คิดจากส่วนที่ไม่ใช่น้ำ)</summary>
            public double rock;
            /// <summary>สัดส่วนพื้นที่ที่เป็นน้ำ 0 ถึง 1</summary>
            public double water;
        }

        [Serializable]
        public sealed class Ore
        {
            public string id;
            public string[] zones;
            /// <summary>ขนาดของกลุ่มแร่</summary>
            public double scale;
            /// <summary>สัดส่วนของหินในเขตที่มีแร่นี้ 0 ถึง 1</summary>
            public double amount;
        }

        /// <summary>ลานบอส ตำแหน่งจริงเลือกจาก world seed ภายในระยะที่กำหนด</summary>
        [Serializable]
        public sealed class Boss
        {
            public string id;
            public string zone;
            public string biome;
            /// <summary>ระยะของกลางลานจากศูนย์กลางแผนที่</summary>
            public int minDistance;
            public int maxDistance;
            public int arenaRadius;
        }

        /// <summary>ทางเดินที่เปิดไว้จากศูนย์กลางถึงทุกลานบอส ค่า cost ยิ่งสูงทางยิ่งเลี่ยงพื้นแบบนั้น (ทางที่มีอยู่แล้ว = 1)</summary>
        [Serializable]
        public sealed class Route
        {
            public int halfWidth;
            public int floorCost;
            public int rockCost;
            public int waterCost;
        }

        /// <summary>เพดานของจำนวนเขต ไบโอม และแร่ เพราะเก็บลำดับเป็น byte</summary>
        const int MaxEntries = 250;

        public int worldRadius;
        public int chunkSize;
        /// <summary>รัศมีรอบจุดเริ่มที่เป็นพื้นว่างเสมอ</summary>
        public int safeRadius;
        /// <summary>ขอบเขตของแต่ละเขตเบี้ยวจากวงกลมได้ไม่เกินกี่ช่อง</summary>
        public int borderWobble;
        public Noise borderNoise = new Noise();
        public Noise rockNoise = new Noise();
        public Noise waterNoise = new Noise();
        public Noise biomeNoise = new Noise();
        public Zone[] zones = new Zone[0];
        public Biome[] biomes = new Biome[0];
        public Ore[] ores = new Ore[0];
        public Route route = new Route();
        public Boss[] bosses = new Boss[0];

        /// <summary>คืนรายการปัญหาทั้งหมด ว่าง = ใช้ได้</summary>
        public List<string> Validate()
        {
            var problems = new List<string>();
            Require(worldRadius >= 1 && worldRadius <= 4096, "worldRadius must be 1 to 4096", problems);
            Require(chunkSize >= 8 && chunkSize <= 128 && chunkSize % 2 == 0, "chunkSize must be an even number from 8 to 128", problems);
            Require(safeRadius >= 0, "safeRadius must not be negative", problems);
            Require(borderWobble >= 0, "borderWobble must not be negative", problems);
            CheckNoise("borderNoise", borderNoise, problems);
            CheckNoise("rockNoise", rockNoise, problems);
            CheckNoise("waterNoise", waterNoise, problems);
            CheckNoise("biomeNoise", biomeNoise, problems);

            CheckIds("zones", zones?.Select(z => z?.id), problems);
            CheckIds("biomes", biomes?.Select(b => b?.id), problems);
            CheckIds("ores", ores?.Select(o => o?.id), problems);
            CheckIds("bosses", bosses?.Select(b => b?.id), problems);
            Require(zones?.Length > 0, "zones must not be empty", problems);
            if (problems.Count > 0) return problems;

            int previous = safeRadius;
            foreach (Zone zone in zones)
            {
                Require(zone.outerRadius > previous, "zones." + zone.id + ".outerRadius must be greater than " + previous, problems);
                previous = zone.outerRadius;
                CheckReferences("zones." + zone.id + ".biomes", zone.biomes, biomes.Select(b => b.id), problems);
            }

            Require(previous == worldRadius, "the last zone's outerRadius must equal worldRadius", problems);
            foreach (Biome biome in biomes)
            {
                CheckShare("biomes." + biome.id + ".rock", biome.rock, problems);
                CheckShare("biomes." + biome.id + ".water", biome.water, problems);
            }

            foreach (Ore ore in ores)
            {
                Require(ore.scale > 0, "ores." + ore.id + ".scale must be greater than 0", problems);
                CheckShare("ores." + ore.id + ".amount", ore.amount, problems);
                CheckReferences("ores." + ore.id + ".zones", ore.zones, zones.Select(z => z.id), problems);
            }

            if (bosses?.Length > 0) CheckBosses(problems);
            return problems;
        }

        void CheckBosses(List<string> problems)
        {
            Require(route != null && route.halfWidth >= 1 && route.halfWidth <= 8, "route.halfWidth must be 1 to 8", problems);
            Require(route != null && new[] { route.floorCost, route.rockCost, route.waterCost }.All(cost => cost >= 1 && cost <= 100),
                "route costs must be 1 to 100", problems);
            if (problems.Count > 0) return;

            foreach (Boss boss in bosses)
            {
                string key = "bosses." + boss.id;
                int zone = Array.FindIndex(zones, z => z.id == boss.zone);
                if (zone < 0)
                {
                    problems.Add(key + ".zone: '" + boss.zone + "' does not exist");
                    continue;
                }

                int nearest = Math.Max(zone == 0 ? 0 : zones[zone - 1].outerRadius, safeRadius + boss.arenaRadius + 2 * BossRoutes.Clearance(route));
                int farthest = Math.Min(zones[zone].outerRadius, worldRadius - borderWobble - boss.arenaRadius - BossRoutes.Clearance(route));
                Require(zones[zone].biomes.Contains(boss.biome), key + ".biome: '" + boss.biome + "' is not in zone '" + boss.zone + "'", problems);
                Require(boss.arenaRadius >= 5 && boss.arenaRadius <= 64, key + ".arenaRadius must be 5 to 64", problems);
                Require(boss.minDistance >= nearest, key + ".minDistance must be at least " + nearest, problems);
                Require(boss.maxDistance <= farthest, key + ".maxDistance must be at most " + farthest, problems);
                Require(boss.minDistance < boss.maxDistance, key + ".minDistance must be less than maxDistance", problems);
            }
        }

        static void CheckNoise(string key, Noise noise, List<string> problems)
        {
            Require(noise != null && noise.scale > 0, key + ".scale must be greater than 0", problems);
            Require(noise != null && noise.octaves >= 1 && noise.octaves <= 8, key + ".octaves must be 1 to 8", problems);
        }

        static void CheckIds(string key, IEnumerable<string> ids, List<string> problems)
        {
            string[] list = ids?.ToArray() ?? new string[0];
            Require(list.Length <= MaxEntries, key + " must have at most " + MaxEntries + " entries", problems);
            Require(list.All(id => !string.IsNullOrWhiteSpace(id)), key + ": every entry needs an id", problems);
            Require(list.Distinct().Count() == list.Length, key + ": ids must be unique", problems);
        }

        static void CheckReferences(string key, string[] ids, IEnumerable<string> known, List<string> problems)
        {
            Require(ids?.Length > 0, key + " must not be empty", problems);
            foreach (string unknown in (ids ?? new string[0]).Except(known))
                problems.Add(key + ": '" + unknown + "' does not exist");
        }

        static void CheckShare(string key, double value, List<string> problems)
        {
            Require(value >= 0 && value <= 1, key + " must be 0 to 1", problems);
        }

        static void Require(bool ok, string problem, List<string> problems)
        {
            if (!ok) problems.Add(problem);
        }
    }
}
