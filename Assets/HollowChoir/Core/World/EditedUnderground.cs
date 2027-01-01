using System;
using System.Collections.Generic;
using System.Linq;
using HollowChoir.Logging;

namespace HollowChoir.World
{
    /// <summary>
    /// แผนที่ใต้ดินที่ผู้เล่นเห็นจริง: แผนที่ตั้งต้นจาก seed แล้วทับด้วยการขุดและสร้าง
    /// Apply, Resolve และ SurfaceAt เรียกจากหลาย thread ได้ ส่วน Dig และ TryBuild ต้องเรียกจาก main thread
    /// </summary>
    public sealed class EditedUnderground
    {
        static readonly ModuleLog Log = GameLog.For("Digging");

        readonly Dictionary<string, DiggingConfig.Dig> _rules;
        readonly int _size;

        public UndergroundWorld World { get; }

        public DiggingConfig Config { get; }

        /// <summary>ตารางของจาก loot.json null = ยังไม่มี ให้ใช้ item/amount ใน digging.json แทน (หัวข้อ 10 ขั้น F)</summary>
        public LootRules Loot { get; }

        /// <summary>ของที่สุ่มได้จากการขุดครั้งล่าสุด ใช้พิมพ์บนจอ เรียกจาก main thread เท่านั้น</summary>
        public List<KeyValuePair<string, int>> LastGrant { get; private set; } = new List<KeyValuePair<string, int>>();

        public UndergroundEdits Edits { get; }

        /// <exception cref="ArgumentException">digging.json ใช้ไม่ได้ ข้อความมีปัญหาทุกข้อ</exception>
        public EditedUnderground(UndergroundWorld world, DiggingConfig config, LootRules loot = null)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            List<string> problems = config.Validate(world);
            if (problems.Count > 0) throw new ArgumentException("Invalid digging config: " + string.Join("; ", problems));

            World = world;
            Config = config;
            Loot = loot;
            _size = world.Config.chunkSize;
            _rules = config.dig.ToDictionary(rule => rule.id);
            Edits = new UndergroundEdits(_size);
        }

        /// <summary>รวมการขุดและสร้างเข้ากับ chunk ตั้งต้น ลำดับช่องเหมือน UndergroundChunk</summary>
        public GroundTile[] Apply(UndergroundChunk chunk)
        {
            var tiles = new GroundTile[_size * _size];
            for (int i = 0; i < tiles.Length; i++)
                tiles[i] = Resolve(chunk.Coord.X * _size + i % _size, chunk.Coord.Y * _size + i / _size, chunk.Macro[i], World.Tiles[chunk.Tiles[i]]);
            return tiles;
        }

        /// <param name="macro">ค่าจากแผนที่ตั้งต้น</param>
        /// <param name="tile">ค่าจากแผนที่ตั้งต้น</param>
        public GroundTile Resolve(int x, int y, MacroTile macro, TileVariant tile)
        {
            TileEdit edit = Edits.At(x, y);
            if (edit.Cleared)
            {
                macro = new MacroTile(TerrainKind.Floor, macro.Zone, macro.Biome, MacroTile.None, macro.Area);
                tile = PlainTile(macro);
            }

            return new GroundTile(macro, tile, edit.Block == 0 ? null : Config.blocks[edit.Block - 1]);
        }

        /// <summary>ช่องไหนก็ได้โดยไม่ต้องโหลด chunk แต่ไม่รู้ไทล์ละเอียด วัตถุที่ยังไม่ถูกขุดจึงเห็นเป็นพื้น</summary>
        public GroundTile SurfaceAt(int x, int y)
        {
            MacroTile macro = World.MacroAt(x, y);
            return Resolve(x, y, macro, PlainTile(macro));
        }

        /// <summary>
        /// ช่องนี้ทุบได้ไหม หัวข้อ 13.1: ผนังทุบไม่ได้ เหลือแต่วัตถุที่ตั้งบนพื้นกับของที่ผู้เล่นวางไว้
        /// ปิดสวิตช์ได้ ใน digging.json จึงทดสอบและเปิดกลับมาให้บทถัดไปได้โดยไม่ต้องแก้โค้ด
        /// </summary>
        public bool Breakable(GroundTile ground)
        {
            return Config.wallsBreakable || ground.Block != null || ground.Tile != null && ground.Tile.IsObject;
        }

