using System;
using System.Collections.Generic;
using HollowChoir.Logging;

namespace HollowChoir.World
{
    /// <summary>
    /// เลือกจุดลานบอสจาก world seed แล้วเปิดทางเดินจากศูนย์กลางไปถึงทุกลาน (กฎแผนที่ข้อ 6)
    /// ทางไปบอสตัวหนึ่งไม่ผ่านลานของบอสตัวอื่น และทางใหม่ชอบใช้ทางเดิมก่อน จึงแตกแขนงเหมือนกิ่งไม้
    /// ใช้จำนวนเต็มทั้งหมด (ไม่มี Sin/Cos/Log) เพราะฟังก์ชันเหล่านั้นให้ผลต่างกันได้ในแต่ละเครื่อง
    /// </summary>
    sealed class BossRoutes
    {
        /// <summary>หาทางบนตารางหยาบ จุดละ 4 ช่อง</summary>
        const int Step = 4;
        const int SiteTries = 4000;
        const int Blocked = -1;

        static readonly ModuleLog Log = GameLog.For("WorldGen");
        static readonly (int x, int y, int length)[] Moves =
        {
            (1, 0, 10), (0, 1, 10), (-1, 0, 10), (0, -1, 10), (1, 1, 14), (-1, 1, 14), (-1, -1, 14), (1, -1, 14)
        };

        readonly UndergroundMap _map;
        readonly UndergroundConfig _config;
        readonly List<BossSite> _sites = new List<BossSite>();
        readonly HashSet<long> _route = new HashSet<long>();
        readonly int _gridRadius;
        readonly int _gridSide;
        /// <summary>ต้นทุนของแต่ละจุดในตารางหยาบ 0 = ยังไม่ได้ดู</summary>
        readonly int[] _cost;
        readonly uint _roughness;

        public IReadOnlyList<BossSite> Sites => _sites;

        public BossRoutes(UndergroundMap map, UndergroundConfig config)
        {
            _map = map;
            _config = config;
            if (config.bosses.Length == 0) return;

            _gridRadius = config.worldRadius / Step;
            _gridSide = _gridRadius * 2 + 1;
            _cost = new int[_gridSide * _gridSide];
            _roughness = StableHash.Seed(map.WorldSeed, "route");
            foreach (UndergroundConfig.Boss boss in config.bosses) _sites.Add(PlaceSite(boss));
            foreach (BossSite site in _sites) CarveRoute(site);
        }

        /// <summary>ระยะที่ทางเดินต้องห่างจากลานบอสและขอบโลก ลานสองแห่งห่างกันอย่างน้อยสองเท่าของค่านี้ จึงมีช่องให้ทางลอดเสมอ</summary>
        public static int Clearance(UndergroundConfig.Route route)
        {
            return route.halfWidth + 1 + 2 * Step;
        }

        public MacroTile Apply(int x, int y, MacroTile tile)
        {
            if (tile.Terrain == TerrainKind.Bedrock) return tile;
            foreach (BossSite site in _sites)
            {
                if (site.Covers(x, y, 0)) return new MacroTile(TerrainKind.Floor, site.Zone, site.Biome, MacroTile.None, AreaKind.Arena);
            }

            return _route.Contains(Key(x, y))
                ? new MacroTile(TerrainKind.Floor, tile.Zone, tile.Biome, MacroTile.None, AreaKind.Route)
                : tile;
        }

        BossSite PlaceSite(UndergroundConfig.Boss boss)
        {
            byte zone = (byte)Array.FindIndex(_config.zones, z => z.id == boss.zone);
            byte biome = (byte)Array.FindIndex(_config.biomes, b => b.id == boss.biome);
            uint seed = StableHash.Seed(_map.WorldSeed, "boss:" + boss.id);
            uint width = (uint)(boss.maxDistance * 2 + 1);
            long min = (long)boss.minDistance * boss.minDistance, max = (long)boss.maxDistance * boss.maxDistance;

            BossSite best = null;
            int bestScore = -1;
            for (int i = 0; i < SiteTries && bestScore < SiteSamples; i++)
            {
                int x = (int)(StableHash.At(seed, i, 0) % width) - boss.maxDistance;
                int y = (int)(StableHash.At(seed, i, 1) % width) - boss.maxDistance;
                long distance = (long)x * x + (long)y * y;
                if (distance < min || distance > max) continue;

                var site = new BossSite(boss.id, x, y, boss.arenaRadius, zone, biome);
                if (_sites.Exists(other => other.Covers(x, y, site.Radius + 2 * Clearance(_config.route)))) continue;

                int score = ScoreSite(site);
                if (score <= bestScore) continue;
                best = site;
                bestScore = score;
            }

            if (best == null) throw new ArgumentException("No room for boss '" + boss.id + "': widen its distance range or shrink the arenas");

            // ลานจะถูกเปลี่ยนเป็นไบโอมของบอสอยู่แล้ว ข้อความนี้บอกแค่ว่ารอบ ๆ ลานเป็นไบโอมอื่นด้วย
            if (bestScore < SiteSamples)
                Log.Warn("Boss arena is not fully inside its biome", new { boss = boss.id, best.X, best.Y, matched = bestScore, of = SiteSamples, _map.WorldSeed });
            return best;
        }

        const int SiteSamples = 9;

