namespace HollowChoir.World
{
    /// <summary>
    /// แผนที่ตั้งต้นของหนึ่ง chunk ช่อง (x, y) ภายใน chunk อยู่ที่ index y * chunkSize + x
    /// ห้ามแก้ค่าในนี้ การขุดและสร้างของผู้เล่นต้องเก็บแยกแล้วนำมาทับ (กฎแผนที่ข้อ 7)
    /// </summary>
    public sealed class UndergroundChunk
    {
        public readonly ChunkCoord Coord;
        public readonly MacroTile[] Macro;
        /// <summary>ไทล์ละเอียด เป็นลำดับใน UndergroundWorld.Tiles</summary>
        public readonly ushort[] Tiles;

        internal UndergroundChunk(ChunkCoord coord, MacroTile[] macro, ushort[] tiles)
        {
            Coord = coord;
            Macro = macro;
            Tiles = tiles;
        }
    }
}
