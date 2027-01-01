using System;
using System.Collections.Generic;
using System.Linq;

namespace HollowChoir.World
{
    /// <summary>รูปแบบของไฟล์ digging.json (ชื่อ field ต้องตรงกับ key ใน JSON) แก้ไฟล์นี้ได้โดยแผนที่ไม่เปลี่ยน</summary>
    [Serializable]
    public sealed class DiggingConfig
    {
        /// <summary>ข้อความที่ทั้งสองแผนที่คืนตรงกัน เมื่อปิดการวางบล็อกอิสระในไฟล์ (หัวข้อ 12.3)</summary>
        public const string FreePlacementOff = "free placement is off in digging.json, build from a blueprint instead";

        /// <summary>ข้อความที่ทุกแผนที่คืนตรงกัน เมื่อช่องนั้นเป็นผนังที่ยังไม่ได้เปิด (หัวข้อ 13.1)</summary>
        public const string WallsIntact = "the walls here are solid rock, break things that stand on the floor";

        /// <summary>id ของหินธรรมดาที่ไม่มีแร่</summary>
        public const string Rock = "rock";
        public const string OnFloor = "floor";
        public const string OnWater = "water";

        /// <summary>สิ่งที่ขุดได้ id คือ "rock", id ของแร่ใน underground.json หรือ id ของวัตถุใน underground_tiles.json</summary>
        [Serializable]
        public sealed class Dig
        {
            public string id;
            /// <summary>ต้องใช้เครื่องมือ tier นี้ขึ้นไป (ดู crafting.json) 0 = มือเปล่าก็ขุดได้</summary>
            public int tier;
            /// <summary>เวลาขุดด้วยมือเปล่า</summary>
            public float seconds;
            /// <summary>ของที่ได้เมื่อไม่มีตาราง loot หรือใช้เป็นค่าเฉลี่ยเมื่อมีตาราง</summary>
            public string item;
            public int amount;
            /// <summary>ตารางใน loot.json null = ได้ item x amount ตามนี้เสมอ (หัวข้อ 10 ขั้น F)</summary>
            public string loot;
        }

        /// <summary>สิ่งที่ผู้เล่นสร้างได้ ขุดออกแล้วได้ของคืนเท่าที่จ่าย</summary>
        [Serializable]
        public sealed class Block
        {
            public string id;
            /// <summary>วางบน "floor" หรือ "water"</summary>
            public string[] on;
            /// <summary>true = เป็นกำแพง, false = เดินบนได้</summary>
            public bool solid;
            /// <summary>เวลาที่ใช้ขุดออก</summary>
            public float seconds;
            public string item;
            public int cost;
            /// <summary>false = ผู้เล่นวางเองไม่ได้ มีแต่ระบบที่เป็นคนวาง เช่นหินถล่มจากโพรง</summary>
            public bool buildable = true;
        }

        const int MaxBlocks = 250;

        /// <summary>ขุดและสร้างได้ไกลจากตัวละครกี่ช่อง วัดถึงขอบช่องที่ใกล้ที่สุด</summary>
        /// <summary>
        /// true = วางบล็อกที่ถือลงช่องเปล่าได้แบบเดิม (หัวข้อ 10 ขั้น E)
        /// false = ห้ามวางอิสระ เหลือแต่การสร้างจากโครงเงาตามหัวข้อ 12.3 การขุดและการรื้อยังทำได้ปกติ
        /// </summary>
        public bool freePlacement = true;

        /// <summary>
        /// true = ขุดหินที่เป็นผนังได้แบบเดิม (หัวข้อ 8)
        /// false = หัวข้อ 13.1 ผนังทุบไม่ได้ ทำลายได้เฉพาะวัตถุที่ตั้งอยู่บนพื้นกับของที่ผู้เล่นวางไว้
        /// </summary>
        public bool wallsBreakable = true;

        public float reach;
        public Dig[] dig = new Dig[0];
        public Block[] blocks = new Block[0];

        /// <summary>คืนรายการปัญหาทั้งหมด ว่าง = ใช้ได้</summary>
        public List<string> Validate(UndergroundWorld world)
        {
            var problems = new List<string>();
            if (!(reach >= 0.5f && reach <= 10)) problems.Add("reach must be 0.5 to 10");

            CheckIds("dig", dig?.Select(d => d?.id), problems);
            CheckIds("blocks", blocks?.Select(b => b?.id), problems);
            if (problems.Count > 0) return problems;

            var needed = new HashSet<string>(world.Config.ores.Select(ore => ore.id)) { Rock };
            for (int i = 0; i < world.Tiles.Count; i++)
                if (world.Tiles[i].IsObject) needed.Add(world.Tiles[i].Id);
            foreach (string id in needed.Except(dig.Select(d => d.id))) problems.Add("dig: '" + id + "' is on the map but has no entry");
            foreach (string id in dig.Select(d => d.id).Except(needed)) problems.Add("dig." + id + ": no such ore or object");

            foreach (Dig entry in dig)
            {
                CheckCost("dig." + entry.id, entry.seconds, entry.item, "amount", entry.amount, problems);
                if (entry.tier < 0) problems.Add("dig." + entry.id + ".tier must not be negative");
            }

            // หัวข้อ 13.1: เมื่อผนังทุบไม่ได้ ต้องมีอย่างอื่นให้ทุบ ไม่งั้นโลกจะไม่มีทรัพยากรเลย
            if (!wallsBreakable)
            {
                var objects = new HashSet<string>();
                for (int i = 0; i < world.Tiles.Count; i++) if (world.Tiles[i].IsObject) objects.Add(world.Tiles[i].Id);
                if (!dig.Any(entry => objects.Contains(entry.id))) problems.Add("wallsBreakable is off, so dig needs at least one object tile entry");
            }

            if (blocks.Length > MaxBlocks) problems.Add("blocks must have at most " + MaxBlocks + " entries");
            if (blocks.All(block => !block.buildable)) problems.Add("blocks: at least one must be buildable");
            foreach (Block block in blocks)
            {
                string key = "blocks." + block.id;
                CheckCost(key, block.seconds, block.item, "cost", block.cost, problems);
                if (!(block.on?.Length > 0) || block.on.Any(name => name != OnFloor && name != OnWater)) problems.Add(key + ".on must be floor, water or both");
                // ของที่ใช้วางจะหามาจากไหน (ขุดหรือคราฟต์) เป็นเรื่องระหว่างไฟล์ จึงตรวจใน items.json
            }

            return problems;
        }

        static void CheckIds(string key, IEnumerable<string> ids, List<string> problems)
        {
            string[] list = ids?.ToArray() ?? new string[0];
            if (list.Length == 0) problems.Add(key + " must not be empty");
            if (list.Any(string.IsNullOrWhiteSpace)) problems.Add(key + ": every entry needs an id");
            if (list.Distinct().Count() != list.Length) problems.Add(key + ": ids must be unique");
        }

        static void CheckCost(string key, float seconds, string item, string amountName, int amount, List<string> problems)
        {
            if (!(seconds > 0 && seconds <= 60)) problems.Add(key + ".seconds must be more than 0 and at most 60");
            if (string.IsNullOrWhiteSpace(item)) problems.Add(key + ".item must not be empty");
            if (amount < 1 || amount > 999) problems.Add(key + "." + amountName + " must be 1 to 999");
        }
    }
}