        /// <summary>จำนวนจุดตรวจ (กลางลานและรอบขอบ) ที่อยู่ในเขตและไบโอมของบอส</summary>
        int ScoreSite(BossSite site)
        {
            int score = 0;
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int reach = dx != 0 && dy != 0 ? site.Radius * 7 / 10 : site.Radius;
                    MacroTile tile = _map.TileAt(site.X + dx * reach, site.Y + dy * reach);
                    if (tile.Zone == site.Zone && tile.Biome == site.Biome) score++;
                }
            }

            return score;
        }

        /// <summary>Dijkstra จากศูนย์กลางถึงลาน แล้วเปิดพื้นตามทาง</summary>
        void CarveRoute(BossSite goal)
        {
            int start = Node(0, 0), end = Node(NearestGrid(goal.X), NearestGrid(goal.Y));
            var distance = new int[_cost.Length];
            var previous = new int[_cost.Length];
            var open = new MinHeap();
            distance[start] = 1;
            open.Push(1, start);

            while (open.Count > 0)
            {
                int node = open.Pop(out int reached);
                if (node == end) break;
                if (reached > distance[node]) continue;

                int gridX = node % _gridSide - _gridRadius, gridY = node / _gridSide - _gridRadius;
                foreach ((int x, int y, int length) move in Moves)
                {
                    int nextX = gridX + move.x, nextY = gridY + move.y;
                    int cost = CostAt(nextX, nextY, goal);
                    if (cost == Blocked) continue;

                    int next = Node(nextX, nextY), total = reached + move.length * cost;
                    if (distance[next] != 0 && distance[next] <= total) continue;
                    distance[next] = total;
                    previous[next] = node;
                    open.Push(total, next);
                }
            }

            if (distance[end] == 0)
                throw new InvalidOperationException("No route to boss '" + goal.BossId + "' for world seed " + _map.WorldSeed);

            for (int node = end; node != start; node = previous[node]) Carve(node, previous[node]);
        }

        int CostAt(int gridX, int gridY, BossSite goal)
        {
            int x = gridX * Step, y = gridY * Step;
            long limit = _config.worldRadius - _config.borderWobble - _config.route.halfWidth - 1;
            if ((long)x * x + (long)y * y >= limit * limit) return Blocked;
            foreach (BossSite site in _sites)
            {
                if (site != goal && site.Covers(x, y, _config.route.halfWidth + 1 + Step)) return Blocked;
            }

            int node = Node(gridX, gridY);
            if (_cost[node] == 0)
            {
                TerrainKind terrain = _map.TileAt(x, y).Terrain;
                int cost = terrain == TerrainKind.Rock ? _config.route.rockCost
                    : terrain == TerrainKind.Water ? _config.route.waterCost
                    : _config.route.floorCost;
                // บวกค่าสุ่มให้ทางคดเคี้ยว ไม่เป็นเส้นตรงยาว
                _cost[node] = cost + (int)(StableHash.At(_roughness, gridX, gridY) % (uint)(cost + 1));
            }

            return _cost[node];
        }

        void Carve(int from, int to)
        {
            int x = (from % _gridSide - _gridRadius) * Step, y = (from / _gridSide - _gridRadius) * Step;
            int stepX = to % _gridSide - from % _gridSide, stepY = to / _gridSide - from / _gridSide;
            // บางจุดกว้างขึ้นหนึ่งช่อง ขอบทางจึงไม่ขนานกันตลอด
            int bulge = (int)(StableHash.At(_roughness, to, 1) & 1);
            for (int i = 0; i <= Step; i++)
            {
                int half = _config.route.halfWidth + (i >= Step / 2 ? bulge : 0);
                for (int dy = -half; dy <= half; dy++)
                    for (int dx = -half; dx <= half; dx++)
                        if (dx * dx + dy * dy <= half * half + half)
                            _route.Add(Key(x + stepX * i + dx, y + stepY * i + dy));
            }

            _cost[from] = _cost[to] = 1;
        }

        int Node(int gridX, int gridY)
        {
            return (gridY + _gridRadius) * _gridSide + gridX + _gridRadius;
        }

        static int NearestGrid(int tile)
        {
            return (tile >= 0 ? tile + Step / 2 : tile - Step / 2) / Step;
        }

        static long Key(int x, int y)
        {
            return ((long)x << 32) | (uint)y;
        }

        /// <summary>คิวตามลำดับความสำคัญ (.NET ที่ Unity ใช้ยังไม่มี PriorityQueue) ค่าเท่ากันเรียงตามหมายเลขจุด ผลจึงซ้ำได้</summary>
        sealed class MinHeap
        {
            readonly List<long> _items = new List<long>();

            public int Count => _items.Count;

            public void Push(int priority, int node)
            {
                long item = ((long)priority << 32) | (uint)node;
                int i = _items.Count;
                _items.Add(item);
                for (int parent = (i - 1) / 2; i > 0 && _items[parent] > item; parent = (i - 1) / 2)
                {
                    _items[i] = _items[parent];
                    i = parent;
                }

                _items[i] = item;
            }

            public int Pop(out int priority)
            {
                long top = _items[0], last = _items[_items.Count - 1];
                _items.RemoveAt(_items.Count - 1);
                if (_items.Count > 0)
                {
                    int i = 0;
                    while (true)
                    {
                        int child = i * 2 + 1;
                        if (child >= _items.Count) break;
                        if (child + 1 < _items.Count && _items[child + 1] < _items[child]) child++;
                        if (_items[child] >= last) break;
                        _items[i] = _items[child];
                        i = child;
                    }

                    _items[i] = last;
                }

                priority = (int)(top >> 32);
                return (int)(top & 0xFFFFFFFF);
            }
        }
    }
}
