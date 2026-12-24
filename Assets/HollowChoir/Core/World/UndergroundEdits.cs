using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;

namespace HollowChoir.World
{
    /// <summary>สิ่งที่ผู้เล่นทำกับหนึ่งช่อง</summary>
    public readonly struct TileEdit
    {
        /// <summary>หิน แร่ หรือวัตถุถูกขุดออกแล้ว เหลือพื้นว่าง</summary>
        public readonly bool Cleared;
        /// <summary>0 = ไม่ได้สร้างอะไร, n = รายการที่ n ใน blocks ของ digging.json</summary>
        public readonly byte Block;

        public TileEdit(bool cleared, byte block)
        {
            Cleared = cleared;
            Block = block;
        }

        public bool IsEmpty => !Cleared && Block == 0;
    }

    /// <summary>
    /// การขุดและสร้างของผู้เล่น เก็บแยกจากแผนที่ตั้งต้น (กฎแผนที่ข้อ 7)
    /// แก้จาก main thread เท่านั้น แต่ thread ที่โหลด chunk อ่านพร้อมกันได้ เพราะทุกครั้งที่แก้จะสร้าง array ใหม่มาแทน
    /// </summary>
    public sealed class UndergroundEdits
    {
        readonly ConcurrentDictionary<ChunkCoord, TileEdit[]> _chunks = new ConcurrentDictionary<ChunkCoord, TileEdit[]>();
        readonly int _size;
        int _version;

        /// <summary>เพิ่มทุกครั้งที่มีการแก้ ใช้ตรวจว่าภาพที่เตรียมไว้เก่าไปแล้วหรือยัง</summary>
        public int Version => Volatile.Read(ref _version);

        public IEnumerable<KeyValuePair<ChunkCoord, TileEdit[]>> Chunks => _chunks;

        public UndergroundEdits(int chunkSize)
        {
            _size = chunkSize;
        }

        public TileEdit At(int x, int y)
        {
            ChunkCoord chunk = ChunkCoord.Containing(x, y, _size);
            return _chunks.TryGetValue(chunk, out TileEdit[] edits) ? edits[Index(chunk, x, y)] : default;
        }

        public void Set(int x, int y, TileEdit edit)
        {
            ChunkCoord chunk = ChunkCoord.Containing(x, y, _size);
            TileEdit[] edits = _chunks.TryGetValue(chunk, out TileEdit[] old) ? (TileEdit[])old.Clone() : new TileEdit[_size * _size];
            edits[Index(chunk, x, y)] = edit;
            _chunks[chunk] = edits;
            Interlocked.Increment(ref _version);
        }

        int Index(ChunkCoord chunk, int x, int y)
        {
            return (y - chunk.Y * _size) * _size + x - chunk.X * _size;
        }
    }
}
