using System;
using System.Collections.Generic;
using System.Linq;
using HollowChoir.Logging;

namespace HollowChoir.World
{
    /// <summary>
    /// แผนที่บนดินทั้งใบ: Perlin วางป่าและน้ำ แล้ววางหมู่บ้าน ฟาร์ม และทางเดิน แล้ว WFC วางไทล์ละเอียด
    /// ขึ้นกับไฟล์ข้อมูลและ world seed เท่านั้น และไม่เปลี่ยนหลังสร้างเสร็จ จึงอ่านจากหลาย thread ได้
    /// </summary>
    public sealed class SurfaceMap
    {
        const int BlockSize = 32;
        const int CachedBlocks = 256;
        /// <summary>ป่านอกแผนที่ที่เตรียมไว้ให้วาด ผู้เล่นที่ยืนริมขอบจึงไม่เห็นที่ว่าง</summary>
        public const int Scenery = 16;

        static readonly ModuleLog Log = GameLog.For("WorldGen");
        static readonly string[] Grounds = Enum.GetNames(typeof(SurfaceKind)).Select(name => name.ToLowerInvariant()).ToArray();
        static readonly string[] Walkable = { "path", "field" };
        static readonly string[] Biomes = { "village", "wild" };

        readonly VillagePlan _plan;
        readonly ushort[] _tiles;
        readonly int _side;

        public long WorldSeed { get; }

        public SurfaceConfig Config { get; }

        public TileSet Tiles { get; }

        public int Size => Config.size;

        public IReadOnlyList<SurfaceBuilding> Buildings => _plan.Buildings;

        public SurfaceBuilding WayDown { get; }

        public SurfaceBuilding Home { get; }

        /// <summary>มุมล่างของแปลง</summary>
        public int FieldX => _plan.FieldX;

        public int FieldY => _plan.FieldY;

        /// <exception cref="ArgumentException">ไฟล์ใช้ไม่ได้ ข้อความมีปัญหาทุกข้อ</exception>
        public SurfaceMap(SurfaceConfig config, TileSetConfig tiles, long worldSeed)
        {
            Log.Received("new surface map", new { worldSeed, config?.size, houses = config?.village?.houses, tiles = tiles?.tiles?.Length });
            if (config == null) throw new ArgumentNullException(nameof(config));
            List<string> problems = config.Validate();
            if (problems.Count > 0) throw new ArgumentException("Invalid surface config: " + string.Join("; ", problems));

            Tiles = new TileSet(tiles, Grounds, Walkable, Biomes);
            Config = config;
            WorldSeed = worldSeed;
            _plan = new VillagePlan(config, worldSeed);
            WayDown = Buildings.First(building => building.Kind == BuildingKind.WayDown);
            Home = Buildings.First(building => building.Kind == BuildingKind.Home);
            _side = config.size + 2 * Scenery;
            _tiles = new LayeredWfc(worldSeed, "surface_wfc", BlockSize, tiles.maxAttempts, CachedBlocks, PalettesOf).Solve(-Scenery, -Scenery, _side);
            Log.Info("Surface map ready", new
            {
                worldSeed,
                houses = Buildings.Count(building => building.Kind == BuildingKind.House),
                wayDown = WayDown.X + "," + WayDown.Y,
                home = Home.X + "," + Home.Y,
                field = FieldX + "," + FieldY
            });
        }

        /// <summary>ช่องไหนก็ได้ รวมถึงป่านอกแผนที่ไม่เกิน Scenery ช่อง ไกลกว่านั้นได้ช่องที่ขอบแทน</summary>
        public SurfaceTile At(int x, int y)
        {
            int column = Math.Max(0, Math.Min(_side - 1, x + Scenery)), row = Math.Max(0, Math.Min(_side - 1, y + Scenery));
            return new SurfaceTile(KindAt(x, y), Tiles[_tiles[row * _side + column]]);
        }

        public bool IsInVillage(int x, int y)
        {
            return _plan.IsInVillage(x, y);
        }

        /// <summary>ไทล์ของช่องนี้ถูกกฎของพื้นที่หรือไม่</summary>
        internal bool FollowsRules(int x, int y)
        {
            ushort tile = _tiles[(y + Scenery) * _side + x + Scenery];
            return Tiles.CanPlace(tile, (int)KindAt(x, y), BiomeAt(x, y));
        }

        internal bool FitsNeighbour(int x, int y, int direction)
        {
            int index = (y + Scenery) * _side + x + Scenery;
            return Tiles.Fits(_tiles[index], direction, _tiles[index + (direction == 0 ? _side : direction == 1 ? 1 : direction == 2 ? -_side : -1)]);
        }

        SurfaceKind KindAt(int x, int y)
        {
            return x < 0 || y < 0 || x >= Size || y >= Size ? SurfaceKind.Outside : _plan.Kinds[y * Size + x];
        }

        int BiomeAt(int x, int y)
        {
            return IsInVillage(x, y) ? 0 : 1;
        }

        TileSet.Palette[] PalettesOf(int originX, int originY, int side)
        {
            var palettes = new TileSet.Palette[side * side];
            for (int i = 0; i < palettes.Length; i++)
            {
                int x = originX + i % side, y = originY + i / side;
                palettes[i] = Tiles.PaletteFor((int)KindAt(x, y), BiomeAt(x, y));
            }

            return palettes;
        }
    }
}
