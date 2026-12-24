using System;
using System.Collections.Generic;
using HollowChoir.Logging;

namespace HollowChoir.World
{
    /// <summary>
    /// ภาพใหญ่ของแผนที่บนดิน: ป่าและน้ำจาก Perlin แล้ววางหมู่บ้าน ฟาร์ม และทางเดินที่ต่อถึงกันทุกประตู
    /// ช่อง (0, 0) คือมุมล่างของแผนที่
    /// </summary>
    sealed class VillagePlan
    {
        const int SiteTries = 400;
        const int FarmSites = 40;
        const int FarmTries = 4000;

        static readonly ModuleLog Log = GameLog.For("WorldGen");
        static readonly (int x, int y)[] Sides = { (0, 1), (1, 0), (0, -1), (-1, 0) };

        readonly SurfaceConfig _config;
        readonly SurfaceKind[] _kinds;
        readonly List<SurfaceBuilding> _buildings = new List<SurfaceBuilding>();
        readonly long _worldSeed;
        readonly int _size;
        readonly int _centerX;
        readonly int _centerY;

        public SurfaceKind[] Kinds => _kinds;

        public IReadOnlyList<SurfaceBuilding> Buildings => _buildings;

        /// <summary>มุมล่างของแปลง</summary>
        public int FieldX { get; private set; }

        public int FieldY { get; private set; }

        /// <param name="config">ต้องผ่าน Validate มาแล้ว</param>
        public VillagePlan(SurfaceConfig config, long worldSeed)
        {
            _config = config;
            _worldSeed = worldSeed;
            _size = config.size;
            _kinds = new SurfaceKind[_size * _size];
            GrowWilderness();
            (_centerX, _centerY) = ChooseCenter();
            ClearVillage();
            AddWayDown();
            AddFarm();
            AddHouses();
            JoinDoors();
        }

        public bool IsInVillage(int x, int y)
        {
            int dx = x - _centerX, dy = y - _centerY;
            return dx * dx + dy * dy <= _config.village.radius * _config.village.radius;
        }

        void GrowWilderness()
        {
            PerlinNoise forest = CreateNoise("surface_forest", _config.forestNoise), water = CreateNoise("surface_water", _config.waterNoise);
            var border = new PerlinNoise(StableHash.Seed(_worldSeed, "surface_border"), 12, 2);
            double forestLimit = forest.ThresholdFor(_config.forest), waterLimit = water.ThresholdFor(_config.water);
            for (int i = 0; i < _kinds.Length; i++)
            {
                int x = i % _size, y = i / _size;
                int edge = Math.Min(Math.Min(x, _size - 1 - x), Math.Min(y, _size - 1 - y));
                bool atBorder = edge < _config.border + Math.Abs(border.Sample(x, y)) * _config.borderWobble;
                _kinds[i] = atBorder ? SurfaceKind.Forest
                    : water.Sample(x, y) > waterLimit ? SurfaceKind.Water
                    : forest.Sample(x, y) > forestLimit ? SurfaceKind.Forest
                    : SurfaceKind.Grass;
            }
        }

        PerlinNoise CreateNoise(string name, UndergroundConfig.Noise noise)
        {
            return new PerlinNoise(StableHash.Seed(_worldSeed, name), noise.scale, noise.octaves);
        }

        /// <summary>กลางหมู่บ้านอยู่ใกล้กลางแผนที่ ตรงที่มีน้ำน้อยสุด</summary>
        (int, int) ChooseCenter()
        {
            uint seed = StableHash.Seed(_worldSeed, "surface_village");
            int margin = _config.border + _config.borderWobble + _config.village.radius + 1;
            int spread = Math.Min(_size / 4, _size - 2 * margin);
            int bestX = _size / 2, bestY = _size / 2, bestWater = int.MaxValue;
            for (int i = 0; i < 12; i++)
            {
                int x = (_size - spread) / 2 + (int)(StableHash.At(seed, i, 0) % (uint)(spread + 1));
                int y = (_size - spread) / 2 + (int)(StableHash.At(seed, i, 1) % (uint)(spread + 1));
                int radius = _config.village.radius, water = CountWater(x - radius, y - radius, 2 * radius + 1, 2 * radius + 1);
                if (water >= bestWater) continue;
                (bestX, bestY, bestWater) = (x, y, water);
            }

            return (bestX, bestY);
        }

