using System;
using System.Collections.Generic;
using System.Linq;
using HollowChoir.Logging;
using HollowChoir.World;

namespace HollowChoir.Survival
{
    /// <summary>
    /// โพรงถล่มตามหัวข้อ 4 และ 9 ขั้น D: การขุดช่องที่รอบข้างโล่งหมดคือไม่มีอะไรค้ำ
    /// ครั้งแรกที่รอยร้าวได้แค่ "เสียงร้าว" เตือนก่อน แล้วโพรงจะถล่มจริงเมื่อขุดช่องเดิมหรือช่องติดกันอีกครั้ง
    /// ทุกผลมาจาก world seed และตำแหน่งล้วน ๆ เปิดเซฟซ้ำหรืออีกเครื่องคำนวณก็จะได้เรื่องเดียวกัน
    /// </summary>
    public sealed class CaveIn
    {
        static readonly ModuleLog Log = GameLog.For("Survival");

        /// <summary>เก็บรอยร้าวได้ไม่จำกัดไม่ได้ กันหน่วยความจำโตตามจำนวนช่องที่ขุด</summary>
        public const int MaxCracks = 64;

        static readonly (int x, int y)[] NeighbourOffsets = { (1, 0), (-1, 0), (0, 1), (0, -1) };

        public SurvivalConfig.CaveInRules Rules { get; }

        /// <summary>ช่องที่มีรอยร้าวอยู่ เรียงตามเวลาที่เจอ</summary>
        readonly List<(int x, int y)> _cracks = new List<(int x, int y)>();
        readonly uint _seed;

        /// <exception cref="ArgumentException">กติกาโพรงถล่มใน survival.json ใช้ไม่ได้</exception>
        public CaveIn(SurvivalConfig.CaveInRules rules, long worldSeed)
        {
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            if (rules.unsupportedNeeded < 1 || rules.unsupportedNeeded > 4)
                throw new ArgumentException("caveIn.unsupportedNeeded must be 1 to 4, not " + rules.unsupportedNeeded);
            if (string.IsNullOrWhiteSpace(rules.block)) throw new ArgumentException("caveIn.block must name a block in digging.json");

            Rules = rules;
            _seed = StableHash.Seed(worldSeed, "cave-in");
            Log.Info("Cave-ins ready", new { rules.unsupportedNeeded, rules.chance, rules.deepChance, rules.damage, rules.rubble, rules.block }, null);
        }

        public int Cracks => _cracks.Count;

        /// <summary>ช่องที่เพิ่งขุด (x, y) มีรอบข้างโล่งกี่ช่อง 4 = อุโมงค์ลอย ๆ ไม่มีอะไรค้ำ</summary>
        public static int EmptyAround(int x, int y, Func<int, int, bool> isOpen)
        {
            if (isOpen == null) throw new ArgumentNullException(nameof(isOpen));
            int empty = 0;
            for (int i = 0; i < NeighbourOffsets.Length; i++)
                if (isOpen(x + NeighbourOffsets[i].x, y + NeighbourOffsets[i].y)) empty++;
            return empty;
        }

        /// <summary>
        /// ตัดสินผลหลังขุดช่อง (x, y) เสร็จแล้ว
        /// </summary>
        /// <param name="depth">0-1 ว่าอยู่ลึกแค่ไหน ใช้เพิ่มโอกาสถล่ม</param>
        /// <param name="isOpen">ช่องนี้ว่าง เดินผ่านได้อยู่ไหม</param>
        /// <param name="playerTile">ช่องที่ผู้เล่นยืน ไม่เอาหินถล่มทับช่องนี้</param>
        public Outcome Check(int x, int y, float depth, Func<int, int, bool> isOpen, (int x, int y) playerTile)
        {
            if (isOpen == null) throw new ArgumentNullException(nameof(isOpen));

            // หัวข้อ 13.1: ผนังทุบไม่ได้ จึงไม่มีโพรงที่ผู้เล่นเจาะเอง ไฟล์ปิดไว้ได้โดยไม่ลบระบบ (หัวข้อ 12)
            if (!Rules.enabled) return new Outcome(CaveInKind.None, (x, y), new (int x, int y)[0], 0);

            (int x, int y) cracked = NearestCrack(x, y);
            if (cracked.x != int.MinValue)
            {
                Outcome collapse = Collapse(cracked, isOpen, playerTile);
                _cracks.Remove(cracked);
                Log.Warn("The ceiling came down", new { at = Describe(cracked), dug = Describe((x, y)), tiles = collapse.Rubble.Length, Rules.damage }, null, null);
                return collapse;
            }

            int empty = EmptyAround(x, y, isOpen);
            if (empty < Rules.unsupportedNeeded) return new Outcome(CaveInKind.None, (x, y), new (int x, int y)[0], empty);

            float risk = Rules.chance + (Rules.deepChance - Rules.chance) * Math.Max(0, Math.Min(1, depth));
            if (Roll(x, y) >= risk) return new Outcome(CaveInKind.None, (x, y), new (int x, int y)[0], empty);

            _cracks.Add((x, y));
            if (_cracks.Count > MaxCracks) _cracks.RemoveAt(0);
            Log.Warn("You hear cracking above the new hole", new { at = Describe((x, y)), empty, risk = (float)Math.Round(risk, 2) }, null, null);
            return new Outcome(CaveInKind.Warning, (x, y), new (int x, int y)[0], empty);
        }

