using System;
using System.Collections.Generic;
using System.Linq;
using HollowChoir.Progression;
using HollowChoir.Survival;

namespace HollowChoir.World
{
    /// <summary>
    /// รูปแบบของไฟล์เซฟ เก็บเฉพาะสิ่งที่ผู้เล่นเปลี่ยน แผนที่ตั้งต้นสร้างใหม่จาก seed ได้
    /// สิ่งก่อสร้างอ้างด้วย id จึงสลับลำดับหรือเพิ่มใน digging.json ได้โดยเซฟเก่าไม่เสีย
    /// </summary>
    [Serializable]
    public sealed class WorldSave
    {
        [Serializable]
        public sealed class Item
        {
            public string id;
            public int count;
            /// <summary>หมายเลขช่องจริงบวกหนึ่ง 0 = เซฟรุ่นก่อนที่ยังไม่มีแถบของ</summary>
            public int slot;
        }

        [Serializable]
        public sealed class Chunk
        {
            public int x;
            public int y;
            /// <summary>ลำดับช่องใน chunk</summary>
            public int[] tiles;
            /// <summary>ของช่องเดียวกันใน tiles: 1 = ขุดแล้ว บวกด้วย 2 x ลำดับใน blocks (เริ่มที่ 1)</summary>
            public int[] edits;
        }

        /// <summary>ของที่ตกอยู่บนพื้น (หัวข้อ 10 ขั้น F) ใส่กระเป๋ามากเกินตอนที่ขุดหรือเก็บเกี่ยว</summary>
        [Serializable]
        public sealed class Drop
        {
            public int x;
            public int y;
            public bool onSurface;
            public string item;
            public int count;
        }

        /// <summary>1 = ก่อนมีแผนที่บนดิน ยังอ่านได้ ผู้เล่นอยู่ใต้ดินและเริ่มที่วันแรก</summary>
        public const int BeforeSurface = 1;
        /// <summary>2 = ก่อนมีเลเวลทักษะ ยังอ่านได้ ทุกคนเริ่มเลเวล 1</summary>
        public const int BeforeSkills = 2;
        /// <summary>3 = ก่อนมีการเอาตัวรอด ยังอ่านได้ ใช้โหมด default ใน survival.json</summary>
        public const int BeforeSurvival = 3;
        /// <summary>4 = ก่อนมีความหิว ยังอ่านได้ ทุกคนเริ่มอิ่ม</summary>
        public const int BeforeHunger = 4;
        /// <summary>5 = ก่อนมีเชื้อเพลิงตะเกียงและความระแวง ยังอ่านได้ ตะเกียงเต็มและไม่วิตก</summary>
        public const int BeforeLamp = 5;
        /// <summary>6 = ก่อนมีแถบของ ยังอ่านได้ ของถูกเรียงลงช่องเอง</summary>
        public const int BeforeHotbar = 6;
        /// <summary>7 = ก่อนมีของตกพื้นและตารางของสุ่ม ยังอ่านได้ ของที่หายไปตอนกระเป๋าเต็มไม่กลับมาจากความตาย</summary>
        public const int BeforeLoot = 7;
        public const int CurrentVersion = 8;

