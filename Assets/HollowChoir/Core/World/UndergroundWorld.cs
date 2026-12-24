using System;
using System.Collections.Generic;
using HollowChoir.Logging;

namespace HollowChoir.World
{
    /// <summary>
    /// แผนที่ใต้ดินฉบับเต็ม: Perlin (ภาพใหญ่) แล้วเปิดทางไปบอส แล้ว WFC (ไทล์ละเอียด)
    ///
    /// WFC วางซ้อน 4 ชั้น บล็อกใหญ่เท่า chunk แต่ละชั้นเหลื่อมกันครึ่งบล็อก
    /// ช่องบนเส้นขอบบล็อกคงไทล์จากชั้นก่อนหน้า บล็อกในชั้นเดียวกันจึงไม่กระทบกัน และผลไม่ขึ้นกับลำดับที่โหลด
    /// ถ้าบล็อกไหนหาคำตอบไม่ได้จะใช้ไทล์ชั้นก่อนหน้า ซึ่งต่อกันถูกกฎอยู่แล้ว
    /// เรียกจากหลาย thread ได้
    /// </summary>
    public sealed class UndergroundWorld
    {
        const int LayerCount = 4;

        static readonly ModuleLog Log = GameLog.For("WorldGen");

        readonly UndergroundMap _map;
        readonly BossRoutes _routes;
        readonly BlockCache<MacroTile[]> _macro;
        readonly BlockCache<ushort[]> _blocks;
        readonly uint[] _layerSeeds = new uint[LayerCount];
        readonly int _maxAttempts;
        readonly int _size;

        public long WorldSeed { get; }

        public UndergroundConfig Config { get; }

        public TileSet Tiles { get; }

        public IReadOnlyList<BossSite> BossSites => _routes.Sites;

        /// <exception cref="ArgumentException">config หรือไฟล์ไทล์ใช้ไม่ได้ จะไม่ใช้ค่าเริ่มต้นแทน เพราะจะได้โลกคนละใบโดยไม่มีใครรู้</exception>
        public UndergroundWorld(UndergroundConfig config, TileSetConfig tiles, long worldSeed)
            : this(config, tiles, worldSeed, 2048)
        {
        }

        internal UndergroundWorld(UndergroundConfig config, TileSetConfig tiles, long worldSeed, int cachedBlocks)
        {
            Log.Received("new underground world", new { worldSeed, config?.chunkSize, bosses = config?.bosses?.Length, tiles = tiles?.tiles?.Length });
            _map = new UndergroundMap(config, worldSeed);
            Tiles = new TileSet(tiles, config);
            _routes = new BossRoutes(_map, config);
            Config = config;
            WorldSeed = worldSeed;

            _size = config.chunkSize;
            _maxAttempts = tiles.maxAttempts;
            for (int layer = 0; layer < LayerCount; layer++) _layerSeeds[layer] = StableHash.Seed(worldSeed, "wfc:" + layer);
            _macro = new BlockCache<MacroTile[]>(cachedBlocks / 2, key => CreateMacro(key.x, key.y));
            _blocks = new BlockCache<ushort[]>(cachedBlocks, key => SolveBlock(key.layer, key.x, key.y));
        }

        /// <summary>ภาพใหญ่ของช่องนี้ รวมทางไปบอสแล้ว</summary>
        public MacroTile MacroAt(int x, int y)
        {
            return _routes.Apply(x, y, _map.TileAt(x, y));
        }

        /// <summary>เดินผ่านช่องนี้ได้หรือไม่ น้ำยังเดินผ่านไม่ได้</summary>
        public static bool IsWalkable(MacroTile macro, TileVariant tile)
        {
            return macro.Terrain == TerrainKind.Floor && !tile.Solid;
        }

        /// <summary>chunk นี้มีส่วนที่อยู่ในกรอบสี่เหลี่ยมของโลกหรือไม่</summary>
        public bool Contains(ChunkCoord chunk)
        {
            return Overlaps(chunk.X) && Overlaps(chunk.Y);
        }

        public UndergroundChunk GenerateChunk(ChunkCoord chunk)
        {
            Log.Received("generate chunk", chunk, chunk);
            if (!Contains(chunk))
            {
                var error = new ArgumentOutOfRangeException(nameof(chunk), chunk.ToString(), "Chunk is outside the world");
                Log.Error("Cannot generate chunk", new { chunk, Config.worldRadius, Config.chunkSize, WorldSeed }, error, chunk);
                throw error;
            }

            // คัดลอกออกจาก cache ผู้เรียกที่เผลอแก้ค่าจึงไม่ทำให้ chunk ข้างเคียงผิดไปด้วย
            var macro = (MacroTile[])_macro.Get(0, chunk.X, chunk.Y).Clone();
            var tiles = new ushort[_size * _size];
            CopyLayer(LayerCount - 1, chunk.X * _size, chunk.Y * _size, _size, tiles);

            LogSummary(chunk, macro);
            return new UndergroundChunk(chunk, macro, tiles);
        }

