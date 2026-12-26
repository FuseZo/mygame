using System;
using System.Collections.Generic;
using HollowChoir.Logging;

namespace HollowChoir.World
{
    /// <summary>
    /// ของที่ผู้เล่นหนึ่งคนถืออยู่ เป็นช่อง ๆ ซ้อนกันได้ และเลือกได้หนึ่งช่องว่าถืออะไร (หัวข้อ 10 ขั้น E)
    /// แถบของแบ่งเป็น hotbar ล่างจอก่อน แล้วจึงเป็นกระเป๋าที่เปิดด้วย Tab
    /// API เดิม (Count, Add, TryTake, Items) ยังใช้ได้เหมือนสมัยที่ยังไม่จำกัดช่อง
    /// </summary>
    public sealed class Inventory
    {
        static readonly ModuleLog Log = GameLog.For("Inventory");

        readonly string[] _item;
        readonly int[] _count;
        readonly Dictionary<string, int> _totals = new Dictionary<string, int>(StringComparer.Ordinal);
        IReadOnlyDictionary<string, int> _view;

        public ItemRules Rules { get; }

        /// <summary>เลขช่องที่เลือกอยู่ เริ่มที่ 0 เสมอ</summary>
        public int Selected { get; private set; }

        public Inventory(ItemRules rules = null)
        {
            Rules = rules ?? ItemRules.Bare;
            int slots = Math.Max(1, Rules.TotalSlots);
            _item = new string[slots];
            _count = new int[slots];
        }

        public int SlotCount => _item.Length;

        public int HotbarSlots => Math.Min(Rules.HotbarSlots, _item.Length);

        /// <summary>ช่องนี้อยู่บนแถบล่างจอไหม ถ้ามีกระเป๋า กระเป๋าคือช่องที่เหลือ</summary>
        public bool IsHotbar(int slot)
        {
            return slot >= 0 && slot < HotbarSlots;
        }

        /// <summary>ของในช่องที่เลือก อยู่ที่ไหนก็ถืออันนี้ null = มือเปล่า</summary>
        public string Held => ItemAt(Selected);

        public int HeldCount => CountAt(Selected);

        public string ItemAt(int slot)
        {
            return slot >= 0 && slot < _item.Length ? _item[slot] : null;
        }

        public int CountAt(int slot)
        {
            return slot >= 0 && slot < _count.Length ? _count[slot] : 0;
        }

        public int Count(string item)
        {
            int total;
            return item != null && _totals.TryGetValue(item, out total) ? total : 0;
        }

        /// <summary>สรุปเป็น id กับจำนวนรวม เรียงตาม ordinal เหมือนของเดิม</summary>
        public IReadOnlyDictionary<string, int> Items
        {
            get
            {
                if (_view == null) _view = new SortedDictionary<string, int>(_totals, StringComparer.Ordinal);
                return _view;
            }
        }

        /// <summary>ช่องที่ยังว่างทั้งกระเป๋า</summary>
        public int FreeSlots
        {
            get
            {
                int free = 0;
                for (int slot = 0; slot < _item.Length; slot++) if (_item[slot] == null) free++;
                return free;
            }
        }

        /// <summary>เก็บของ idนี้ได้เพิ่มอีกกี่ชิ้น รวมช่องที่ซ้อนค้างอยู่</summary>
        public int SpaceFor(string item)
        {
            int stack = Rules.StackOf(item);
            int room = 0;
            for (int slot = 0; slot < _item.Length; slot++)
            {
                if (_item[slot] == null) room += stack;
                else if (string.Equals(_item[slot], item, StringComparison.Ordinal)) room += Math.Max(0, stack - _count[slot]);
            }
            return room;
        }

        public bool CanFit(string item, int amount)
        {
            return amount <= 0 || SpaceFor(item) >= amount;
        }

