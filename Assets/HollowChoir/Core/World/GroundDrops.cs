using System;
using System.Collections.Generic;
using System.Linq;
using HollowChoir.Logging;

namespace HollowChoir.World
{
    /// <summary>
    /// ของที่ตกอยู่บนพื้น (หัวข้อ 10 ขั้น F) เดิมของที่ใส่กระเป๋าไม่ลงจะถูกเกมปฏิเสธไปเลย
    /// ตอนนี้ของจะหล่นตรงจุดที่ได้มา เดินกลับไปทับแล้วเก็บได้ จึงไม่มีของหายไปเงียบ ๆ และไม่มีทางลัดให้กระเป๋าเต็มแล้วขุดไม่ลง
    /// เก็บตำแหน่งเป็นพิกัดของแผนที่นั้น ๆ (บนดินกับใต้ดินใช้เลขช่องเดียวกันไม่ได้)
    /// </summary>
    public sealed class GroundDrops
    {
        /// <summary>หนึ่งกองบนหนึ่งช่อง ของชนิดเดียวกันซ้อนกันได้ถึง limit ของ items.json</summary>
        public sealed class Stack
        {
            public bool onSurface;
            public int x;
            public int y;
            public string item;
            public int count;
        }

        static readonly ModuleLog Log = GameLog.For("Drops");

        /// <summary>รัศมีที่เดินเข้าไปแล้วของถูกดูดเข้ากระเป๋า เป็นจำนวนช่องจากจุดที่ยืน</summary>
        public const int PickupRadius = 1;

        readonly ItemRules _rules;
        readonly List<Stack> _stacks = new List<Stack>();

        public GroundDrops(ItemRules rules = null)
        {
            _rules = rules ?? ItemRules.Bare;
        }

        public int Count => _stacks.Count;

        public int TotalOnGround => _stacks.Sum(stack => stack.count);

        /// <summary>เพิ่มทุกครั้งที่มีการเปลี่ยน ฝ่ายภาพใช้รู้ว่าต้องวาดใหม่หรือเปล่า</summary>
        public int Version { get; private set; }

        /// <summary>กองทั้งหมด เรียงแน่นอนเสมอ host กับเพื่อนจึงวาดเหมือนกัน</summary>
        public IEnumerable<Stack> Stacks => _stacks.OrderBy(stack => stack.onSurface)
            .ThenBy(stack => stack.y).ThenBy(stack => stack.x).ThenBy(stack => stack.item, StringComparer.Ordinal);

        /// <summary>
        /// ทำของหล่นลงพื้น รวมกับกองเดิมที่ยังไม่เต็มก่อน แล้วค่อยเปิดกองใหม่
        /// </summary>
        /// <param name="chunk">chunk ที่เกิดเหตุ ใช้เขียน log ให้กระโดดไปหาได้ในไฟล์ log</param>
        public void Drop(bool onSurface, int x, int y, string item, int count, ChunkCoord? chunk = null)
        {
            if (string.IsNullOrEmpty(item) || count <= 0) return;

            int limit = Math.Max(1, _rules.StackOf(item));
            int left = count;
            foreach (Stack stack in _stacks.Where(stack => stack.onSurface == onSurface && stack.x == x && stack.y == y && stack.item == item))
            {
                if (left <= 0) break;
                int room = limit - stack.count;
                if (room <= 0) continue;
                int take = Math.Min(room, left);
                stack.count += take;
                left -= take;
                Version++;
            }

            if (left > 0)
            {
                // กองที่เกินเพดานการซ้อนวางกองที่สองบนช่องเดียวกัน ไม่ได้หายไปไหน
                while (left > 0)
                {
                    int take = Math.Min(limit, left);
                    _stacks.Add(new Stack { onSurface = onSurface, x = x, y = y, item = item, count = take });
                    left -= take;
                    Version++;
                }
            }

            Log.Info("Dropped on the ground", new { item, count, left = count - left, x, y, onSurface, stacks = _stacks.Count }, chunk);
        }

        /// <summary>กองที่อยู่ใกล้มือผู้เล่น เรียงจากช่องที่ยืนอยู่ก่อน แล้วจึงช่องรอบข้าง</summary>
        public List<Stack> Near(bool onSurface, int x, int y)
        {
            return _stacks.Where(stack => stack.onSurface == onSurface)
                .OrderBy(stack => Math.Abs(stack.x - x) + Math.Abs(stack.y - y))
                .ThenBy(stack => stack.y).ThenBy(stack => stack.x)
                .Where(stack => Math.Abs(stack.x - x) + Math.Abs(stack.y - y) <= PickupRadius)
                .ToList();
        }

        /// <summary>
        /// เดินทับแล้วเก็บของเข้ากระเป๋า เอาเท่าที่ช่องว่างพอ กองที่เก็บหมดจะหายไปจากพื้น
        /// </summary>
        /// <returns>รายการของที่เก็บได้ คืนค่าว่างเมื่อไม่ได้อะไร</returns>
        public List<KeyValuePair<string, int>> Pickup(bool onSurface, int x, int y, Inventory items, ChunkCoord? chunk = null)
        {
            if (items == null) return new List<KeyValuePair<string, int>>();

            var taken = new List<KeyValuePair<string, int>>();
            foreach (Stack stack in Near(onSurface, x, y))
            {
                int room = items.SpaceFor(stack.item);
                if (room <= 0) continue;

                int grab = Math.Min(room, stack.count);
                items.Add(stack.item, grab);
                stack.count -= grab;
                taken.Add(new KeyValuePair<string, int>(stack.item, grab));
                Version++;
                Log.Info("Picked up from the ground", new { item = stack.item, grab, x = stack.x, y = stack.y, onSurface, left = stack.count }, chunk);
            }

            _stacks.RemoveAll(stack => stack.count <= 0);
            return taken;
        }

        /// <summary>ของบนพื้นช่องนี้มีกี่ชิ้น ใช้แสดงในข้อมูลหน้าจอ</summary>
        public int CountAt(bool onSurface, int x, int y)
        {
            return _stacks.Where(stack => stack.onSurface == onSurface && stack.x == x && stack.y == y).Sum(stack => stack.count);
        }

        /// <summary>เขียนลงไฟล์เซฟ เรียงแน่นอนเสมอ</summary>
        public WorldSave.Drop[] Save()
        {
            return Stacks.Select(stack => new WorldSave.Drop
            {
                x = stack.x,
                y = stack.y,
                onSurface = stack.onSurface,
                item = stack.item,
                count = stack.count
            }).ToArray();
        }

        /// <summary>โหลดจากเซฟ ของที่ items.json ไม่มีแล้วจะถูกข้ามพร้อม log</summary>
        public void Restore(WorldSave.Drop[] drops, long worldSeed)
        {
            _stacks.Clear();
            Version++;
            if (drops == null) return;

            foreach (WorldSave.Drop drop in drops)
            {
                if (drop == null || string.IsNullOrEmpty(drop.item) || drop.count <= 0) continue;
                if (!_rules.IsKnown(drop.item))
                {
                    Log.Warn("items.json no longer has " + drop.item, new { x = drop.x, y = drop.y, onSurface = drop.onSurface, worldSeed });
                    continue;
                }

                _stacks.Add(new Stack { onSurface = drop.onSurface, x = drop.x, y = drop.y, item = drop.item, count = drop.count });
            }

            if (_stacks.Count > 0) Log.Info("Ground items restored", new { stacks = _stacks.Count, pieces = TotalOnGround, worldSeed });
        }
    }
}