        MacroTile[] CreateMacro(int chunkX, int chunkY)
        {
            var macro = new MacroTile[_size * _size];
            for (int i = 0; i < macro.Length; i++) macro[i] = MacroAt(chunkX * _size + i % _size, chunkY * _size + i / _size);
            return macro;
        }

        ushort[] SolveBlock(int layer, int blockX, int blockY)
        {
            // พื้นที่ทำงานกว้างกว่าบล็อกหนึ่งช่อง เพื่อให้มีเส้นขอบที่คงเดิมครบทั้งสี่ด้าน
            int side = _size + 1;
            int originX = blockX * _size + OffsetX(layer), originY = blockY * _size + OffsetY(layer);
            var macro = new MacroTile[side * side];
            CopyBlocks(_macro, 0, originX, originY, side, macro);
            TileSet.Palette[] palettes = Array.ConvertAll(macro, Tiles.PaletteFor);

            var tiles = new ushort[side * side];
            if (layer == 0) tiles = Array.ConvertAll(palettes, palette => palette.Fallback);
            else CopyLayer(layer - 1, originX, originY, side, tiles);

            uint seed = StableHash.At(_layerSeeds[layer], blockX, blockY);
            int attempt = 0;
            while (attempt < _maxAttempts && !WfcSolver.TrySolve(palettes, tiles, side, seed, attempt)) attempt++;
            if (attempt == _maxAttempts)
            {
                Log.Warn("WFC found no solution, keeping the tiles of the previous layer",
                    new { layer, originX, originY, size = _size, attempts = attempt, WorldSeed }, null,
                    ChunkCoord.Containing(originX, originY, _size));
            }

            var block = new ushort[_size * _size];
            for (int y = 0; y < _size; y++) Array.Copy(tiles, y * side, block, y * _size, _size);
            return block;
        }

        void CopyLayer(int layer, int originX, int originY, int side, ushort[] target)
        {
            CopyBlocks(_blocks, layer, originX - OffsetX(layer), originY - OffsetY(layer), side, target);
        }

        /// <summary>คัดลอกพื้นที่ side x side จากบล็อกที่คลุมอยู่ (ไม่เกิน 2 x 2 บล็อก)</summary>
        void CopyBlocks<T>(BlockCache<T[]> cache, int layer, int originX, int originY, int side, T[] target)
        {
            for (int y = 0; y < side;)
            {
                int blockY = ChunkCoord.FloorDivide(originY + y, _size), localY = originY + y - blockY * _size;
                int rows = Math.Min(_size - localY, side - y);
                for (int x = 0; x < side;)
                {
                    int blockX = ChunkCoord.FloorDivide(originX + x, _size), localX = originX + x - blockX * _size;
                    int columns = Math.Min(_size - localX, side - x);
                    T[] block = cache.Get(layer, blockX, blockY);
                    for (int row = 0; row < rows; row++)
                        Array.Copy(block, (localY + row) * _size + localX, target, (y + row) * side + x, columns);
                    x += columns;
                }

                y += rows;
            }
        }

        void LogSummary(ChunkCoord chunk, MacroTile[] macro)
        {
            if (!Log.IsEnabled(LogLevel.Debug)) return;

            var terrain = new int[4];
            int ore = 0, route = 0, arena = 0;
            foreach (MacroTile tile in macro)
            {
                terrain[(int)tile.Terrain]++;
                if (tile.Ore != MacroTile.None) ore++;
                if (tile.Area == AreaKind.Route) route++;
                if (tile.Area == AreaKind.Arena) arena++;
            }

            Log.Debug("Chunk generated", new
            {
                rock = terrain[(int)TerrainKind.Rock],
                floor = terrain[(int)TerrainKind.Floor],
                water = terrain[(int)TerrainKind.Water],
                bedrock = terrain[(int)TerrainKind.Bedrock],
                ore,
                route,
                arena
            }, chunk);
        }

        bool Overlaps(int chunk)
        {
            long start = (long)chunk * _size;
            return start < Config.worldRadius && start + _size > -Config.worldRadius;
        }

        // ชั้น 0: (0,0)  ชั้น 1: (ครึ่ง,0)  ชั้น 2: (0,ครึ่ง)  ชั้น 3: (ครึ่ง,ครึ่ง) ทุกช่องจึงอยู่กลางบล็อกอย่างน้อยหนึ่งชั้น
        int OffsetX(int layer)
        {
            return (layer & 1) * _size / 2;
        }

        int OffsetY(int layer)
        {
            return (layer >> 1) * _size / 2;
        }
    }
}