        /// <summary>เลือกช่องด้วยปุ่มตัวเลขหรือล้อเมาส์ เลยขอบคือไม่เปลี่ยน</summary>
        /// <returns>false = ช่องนั้นไม่มีอยู่จริง</returns>
        /// <summary>
        /// เลือกช่องแรกที่วางเครื่องมืออยู่ ใช้ตอนสร้างโลกใหม่ เพราะเกมนี้ต้องถือจึงจะขุดได้
        /// เรียงจากแถบของลงกระเป๋า จึงได้ของใกล้มือก่อน
        /// </summary>
        /// <returns>false = ในกระเป๋าไม่มีเครื่องมือเลย</returns>
        public bool SelectFirstTool(Func<string, bool> isTool)
        {
            if (isTool == null) throw new ArgumentNullException(nameof(isTool));
            for (int slot = 0; slot < SlotCount; slot++)
            {
                string id = ItemAt(slot);
                if (id != null && isTool(id) && Select(slot)) return true;
            }

            return false;
        }

        public bool Select(int slot)
        {
            if (slot < 0 || slot >= _item.Length) return false;
            if (slot == Selected) return true;

            Log.Info("Held item changes", new { from = Selected, to = slot, was = Held, willBe = _item[slot] });
            Selected = slot;
            return true;
        }

        /// <summary>เลื่อนที่เลือกบน hotbar เท่านั้น (ล้อเมาส์) หมุนวนกลับปลาย</summary>
        public void ScrollHotbar(int step)
        {
            int size = HotbarSlots;
            if (size <= 0) return;
            int next = ((Selected % size) + step % size + size) % size;
            Select(next);
        }

        /// <summary>
        /// ใส่ของลงกระเป๋า เหมือน API เดิมแต่ล้นได้
        /// </summary>
        /// <returns>จำนวนชิ้นที่เก็บไม่ได้ เพราะกระเป๋าเต็ม (0 = เข้าครบ)</returns>
        public int Add(string item, int amount)
        {
            if (string.IsNullOrEmpty(item)) throw new ArgumentException("An item needs an id", nameof(item));
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount), amount, "Use TryTake to remove items");
            if (amount == 0) return 0;