        public int version;
        public long worldSeed;
        /// <summary>เปลี่ยนเมื่อไฟล์ที่ใช้สร้างแผนที่ใต้ดินถูกแก้</summary>
        public string mapVersion;
        /// <summary>เวลาในเกม ดู WorldClock.TotalMinutes</summary>
        public double minutes;
        /// <summary>ตำแหน่งผู้เล่นเป็นของแผนที่บนดิน</summary>
        public bool onSurface;
        public float playerX;
        public float playerY;
        public Item[] items = new Item[0];
        public string[] blocks = new string[0];
        public Chunk[] chunks = new Chunk[0];
        public FarmSave farm = new FarmSave();
        /// <summary>ทักษะแยกต่อผู้เล่น co-op จึงมีมากกว่าหนึ่งรายการ</summary>
        public SkillsSave[] skills = new SkillsSave[0];
        /// <summary>โหมดความยากของโลกนี้ ล็อกไว้ตั้งแต่สร้าง เปลี่ยนไม่ได้</summary>
        public string mode;
        public VitalsSave[] vitals = new VitalsSave[0];
        public HungerSave[] hunger = new HungerSave[0];
        /// <summary>ช่องที่เลือกไว้ในแถบของ หัวข้อ 10 ขั้น E บวกหนึ่ง 0 = ไม่เคยเลือก</summary>
        /// <summary>ของที่ตกอยู่ตามพื้น หัวข้อ 10 ขั้น F เซฟรุ่นก่อนไม่มี ปล่อยให้พื้นโล่ง</summary>
        public Drop[] drops = new Drop[0];
        public int selected;
        /// <summary>เชื้อเพลิงตะเกียงเหลือเท่าไร หัวข้อ 9 ขั้น C</summary>
        public LampSave[] lamp = new LampSave[0];
        /// <summary>ความระแวงที่สะสมไว้ หัวข้อ 9 ขั้น D</summary>
        public DarknessSave[] dread = new DarknessSave[0];

        public static WorldSave Create(EditedUnderground ground, string mapVersion, Farm farm, WorldClock clock, Inventory items, bool onSurface, float playerX, float playerY, Skills progress = null, SurvivalState survival = null, GroundDrops drops = null)
        {
            var chunks = new List<Chunk>();
            foreach (KeyValuePair<ChunkCoord, TileEdit[]> chunk in ground.Edits.Chunks.OrderBy(c => c.Key.Y).ThenBy(c => c.Key.X))
            {
                int[] tiles = Enumerable.Range(0, chunk.Value.Length).Where(i => !chunk.Value[i].IsEmpty).ToArray();
                if (tiles.Length == 0) continue;
                chunks.Add(new Chunk
                {
                    x = chunk.Key.X,
                    y = chunk.Key.Y,
                    tiles = tiles,
                    edits = Array.ConvertAll(tiles, i => (chunk.Value[i].Cleared ? 1 : 0) + 2 * chunk.Value[i].Block)
                });
            }

            var save = new WorldSave
            {
                version = CurrentVersion,
                worldSeed = ground.World.WorldSeed,
                mapVersion = mapVersion,
                minutes = clock.TotalMinutes,
                onSurface = onSurface,
                playerX = playerX,
                playerY = playerY,
                // เก็บเลขช่องด้วย เพื่อกด 1-9 แล้วได้ถือของชิ้นเดิมเหมือนตอนที่ปิดเกม
                items = Enumerable.Range(0, items.SlotCount)
                    .Where(slot => items.ItemAt(slot) != null)
                    .Select(slot => new Item { id = items.ItemAt(slot), count = items.CountAt(slot), slot = slot + 1 })
                    .ToArray(),
                selected = items.Selected + 1,
                blocks = Array.ConvertAll(ground.Config.blocks, block => block.id),
                chunks = chunks.ToArray(),
                farm = farm.Save(),
                skills = progress?.Save() ?? new SkillsSave[0],
                drops = drops?.Save() ?? new Drop[0]
            };
            survival?.WriteTo(save);
            return save;
        }

