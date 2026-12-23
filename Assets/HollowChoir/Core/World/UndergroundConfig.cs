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

        /// <summary>คืนรายการปัญหาทั้งหมด ว่าง = ใช้ได้</summary>
        public List<string> Validate()
        {
            var problems = new List<string>();
            Require(worldRadius >= 1 && worldRadius <= 100000, "worldRadius must be 1 to 100000", problems);
            Require(chunkSize >= 1 && chunkSize <= 256, "chunkSize must be 1 to 256", problems);
            Require(safeRadius >= 0, "safeRadius must not be negative", problems);
            Require(borderWobble >= 0, "borderWobble must not be negative", problems);
            CheckNoise("borderNoise", borderNoise, problems);
            CheckNoise("rockNoise", rockNoise, problems);
            CheckNoise("waterNoise", waterNoise, problems);
            CheckNoise("biomeNoise", biomeNoise, problems);

            CheckIds("zones", zones?.Select(z => z?.id), problems);
            CheckIds("biomes", biomes?.Select(b => b?.id), problems);
            CheckIds("ores", ores?.Select(o => o?.id), problems);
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

            return problems;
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
