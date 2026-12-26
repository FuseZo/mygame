using System;
using System.Collections.Generic;
using HollowChoir.Logging;

namespace HollowChoir.World
{
    /// <summary>
    /// สิ่งที่ผู้เล่นวางไว้บนแผนที่บนดิน (หัวข้อ 10): กำแพงหิน ทางเดิน และโต๊ะงาน
    /// ใช้กติกาเดียวกันกับใต้ดิน คือดูจาก blocks ใน digging.json แต่ตัดสินตามผิวของแผนที่บนดิน
    /// </summary>
    public sealed class SurfaceBuilds
    {
        static readonly ModuleLog Log = GameLog.For("Surface");

        readonly DiggingConfig _digging;
        readonly Dictionary<(int x, int y), string> _blocks = new Dictionary<(int x, int y), string>();

        /// <summary>ตำแหน่งที่วางไว้ เรียงตามแถวจากบนลงล่าง ใช้เขียนลงไฟล์เซฟ</summary>
        List<(int x, int y)> Sorted()
        {
            var list = new List<(int x, int y)>(_blocks.Keys);
            list.Sort((a, b) => a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
            return list;
        }

        public SurfaceBuilds(DiggingConfig digging)
        {
            if (digging == null) throw new ArgumentNullException(nameof(digging));
            _digging = digging;
        }

        public int Count => _blocks.Count;

        /// <summary>ตำแหน่งที่วางไว้ เรียงตามแถวจากบนลงล่าง ให้ฝ่ายภาพไปวาด</summary>
        public List<(int x, int y)> Positions => Sorted();

        /// <summary>สิ่งก่อสร้างที่วางไว้ช่องนี้ null = ไม่มี</summary>
        public string IdAt(int x, int y)
        {
            string id;
            return _blocks.TryGetValue((x, y), out id) ? id : null;
        }

        public bool HasAt(int x, int y)
        {
            return IdAt(x, y) != null;
        }

        /// <summary>เดินผ่านไม่ได้ไหม ช่องที่มีกำแพงหรือโต๊ะงานย่อม blocked</summary>
        public bool IsSolid(int x, int y)
        {
            DiggingConfig.Block type = TypeAt(x, y);
            return type != null && type.solid;
        }

        public DiggingConfig.Block TypeAt(int x, int y)
        {
            string id = IdAt(x, y);
            return id == null ? null : Array.Find(_digging.blocks, block => block != null && block.id == id);
        }

        /// <summary>หาลำดับสิ่งก่อสร้างใน digging.json ของที่ถือสำหรับช่องนี้ คืน -1 = วางไม่ได้</summary>
        public int BlockFor(string held, SurfaceTile tile)
        {
            if (string.IsNullOrEmpty(held)) return -1;
            bool water = tile.Kind == SurfaceKind.Water;
            if (!CanHoldHere(tile)) return -1;

            for (int i = 0; i < _digging.blocks.Length; i++)
            {
                DiggingConfig.Block type = _digging.blocks[i];
                if (type == null || !type.buildable || type.item != held || type.on == null) continue;
                if (water ? Array.IndexOf(type.on, DiggingConfig.OnWater) >= 0 : Array.IndexOf(type.on, DiggingConfig.OnFloor) >= 0) return i;
            }
            return -1;
        }

        /// <summary>ช่องนี้รองรับสิ่งก่อสร้างได้ไหม ป่าทึบและใต้บ้านไม่ใช่ที่ของเรา</summary>
        static bool CanHoldHere(SurfaceTile tile)
        {
            return tile.Kind != SurfaceKind.Outside && tile.Kind != SurfaceKind.Building && tile.Kind != SurfaceKind.Field;
        }

        /// <summary>
        /// วางของที่ถือลงช่องนี้ และหักของที่ใช้
        /// </summary>
        /// <param name="occupied">มีตัวละครยืนทับช่องนี้</param>
        /// <param name="reserved">ช่องที่ต้องเปิดไว้เสมอ เช่น ทางลงบ้านและประตู</param>
        /// <param name="problem">เหตุผลที่วางไม่ได้ ใช้แสดงให้ผู้เล่นเห็น</param>
        public bool TryPlace(int x, int y, SurfaceTile tile, bool occupied, Func<int, int, bool> reserved, Inventory items, out string problem)
        {
            ChunkCoord chunk = ChunkCoord.Containing(x, y, 32);
            string held = items == null ? null : items.Held;
            Log.Received("surface build", new { x, y, kind = tile.Kind.ToString(), held }, chunk);

            int index = BlockFor(held, tile);
            problem = Describe(index, tile, occupied, reserved, x, y, items);
            if (problem != null)
            {
                Log.Info("Cannot build here", new { x, y, problem }, chunk);
                return false;
            }

            DiggingConfig.Block type = _digging.blocks[index];
            if (!items.TryTake(type.item, type.cost))
            {
                problem = "needs " + type.cost + " " + type.item;
                Log.Info("Cannot build", new { x, y, type.id, problem }, chunk);
                return false;
            }

            _blocks[(x, y)] = type.id;
            Log.Info("Built on the surface", new { x, y, type.id, type.item, left = items.Count(type.item) }, chunk);
            return true;
        }

        string Describe(int index, SurfaceTile tile, bool occupied, Func<int, int, bool> reserved, int x, int y, Inventory items)
        {
            if (items == null) return "no bag";
            // หัวข้อ 12.3 บนดินกับใต้ดินต้องตอบข้อความเดียวกันเมื่อปิดการวางอิสระ
            if (!_digging.freePlacement) return DiggingConfig.FreePlacementOff;
            if (index < 0) return "cannot place " + (items.Held == null ? "an empty hand" : items.Held) + " on " + tile.Kind.ToString().ToLowerInvariant();
            if (HasAt(x, y)) return "something is already built here";
            if (occupied) return "someone is standing here";
            if (reserved != null && reserved(x, y)) return "this tile must stay open";
            return null;
        }

        /// <summary>รื้อสิ่งก่อสร้างที่วางไว้ คืนของที่ใช้วางหนึ่งชิ้น</summary>
        /// <param name="drops">ของที่ใส่กระเป๋าไม่ลงจะตกบนช่องนี้ทันที หัวข้อ 10 ขั้น F null = ห้ามรื้อถ้ากระเป๋าเต็มแบบเดิม</param>
        public bool TryRemove(int x, int y, Inventory items, out string problem, GroundDrops drops = null)
        {
            string id = IdAt(x, y);
            DiggingConfig.Block type = TypeAt(x, y);
            bool room = drops != null || items != null && items.CanFit(type.item, 1);
            problem = id == null ? "nothing is built here"
                : type == null ? "digging.json no longer has block '" + id + "'"
                : room ? null : "your bag has no room for " + type.item;
            if (problem != null) return false;

            _blocks.Remove((x, y));
            int left = items == null ? 1 : items.Add(type.item, 1);
            if (left > 0 && drops != null) drops.Drop(true, x, y, type.item, left);
            Log.Info("Removed a surface build", new { x, y, id, type.item });
            return true;
        }

        /// <summary>มีสิ่งก่อสร้าง id นี้อยู่ใกล้พอที่จะทำงานด้วยไหม ใช้กับโต๊ะงาน</summary>
        public bool IsNear(string blockId, int x, int y, float reach)
        {
            int radius = (int)Math.Ceiling(reach);
            for (int dy = -radius; dy <= radius; dy++)
                for (int dx = -radius; dx <= radius; dx++)
                {
                    if (IdAt(x + dx, y + dy) != blockId) continue;
                    if (Math.Sqrt(dx * (double)dx + dy * dy) <= reach + 0.001) return true;
                }
            return false;
        }

        /// <summary>เขียนลงเซฟเป็น id กับตำแหน่งจากมุมซ้ายบนของแผนที่ทั้งใบ</summary>
        public FarmSave.Placed[] Save()
        {
            var saved = new List<FarmSave.Placed>();
            foreach (var at in Sorted()) saved.Add(new FarmSave.Placed { x = at.Item1, y = at.Item2, block = IdAt(at.Item1, at.Item2) });
            return saved.ToArray();
        }

        /// <summary>โหลดจากเซฟ ของที่ digging.json ไม่มีแล้วจะถูกข้ามพร้อม log</summary>
        public void Restore(FarmSave.Placed[] placed)
        {
            _blocks.Clear();
            if (placed == null) return;
            foreach (FarmSave.Placed entry in placed)
            {
                if (entry == null || string.IsNullOrEmpty(entry.block)) continue;
                if (Array.FindIndex(_digging.blocks, block => block != null && block.id == entry.block) < 0)
                {
                    Log.Warn("digging.json no longer has " + entry.block, new { x = entry.x, y = entry.y });
                    continue;
                }
                _blocks[(entry.x, entry.y)] = entry.block;
            }
        }
    }
}
