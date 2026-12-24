using System;
using System.Globalization;

namespace HollowChoir
{
    /// <summary>พิกัดของ chunk ในแผนที่ (นับเป็น chunk ไม่ใช่ช่อง)</summary>
    public readonly struct ChunkCoord : IEquatable<ChunkCoord>
    {
        public readonly int X;
        public readonly int Y;

        public ChunkCoord(int x, int y)
        {
            X = x;
            Y = y;
        }

        /// <summary>chunk ที่มีช่องนี้อยู่ ใช้กับพิกัดติดลบได้</summary>
        public static ChunkCoord Containing(int tileX, int tileY, int chunkSize)
        {
            return new ChunkCoord(FloorDivide(tileX, chunkSize), FloorDivide(tileY, chunkSize));
        }

        /// <summary>ห่างกันกี่ chunk นับแนวทแยงเป็น 1</summary>
        public int DistanceTo(ChunkCoord other)
        {
            return Math.Max(Math.Abs(X - other.X), Math.Abs(Y - other.Y));
        }

        public bool Equals(ChunkCoord other)
        {
            return X == other.X && Y == other.Y;
        }

        public override bool Equals(object other)
        {
            return other is ChunkCoord coord && Equals(coord);
        }

        public override int GetHashCode()
        {
            return unchecked(X * 73856093 ^ Y * 19349663);
        }

        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture, "({0},{1})", X, Y);
        }

        internal static int FloorDivide(int value, int divisor)
        {
            return value >= 0 ? value / divisor : -((divisor - 1 - value) / divisor);
        }
    }
}