        /// <summary>เหตุผลที่ช่องนี้ทุบไม่ได้ คืน null = ทุบได้ ใช้แสดงให้ผู้เล่นเห็นตรง ๆ</summary>
        public string BreakProblem(GroundTile ground)
        {
            if (Breakable(ground)) return null;
            return ground.Macro.Terrain == TerrainKind.Bedrock ? "the edge of the world cannot be broken" : DiggingConfig.WallsIntact;
        }

        /// <summary>เวลาขุด เครื่องมือที่ต้องใช้ และของที่จะได้ null = ไม่มีอะไรให้ขุด</summary>
        public DiggingConfig.Dig RuleFor(int x, int y, GroundTile ground)
        {
            if (ground.Block != null)
            {
                DiggingConfig.Block block = ground.Block;
                return new DiggingConfig.Dig { id = block.id, seconds = block.seconds, item = block.item, amount = block.cost };
            }

            if (ground.Tile.IsObject)
            {
                DiggingConfig.Dig rule = _rules[ground.Tile.Id];
                int tier = rule.tier; // ได้แร่ใต้วัตถุด้วย จึงต้องใช้เครื่องมือที่ขุดแร่นั้นได้
                foreach ((int partX, int partY) in PartsOf(x, y, ground.Tile))
                {
                    byte ore = World.MacroAt(partX, partY).Ore;
                    if (ore != MacroTile.None && !Edits.At(partX, partY).Cleared) tier = Math.Max(tier, _rules[World.Config.ores[ore].id].tier);
                }

                // ต้องลอก loot มาด้วย ไม่งั้นกล่องและซากจะกลับไปใช้จำนวนตายตัวใน digging.json หัวข้อ 10 ขั้น F
                return new DiggingConfig.Dig { id = rule.id, tier = tier, seconds = rule.seconds, item = rule.item, amount = rule.amount, loot = rule.loot };
            }

            if (ground.Macro.Terrain != TerrainKind.Rock) return null;
            return _rules[ground.Macro.Ore == MacroTile.None ? DiggingConfig.Rock : World.Config.ores[ground.Macro.Ore].id];
        }

        /// <summary>ขุดช่องนี้ออก วัตถุหลายช่องหายไปทั้งชิ้น และแร่ที่อยู่ใต้วัตถุก็ได้ด้วย</summary>
        /// <returns>ทุกช่องที่เปลี่ยน ใช้วาดภาพใหม่</returns>
        /// <exception cref="InvalidOperationException">ช่องนี้ไม่มีอะไรให้ขุด หรือเครื่องมือ tier ต่ำเกินไป ให้ตรวจจาก RuleFor ก่อน</exception>
        /// <param name="drops">ของที่ใส่กระเป๋าไม่ลงจะหล่นตรงนี้ null = ของที่ใส่ไม่ลงจะหายไป (โหมดทดสอบ)</param>
        public List<(int x, int y)> Dig(int x, int y, GroundTile ground, int toolTier, Inventory items, GroundDrops drops = null)
        {
            ChunkCoord chunk = ChunkCoord.Containing(x, y, _size);
            DiggingConfig.Dig rule = RuleFor(x, y, ground);
            Log.Received("dig", new { x, y, target = rule?.id, toolTier }, chunk);
            if (rule == null) throw new InvalidOperationException("There is nothing to dig at (" + x + ", " + y + ")");
            if (toolTier < rule.tier) throw new InvalidOperationException(rule.id + " needs a tool of tier " + rule.tier + ", not " + toolTier);
            // หัวข้อ 13.1: ผู้เรียกต้องถาม BreakProblem ก่อน แต่กันไว้ไม่ให้มีการทุบผนังหลุดมาจากทางอื่น
            string blocked = BreakProblem(ground);
            if (blocked != null) throw new InvalidOperationException(blocked);

            var changed = new List<(int x, int y)>();
            if (ground.Block != null)
            {
                Edits.Set(x, y, new TileEdit(Edits.At(x, y).Cleared, 0));
                changed.Add((x, y));
            }
            else
            {
                foreach ((int partX, int partY) in PartsOf(x, y, ground.Tile))
                {
                    TileEdit edit = Edits.At(partX, partY);
                    if (edit.Cleared) continue; // เกิดได้เมื่อไฟล์แผนที่ถูกแก้หลังเซฟ แล้ววัตถุใหม่มาทับที่ที่เคยขุด

                    byte ore = World.MacroAt(partX, partY).Ore;
                    if (ground.Tile.IsObject && ore != MacroTile.None) Give(_rules[World.Config.ores[ore].id], items, drops, partX, partY, chunk);
                    Edits.Set(partX, partY, new TileEdit(true, edit.Block));
                    changed.Add((partX, partY));
                }
            }

            LastGrant = Give(rule, items, drops, x, y, chunk);
            List<KeyValuePair<string, int>> granted = LastGrant;
            Log.Info("Dug", new { x, y, rule.id, rule.loot, tiles = changed.Count, got = string.Join(" ", granted.Select(pair => pair.Key + " " + pair.Value)), total = items.Count(rule.item) }, chunk);
            return changed;
        }