        int CountWater(int x0, int y0, int width, int height)
        {
            int water = 0;
            for (int y = y0; y < y0 + height; y++)
                for (int x = x0; x < x0 + width; x++)
                    if (_kinds[y * _size + x] == SurfaceKind.Water) water++;
            return water;
        }

        void ClearVillage()
        {
            for (int i = 0; i < _kinds.Length; i++)
                if (_kinds[i] == SurfaceKind.Forest && IsInVillage(i % _size, i / _size)) _kinds[i] = SurfaceKind.Grass;
        }

        void AddWayDown()
        {
            Fill(_centerX - 2, _centerY - 2, SurfaceConfig.WayDownSize + 3, SurfaceConfig.WayDownSize + 3, SurfaceKind.Path);
            Add(new SurfaceBuilding(BuildingKind.WayDown, _centerX, _centerY, SurfaceConfig.WayDownSize, false, 0));
        }

        /// <summary>แปลงอยู่นอกหมู่บ้าน บ้านของผู้เล่นอยู่ด้านหลังแปลงเพื่อไม่ให้บังแปลง ประตูติดกับแปลง</summary>
        void AddFarm()
        {
            uint seed = StableHash.Seed(_worldSeed, "surface_farm");
            int width = _config.field.width, height = _config.field.height + 1 + SurfaceConfig.HouseSize;
            int start = _config.border + _config.borderWobble + 1, bestScore = int.MaxValue;
            uint rangeX = (uint)(_size - 2 * start - width + 1), rangeY = (uint)(_size - 2 * start - height + 1);
            for (int i = 0, found = 0; found < FarmSites && i < FarmTries; i++)
            {
                int x = start + (int)(StableHash.At(seed, i, 0) % rangeX), y = start + (int)(StableHash.At(seed, i, 1) % rangeY);
                if (DistanceToCenter(x, y, width, height) < _config.village.radius + 2) continue;

                found++;
                int score = CountWater(x, y, width, height) * 4 + DistanceToCenter(x, y, width, height);
                if (score >= bestScore) continue;
                (FieldX, FieldY, bestScore) = (x, y, score);
            }

            if (bestScore == int.MaxValue) throw new ArgumentException("No room for the farm: make the map larger, or shrink the village, the border or the field");

            Fill(FieldX - 1, FieldY - 1, width + 2, height + 2, SurfaceKind.Grass);
            Fill(FieldX, FieldY, width, _config.field.height, SurfaceKind.Field);
            int homeX = FieldX + (int)(StableHash.At(seed, -1, 0) % (uint)(width - SurfaceConfig.HouseSize + 1));
            Add(new SurfaceBuilding(BuildingKind.Home, homeX, FieldY + _config.field.height + 1, SurfaceConfig.HouseSize, false, 0));
        }

        /// <summary>ระยะจากกลางหมู่บ้านถึงขอบที่ใกล้ที่สุดของสี่เหลี่ยม</summary>
        int DistanceToCenter(int x, int y, int width, int height)
        {
            return (int)TileMovement.DistanceToArea(_centerX, _centerY, x, y, width, height);
        }

        void AddHouses()
        {
            uint seed = StableHash.Seed(_worldSeed, "surface_houses");
            int radius = _config.village.radius, size = SurfaceConfig.HouseSize, placed = 0;
            for (int i = 0; i < SiteTries && placed < _config.village.houses; i++)
            {
                int x = _centerX - radius + (int)(StableHash.At(seed, i, 0) % (uint)(2 * radius - size + 2));
                int y = _centerY - radius + (int)(StableHash.At(seed, i, 1) % (uint)(2 * radius - size + 2));
                if (!IsInVillage(x, y) || !IsInVillage(x + size - 1, y) || !IsInVillage(x, y + size - 1) || !IsInVillage(x + size - 1, y + size - 1)) continue;
                if (CountWater(x - 1, y - 1, size + 2, size + 2) > 0 || IsTooClose(x, y, size)) continue;

                uint look = StableHash.At(seed, i, 2);
                Add(new SurfaceBuilding(BuildingKind.House, x, y, size, (look & 1) == 0, 1 + (int)(look >> 1 & 1)));
                placed++;
            }

            if (placed < _config.village.houses)
                Log.Warn("Not every house fits in the village", new { placed, wanted = _config.village.houses, radius, _config.village.gap, WorldSeed = _worldSeed });
        }

