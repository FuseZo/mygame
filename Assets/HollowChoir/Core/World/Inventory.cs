using System;
using System.Collections.Generic;

namespace HollowChoir.World
{
    /// <summary>ของที่ผู้เล่นหนึ่งคนถืออยู่ ยังไม่จำกัดช่องหรือน้ำหนัก</summary>
    public sealed class Inventory
    {
        readonly SortedDictionary<string, int> _items = new SortedDictionary<string, int>(StringComparer.Ordinal);

        public IReadOnlyDictionary<string, int> Items => _items;

        public int Count(string item)
        {
            return _items.TryGetValue(item, out int count) ? count : 0;
        }

        public void Add(string item, int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount), amount, "Use TryTake to remove items");
            _items[item] = checked(Count(item) + amount);
        }

        /// <returns>false = มีไม่พอ และไม่ได้หักอะไรออก</returns>
        public bool TryTake(string item, int amount)
        {
            int left = Count(item) - amount;
            if (left < 0) return false;

            if (left == 0) _items.Remove(item);
            else _items[item] = left;
            return true;
        }
    }
}