        /// <summary>โพรงนี้ยังอยู่หรือไม่ ถ้าผู้เล่นกลบทางไปแล้วก็ไม่ต้องถล่ม</summary>
        public void Forget(int x, int y)
        {
            _cracks.RemoveAll(crack => crack.x == x && crack.y == y);
        }

        /// <summary>Random ที่ไม่ใช้ System.Random: ผลต้องเท่ากันทุกเครื่องและทุกครั้งที่ใช้ seed เดียวกัน</summary>
        double Roll(int x, int y)
        {
            return (StableHash.At(_seed, x, y) & 0xFFFFFF) / (double)(0x1000000);
        }

        (int x, int y) NearestCrack(int x, int y)
        {
            for (int i = 0; i < _cracks.Count; i++)
            {
                (int x, int y) crack = _cracks[i];
                if (Math.Abs(crack.x - x) <= 1 && Math.Abs(crack.y - y) <= 1) return crack;
            }

            return (int.MinValue, int.MinValue);
        }

        /// <summary>เลือกช่องที่จะถูกหินพังทลายทับ: ช่องที่มีรอยร้าวกับโพรงรอบข้างที่ว่าง</summary>
        Outcome Collapse((int x, int y) at, Func<int, int, bool> isOpen, (int x, int y) playerTile)
        {
            var tiles = new List<(int x, int y)>();
            if (isOpen(at.x, at.y) && !IsPlayer(at, playerTile)) tiles.Add(at);

            // เรียงตาม hash เสมอ เครื่องอื่นคำนวณซ้ำต้องได้ช่องเดียวกัน
            (int x, int y)[] around = NeighbourOffsets
                .Select(offset => (x: at.x + offset.x, y: at.y + offset.y))
                .OrderBy(tile => StableHash.At(_seed, tile.x, tile.y))
                .ToArray();

            foreach ((int x, int y) tile in around)
            {
                if (tiles.Count >= Rules.rubble) break;
                if (!isOpen(tile.x, tile.y) || IsPlayer(tile, playerTile)) continue;
                tiles.Add(tile);
            }

            return new Outcome(CaveInKind.Collapse, at, tiles.ToArray(), EmptyAround(at.x, at.y, isOpen));
        }

        static bool IsPlayer((int x, int y) tile, (int x, int y) playerTile)
        {
            return tile.x == playerTile.x && tile.y == playerTile.y;
        }

        static string Describe((int x, int y) tile)
        {
            return "(" + tile.x + ", " + tile.y + ")";
        }

        /// <summary>อะไรเพิ่งเกิดกับโพรงนี้</summary>
        public enum CaveInKind
        {
            None,
            /// <summary>ได้แค่เสียงร้าว ครั้งหน้าตรงนี้อีกคือถล่ม</summary>
            Warning,
            /// <summary>หินพังทลายจริง</summary>
            Collapse
        }

        /// <summary>ผลหนึ่งครั้งของการขุด Rubble = ช่องที่ควรกลายเป็นหินถล่ม</summary>
        public struct Outcome
        {
            public CaveInKind Kind { get; }
            public (int x, int y) At { get; }
            public (int x, int y)[] Rubble { get; }
            /// <summary>รอบข้างโล่งกี่ช่อง ใช้เขียนข้อความให้ผู้เล่นเข้าใจว่าทำไม</summary>
            public int Empty { get; }

            public Outcome(CaveInKind kind, (int x, int y) at, (int x, int y)[] rubble, int empty)
            {
                Kind = kind;
                At = at;
                Rubble = rubble ?? new (int x, int y)[0];
                Empty = empty;
            }

            public bool IsCollapse { get { return Kind == CaveInKind.Collapse; } }
        }
    }
}
