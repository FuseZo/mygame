using System;
using System.Collections.Generic;
using System.Linq;

namespace HollowChoir.World
{
    /// <summary>ไทล์หนึ่งแบบหลังหมุนและตัดเป็นช่องแล้ว</summary>
    public sealed class TileVariant
    {
        public readonly string Id;
        /// <summary>หมุนตามเข็มนาฬิกากี่ครั้ง ครั้งละ 90 องศา</summary>
        public readonly int Rotation;
        /// <summary>ช่องนี้เป็นส่วนไหนของวัตถุหลายช่อง นับจากมุมตะวันตกเฉียงใต้</summary>
        public readonly int PartX;
        public readonly int PartY;
        /// <summary>ขนาดของวัตถุทั้งชิ้น</summary>
        public readonly int Width;
        public readonly int Height;
        /// <summary>เดินผ่านไม่ได้</summary>
        public readonly bool Solid;
        /// <summary>ชื่อขอบ เหนือ ตะวันออก ใต้ ตะวันตก</summary>
        public readonly IReadOnlyList<string> Edges;
        internal readonly int[] Sockets;

        /// <summary>เป็นวัตถุที่ขุดออกได้ทั้งชิ้น ไม่ใช่ลายพื้นหรือของตกแต่ง</summary>
        public bool IsObject => Solid || Width * Height > 1;

        internal TileVariant(string id, int rotation, int partX, int partY, int width, int height, bool solid, string[] edges, int[] sockets)
        {
            Id = id;
            Rotation = rotation;
            PartX = partX;
            PartY = partY;
            Width = width;
            Height = height;
            Solid = solid;
            Edges = edges;
            Sockets = sockets;
        }
    }

    /// <summary>
    /// ไทล์ทั้งหมดและกฎการต่อกัน แปลงจาก underground_tiles.json หรือ surface_tiles.json ให้ WFC ใช้ได้เร็ว
    /// ทิศ: 0 = เหนือ (y+1), 1 = ตะวันออก (x+1), 2 = ใต้, 3 = ตะวันตก
    /// </summary>
    public sealed class TileSet
    {
        /// <summary>ไทล์ที่ขอบด้านหนึ่งเป็นแบบเดียวกัน กับไทล์ของเพื่อนบ้านที่ต่อขอบนั้นได้</summary>
        internal struct EdgeGroup
        {
            public ulong Tiles;
            /// <summary>index = Palette.Index ของเพื่อนบ้าน</summary>
            public ulong[] Neighbours;
        }

        /// <summary>ไทล์ที่วางได้บนพื้นและไบโอมหนึ่งแบบ หนึ่งบิตต่อหนึ่งไทล์</summary>
        internal sealed class Palette
        {
            public int Index;
            public ushort[] Tiles;
            public int[] Weights;
            public ushort Fallback;
            public ulong All;
            public EdgeGroup[][] Edges;
        }

        public const string OpenEdge = "open";
        const int MaxPaletteTiles = 64;
        // หัวข้อ 13.1: แร่ไม่ได้ฝังในผนัง แต่เป็นก้อนแร่ที่ตั้งบนพื้น จึงมีพื้นที่ของตัวเองหนึ่งชื่อต่อแร่หนึ่งชนิด
        // ("ore_copper" ฯลฯ ต่อท้ายจากรายการ ores ใน underground.json) ไทล์ของมัน solid จึงเดินผ่านไม่ได้จนกว่าจะทุบ
        static readonly string[] UndergroundNames = { "bedrock", "floor", "rock", "water", "route", "arena" };
        const string OrePrefix = "ore_";
        readonly int _oreBase = UndergroundNames.Length;
        readonly int _oreCount;
        readonly string[] _lookup;

        readonly List<TileVariant> _variants = new List<TileVariant>();
        readonly List<TileSetConfig.Tile> _sources = new List<TileSetConfig.Tile>();
        readonly Dictionary<string, int> _sockets = new Dictionary<string, int>();
        readonly bool[,] _joins;
        readonly Palette[] _palettes;
        readonly string[] _grounds;
        readonly string[] _walkable;
        readonly int _biomeCount;

