using System;
using HollowChoir.Logging;

namespace HollowChoir.World
{
    /// <summary>
    /// WFC ของแผนที่ที่ใหญ่กว่าหนึ่งบล็อก วางซ้อน 4 ชั้น แต่ละชั้นเหลื่อมกันครึ่งบล็อก
    /// ช่องบนเส้นขอบบล็อกคงไทล์จากชั้นก่อนหน้า บล็อกในชั้นเดียวกันจึงไม่กระทบกัน และผลไม่ขึ้นกับลำดับที่โหลด
    /// ถ้าบล็อกไหนหาคำตอบไม่ได้จะใช้ไทล์ชั้นก่อนหน้า ซึ่งต่อกันถูกกฎอยู่แล้ว
    /// เรียกจากหลาย thread ได้
    /// </summary>
    sealed class LayeredWfc
    {
        const int LayerCount = 4;

        static readonly ModuleLog Log = GameLog.For("WorldGen");

        readonly Func<int, int, int, TileSet.Palette[]> _palettes;
        readonly BlockCache<ushort[]> _blocks;
        readonly uint[] _layerSeeds = new uint[LayerCount];
        readonly long _worldSeed;
        readonly string _name;
        readonly int _maxAttempts;
        readonly int _size;

        /// <param name="name">แผนที่คนละชื่อได้ผลสุ่มคนละชุด</param>
        /// <param name="palettes">ไทล์ที่วางได้ของพื้นที่จัตุรัส (มุมล่าง x, y และความกว้าง) เรียงตามแถว</param>
        public LayeredWfc(long worldSeed, string name, int blockSize, int maxAttempts, int cachedBlocks, Func<int, int, int, TileSet.Palette[]> palettes)
        {
            _worldSeed = worldSeed;
            _name = name;
            _size = blockSize;
            _maxAttempts = maxAttempts;
            _palettes = palettes;
            for (int layer = 0; layer < LayerCount; layer++) _layerSeeds[layer] = StableHash.Seed(worldSeed, name + ":" + layer);
            _blocks = new BlockCache<ushort[]>(cachedBlocks, key => SolveBlock(key.layer, key.x, key.y));
        }

        /// <summary>ไทล์ของพื้นที่จัตุรัสตรงไหนก็ได้ เรียงตามแถว</summary>
        public ushort[] Solve(int originX, int originY, int side)
        {
            var tiles = new ushort[side * side];
            CopyLayer(LayerCount - 1, originX, originY, side, tiles);
            return tiles;
        }

        /// <summary>คัดลอกพื้นที่ side x side จากบล็อกที่คลุมอยู่</summary>
        public static void Copy<T>(BlockCache<T[]> cache, int layer, int originX, int originY, int side, T[] target, int blockSize)
        {
            for (int y = 0; y < side;)
            {
                int blockY = ChunkCoord.FloorDivide(originY + y, blockSize), localY = originY + y - blockY * blockSize;
                int rows = Math.Min(blockSize - localY, side - y);
                for (int x = 0; x < side;)
                {
                    int blockX = ChunkCoord.FloorDivide(originX + x, blockSize), localX = originX + x - blockX * blockSize;
                    int columns = Math.Min(blockSize - localX, side - x);
                    T[] block = cache.Get(layer, blockX, blockY);
                    for (int row = 0; row < rows; row++)
                        Array.Copy(block, (localY + row) * blockSize + localX, target, (y + row) * side + x, columns);
                    x += columns;
                }

                y += rows;
            }
        }

        ushort[] SolveBlock(int layer, int blockX, int blockY)
        {
            // พื้นที่ทำงานกว้างกว่าบล็อกหนึ่งช่อง เพื่อให้มีเส้นขอบที่คงเดิมครบทั้งสี่ด้าน
            int side = _size + 1;
            int originX = blockX * _size + OffsetX(layer), originY = blockY * _size + OffsetY(layer);
            TileSet.Palette[] palettes = _palettes(originX, originY, side);

            var tiles = new ushort[side * side];
            if (layer == 0) tiles = Array.ConvertAll(palettes, palette => palette.Fallback);
            else CopyLayer(layer - 1, originX, originY, side, tiles);

            uint seed = StableHash.At(_layerSeeds[layer], blockX, blockY);
            int attempt = 0;
            while (attempt < _maxAttempts && !WfcSolver.TrySolve(palettes, tiles, side, seed, attempt)) attempt++;
            if (attempt == _maxAttempts)
            {
                Log.Warn("WFC found no solution, keeping the tiles of the previous layer",
                    new { map = _name, layer, originX, originY, size = _size, attempts = attempt, WorldSeed = _worldSeed }, null,
                    ChunkCoord.Containing(originX, originY, _size));
            }

            var block = new ushort[_size * _size];
            for (int y = 0; y < _size; y++) Array.Copy(tiles, y * side, block, y * _size, _size);
            return block;
        }

        void CopyLayer(int layer, int originX, int originY, int side, ushort[] target)
        {
            Copy(_blocks, layer, originX - OffsetX(layer), originY - OffsetY(layer), side, target, _size);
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
