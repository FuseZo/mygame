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

    /// <summary>
    /// ภาพใหญ่ของหนึ่งช่องจาก Perlin ใช้เป็นข้อจำกัดของ WFC ในขั้นถัดไป
    /// Zone, Biome และ Ore เป็นลำดับในไฟล์ underground.json
    /// </summary>
    public readonly struct MacroTile
    {
        public const byte None = 255;

        public readonly TerrainKind Terrain;
        public readonly byte Zone;
        public readonly byte Biome;
        public readonly byte Ore;

        public MacroTile(TerrainKind terrain, byte zone, byte biome, byte ore)
        {
            Terrain = terrain;
            Zone = zone;
            Biome = biome;
            Ore = ore;
        }
    }
}
