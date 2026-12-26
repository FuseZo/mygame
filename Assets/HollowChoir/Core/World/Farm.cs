using System;
using System.Collections.Generic;
using System.Linq;
using HollowChoir.Logging;

namespace HollowChoir.World
{
    /// <summary>หนึ่งช่องในแปลง</summary>
    public readonly struct Soil
    {
        public readonly bool Tilled;
        public readonly bool Watered;
        /// <summary>0 = ไม่ได้ปลูก, n = รายการที่ n ใน crops ของ farming.json</summary>
        public readonly byte Crop;
        /// <summary>โตมาแล้วกี่วัน</summary>
        public readonly byte Growth;

        public Soil(bool tilled, bool watered, byte crop, byte growth)
        {
            Tilled = tilled;
            Watered = watered;
            Crop = crop;
            Growth = growth;
        }
    }

    public enum FarmJobKind
    {
        None,
        Pick,
        Till,
        Water,
        Harvest
    }

    /// <summary>สิ่งที่ทำกับช่องหนึ่งได้ตอนนี้</summary>
    public readonly struct FarmJob
    {
        public readonly FarmJobKind Kind;
        public readonly float Seconds;
        /// <summary>ของที่ต้องมีในกระเป๋า null = มือเปล่า</summary>
        public readonly string Tool;

        public FarmJob(FarmJobKind kind, float seconds, string tool = null)
        {
            Kind = kind;
            Seconds = seconds;
            Tool = tool;
        }
    }

    /// <summary>
    /// สิ่งที่ผู้เล่นทำบนดิน: พรวน รดน้ำ ปลูก เก็บเกี่ยว และเก็บพืชป่า เก็บแยกจากแผนที่ตั้งต้น
    /// ทุกเมธอดต้องเรียกจาก main thread
    /// </summary>
    public sealed class Farm
    {
        static readonly ModuleLog Log = GameLog.For("Farm");

        readonly Dictionary<string, FarmingConfig.Wild> _wild;
        readonly Dictionary<(int x, int y), int> _picked = new Dictionary<(int x, int y), int>();
        readonly Soil[] _soil;
        readonly int _width;
        readonly int _height;

        /// <summary>กำแพงและโต๊ะงานที่ผู้เล่นวางไว้บนดิน หัวข้อ 10 ว่างไม่ได้ถ้าไม่มี digging.json</summary>
        public SurfaceBuilds Placed { get; private set; }

        public SurfaceMap Map { get; }

        public FarmingConfig Config { get; }

        /// <summary>ผ่านตอนเช้ามาแล้วกี่ครั้ง ดู WorldClock.Mornings</summary>
        public int Mornings { get; private set; }

        /// <summary>พืชป่าที่ถูกเก็บไปและยังไม่ขึ้นใหม่ กับเช้าที่เก็บ</summary>
        public IReadOnlyDictionary<(int x, int y), int> Picked => _picked;

        /// <exception cref="ArgumentException">farming.json ใช้ไม่ได้ ข้อความมีปัญหาทุกข้อ</exception>
        /// <param name="digging">ใช้รู้ว่ามี block อะไรวางบนดินได้บ้าง เว้นว่าง = บนดินวางอะไรไม่ได้</param>
        public Farm(SurfaceMap map, FarmingConfig config, CraftingConfig crafting, DiggingConfig digging = null)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            List<string> problems = config.Validate(map, crafting);
            if (problems.Count > 0) throw new ArgumentException("Invalid farming config: " + string.Join("; ", problems));

            Placed = digging == null ? null : new SurfaceBuilds(digging);
            Map = map;
            Config = config;
            _wild = config.wild.ToDictionary(plant => plant.id);
            _width = map.Config.field.width;
            _height = map.Config.field.height;
            _soil = new Soil[_width * _height];
        }

        /// <summary>นอกแปลงได้ช่องว่างเสมอ</summary>
        public Soil SoilAt(int x, int y)
        {
            int index = IndexOf(x, y);
            return index < 0 ? default : _soil[index];
        }

        /// <summary>null = ช่องนี้ไม่ได้ปลูกอะไร</summary>
        public FarmingConfig.Crop CropAt(int x, int y)
        {
            byte crop = SoilAt(x, y).Crop;
            return crop == 0 ? null : Config.crops[crop - 1];
        }

        public bool IsRipe(int x, int y)
        {
            FarmingConfig.Crop crop = CropAt(x, y);
            return crop != null && SoilAt(x, y).Growth >= crop.days;
        }

