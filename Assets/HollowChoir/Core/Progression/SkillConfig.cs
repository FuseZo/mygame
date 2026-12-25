using System;
using System.Collections.Generic;
using System.Linq;

namespace HollowChoir.Progression
{
    /// <summary>
    /// รูปแบบของไฟล์ skills.json (หัวข้อ 4 ของเอกสารออกแบบ)
    /// ชื่อ field ต้องตรงกับ key ใน JSON และใส่ public ไว้ให้ JsonUtility เขียนอ่านได้
    /// ทุกตัวเลขอยู่ในไฟล์นี้ เพื่อให้ปรับความเร็วการโตได้โดยไม่แก้โค้ด
    /// </summary>
    [Serializable]
    public sealed class SkillConfig
    {
        /// <summary>ผลของความสามารถที่โค้ดรู้จัก ถ้าใส่ชื่ออื่นจะ validate ไม่ผ่าน</summary>
        public static readonly string[] KnownEffects = { "dig_speed", "extra_item_chance", "reach_bonus", "xp_bonus" };

        [Serializable]
        public sealed class Path
        {
            public string id;
            public string name;
        }

        [Serializable]
        public sealed class Line
        {
            public string id;
            public string name;
            public Path[] paths = new Path[0];
        }

        /// <summary>ให้ กี่ xp เมื่อเกิด action นี้ เช่น "dig:copper" หรือ "craft" ทั้งหมวด</summary>
        [Serializable]
        public sealed class Award
        {
            public string action;
            public string path;
            public int xp;
        }

        [Serializable]
        public sealed class Ability
        {
            public string id;
            public string path;
            /// <summary>เลเวลที่เปิดให้เลือก ต้องเป็นตัวเลขห่างกันตาม choiceEvery</summary>
            public int level;
            public string name;
            public string effect;
            public float value;
            /// <summary>ข้อความที่ผู้เล่นเห็น</summary>
            public string text;
        }

        /// <summary>เงื่อนไขเปิดบอส ใช้อักษรย่อตรงกับ bosses ใน underground.json</summary>
        [Serializable]
        public sealed class BossGate
        {
            public string id;
            /// <summary>สายหลักที่ต้องเก่ง ถ้าเว้นว่าง = บอสเปิดเกม ไม่ต้องมีเงื่อนไข</summary>
            public string line;
            public int main;
            public int secondary;
        }

        /// <summary>เลเวลสูงสุดของแต่ละทางย่อย หัวข้อ 4 กำหนด 1-20</summary>
        public int maxLevel = 20;
        /// <summary>xp ที่ต้องเก็บจากเลเวล i+1 ไปเลเวล i+2 ต้องยาว maxLevel - 1 ค่า</summary>
        public int[] xpToLevel = new int[0];
        /// <summary>ทุกกี่เลเวลให้เลือกความสามารถหนึ่งจากสอง</summary>
        public int choiceEvery = 5;
        public Line[] lines = new Line[0];
        public Award[] awards = new Award[0];
        public Ability[] abilities = new Ability[0];
        public BossGate[] bosses = new BossGate[0];

        public Path[] AllPaths()
        {
            return (lines ?? new Line[0]).Where(line => line?.paths != null).SelectMany(line => line.paths).Where(path => path != null).ToArray();
        }

        public string LineOf(string pathId)
        {
            Line line = (lines ?? new Line[0]).FirstOrDefault(l => l?.paths != null && l.paths.Any(p => p != null && p.id == pathId));
            return line?.id;
        }

        /// <summary>ทางย่อยที่เปิดให้เลือกความสามารถได้ที่เลเวลนี้</summary>
        public int[] ChoiceLevels()
        {
            var levels = new List<int>();
            for (int level = Math.Max(1, choiceEvery); level <= maxLevel; level += Math.Max(1, choiceEvery)) levels.Add(level);
            return levels.ToArray();
        }

