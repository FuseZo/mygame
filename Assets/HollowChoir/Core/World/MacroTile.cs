namespace HollowChoir.World
{
    public enum TerrainKind : byte
    {
        /// <summary>ขอบโลก ขุดไม่ได้</summary>
        Bedrock = 0,
        Floor = 1,
        Rock = 2,
        Water = 3
    }

    /// <summary>พื้นที่ที่ถูกเปิดไว้เพื่อรับประกันทางไปถึงบอส เป็น Floor เสมอ</summary>
    public enum AreaKind : byte
    {
        Wild = 0,
        Route = 1,
        Arena = 2
    }

    /// <summary>
    /// ภาพใหญ่ของหนึ่งช่องจาก Perlin และเส้นทางบอส ใช้เป็นข้อจำกัดของ WFC
    /// Zone, Biome และ Ore เป็นลำดับในไฟล์ underground.json
    /// </summary>
    public readonly struct MacroTile
    {
        public const byte None = 255;

        public readonly TerrainKind Terrain;
        public readonly byte Zone;
        public readonly byte Biome;
        public readonly byte Ore;
        public readonly AreaKind Area;

        public MacroTile(TerrainKind terrain, byte zone, byte biome, byte ore, AreaKind area = AreaKind.Wild)
        {
            Terrain = terrain;
            Zone = zone;
            Biome = biome;
            Ore = ore;
            Area = area;
        }
    }
}
