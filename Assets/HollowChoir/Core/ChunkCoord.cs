using System.Globalization;

namespace HollowChoir
{
    /// <summary>พิกัดของ chunk ในแผนที่ (นับเป็น chunk ไม่ใช่ช่อง)</summary>
    public readonly struct ChunkCoord
    {
        public readonly int X;
        public readonly int Y;

        public ChunkCoord(int x, int y)
        {
            X = x;
            Y = y;
        }

        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture, "({0},{1})", X, Y);
        }
    }
}
