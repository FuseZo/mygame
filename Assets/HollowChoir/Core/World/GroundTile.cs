namespace HollowChoir.World
{
    /// <summary>หนึ่งช่องหลังรวมสิ่งที่ผู้เล่นขุดและสร้างแล้ว ระบบอื่นต้องดูจากตัวนี้ ไม่ใช่จากแผนที่ตั้งต้น</summary>
    public readonly struct GroundTile
    {
        public readonly MacroTile Macro;
        public readonly TileVariant Tile;
        /// <summary>สิ่งที่ผู้เล่นสร้างทับไว้ null = ไม่มี</summary>
        public readonly DiggingConfig.Block Block;

        public GroundTile(MacroTile macro, TileVariant tile, DiggingConfig.Block block)
        {
            Macro = macro;
            Tile = tile;
            Block = block;
        }

        /// <summary>น้ำเดินผ่านไม่ได้จนกว่าจะปูทางทับ</summary>
        public bool Walkable => Block != null ? !Block.solid : Macro.Terrain == TerrainKind.Floor && !Tile.Solid;
    }
}
