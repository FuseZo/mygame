using System;
using System.Collections.Generic;

namespace HollowChoir.World
{
    /// <summary>
    /// เก็บบล็อกที่คำนวณแล้ว เรียกจากหลาย thread ได้และแต่ละบล็อกถูกคำนวณครั้งเดียว
    /// เมื่อเต็มจะทิ้งครึ่งที่ไม่ได้ใช้นานกว่า การทิ้งไม่เปลี่ยนแผนที่ เพราะคำนวณใหม่ได้ผลเดิม
    /// </summary>
    sealed class BlockCache<T>
    {
        readonly object _gate = new object();
        readonly int _halfCapacity;
        readonly Func<(int layer, int x, int y), T> _create;
        Dictionary<(int, int, int), Lazy<T>> _recent = new Dictionary<(int, int, int), Lazy<T>>();
        Dictionary<(int, int, int), Lazy<T>> _older = new Dictionary<(int, int, int), Lazy<T>>();

        public BlockCache(int halfCapacity, Func<(int layer, int x, int y), T> create)
        {
            _halfCapacity = halfCapacity;
            _create = create;
        }

        public T Get(int layer, int x, int y)
        {
            var key = (layer, x, y);
            Lazy<T> block;
            lock (_gate)
            {
                if (!_recent.TryGetValue(key, out block))
                {
                    if (!_older.TryGetValue(key, out block)) block = new Lazy<T>(() => _create(key));
                    if (_recent.Count >= _halfCapacity)
                    {
                        _older = _recent;
                        _recent = new Dictionary<(int, int, int), Lazy<T>>();
                    }

                    _recent.Add(key, block);
                }
            }

            return block.Value; // คำนวณนอก lock เพื่อไม่ให้ thread อื่นรอ
        }
    }
}
