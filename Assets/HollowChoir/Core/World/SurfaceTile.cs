namespace HollowChoir.World
{
    /// <summary>ชื่อใน "on" ของ surface_tiles.json คือชื่อเดียวกันแบบตัวพิมพ์เล็ก</summary>
    public enum SurfaceKind : byte
    {
        /// <summary>นอกแผนที่ เป็นป่าทึบ</summary>
        Outside = 0,
        Grass = 1,
        Forest = 2,
        Water = 3,
        Path = 4,
        /// <summary>แปลงของผู้เล่น พรวนดินและปลูกได้</summary>
        Field = 5,
        /// <summary>ใต้บ้านหรือทางลง เดินผ่านไม่ได้</summary>
        Building = 6
    }

    /// <summary>หนึ่งช่องของแผนที่บนดิน ไม่รวมสิ่งที่ผู้เล่นปลูกหรือเก็บ</summary>
    public readonly struct SurfaceTile
    {
        public readonly SurfaceKind Kind;
        public readonly TileVariant Tile;

        public SurfaceTile(SurfaceKind kind, TileVariant tile)
        {
            Kind = kind;
            Tile = tile;
        }

        public bool Walkable => Kind != SurfaceKind.Outside && Kind != SurfaceKind.Building && Kind != SurfaceKind.Water && !Tile.Solid;
    }

    public enum BuildingKind : byte
    {
        House = 0,
        /// <summary>บ้านของผู้เล่น</summary>
        Home = 1,
        /// <summary>ทางลงไปใต้ดิน</summary>
        WayDown = 2
    }

    /// <summary>สิ่งก่อสร้างของหมู่บ้าน กินพื้นที่จัตุรัสจากมุม (X, Y)</summary>
    public sealed class SurfaceBuilding
    {
        public readonly BuildingKind Kind;
        public readonly int X;
        public readonly int Y;
        public readonly int Size;
        /// <summary>true = ประตูหันไปทาง -x, false = หันไปทาง -y กล้องเห็นได้แค่สองด้านนี้</summary>
        public readonly bool FacesWest;
        /// <summary>0 ถึง 2 เลือกสีหลังคา</summary>
        public readonly int Style;

        public SurfaceBuilding(BuildingKind kind, int x, int y, int size, bool facesWest, int style)
        {
            Kind = kind;
            X = x;
            Y = y;
            Size = size;
            FacesWest = facesWest;
            Style = style;
        }

        /// <summary>ช่องหน้าประตู เดินถึงได้จากทุกประตูเสมอ</summary>
        public int DoorX => FacesWest ? X - 1 : X + Size / 2 - 1;

        public int DoorY => FacesWest ? Y + Size / 2 - 1 : Y - 1;

        /// <param name="margin">ขยายออกรอบด้านกี่ช่อง</param>
        public bool Covers(int x, int y, int margin)
        {
            return x >= X - margin && x < X + Size + margin && y >= Y - margin && y < Y + Size + margin;
        }
    }
}
