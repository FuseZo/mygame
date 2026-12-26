using System;
using System.Collections.Generic;
using System.Linq;
using HollowChoir.Logging;

namespace HollowChoir.World
{
    /// <summary>ตารางของในไฟล์ loot.json (หัวข้อ 10 ขั้น F)</summary>
    [Serializable]
    public sealed class LootConfig
    {
        [Serializable]
        public sealed class Entry
        {
            public string item;
            /// <summary>ได้อย่างน้อยกี่ชิ้น</summary>
            public int count = 1;
            /// <summary>อย่างมากกี่ชิ้น 0 = เท่ากับ count</summary>
            public int countMax;
            /// <summary>โอกาสถูกเลือก เทียบกับข้ออื่นในตารางเดียวกัน</summary>
            public int weight = 1;
        }

        [Serializable]
        public sealed class Table
        {
            public string id;
            /// <summary>สุ่มกี่ครั้งเมื่อเปิดหนึ่งครั้ง</summary>
            public int rolls = 1;
            public Entry[] entries = new Entry[0];
        }

        public Table[] tables = new Table[0];

        /// <summary>คืนรายการปัญหาทั้งหมด ว่าง = ใช้ได้</summary>
        public List<string> Validate()
        {
            var problems = new List<string>();
            if (tables == null || tables.Length == 0) { problems.Add("loot.json needs at least one table"); return problems; }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (Table table in tables)
            {
                if (table == null || string.IsNullOrEmpty(table.id)) { problems.Add("loot: every table needs an id"); continue; }
                if (!seen.Add(table.id)) problems.Add("loot: table " + table.id + " is listed twice");
                if (!(table.rolls >= 1 && table.rolls <= 12)) problems.Add("loot." + table.id + ".rolls must be 1 to 12");
                if (table.entries == null || table.entries.Length == 0) { problems.Add("loot." + table.id + " needs entries"); continue; }
                if (table.entries.Length > 24) problems.Add("loot." + table.id + " has more than 24 entries");

                int total = 0;
                foreach (Entry entry in table.entries)
                {
                    if (entry == null || string.IsNullOrEmpty(entry.item)) { problems.Add("loot." + table.id + ": every entry needs an item"); continue; }
                    if (!(entry.count >= 1 && entry.count <= 999)) problems.Add("loot." + table.id + "." + entry.item + ".count must be 1 to 999");
                    if (!(entry.countMax == 0 || (entry.countMax >= entry.count && entry.countMax <= 999))) problems.Add("loot." + table.id + "." + entry.item + ".countMax must be 0 or at least count");
                    if (!(entry.weight >= 1 && entry.weight <= 1000)) problems.Add("loot." + table.id + "." + entry.item + ".weight must be 1 to 1000");
                    total += entry.weight;
                }

                if (total > 100000) problems.Add("loot." + table.id + ": the weights add up to more than 100000");
            }

            return problems;
        }
    }

    /// <summary>
    /// สุ่มของจากตารางแบบ deterministic (หัวข้อ 10 ขั้น F): ผลขึ้นกับ seed + ตำแหน่ง + ครั้งที่เปิดเท่านั้น
    /// host กับเครื่องเพื่อนจึงได้ของจากกล่องเดียวกันตรงกัน และไม่พึ่ง Random ของ Unity
    /// </summary>
    public sealed class LootRules
    {
        static readonly ModuleLog Log = GameLog.For("Loot");

        public LootConfig Config { get; }

        /// <exception cref="ArgumentException">loot.json ใช้ไม่ได้</exception>
        public LootRules(LootConfig config)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            List<string> problems = config.Validate();
            if (problems.Count > 0) throw new ArgumentException("Invalid loot config: " + string.Join("; ", problems), nameof(config));

            Config = config;
            Log.Info("Loot tables ready", new { tables = config.tables.Length, rolls = config.tables.Sum(table => table.rolls) }, null);
        }

        LootConfig.Table Find(string tableId)
        {
            return Array.Find(Config.tables, table => table != null && table.id == tableId);
        }

        public bool Has(string tableId)
        {
            return tableId != null && Find(tableId) != null;
        }

        public IEnumerable<string> TableIds => Config.tables.Where(table => table != null).Select(table => table.id);

        public IEnumerable<string> ItemsOf(string tableId)
        {
            LootConfig.Table table = Find(tableId);
            return table == null ? Enumerable.Empty<string>() : table.entries.Where(entry => entry != null).Select(entry => entry.item).Distinct(StringComparer.Ordinal);
        }

        /// <summary>
        /// สุ่มของจากตารางหนึ่งครั้ง
        /// </summary>
        /// <param name="tableId">id ตารางใน loot.json</param>
        /// <param name="worldSeed">seed ของโลก</param>
        /// <param name="place">ชื่อสิ่งที่ถูกเปิด เช่น (supply_crate, 12, -4) ใช้ไม่ให้กล่องสองใบที่ช่องเดียวกันให้ของเหมือนตอน re-load</param>
        /// <param name="opening">เปิดครั้งที่เท่าไรของจุดนี้ (นับจาก 0) การขุดซ้ำจุดเดิมต้องได้ของต่างกัน</param>
        public List<KeyValuePair<string, int>> Roll(string tableId, long worldSeed, string place, int opening)
        {
            var taken = new List<KeyValuePair<string, int>>();
            LootConfig.Table table = Find(tableId);
            if (table == null)
            {
                Log.Warn("There is no loot table named " + tableId, new { place, opening });
                return taken;
            }

            uint seed = StableHash.Seed(worldSeed, "loot:" + tableId + ":" + place + ":" + opening);
            int total = table.entries.Sum(entry => entry?.weight ?? 0);
            for (int roll = 0; roll < table.rolls; roll++)
            {
                uint pick = StableHash.At(seed, roll, 0) % (uint)total;
                foreach (LootConfig.Entry entry in table.entries)
                {
                    if (entry == null) continue;
                    if (pick >= (uint)entry.weight) { pick -= (uint)entry.weight; continue; }

                    int max = entry.countMax >= entry.count ? entry.countMax : entry.count;
                    int count = max == entry.count ? entry.count : entry.count + (int)(StableHash.At(seed, roll, 1) % (uint)(max - entry.count + 1));
                    taken.Add(new KeyValuePair<string, int>(entry.item, count));
                    break;
                }
            }

            return taken;
        }

        /// <summary>ของทุกชิ้นในตารางต้องมีใน items.json ไม่งั้นแถบของจะวาดของที่ไม่รู้จัก</summary>
        public List<string> CrossProblems(ItemRules items)
        {
            var problems = new List<string>();
            if (items == null || Config.tables == null) return problems;

            foreach (LootConfig.Table table in Config.tables.Where(t => t != null))
                foreach (LootConfig.Entry entry in table.entries ?? new LootConfig.Entry[0])
                    if (entry != null && !string.IsNullOrEmpty(entry.item) && !items.IsKnown(entry.item))
                        problems.Add("loot." + table.id + " refers to " + entry.item + " which is not in items.json");

            return problems;
        }

        /// <summary>ตารางที่ไม่มีใน digging.json อ้างถึงเลยไม่ใช่ความผิด แต่นับไว้ให้ log เตือนว่าไฟล์เริ่มรก</summary>
        public int UnusedTables(IEnumerable<string> referenced)
        {
            var used = new HashSet<string>(referenced ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
            return Config.tables.Count(table => table != null && !used.Contains(table.id));
        }
    }
}