        bool IsTooClose(int x, int y, int size)
        {
            foreach (SurfaceBuilding other in _buildings)
            {
                // ลานรอบทางลงกว้างกว่าตัวทางลง
                int gap = other.Kind == BuildingKind.WayDown ? 3 : _config.village.gap;
                if (x < other.X + other.Size + gap && other.X < x + size + gap && y < other.Y + other.Size + gap && other.Y < y + size + gap) return true;
            }

            return false;
        }

        void Add(SurfaceBuilding building)
        {
            _buildings.Add(building);
            Fill(building.X, building.Y, building.Size, building.Size, SurfaceKind.Building);
        }

        void Fill(int x0, int y0, int width, int height, SurfaceKind kind)
        {
            for (int y = y0; y < y0 + height; y++)
                for (int x = x0; x < x0 + width; x++)
                    _kinds[y * _size + x] = kind;
        }

        /// <summary>ทางจากทุกประตูไปถึงทางเดินที่มีอยู่แล้ว เริ่มจากลานรอบทางลง จึงเดินถึงกันได้หมด</summary>
        void JoinDoors()
        {
            uint seed = StableHash.Seed(_worldSeed, "surface_path");
            var joined = new bool[_kinds.Length];
            for (int i = 0; i < _kinds.Length; i++) joined[i] = _kinds[i] == SurfaceKind.Path;

            foreach (SurfaceBuilding building in _buildings)
            {
                if (building.Kind == BuildingKind.WayDown) continue;

                int door = building.DoorY * _size + building.DoorX;
                foreach (int tile in FindPath(door, joined, seed))
                {
                    joined[tile] = true;
                    _kinds[tile] = SurfaceKind.Path;
                }

                // ประตูกว้างสองช่อง
                int beside = building.FacesWest ? door + _size : door + 1;
                joined[beside] = true;
                _kinds[beside] = SurfaceKind.Path;
            }
        }

        /// <summary>Dijkstra ไปช่องที่เชื่อมแล้วช่องแรกที่ถึง ข้ามน้ำได้แต่แพง จึงหาทางเจอเสมอ</summary>
        List<int> FindPath(int start, bool[] joined, uint seed)
        {
            var distance = new int[_kinds.Length];
            var previous = new int[_kinds.Length];
            var open = new MinHeap();
            distance[start] = 1;
            open.Push(1, start);
            while (open.Count > 0)
            {
                int tile = open.Pop(out int reached);
                if (reached > distance[tile]) continue;
                if (joined[tile])
                {
                    var path = new List<int>();
                    for (; tile != start; tile = previous[tile]) path.Add(tile);
                    path.Add(start);
                    return path;
                }

                foreach ((int dx, int dy) in Sides)
                {
                    int x = tile % _size + dx, y = tile / _size + dy;
                    if (x < _config.border || y < _config.border || x >= _size - _config.border || y >= _size - _config.border) continue;

                    int next = y * _size + x, cost = CostOf(_kinds[next]);
                    if (cost == 0) continue;
                    // บวกค่าสุ่มให้ทางคดเคี้ยว ไม่เป็นเส้นตรงยาว
                    int total = reached + cost + (int)(StableHash.At(seed, x, y) % (uint)(cost + 1));
                    if (distance[next] != 0 && distance[next] <= total) continue;
                    distance[next] = total;
                    previous[next] = tile;
                    open.Push(total, next);
                }
            }

            throw new InvalidOperationException("No path from the door at (" + start % _size + ", " + start / _size + ") for world seed " + _worldSeed);
        }

        /// <summary>0 = ผ่านไม่ได้</summary>
        int CostOf(SurfaceKind kind)
        {
            switch (kind)
            {
                case SurfaceKind.Path: return 1;
                case SurfaceKind.Grass: return _config.path.grassCost;
                case SurfaceKind.Forest: return _config.path.forestCost;
                case SurfaceKind.Water: return _config.path.waterCost;
                default: return 0;
            }
        }
    }
}