        /// <summary>
        /// หาลำดับสิ่งก่อสร้างใน digging.json ของที่ถืออยู่ในมือสำหรับช่องนี้ หัวข้อ 10 ขั้น E
        /// หินหนึ่งชนิดเป็นได้ทั้งกำแพงและทางเดิน จึงเลือกตามว่าช่องปลายทางเป็นพื้นหรือน้ำ
        /// </summary>
        /// <returns>-1 = สิ่งที่ถือวางบนช่องนี้ไม่ได้</returns>
        public int BlockFor(string item, GroundTile ground)
        {
            if (string.IsNullOrEmpty(item)) return -1;

            bool water = ground.Macro.Terrain == TerrainKind.Water;
            bool floor = ground.Macro.Terrain == TerrainKind.Floor && !ground.Tile.IsObject;
            for (int i = 0; i < Config.blocks.Length; i++)
            {
                DiggingConfig.Block type = Config.blocks[i];
                if (type == null || !type.buildable || !string.Equals(type.item, item, StringComparison.Ordinal) || type.on == null) continue;
                if (water && type.on.Contains(DiggingConfig.OnWater)) return i;
                if (floor && type.on.Contains(DiggingConfig.OnFloor)) return i;
            }
            return -1;
        }

        /// <summary>วางสิ่งก่อสร้างลงบนช่องที่ว่าง และหักของที่ใช้</summary>
        /// <param name="block">ลำดับใน Config.blocks</param>
        /// <param name="occupied">มีตัวละครยืนทับช่องนี้อยู่</param>
        /// <param name="problem">เหตุผลที่วางไม่ได้ ใช้แสดงให้ผู้เล่นเห็น</param>
        public bool TryBuild(int x, int y, GroundTile ground, int block, bool occupied, Inventory items, out string problem)
        {
            ChunkCoord chunk = ChunkCoord.Containing(x, y, _size);
            DiggingConfig.Block type = Config.blocks[block];
            Log.Received("build", new { x, y, type.id, occupied, has = items.Count(type.item) }, chunk);

            // หัวข้อ 12.3: ปิดการวางบล็อกอิสระได้จากไฟล์ เหลือไว้แค่การสร้างแบบโครงเงาซึ่งจะมาพร้อมขั้น G
            problem = Config.freePlacement ? ProblemWith(x, y, ground, type, occupied) : DiggingConfig.FreePlacementOff;
            if (problem == null && !items.TryTake(type.item, type.cost)) problem = "needs " + type.cost + " " + type.item;
            if (problem != null)
            {
                Log.Info("Cannot build", new { x, y, type.id, problem }, chunk);
                return false;
            }

            Edits.Set(x, y, new TileEdit(Edits.At(x, y).Cleared, (byte)(block + 1)));
            Log.Info("Built", new { x, y, type.id, type.item, type.cost, left = items.Count(type.item) }, chunk);
            return true;
        }

        static string ProblemWith(int x, int y, GroundTile ground, DiggingConfig.Block type, bool occupied)
        {
            if (ground.Block != null) return "something is already built here";

            bool floor = ground.Macro.Terrain == TerrainKind.Floor && !ground.Tile.IsObject;
            bool water = ground.Macro.Terrain == TerrainKind.Water;
            if (!(floor && type.on.Contains(DiggingConfig.OnFloor) || water && type.on.Contains(DiggingConfig.OnWater)))
                return "can only be placed on " + string.Join(" or ", type.on);
            if (!type.solid) return null;
            if (occupied) return "someone is standing here";
            return x == 0 && y == 0 ? "the start tile must stay open" : null; // จุดเกิดและทางขึ้นหมู่บ้าน
        }

