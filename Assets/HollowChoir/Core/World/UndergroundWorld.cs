using System;
using System.Collections.Generic;
using HollowChoir.Logging;

namespace HollowChoir.World
{
    /// <summary>
    /// แผนที่ใต้ดินฉบับเต็ม: Perlin (ภาพใหญ่) แล้วเปิดทางไปบอส แล้ว WFC (ไทล์ละเอียด)
    /// เรียกจากหลาย thread ได้
    /// </summary>
    public sealed class UndergroundWorld
    {
        static readonly ModuleLog Log = GameLog.For("WorldGen");

        readonly UndergroundMap _map;
        readonly BossRoutes _routes;
        readonly BlockCache<MacroTile[]> _macro;
        readonly LayeredWfc _tiles;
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
            _macro = new BlockCache<MacroTile[]>(cachedBlocks / 2, key => CreateMacro(key.x, key.y));
            _tiles = new LayeredWfc(worldSeed, "wfc", _size, tiles.maxAttempts, cachedBlocks, PalettesOf);
        }

        /// <summary>ภาพใหญ่ของช่องนี้ รวมทางไปบอสแล้ว</summary>
        public MacroTile MacroAt(int x, int y)
        {
            return _routes.Apply(x, y, _map.TileAt(x, y));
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
            ushort[] tiles = _tiles.Solve(chunk.X * _size, chunk.Y * _size, _size);

            LogSummary(chunk, macro);
            return new UndergroundChunk(chunk, macro, tiles);
        }

        MacroTile[] CreateMacro(int chunkX, int chunkY)
        {
            var macro = new MacroTile[_size * _size];
            for (int i = 0; i < macro.Length; i++) macro[i] = MacroAt(chunkX * _size + i % _size, chunkY * _size + i / _size);
            return macro;
        }

        TileSet.Palette[] PalettesOf(int originX, int originY, int side)
        {
            var macro = new MacroTile[side * side];
            LayeredWfc.Copy(_macro, 0, originX, originY, side, macro, _size);
            return Array.ConvertAll(macro, Tiles.PaletteFor);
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
    }
}