        /// <summary>คืนรายการปัญหาทั้งหมด ว่าง = ใช้ได้</summary>
        public List<string> Validate()
        {
            var problems = new List<string>();
            if (maxLevel < 2 || maxLevel > 99) problems.Add("maxLevel must be 2 to 99");
            if (choiceEvery < 1 || choiceEvery > maxLevel) problems.Add("choiceEvery must be 1 to maxLevel");
            if (xpToLevel == null || xpToLevel.Length != maxLevel - 1)
                problems.Add("xpToLevel must have " + (maxLevel - 1) + " values, it has " + (xpToLevel?.Length ?? -1));
            if (xpToLevel != null && xpToLevel.Any(xp => xp <= 0)) problems.Add("xpToLevel values must be more than 0");
            if (xpToLevel != null)
                for (int i = 1; i < xpToLevel.Length; i++)
                    if (xpToLevel[i] < xpToLevel[i - 1]) { problems.Add("xpToLevel must not go down as levels rise"); break; }

            if (lines == null || lines.Length == 0) problems.Add("lines: need at least one");
            foreach (Line line in lines ?? new Line[0])
            {
                if (string.IsNullOrWhiteSpace(line?.id)) problems.Add("lines: every entry needs an id");
                if (line?.paths == null || line.paths.Length == 0) problems.Add("lines." + line?.id + ": needs at least one path");
            }

            Path[] paths = AllPaths();
            if (paths.Select(path => path.id).Distinct().Count() != paths.Length) problems.Add("path ids must be unique across all lines");
            var known = new HashSet<string>(paths.Select(path => path.id), StringComparer.Ordinal);

            if (awards == null || awards.Length == 0) problems.Add("awards: need at least one");
            foreach (Award award in awards ?? new Award[0])
            {
                if (string.IsNullOrWhiteSpace(award?.action)) problems.Add("awards: every entry needs an action");
                if (award.xp <= 0) problems.Add("awards." + award?.action + ".xp must be more than 0");
                if (!known.Contains(award?.path)) problems.Add("awards." + award?.action + ".path: no such path '" + award?.path + "'");
            }
            if ((awards ?? new Award[0]).Where(a => a != null).Select(a => a.action).Distinct().Count() != (awards ?? new Award[0]).Length)
                problems.Add("awards: an action may only appear once");

            ValidateAbilities(problems, known);
            ValidateBosses(problems);
            return problems;
        }

        void ValidateAbilities(List<string> problems, HashSet<string> known)
        {
            int[] choiceLevels = ChoiceLevels();
            foreach (Ability ability in abilities ?? new Ability[0])
            {
                if (string.IsNullOrWhiteSpace(ability?.id)) problems.Add("abilities: every entry needs an id");
                if (!known.Contains(ability?.path)) problems.Add("abilities." + ability?.id + ".path: no such path '" + ability?.path + "'");
                if (Array.IndexOf(choiceLevels, ability?.level ?? 0) < 0)
                    problems.Add("abilities." + ability?.id + ".level must be one of " + string.Join(",", choiceLevels));
                if (Array.IndexOf(KnownEffects, ability?.effect) < 0)
                    problems.Add("abilities." + ability?.id + ".effect must be one of " + string.Join(",", KnownEffects));
                if (!(ability?.value > 0 && ability.value <= 10)) problems.Add("abilities." + ability?.id + ".value must be more than 0 and at most 10");
            }
            if ((abilities ?? new Ability[0]).Where(a => a != null).Select(a => a.id).Distinct().Count() != (abilities ?? new Ability[0]).Length)
                problems.Add("abilities: ids must be unique");

            // หัวข้อ 4: ทุก 5 เลเวลเลือก 1 จาก 2 จึงต้องมีสองตัวเลือกเสมอต่อหนึ่ง (ทางย่อย, เลเวล)
            foreach (var group in (abilities ?? new Ability[0]).Where(a => a != null).GroupBy(a => a.path + "/" + a.level))
                if (group.Count() != 2) problems.Add("abilities at " + group.Key + " must offer exactly 2 choices, it has " + group.Count());
        }

        void ValidateBosses(List<string> problems)
        {
            var lineIds = new HashSet<string>((lines ?? new Line[0]).Where(l => l != null).Select(l => l.id), StringComparer.Ordinal);
            foreach (BossGate gate in bosses ?? new BossGate[0])
            {
                if (string.IsNullOrWhiteSpace(gate?.id)) problems.Add("bosses: every entry needs an id");
                if (string.IsNullOrEmpty(gate?.line)) continue; // บอสเปิดเกมไม่มีเงื่อนไข
                if (!lineIds.Contains(gate.line)) problems.Add("bosses." + gate.id + ".line: no such line '" + gate.line + "'");
                if (gate.main < 1 || gate.main > maxLevel) problems.Add("bosses." + gate.id + ".main must be 1 to " + maxLevel);
                if (gate.secondary < 1 || gate.secondary > maxLevel) problems.Add("bosses." + gate.id + ".secondary must be 1 to " + maxLevel);
            }
            if ((bosses ?? new BossGate[0]).Where(b => b != null).Select(b => b.id).Distinct().Count() != (bosses ?? new BossGate[0]).Length)
                problems.Add("bosses: ids must be unique");
        }
    }
}
