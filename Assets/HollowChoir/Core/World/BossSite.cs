namespace HollowChoir.World
{
    /// <summary>ลานบอสหนึ่งแห่ง X, Y คือช่องกลางลาน</summary>
    public sealed class BossSite
    {
        public readonly string BossId;
        public readonly int X;
        public readonly int Y;
        public readonly int Radius;
        internal readonly byte Zone;
        internal readonly byte Biome;

        internal BossSite(string bossId, int x, int y, int radius, byte zone, byte biome)
        {
            BossId = bossId;
            X = x;
            Y = y;
            Radius = radius;
            Zone = zone;
            Biome = biome;
        }

        internal bool Covers(int x, int y, int margin)
        {
            long dx = x - X, dy = y - Y, reach = Radius + margin;
            return dx * dx + dy * dy <= reach * reach + reach; // + reach ทำให้วงกลมไม่มีติ่งหนึ่งช่องยื่นออกมาสี่ทิศ
        }
    }
}
