using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using HollowChoir.Logging;

namespace HollowChoir.World
{
    /// <summary>
    /// โหลด chunk รอบผู้เล่นบน thread เบื้องหลัง และทิ้งเมื่ออยู่ไกล
    /// ทุกเมธอดต้องเรียกจาก main thread มีแค่ create ที่ทำงานบน thread อื่น
    /// </summary>
    /// <typeparam name="T">สิ่งที่สร้างจากหนึ่ง chunk</typeparam>
    public sealed class ChunkStreamer<T>
    {
        /// <summary>ทิ้งเมื่อไกลกว่าระยะโหลดหนึ่ง chunk เพื่อไม่ให้โหลดสลับกับทิ้งเมื่อเดินไปมาตรงขอบ</summary>
        const int KeepMargin = 1;

        static readonly ModuleLog Log = GameLog.For("ChunkStream");

        readonly int _radius;
        readonly int _maxPending;
        readonly Func<ChunkCoord, bool> _exists;
        readonly Func<ChunkCoord, T> _create;
        readonly Dictionary<ChunkCoord, T> _loaded = new Dictionary<ChunkCoord, T>();
        readonly Dictionary<ChunkCoord, Task<T>> _pending = new Dictionary<ChunkCoord, Task<T>>();
        readonly HashSet<ChunkCoord> _failed = new HashSet<ChunkCoord>();
        readonly List<ChunkCoord> _offsets = new List<ChunkCoord>();
        readonly List<ChunkCoord> _buffer = new List<ChunkCoord>();
        ChunkCoord? _center;

        public int LoadedCount => _loaded.Count;

        /// <param name="radius">โหลดรอบ chunk ของผู้เล่นออกไปกี่ chunk</param>
        /// <param name="maxPending">สร้างพร้อมกันได้มากสุดกี่ chunk</param>
        /// <param name="exists">chunk นี้อยู่ในโลกหรือไม่</param>
        /// <param name="create">ถูกเรียกจาก thread อื่น ห้ามแตะ object ของ Unity</param>
        public ChunkStreamer(int radius, int maxPending, Func<ChunkCoord, bool> exists, Func<ChunkCoord, T> create)
        {
            _radius = radius;
            _maxPending = maxPending;
            _exists = exists;
            _create = create;
            for (int y = -radius; y <= radius; y++)
                for (int x = -radius; x <= radius; x++)
                    _offsets.Add(new ChunkCoord(x, y));
            _offsets.Sort((a, b) => (a.X * a.X + a.Y * a.Y).CompareTo(b.X * b.X + b.Y * b.Y)); // ใกล้สุดก่อน
        }

        public bool TryGet(ChunkCoord chunk, out T value)
        {
            return _loaded.TryGetValue(chunk, out value);
        }

        /// <summary>เรียกทุกเฟรม</summary>
        /// <param name="maxLoads">รับ chunk ที่เสร็จแล้วได้มากสุดกี่อันในเฟรมนี้ เพื่อไม่ให้ภาพกระตุก</param>
        public void Update(ChunkCoord center, int maxLoads, Action<ChunkCoord, T> onLoaded, Action<ChunkCoord, T> onUnloaded)
        {
            if (!_center.HasValue || !_center.Value.Equals(center))
            {
                Log.Received("new center chunk", new { center, loaded = _loaded.Count, pending = _pending.Count }, center);
                _center = center;
                Unload(center, onUnloaded);
            }

            TakeFinished(center, maxLoads, onLoaded);
            StartMissing(center);
        }

        void Unload(ChunkCoord center, Action<ChunkCoord, T> onUnloaded)
        {
            _failed.RemoveWhere(chunk => chunk.DistanceTo(center) > _radius + KeepMargin); // กลับมาใหม่แล้วลองอีกครั้งได้
            _buffer.Clear();
            foreach (ChunkCoord chunk in _loaded.Keys)
                if (chunk.DistanceTo(center) > _radius + KeepMargin) _buffer.Add(chunk);

            foreach (ChunkCoord chunk in _buffer)
            {
                T value = _loaded[chunk];
                _loaded.Remove(chunk);
                onUnloaded(chunk, value);
            }
        }

        void TakeFinished(ChunkCoord center, int maxLoads, Action<ChunkCoord, T> onLoaded)
        {
            _buffer.Clear();
            foreach (KeyValuePair<ChunkCoord, Task<T>> item in _pending)
                if (item.Value.IsCompleted) _buffer.Add(item.Key);

            int loads = 0;
            foreach (ChunkCoord chunk in _buffer)
            {
                if (loads == maxLoads) return;

                Task<T> task = _pending[chunk];
                _pending.Remove(chunk);
                if (task.IsFaulted)
                {
                    _failed.Add(chunk);
                    Log.Error("Cannot build chunk, it stays empty until the player leaves and returns", new { chunk, center }, task.Exception.GetBaseException(), chunk);
                }
                else if (chunk.DistanceTo(center) <= _radius + KeepMargin)
                {
                    _loaded.Add(chunk, task.Result);
                    onLoaded(chunk, task.Result);
                    loads++;
                }
            }
        }

        void StartMissing(ChunkCoord center)
        {
            foreach (ChunkCoord offset in _offsets)
            {
                if (_pending.Count >= _maxPending) return;

                var chunk = new ChunkCoord(center.X + offset.X, center.Y + offset.Y);
                if (_loaded.ContainsKey(chunk) || _pending.ContainsKey(chunk) || _failed.Contains(chunk) || !_exists(chunk)) continue;
                _pending.Add(chunk, Task.Run(() => _create(chunk)));
            }
        }
    }
}