        /// <summary>นำเซฟมาทับโลกที่ยังไม่มีการแก้ ตรวจทั้งหมดก่อน ถ้าใช้ไม่ได้จะไม่เปลี่ยนอะไรเลย</summary>
        /// <exception cref="FormatException">เซฟเสีย หรือไม่ใช่ของโลกนี้</exception>
        public void Restore(EditedUnderground ground, Farm fields, WorldClock clock, Inventory inventory, Skills progress = null, SurvivalState survival = null, GroundDrops drops = null)
        {
            int size = ground.World.Config.chunkSize;
            Require(version >= 1 && version <= CurrentVersion, "version " + version + " is not supported, this game reads versions 1 to " + CurrentVersion);
            Require(worldSeed == ground.World.WorldSeed, "it belongs to world seed " + worldSeed);
            Require(items != null && items.All(item => !string.IsNullOrEmpty(item?.id) && item.count > 0), "items are damaged");
            Require(blocks != null && chunks != null, "blocks or chunks are missing");
            Require(minutes >= 0 && minutes < int.MaxValue, "the time is damaged");

            // ลำดับในเซฟ -> ลำดับใน digging.json ตอนนี้ (เริ่มที่ 1 เพราะ 0 คือไม่มี)
            int[] map = blocks.Select(id => Array.FindIndex(ground.Config.blocks, block => block.id == id) + 1).ToArray();
            foreach (Chunk chunk in chunks)
            {
                string name = "chunk " + (chunk == null ? "null" : new ChunkCoord(chunk.x, chunk.y).ToString());
                Require(chunk?.tiles != null && chunk.edits != null && chunk.tiles.Length == chunk.edits.Length, name + " is damaged");
                Require(ground.World.Contains(new ChunkCoord(chunk.x, chunk.y)), name + " is outside the world");
                Require(chunk.tiles.All(i => i >= 0 && i < size * size) && chunk.edits.All(e => e >= 0 && e / 2 <= blocks.Length), name + " is damaged");
                foreach (int edit in chunk.edits.Where(e => e / 2 > 0 && map[e / 2 - 1] == 0))
                    throw new FormatException("Cannot use this save: digging.json no longer has block '" + blocks[edit / 2 - 1] + "'");
            }

            if (version <= BeforeSurface) farm = new FarmSave();
            // เซฟก่อนมีทักษะ = ทุกคนเริ่มเลเวล 1 ไม่ต้องมีรายการในไฟล์
            if (version <= BeforeSkills) progress?.Restore(0, new SkillsSave { player = 0 });
            else foreach (SkillsSave record in skills ?? new SkillsSave[0]) progress?.Restore(record?.player ?? 0, record);
            // เซฟก่อนมีการเอาตัวรอดไม่มีโหมด เลือด ความหิว เชื้อเพลิง และความระแวง ปล่อยให้เป็นค่า default ของไฟล์
            survival?.ReadFrom(this);
            farm.Check(fields);

            clock.Restore(minutes);
            fields.Restore(farm, clock.Mornings);
            // เซฟก่อนขั้น F ไม่มีรายการของตกพื้น พื้นจึงโล่ง (ของเดิมที่หายไปตอนกระเป๋าเต็มถือว่าเสียไปจริง)
            drops?.Restore(version >= CurrentVersion ? this.drops : null, worldSeed);
            foreach (Chunk chunk in chunks)
                for (int i = 0; i < chunk.tiles.Length; i++)
                    ground.Edits.Set(chunk.x * size + chunk.tiles[i] % size, chunk.y * size + chunk.tiles[i] / size,
                        new TileEdit((chunk.edits[i] & 1) == 1, chunk.edits[i] < 2 ? (byte)0 : (byte)map[chunk.edits[i] / 2 - 1]));
            // เซฟรุ่นที่ 7 เก็บของพร้อมหมายเลขช่อง รุ่นเก่าไม่มีช่องจึงเรียงลงตามที่ไฟล์-list มา
            bool slotted = items.All(entry => entry.slot > 0);
            Require(!slotted || items.All(entry => entry.slot <= inventory.SlotCount), "an item sits in a slot that does not exist");
            if (slotted)
            {
                foreach (Item entry in items.OrderBy(item => item.slot))
                    Require(entry.count <= inventory.Rules.StackOf(entry.id) && inventory.FillSlot(entry.slot - 1, entry.id, entry.count), "two items claim the same slot");
            }
            else inventory.FillFrom(items.Select(entry => new KeyValuePair<string, int>(entry.id, entry.count)));

            // เซฟก่อนมีแถบของไม่มี selected เลือกช่องแรกคือช่องที่ยิงของที่ได้ใหม่
            inventory.Select(selected - 1);
        }

        static void Require(bool ok, string problem)
        {
            if (!ok) throw new FormatException("Cannot use this save: " + problem);
        }
    }
}