        /// <summary>
        /// หินพังทลายลงทับช่องที่ยังว่างอยู่ ไม่หักของจากกระเป๋า (โพรงถล่ม หัวข้อ 4 และ 9 ขั้น D)
        /// </summary>
        /// <param name="blockId">ชื่อสิ่งก่อสร้างใน digging.json ที่ใช้แทน เช่น rubble</param>
        /// <returns>ทุกช่องที่เปลี่ยน ใช้วาดภาพใหม่</returns>
        public List<(int x, int y)> Collapse(IEnumerable<(int x, int y)> tiles, string blockId, Inventory items)
        {
            int block = Array.FindIndex(Config.blocks, entry => entry.id == blockId);
            if (block < 0)
            {
                Log.Error("Cave-in needs a block that digging.json does not have", new { blockId, blocks = Config.blocks.Select(entry => entry.id).ToArray() }, null);
                return new List<(int x, int y)>();
            }

            var changed = new List<(int x, int y)>();
            foreach ((int x, int y) in tiles ?? Enumerable.Empty<(int x, int y)>())
            {
                if (x == 0 && y == 0) continue; // จุดเกิดและทางขึ้นหมู่บ้านต้องเปิดเสมอ
                TileEdit edit = Edits.At(x, y);
                if (edit.Block != 0) continue; // มีอย่างอื่นวางอยู่ก่อนแล้ว

                GroundTile ground = SurfaceAt(x, y);
                if (ground.Block != null || !ground.Walkable) continue;

                Edits.Set(x, y, new TileEdit(edit.Cleared, (byte)(block + 1)));
                changed.Add((x, y));
            }

            if (changed.Count > 0) Log.Info("Collapsed", new { blockId, tiles = changed.Count, total = items == null ? 0 : items.Count(Config.blocks[block].item) }, ChunkCoord.Containing(changed[0].x, changed[0].y, _size));
            return changed;
        }

        /// <summary>ทุกช่องของวัตถุที่ช่อง (x, y) เป็นส่วนหนึ่ง</summary>
        static IEnumerable<(int x, int y)> PartsOf(int x, int y, TileVariant tile)
        {
            for (int i = 0; i < tile.Width * tile.Height; i++)
                yield return (x - tile.PartX + i % tile.Width, y - tile.PartY + i / tile.Width);
        }

        TileVariant PlainTile(MacroTile macro)
        {
            return World.Tiles[World.Tiles.PaletteFor(macro).Fallback];
        }

        /// <summary>
        /// ให้ของที่ขุดได้ หัวข้อ 10 ขั้น F: ถ้า rule อ้างถึงตาราง loot ให้สุ่มจากตารางนั้น
        /// ส่วนที่ใส่กระเป๋าไม่ลงจะหล่นบนช่องที่ขุด ไม่ได้หายไป
        /// </summary>
        /// <returns>รายการของที่สุ่มได้ (ก่อนยัดกระเป๋า) ใช้เขียน log</returns>
        List<KeyValuePair<string, int>> Give(DiggingConfig.Dig rule, Inventory items, GroundDrops drops, int x, int y, ChunkCoord chunk)
        {
            List<KeyValuePair<string, int>> granted = Roll(rule, x, y);
            foreach (KeyValuePair<string, int> pair in granted)
            {
                int left = items == null ? pair.Value : items.Add(pair.Key, pair.Value);
                if (left > 0 && drops != null) drops.Drop(false, x, y, pair.Key, left, chunk);
            }

            return granted;
        }

        /// <summary>
        /// สุ่มของจากตารางหรือใช้ค่าตายตัวใน digging.json
        /// seed ผูกกับ worldSeed + ตำแหน่ง + รุ่นการแก้แผนที่ การขุดช่องเดิมซ้ำจึงได้ของต่างกัน และ load ซ้ำได้ผลเดิม
        /// </summary>
        List<KeyValuePair<string, int>> Roll(DiggingConfig.Dig rule, int x, int y)
        {
            if (rule.loot != null && Loot != null && Loot.Has(rule.loot))
                return Loot.Roll(rule.loot, World.WorldSeed, rule.id + ":" + x + "," + y, Edits.Version);

            return new List<KeyValuePair<string, int>> { new KeyValuePair<string, int>(rule.item, rule.amount) };
        }
    }
}