        /// <summary>สิ่งที่คลิกซ้ายจะทำกับช่องนี้ ช่องเดียวมีได้ทีละอย่าง</summary>
        public FarmJob JobAt(int x, int y)
        {
            if (WildAt(x, y) is FarmingConfig.Wild plant) return new FarmJob(FarmJobKind.Pick, plant.seconds);
            if (IndexOf(x, y) < 0) return default;

            Soil soil = SoilAt(x, y);
            if (!soil.Tilled) return new FarmJob(FarmJobKind.Till, Config.tillSeconds, Config.hoe);
            if (IsRipe(x, y)) return new FarmJob(FarmJobKind.Harvest, Config.harvestSeconds);
            return soil.Watered ? default : new FarmJob(FarmJobKind.Water, Config.waterSeconds, Config.wateringCan);
        }

        /// <summary>ทำงานของช่องนี้ให้เสร็จ ผู้เรียกจับเวลาเอง</summary>
        /// <param name="held">id ของที่อยู่ในมือ หัวข้อ 10 ขั้น E null = ไม่สนใจว่าถืออะไร (ใช้ในเทสต์)</param>
        /// <returns>ข้อความบอกผู้เล่น</returns>
        /// <exception cref="InvalidOperationException">ไม่มีอะไรให้ทำ หรือไม่มีเครื่องมือ</exception>
        /// <param name="drops">ของที่ใส่กระเป๋าไม่ลงจะตกบนช่องนี้ (หัวข้อ 10 ขั้น F) null = ส่วนที่ล้นหายไปเหมือนเดิม</param>
        /// <summary>เก็บผลผลิตเข้ากระเป๋า ส่วนที่ล้นตกลงพื้นตรงที่เก็บ (หัวข้อ 10 ขั้น F)</summary>
        void Give(Inventory items, GroundDrops drops, int x, int y, string item, int amount)
        {
            if (amount <= 0) return;
            int left = items == null ? amount : items.Add(item, amount);
            if (left > 0 && drops != null) drops.Drop(true, x, y, item, left);
        }

        /// <param name="drops">ของที่ใส่กระเป๋าไม่ลงจะตกบนช่องนี้ (หัวข้อ 10 ขั้น F) null = ส่วนที่ล้นหายไปเหมือนเดิม</param>
        public string Do(int x, int y, Inventory items, string held = null, GroundDrops drops = null)
        {
            FarmJob job = JobAt(x, y);
            Log.Received("farm job", new { x, y, job = job.Kind, job.Tool, held });
            if (job.Kind == FarmJobKind.None) throw new InvalidOperationException("Nothing to do at (" + x + ", " + y + ")");
            CheckTool(job, items, held);

            string message;
            Soil soil = SoilAt(x, y);
            switch (job.Kind)
            {
                case FarmJobKind.Pick:
                    FarmingConfig.Wild plant = WildAt(x, y);
                    _picked[(x, y)] = Mornings;
                    Give(items, drops, x, y, plant.item, plant.amount);
                    message = "+" + plant.amount + " " + plant.item;
                    break;
                case FarmJobKind.Till:
                    _soil[IndexOf(x, y)] = new Soil(true, false, 0, 0);
                    message = "Tilled";
                    break;
                case FarmJobKind.Water:
                    _soil[IndexOf(x, y)] = new Soil(true, true, soil.Crop, soil.Growth);
                    message = "Watered";
                    break;
                default:
                    FarmingConfig.Crop crop = CropAt(x, y);
                    _soil[IndexOf(x, y)] = new Soil(true, soil.Watered, 0, 0);
                    Give(items, drops, x, y, crop.id, crop.amount);
                    if (crop.seeds > 0) Give(items, drops, x, y, crop.seed, crop.seeds);
                    message = "+" + crop.amount + " " + crop.id + (crop.seeds > 0 ? ", +" + crop.seeds + " " + crop.seed : "");
                    break;
            }

            Log.Info("Farm job done", new { x, y, job = job.Kind, message, day = Mornings + 1 });
            return message;
        }

        /// <summary>เมล็ดในมือปลูกพืชชนิดไหน ลำดับใน Config.crops, -1 = ไม่ใช่เมล็ด</summary>
        public int CropFor(string seed)
        {
            if (string.IsNullOrEmpty(seed)) return -1;
            for (int i = 0; i < Config.crops.Length; i++)
                if (Config.crops[i] != null && Config.crops[i].seed == seed) return i;
            return -1;
        }

        void CheckTool(FarmJob job, Inventory items, string held)
        {
            if (job.Tool == null) return;
            // ไม่ตรวจมือ = ของต้องมีแค่ในกระเป๋า ใช้กับเทสต์และระบบอื่นที่ยังไม่รู้เรื่องแถบของ
            if (held == null)
            {
                if (items.Count(job.Tool) == 0) throw new InvalidOperationException(job.Kind + " needs a " + job.Tool);
                return;
            }
            if (!string.Equals(held, job.Tool, StringComparison.Ordinal)) throw new InvalidOperationException(job.Kind + " needs the " + job.Tool + " in your hand");
        }