        public int Count => _variants.Count;

        public TileVariant this[int index] => _variants[index];

        /// <summary>ไทล์ใต้ดิน</summary>
        /// <exception cref="ArgumentException">ไฟล์ไทล์ใช้ไม่ได้ ข้อความมีปัญหาทุกข้อ</exception>
        public TileSet(TileSetConfig config, UndergroundConfig world)
            : this(config, UndergroundGrounds(world), new[] { "route", "arena" }, world.biomes.Select(b => b.id).ToArray())
        {
            _oreCount = world?.ores?.Length ?? 0;
        }

        /// <summary>ชื่อพื้นที่ที่ไฟล์ไทล์ใต้ดินใช้ได้ รวมช่องของแร่ทุกชนิดใน underground.json</summary>
        static string[] UndergroundGrounds(UndergroundConfig world)
        {
            return UndergroundNames
                .Concat((world?.ores ?? new UndergroundConfig.Ore[0]).Select(ore => OrePrefix + ore.id))
                .ToArray();
        }

        /// <param name="grounds">ชื่อพื้นที่ใช้ใน "on" ของไฟล์ได้</param>
        /// <param name="walkable">พื้นที่ต้องเดินได้เสมอ จึงวางไทล์ทึบไม่ได้</param>
        /// <exception cref="ArgumentException">ไฟล์ไทล์ใช้ไม่ได้ ข้อความมีปัญหาทุกข้อ</exception>
        public TileSet(TileSetConfig config, string[] grounds, string[] walkable, string[] biomes)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));

            _grounds = grounds;
            _walkable = walkable;
            ThrowIfAny(CheckTiles(config, biomes));

            foreach (TileSetConfig.Tile tile in config.tiles) AddVariants(tile);
            _joins = new bool[_sockets.Count, _sockets.Count];
            for (int i = 0; i < _sockets.Count; i++) _joins[i, i] = true;

            var problems = new List<string>();
            foreach (TileSetConfig.Join join in config.joins ?? new TileSetConfig.Join[0])
            {
                if (_sockets.TryGetValue(join.a ?? "", out int a) && _sockets.TryGetValue(join.b ?? "", out int b)) _joins[a, b] = _joins[b, a] = true;
                else problems.Add("joins: no tile has edge '" + join.a + "' or '" + join.b + "'");
            }

            _biomeCount = biomes.Length;
            _lookup = Array.ConvertAll(grounds, name => UsedGround(config, name) ? name : "floor");
            _palettes = new Palette[grounds.Length * _biomeCount];
            for (int ground = 0; ground < grounds.Length; ground++)
                for (int biome = 0; biome < _biomeCount; biome++)
                    _palettes[ground * _biomeCount + biome] = CreatePalette(ground * _biomeCount + biome, _lookup[ground], biomes[biome], problems);
            ThrowIfAny(problems);

            CheckFallbacksFit(problems);
            ThrowIfAny(problems);
            foreach (Palette palette in _palettes) palette.Edges = Enumerable.Range(0, 4).Select(d => GroupEdges(palette, d)).ToArray();
        }

        /// <summary>tile b อยู่ทางทิศ direction ของ tile a ได้หรือไม่</summary>
        public bool Fits(ushort a, int direction, ushort b)
        {
            return _joins[_variants[a].Sockets[direction], _variants[b].Sockets[(direction + 2) & 3]];
        }

        /// <summary>tile นี้วางบนช่องนี้ได้ตามพื้นและไบโอมหรือไม่</summary>
        public bool CanPlace(ushort tile, MacroTile macro)
        {
            return Array.IndexOf(PaletteFor(macro).Tiles, tile) >= 0;
        }

        /// <summary>tile นี้วางบนพื้นลำดับที่ ground ในไบโอมลำดับที่ biome ได้หรือไม่</summary>
        public bool CanPlace(ushort tile, int ground, int biome)
        {
            return Array.IndexOf(PaletteFor(ground, biome).Tiles, tile) >= 0;
        }

        internal Palette PaletteFor(MacroTile macro)
        {
            if (macro.Terrain == TerrainKind.Bedrock) return _palettes[0];
            // หัวข้อ 13.1: ช่องที่มีแร่ต้องได้ก้อนแร่ของแร่นั้น ไม่ใช่ลายพื้นสุ่ม ๆ
            if (macro.Area == AreaKind.Wild && macro.Ore != MacroTile.None && macro.Ore < _oreCount)
                return PaletteFor(_oreBase + macro.Ore, macro.Biome);
            return PaletteFor(macro.Area == AreaKind.Wild ? (int)macro.Terrain : 3 + (int)macro.Area, macro.Biome);
        }

        /// <summary>ไฟล์ไทล์นี้พูดถึงพื้นที่ชื่อนี้บ้างไหม ไฟล์เก่าหรือไฟล์ในเทสต์ที่ยังไม่มีช่องแร่จะใช้ไทล์ของพื้นแทน</summary>
        static bool UsedGround(TileSetConfig config, string name)
        {
            foreach (TileSetConfig.Tile tile in config.tiles ?? new TileSetConfig.Tile[0])
                if (tile?.on != null && tile.on.Contains(name)) return true;
            return false;
        }

        internal Palette PaletteFor(int ground, int biome)
        {
            return _palettes[ground * _biomeCount + biome];
        }

        List<string> CheckTiles(TileSetConfig config, string[] biomes)
        {
            var problems = new List<string>();
            if (config.maxAttempts < 1 || config.maxAttempts > 100) problems.Add("maxAttempts must be 1 to 100");
            if (!(config.tiles?.Length > 0)) problems.Add("tiles must not be empty");

            var ids = new HashSet<string>();
            foreach (TileSetConfig.Tile tile in config.tiles ?? new TileSetConfig.Tile[0])
            {
                string key = "tiles." + tile?.id;
                if (string.IsNullOrWhiteSpace(tile?.id)) problems.Add("tiles: every entry needs an id");
                else if (!ids.Add(tile.id)) problems.Add(key + ": ids must be unique");
                if (tile == null) continue;

                bool single = tile.width <= 1 && tile.height <= 1;
                if (!(tile.on?.Length > 0)) problems.Add(key + ".on must not be empty");
                foreach (string name in (tile.on ?? new string[0]).Except(_grounds)) problems.Add(key + ".on: '" + name + "' must be one of " + string.Join(", ", _grounds));
                foreach (string name in (tile.biomes ?? new string[0]).Except(biomes)) problems.Add(key + ".biomes: '" + name + "' does not exist");
                if (tile.edges?.Length > 0 && (tile.edges.Length != 4 || tile.edges.Any(string.IsNullOrWhiteSpace))) problems.Add(key + ".edges must have 4 names: north, east, south, west");
                if (tile.weight < 1 || tile.weight > 10000) problems.Add(key + ".weight must be 1 to 10000");
                if (tile.width < 0 || tile.width > 8 || tile.height < 0 || tile.height > 8) problems.Add(key + ": width and height must be 1 to 8");
                if (!single && tile.rotate) problems.Add(key + ": a tile larger than 1x1 cannot use rotate");
                if (tile.solid && tile.on != null && tile.on.Intersect(_walkable).Any()) problems.Add(key + ": a solid tile cannot be on " + string.Join(" or ", _walkable));
                if (tile.fallback && (!single || tile.rotate)) problems.Add(key + ": a fallback must be 1x1 without rotate");
            }

            return problems;
        }

        void AddVariants(TileSetConfig.Tile tile)
        {
            string[] outer = tile.edges?.Length > 0 ? tile.edges : new[] { OpenEdge, OpenEdge, OpenEdge, OpenEdge };
            int width = Math.Max(1, tile.width), height = Math.Max(1, tile.height);
            var seen = new HashSet<string>();
            for (int rotation = 0; rotation < (tile.rotate ? 4 : 1); rotation++)
            {
                var edges = new string[4];
                for (int d = 0; d < 4; d++) edges[(d + rotation) & 3] = outer[d];
                if (!seen.Add(string.Join("|", edges))) continue; // ทางตรงหมุน 180 องศาแล้วเหมือนเดิม

                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                        AddVariant(tile, rotation, x, y, width, height, edges);
            }
        }

        /// <summary>รอยตัดภายในวัตถุหลายช่องได้ชื่อขอบที่ไม่ซ้ำใคร WFC จึงวางได้เฉพาะแบบครบทุกชิ้น</summary>
        void AddVariant(TileSetConfig.Tile tile, int rotation, int x, int y, int width, int height, string[] outer)
        {
            string Vertical(int row) => tile.id + ":v" + x + "," + row;
            string Horizontal(int column) => tile.id + ":h" + column + "," + y;
            var edges = new[]
            {
                y == height - 1 ? outer[0] : Vertical(y),
                x == width - 1 ? outer[1] : Horizontal(x),
                y == 0 ? outer[2] : Vertical(y - 1),
                x == 0 ? outer[3] : Horizontal(x - 1)
            };
            _variants.Add(new TileVariant(tile.id, rotation, x, y, width, height, tile.solid, edges, Array.ConvertAll(edges, SocketFor)));
            _sources.Add(tile);
        }

        int SocketFor(string edge)
        {
            if (!_sockets.TryGetValue(edge, out int socket)) _sockets.Add(edge, socket = _sockets.Count);
            return socket;
        }

        Palette CreatePalette(int index, string ground, string biome, List<string> problems)
        {
            ushort[] tiles = Enumerable.Range(0, _variants.Count)
                .Where(i => _sources[i].on.Contains(ground) && (!(_sources[i].biomes?.Length > 0) || _sources[i].biomes.Contains(biome)))
                .Select(i => (ushort)i).ToArray();
            ushort[] fallbacks = tiles.Where(i => _sources[i].fallback).ToArray();

            string key = ground + " in " + biome;
            if (fallbacks.Length != 1) problems.Add(key + ": needs exactly 1 fallback tile but has " + fallbacks.Length);
            if (tiles.Length > MaxPaletteTiles) problems.Add(key + ": has " + tiles.Length + " tiles after rotation, the limit is " + MaxPaletteTiles);
            return new Palette
            {
                Index = index,
                Tiles = tiles,
                Weights = Array.ConvertAll(tiles, i => _sources[i].weight),
                Fallback = fallbacks.FirstOrDefault(),
                All = tiles.Length >= 64 ? ulong.MaxValue : (1UL << tiles.Length) - 1
            };
        }

        /// <summary>ไทล์สำรองทุกแบบต้องต่อกันได้หมด แผนที่จึงมีคำตอบที่ถูกกฎเสมออย่างน้อยหนึ่งแบบ</summary>
        void CheckFallbacksFit(List<string> problems)
        {
            ushort[] fallbacks = _palettes.Select(p => p.Fallback).Distinct().ToArray();
            foreach (ushort a in fallbacks)
                foreach (ushort b in fallbacks)
                    if (Enumerable.Range(0, 4).Any(d => !Fits(a, d, b)))
                        problems.Add("fallback tiles '" + _variants[a].Id + "' and '" + _variants[b].Id + "' must fit on every side");
        }

        EdgeGroup[] GroupEdges(Palette palette, int direction)
        {
            return Enumerable.Range(0, palette.Tiles.Length)
                .GroupBy(i => _variants[palette.Tiles[i]].Sockets[direction])
                .Select(group => new EdgeGroup
                {
                    Tiles = Mask(group),
                    Neighbours = Array.ConvertAll(_palettes, other => Mask(Enumerable.Range(0, other.Tiles.Length)
                        .Where(i => _joins[group.Key, _variants[other.Tiles[i]].Sockets[(direction + 2) & 3]])))
                }).ToArray();
        }

        static ulong Mask(IEnumerable<int> bits)
        {
            return bits.Aggregate(0UL, (mask, bit) => mask | (1UL << bit));
        }

        static void ThrowIfAny(List<string> problems)
        {
            if (problems.Count > 0) throw new ArgumentException("Invalid tile set: " + string.Join("; ", problems));
        }
    }
}