            int left = FillStacks(item, amount);
            left = OpenStacks(item, left);
            if (left > 0) Log.Warn("The bag is full", new { item, wanted = amount, stored = amount - left, free = FreeSlots });
            return left;
        }

        /// <summary>เก็บได้ครบไหม ถ้าไม่ครบก็ไม่เก็บอะไรเลย ใช้กับของที่ต้องได้แน่นอน</summary>
        public bool TryAdd(string item, int amount, out int stored)
        {
            stored = 0;
            if (!CanFit(item, amount))
            {
                Log.Info("Cannot store", new { item, amount, room = SpaceFor(item) });
                return false;
            }
            stored = amount - Add(item, amount);
            return true;
        }

        /// <summary>หักของออกทั้งหมดจากช่องหน้าสุดก่อน มีไม่พอ = ไม่หักอะไรเลย</summary>
        /// <returns>false = มีไม่พอ และไม่ได้หักอะไรออก</returns>
        public bool TryTake(string item, int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount), amount, "Use Add to put items in");
            if (Count(item) < amount) return false;
            if (amount == 0) return true;

            int left = amount;
            for (int slot = 0; slot < _item.Length && left > 0; slot++)
            {
                if (!string.Equals(_item[slot], item, StringComparison.Ordinal)) continue;
                int taken = Math.Min(left, _count[slot]);
                TakeFromSlot(slot, taken);
                left -= taken;
            }
            return true;
        }

        /// <summary>หักเฉพาะจากช่องหนึ่ง ใช้ตอนวางของหรือทำตก</summary>
        public bool TryTakeFrom(int slot, int amount)
        {
            if (amount < 0 || CountAt(slot) < amount) return false;
            TakeFromSlot(slot, amount);
            return true;
        }

        /// <summary>ย้ายหรือสลับของสองช่อง ใช้ตอนลากของในกระเป๋า ของชนิดเดียวกันจะซ้อนกันก่อน</summary>
        /// <returns>false = หมายเลขช่องไม่มีอยู่จริง หรือซ้อนเกินจำนวนที่รับได้</returns>
        public bool MoveOrSwap(int from, int to)
        {
            if (from == to) return true;
            if (from < 0 || from >= _item.Length || to < 0 || to >= _item.Length) return false;

            string moving = _item[from];
            int amount = _count[from];
            if (moving == null) return true; // ช่องว่างย้ายไปช่องไหนก็ไม่มีอะไรเกิด

            string other = _item[to];
            int otherCount = _count[to];
            if (other != null && string.Equals(moving, other, StringComparison.Ordinal))
            {
                if (otherCount + amount > Rules.StackOf(moving)) return false;
                TakeFromSlot(from, amount);
                Put(to, moving, amount);
                return true;
            }

            if (other != null && amount > Rules.StackOf(moving)) return false;
            TakeFromSlot(from, amount);
            if (other != null) TakeFromSlot(to, otherCount);
            Put(to, moving, amount);
            if (other != null) Put(from, other, otherCount);
            return true;
        }

        /// <summary>เอาของทุกอย่างของ id ออก คืนจำนวนที่เอาได้จริง ใช้กับสูตรที่ต้องมีแน่</summary>
        public int TakeAll(string item)
        {
            int taken = 0;
            for (int slot = 0; slot < _item.Length; slot++)
            {
                if (!string.Equals(_item[slot], item, StringComparison.Ordinal)) continue;
                taken += _count[slot];
                TakeFromSlot(slot, _count[slot]);
            }
            return taken;
        }

        /// <summary>
        /// วางของลงช่องหนึ่งตรง ๆ ใช้ตอนโหลดเซฟ ช่องไม่ว่างหรือซ้อนเกินคือใช้ไม่ได้
        /// </summary>
        /// <returns>false = ช่องนี้ใส่ไม่ได้</returns>
        public bool FillSlot(int slot, string item, int count)
        {
            if (string.IsNullOrEmpty(item) || count <= 0) return false;
            if (slot < 0 || slot >= _item.Length) return false;
            if (_item[slot] != null || count > Rules.StackOf(item)) return false;

            Put(slot, item, count);
            return true;
        }

        /// <summary>
        /// ใส่ของตามลำดับ id กับจำนวน ใช้โหลดเซฟเก่าที่ไม่มีเลขช่อง
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">จำนวนติดลบ</exception>
        public void FillFrom(IEnumerable<KeyValuePair<string, int>> stacks)
        {
            if (stacks == null) return;
            foreach (KeyValuePair<string, int> stack in stacks) Add(stack.Key, stack.Value);
        }

        int FillStacks(string item, int amount)
        {
            int stack = Rules.StackOf(item);
            for (int slot = 0; slot < _item.Length && amount > 0; slot++)
            {
                if (!string.Equals(_item[slot], item, StringComparison.Ordinal)) continue;
                int room = stack - _count[slot];
                if (room <= 0) continue;
                int put = Math.Min(room, amount);
                Put(slot, item, put);
                amount -= put;
            }
            return amount;
        }

        int OpenStacks(string item, int amount)
        {
            int stack = Rules.StackOf(item);
            for (int slot = 0; slot < _item.Length && amount > 0; slot++)
            {
                if (_item[slot] != null) continue;
                int put = Math.Min(stack, amount);
                Put(slot, item, put);
                amount -= put;
            }
            return amount;
        }

        void Put(int slot, string item, int amount)
        {
            _item[slot] = item;
            _count[slot] = checked(_count[slot] + amount);
            _totals[item] = checked(Count(item) + amount);
            _view = null;
        }

        void TakeFromSlot(int slot, int amount)
        {
            string item = _item[slot];
            if (item == null || amount <= 0) return;

            _count[slot] -= amount;
            _totals[item] -= amount;
            if (_count[slot] <= 0)
            {
                _count[slot] = 0;
                _item[slot] = null;
                // ช่องว่างแล้วไม่ได้แปลว่าไม่มีของชนิดนี้ ยังเหลืออยู่ในช่องอื่นอีกไหม
                if (_totals[item] <= 0) _totals.Remove(item);
            }
            _view = null;
        }
    }
}