        /// <param name="crop">ลำดับใน Config.crops เริ่มที่ 0</param>
        /// <param name="problem">เหตุผลที่ปลูกไม่ได้ ใช้แสดงให้ผู้เล่นเห็น</param>
        public bool TryPlant(int x, int y, int crop, Inventory items, out string problem)
        {
            FarmingConfig.Crop type = Config.crops[crop];
            Log.Received("plant", new { x, y, type.id, seeds = items.Count(type.seed) });
            Soil soil = SoilAt(x, y);
            problem = IndexOf(x, y) < 0 ? "only your field can be planted"
                : !soil.Tilled ? "till the soil first"
                : soil.Crop != 0 ? "something already grows here"
                : items.TryTake(type.seed, 1) ? null
                : "needs 1 " + type.seed;
            if (problem != null)
            {
                Log.Info("Cannot plant", new { x, y, type.id, problem });
                return false;
            }

            _soil[IndexOf(x, y)] = new Soil(true, soil.Watered, (byte)(crop + 1), 0);
            Log.Info("Planted", new { x, y, type.id, day = Mornings + 1 });
            return true;
        }

        /// <summary>
        /// ผ่านตอนเช้าทีละวันจนถึงเช้าที่กำหนด พืชที่รดน้ำแล้วโตขึ้นหนึ่งวัน แล้วดินแห้ง
        /// ผู้เล่นอยู่ใต้ดินก็ต้องเรียก เพราะเวลาเดินพร้อมกันทั้งสองแผนที่
        /// </summary>
        /// <returns>true = มีอะไรเปลี่ยน ต้องวาดใหม่</returns>
        public bool AdvanceTo(int mornings)
        {
            if (mornings <= Mornings) return false;

            int grown = 0;
            while (Mornings < mornings)
            {
                Mornings++;
                for (int i = 0; i < _soil.Length; i++)
                {
                    Soil soil = _soil[i];
                    bool grows = soil.Crop != 0 && soil.Watered && soil.Growth < Config.crops[soil.Crop - 1].days;
                    if (grows) grown++;
                    _soil[i] = new Soil(soil.Tilled, false, soil.Crop, (byte)(soil.Growth + (grows ? 1 : 0)));
                }
            }

            (int x, int y)[] regrown = _picked.Where(plant => Mornings - plant.Value >= Config.wildRegrowDays).Select(plant => plant.Key).ToArray();
            foreach ((int x, int y) in regrown) _picked.Remove((x, y));
            Log.Info("New day", new { day = Mornings + 1, planted = _soil.Count(soil => soil.Crop != 0), grown, wildRegrown = regrown.Length });
            return true;
        }

        /// <summary>พืชป่าที่ยังเก็บได้ในช่องนี้ null = ไม่มี</summary>
        FarmingConfig.Wild WildAt(int x, int y)
        {
            return _wild.TryGetValue(Map.At(x, y).Tile.Id, out FarmingConfig.Wild plant) && !_picked.ContainsKey((x, y)) ? plant : null;
        }

        int IndexOf(int x, int y)
        {
            int column = x - Map.FieldX, row = y - Map.FieldY;
            return column < 0 || row < 0 || column >= _width || row >= _height ? -1 : row * _width + column;
        }

        internal FarmSave Save()
        {
            return new FarmSave
            {
                crops = Array.ConvertAll(Config.crops, crop => crop.id),
                soil = Enumerable.Range(0, _soil.Length).Where(i => _soil[i].Tilled).Select(i => new FarmSave.Plot
                {
                    x = i % _width,
                    y = i / _width,
                    watered = _soil[i].Watered,
                    crop = _soil[i].Crop,
                    growth = _soil[i].Growth
                }).ToArray(),
                picked = _picked.OrderBy(plant => plant.Key.y).ThenBy(plant => plant.Key.x)
                    .Select(plant => new FarmSave.Pick { x = plant.Key.x, y = plant.Key.y, morning = plant.Value }).ToArray(),
                placed = Placed?.Save() ?? new FarmSave.Placed[0]
            };
        }

        /// <param name="save">ต้องผ่าน FarmSave.Check มาแล้ว</param>
        internal void Restore(FarmSave save, int mornings)
        {
            Mornings = mornings;
            foreach (FarmSave.Plot plot in save.soil)
            {
                byte crop = plot.crop == 0 ? (byte)0 : (byte)(Array.FindIndex(Config.crops, type => type.id == save.crops[plot.crop - 1]) + 1);
                _soil[plot.y * _width + plot.x] = new Soil(true, plot.watered, crop, (byte)plot.growth);
            }

            foreach (FarmSave.Pick plant in save.picked) _picked[(plant.x, plant.y)] = plant.morning;
            Placed?.Restore(save.placed);
        }
    }
}
