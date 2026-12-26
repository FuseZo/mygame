using System;
using System.Linq;
using HollowChoir.Logging;
using HollowChoir.World;
using UnityEngine;

namespace HollowChoir.Game
{
    /// <summary>เล่นบนดิน: เก็บพืชป่า ทำฟาร์ม นอนที่บ้าน และลงใต้ดิน</summary>
    sealed class SurfacePlay : PlayMap
    {
        const int LogChunkSize = 32;
        /// <summary>ความสว่างของวันที่ต่ำกว่านี้ถือว่ามืดพอที่ต้องจุดตะเกียง</summary>
        const float NightThreshold = 0.45f;
        const float CameraDistance = 100f;
        const float PlayerCenterHeight = 0.9f;
        const float SeeThroughRadius = 2.2f;
        /// <summary>ตะเกียงอยู่สูงจากพื้นเท่าไร</summary>
        const float LanternHeight = 1.1f;

        static readonly ModuleLog Log = GameLog.For("Surface");
        static readonly ModuleLog PlayerLog = GameLog.For("Player");
        static readonly Color Night = new Color(0.36f, 0.42f, 0.72f);
        static readonly Color Dusk = new Color(0.98f, 0.7f, 0.55f);

        readonly Farm _farm;
        readonly SurfaceMap _map;
        readonly SurfaceView _view;
        readonly MeshFilter _outline;
        readonly Mesh _outlineNear;
        readonly Mesh _outlineFar;
        readonly Transform _progress;

        (Vector2Int tile, FarmJobKind kind)? _working;
        bool _snapCamera;
        float _workSeconds;
        Vector2Int? _planted;
        (int x, int y)? _built;

        public override string Name => "Village";

        public override string Help => "WASD: walk     Left click: gather, till, water, harvest     Right click: plant, place, or take back     1-9 or wheel: hand     Tab: bag";

        /// <summary>เมล็ดในมือคือสิ่งที่คลิกขวาจะปลูก หัวข้อ 10 ขั้น E</summary>
        public override string Choices
        {
            get
            {
                int crop = _farm.CropFor(Session.Held);
                if (crop >= 0) return "Hand: " + Session.HeldLabel + "\nPlant: " + _farm.Config.crops[crop].id + " (" + _farm.Config.crops[crop].days + " days)";
                if (Session.Held == null) return "Hand: empty, hold seeds to plant (1-9 or Tab)";
                return "Hand: " + Session.HeldLabel;
            }
        }

        public override string Details => "Player " + Describe(Mathf.FloorToInt(Player.X), Mathf.FloorToInt(Player.Y))
            + "\nMouse  " + (Target is Vector2Int target ? Describe(target.x, target.y) + (TargetInReach ? "" : "  (too far)") : "-")
            + "\nWay down " + DistanceTo(_map.WayDown) + " tiles away     Home " + DistanceTo(_map.Home) + " tiles away"
            + "\nGround " + (Session.Drops == null ? "-" : Session.Drops.Near(true, Mathf.FloorToInt(Player.X), Mathf.FloorToInt(Player.Y)).Sum(stack => stack.count) + " pieces near hand");

        public override UseKind UseHere => DistanceTo(_map.WayDown) < 1 ? UseKind.GoDown
            : TileMovement.DistanceToArea(Player.X, Player.Y, _map.Home.DoorX, _map.Home.DoorY, 2, 1) <= 0.5f ? UseKind.Sleep
            : UseKind.None;

        public override ChunkCoord PlayerChunk => ChunkCoord.Containing(Mathf.FloorToInt(Player.X), Mathf.FloorToInt(Player.Y), LogChunkSize);

        /// <summary>บนดินความสว่างมากตามเวลาใน วัน หัวข้อ 3 (หนึ่งวันจริงเท่ากับ dayMinutes ใน farming.json)</summary>
        public override float PlaceLight => Session.Clock.Daylight;

        public SurfacePlay(PlaySession session, Farm farm, Material sprites, Material blocks, Transform parent)
            : base(session, "Surface", parent)
        {
            _farm = farm;
            _map = farm.Map;
            _view = new SurfaceView(farm, sprites, blocks, Root);
            _view.Rules = session.Items == null ? null : session.Items.Rules;
            _view.Drops = session.Drops;
            _outlineNear = Mark(PixelArt.OutlineNear);
            _outlineFar = Mark(PixelArt.OutlineFar);
            _outline = UndergroundView.CreateObject("Target outline", _outlineNear, sprites, Root);
            _progress = UndergroundView.CreateObject("Work progress", Mark(PixelArt.Progress), sprites, Root).transform;
        }

        static Mesh Mark(PixelSprite sprite)
        {
            var mesh = new MeshData();
            mesh.Sprite(sprite, Vector3.zero, false);
            return mesh.ToMesh("Tile mark");
        }

        public void RefreshAll()
        {
            _view.RefreshAll();
        }

        int _drawnDrops = -1;

        /// <summary>กองของบนพื้นถูกวาดรวมกับก้อนที่วางไว้ จึงต้องวาดใหม่เมื่อรายการของเปลี่ยน หัวข้อ 10 ขั้น F</summary>
        void RefreshDrops()
        {
            GroundDrops drops = Session.Drops;
            if (drops == null || drops.Version == _drawnDrops) return;
            _drawnDrops = drops.Version;
            _view.RefreshBuilds();
        }

        public override void Enter()
        {
            _working = null;
            _snapCamera = true;
            if (!TileMovement.Overlaps(Player.X, Player.Y, PlayerBody.HalfSize, IsBlocked)) return;
            Log.Warn("The saved position is blocked, moving to the front door", new { x = Player.X, y = Player.Y }, null, PlayerChunk);
            Player.X = _map.Home.DoorX + 0.5f;
            Player.Y = _map.Home.DoorY + 0.5f;
        }

        protected override bool OnSurfaceMap => true;

        public override void Update()
        {
            PlaceCamera();
            RefreshDrops();
            SetDaylight();
            FindTarget();
            Work();
            RightButton();
        }

        /// <summary>ซูมเป็นจำนวนเท่าเต็ม และขยับทีละพิกเซลของจอ ภาพพิกเซลจึงไม่สั่นหรือเบี้ยว</summary>
        void PlaceCamera()
        {
            Camera camera = Session.Camera;
            // ใช้ความสูงของช่องบนจอชุดเดียวกับใต้ดิน ทั้งสองแผนที่จึงเห็นจำนวนช่องเท่ากัน
            float artHeight = Session.Iso.ScreenHeightInArtPixels(Session.CameraSize, PixelArt.PixelsPerUnit);
            int zoom = Mathf.Max(1, Mathf.RoundToInt(camera.pixelRect.height / artHeight));
            float pixel = 1f / (zoom * PixelArt.PixelsPerUnit);
            Vector3 feet = SurfaceView.ToScene(Player.X, Player.Y);
            feet.x = Mathf.Round(feet.x / pixel) * pixel;
            feet.y = Mathf.Round(feet.y / pixel) * pixel;
            Player.Place(feet, Quaternion.identity, new Vector3(1, 1, 1));

            // กล้องตามผู้เล่นแบบหน่วง แล้วค่อยปัดลงตารางพิกเซล ภาพพิกเซลจึงไม่สั่น
            Vector3 center = _snapCamera ? SnapCamera(feet) : Session.Iso.Follow(feet, Time.deltaTime);
            center.x = Mathf.Round(center.x / pixel) * pixel;
            center.y = Mathf.Round(center.y / pixel) * pixel;

            // จอที่กว้างหรือสูงเป็นเลขคี่มีกลางจออยู่กลางพิกเซล ต้องเลื่อนครึ่งพิกเซลให้ขอบภาพตรงกับขอบพิกเซล
            float shiftX = Mathf.RoundToInt(camera.pixelRect.width) % 2 * pixel / 2, shiftY = Mathf.RoundToInt(camera.pixelRect.height) % 2 * pixel / 2;
            camera.orthographicSize = camera.pixelRect.height * pixel / 2;
            // ความระแวงเติมหลังปัดตารางพิกเซลแล้ว เพราะการสั่นคือการทำให้ภาพหลุดตารางโดยตั้งใจ หัวข้อ 9 ขั้น D
            Vector3 shake = DreadShake();
            camera.transform.SetPositionAndRotation(new Vector3(center.x + shiftX + shake.x, center.y + 1 + shiftY + shake.y, -CameraDistance), Quaternion.identity);
            Shader.SetGlobalVector(PlayerProperty, new Vector4(feet.x, feet.y + PlayerCenterHeight, feet.z, SeeThroughRadius));
            PlaceLantern(feet);
        }

        /// <summary>ชื่อกิจกรรมใน skills.json ของงานฟาร์มแต่ละแบบ</summary>
        /// <summary>คำกริยาของงานไร่ ใช้พิมพ์บอกว่าต้องถืออะไรจึงทำได้</summary>
        static string WorkVerb(FarmJobKind kind)
        {
            switch (kind)
            {
                case FarmJobKind.Till: return "till";
                case FarmJobKind.Water: return "water";
                case FarmJobKind.Harvest: return "harvest";
                default: return "gather";
            }
        }

        static string FarmAction(FarmJobKind kind)
        {
            switch (kind)
            {
                case FarmJobKind.Pick: return "farm:wild";
                case FarmJobKind.Till: return "farm:till";
                case FarmJobKind.Water: return "farm:water";
                case FarmJobKind.Harvest: return "farm:harvest";
                default: return "farm:none";
            }
        }

        /// <summary>ตอนเพิ่งมาถึงแผนที่นี้หรือเซฟย้ายที่ กล้องต้องอยู่ที่ตัวละครทันที ไม่ใช่ค่อย ๆ ไหลตามมา</summary>
        Vector3 SnapCamera(Vector3 feet)
        {
            _snapCamera = false;
            Session.Iso.Snap(feet);
            return feet;
        }

        /// <summary>กลางคืนมืดจนมองไม่เห็นทาง ถ้าผู้เล่นถือตะเกียงอยู่</summary>
        /// <summary>กลางคืนมืดจนมองไม่เห็นทาง และถ้าเชื้อเพลิงหมดคือมืดจริง หัวข้อ 9 ขั้น C</summary>
        void PlaceLantern(Vector3 feet)
        {
            CameraConfig config = Session.Iso.Config;
            float full = config.lanternAtNight && NeedsLamp ? config.lantern.radius : 0;
            SetLantern(new Vector3(feet.x, feet.y + LanternHeight, feet.z), LanternRadius(full));
        }

        /// <summary>สีของภาพตามเวลาใน วัน และความมืดจริงเมื่อไม่มีแสง หัวข้อ 9 ขั้น D</summary>
        /// <summary>ความระแวงจากที่มืดทำให้ภาพสั่นเทานี้ หัวข้อ 9 ขั้น D (การรับรู้เท่านั้น)</summary>
        Vector3 DreadShake()
        {
            HollowChoir.Survival.Darkness.PlayerDarkness dread = Session.LocalDarkness;
            if (dread == null || dread.Shake <= 0) return Vector3.zero;

            float amount = dread.Shake * 0.04f;
            return new Vector3(Mathf.Sin(Time.time * 8) * amount, Mathf.Sin(Time.time * 11) * amount, 0);
        }


        void SetDaylight()
        {
            float day = Session.Clock.Daylight;
            Color light = day < 0.5f ? Color.Lerp(Night, Dusk, day * 2) : Color.Lerp(Dusk, new Color(1, 1, 1), day * 2 - 1);
            float scale = Mathf.Clamp01(AmbientToDraw / Mathf.Max(0.0001f, PlaceLight));
            HollowChoir.Survival.Darkness.PlayerDarkness dread = Session.LocalDarkness;
            if (dread != null && dread.Shake > 0)
                light = Color.Lerp(light, new Color(light.r * 0.8f, light.g * 0.7f, light.b * 1.1f), dread.Shake * 0.5f);

            light = light * scale;
            Shader.SetGlobalVector(LightProperty, new Vector4(light.r, light.g, light.b, 1));
            Session.Camera.backgroundColor = new Color(0.1f * light.r, 0.2f * light.g, 0.18f * light.b);
        }

        void FindTarget()
        {
            SetTarget(null);
            Camera camera = Session.Camera;
            if (camera.pixelRect.Contains(Input.mousePosition))
            {
                Vector3 point = camera.ScreenPointToRay(Input.mousePosition).origin;
                Vector2Int pointed = SurfaceView.TileAt(point.x, point.y);
                if (_map.At(pointed.x, pointed.y).Kind != SurfaceKind.Outside) SetTarget(pointed);
            }

            _outline.gameObject.SetActive(Target.HasValue);
            if (!(Target is Vector2Int tile)) return;

            _outline.sharedMesh = TargetInReach ? _outlineNear : _outlineFar;
            _outline.transform.position = OnGround(tile, SurfaceView.MarkDepth);
        }

        static Vector3 OnGround(Vector2Int tile, float depth)
        {
            Vector3 middle = SurfaceView.ToScene(tile.x + 0.5f, tile.y + 0.5f);
            return new Vector3(middle.x, middle.y, depth);
        }

        /// <summary>กดเมาส์ซ้ายค้าง งานของช่องนั้นทำต่อกันเอง เช่น พรวนเสร็จแล้วรดน้ำ</summary>
        void Work()
        {
            Vector2Int tile = Target.GetValueOrDefault();
            if (Session.MouseOnUi)
            {
                _working = null;
                _progress.gameObject.SetActive(false);
                return;
            }

            FarmJob job = Input.GetMouseButton(0) && TargetInReach ? _farm.JobAt(tile.x, tile.y) : default;
            // ต้องถือ Tools ที่งานนั้นต้องการ ไม่ใช่แค่มีในกระเป๋า หัวข้อ 10 ขั้น E
            bool hasTool = job.Tool == null || string.Equals(Session.Held, job.Tool, StringComparison.Ordinal);
            _progress.gameObject.SetActive(job.Kind != FarmJobKind.None && hasTool);
            if (job.Kind == FarmJobKind.None)
            {
                _working = null;
                return;
            }

            if (_working != (tile, job.Kind))
            {
                _working = (tile, job.Kind);
                _workSeconds = 0;
                PlayerLog.Received("farm input", new { tile.x, tile.y, job = job.Kind, job.Tool, hasTool }, PlayerChunk);
            }

            if (!hasTool)
            {
                Session.Message = Session.Items.Count(job.Tool) > 0 ? "Hold the " + job.Tool + " (1-9) to " + WorkVerb(job.Kind)
                    : "You need a " + job.Tool + " here, make one near a workbench";
                return;
            }

            Session.TrackTime(FarmAction(job.Kind), Time.deltaTime, PlayerChunk);
            _workSeconds += Time.deltaTime;
            float done = Mathf.Min(1, _workSeconds / job.Seconds);
            _progress.position = OnGround(tile, SurfaceView.MarkDepth + 1);
            _progress.localScale = new Vector3(done, done, 1);
            if (done < 1) return;

            // ต้องอ่านก่อนเก็บเกี่ยว เพราะเก็บแล้วช่องจะว่าง
            string crop = job.Kind == FarmJobKind.Harvest ? _farm.CropAt(tile.x, tile.y)?.id : null;
            Session.Message = _farm.Do(tile.x, tile.y, Session.Items, Session.Held ?? "", Session.Drops);
            _view.Refresh(tile.x, tile.y);

            HollowChoir.Progression.Skills.XpResult xp = Session.Award(FarmAction(job.Kind), PlayerChunk);
            if (crop != null && xp.Known && Session.RollsExtra(xp.Path))
            {
                // ของที่ล้นกระเป๋าตกอยู่บนช่องที่เก็บเกี่ยว ไม่ได้หายไป (หัวข้อ 10 ขั้น F)
                int left = Session.Items.Add(crop, 1);
                if (left > 0 && Session.Drops != null) Session.Drops.Drop(true, tile.x, tile.y, crop, left, PlayerChunk);
                Session.Message += ", and one extra " + crop;
            }
            _working = null;
        }

        /// <summary>คลิกขวาปลูกเมล็ดที่อยู่ในมือ กดค้างแล้วลากปลูกหลายช่องได้</summary>
        /// <summary>
        /// ปุ่มขวาบนดิน หัวข้อ 10 ขั้น E ของที่ถือเป็นตัวตัดสินใจ: เมล็ด = ปลูก, บล็อก = วาง, เล็งสิ่งที่วางไว้ = ถอนคืน
        /// เดิมบนดินวางอะไรไม่ได้เลย เพราะคำสั่งวางมีแต่ใน EditedUnderground ใต้ดิน
        /// </summary>
        void RightButton()
        {
            if (Session.MouseOnUi) return;
            if (!Input.GetMouseButton(1))
            {
                _planted = null;
                _built = null;
                return;
            }
            if (!(Target is Vector2Int tile)) return;

            if (_farm.Placed != null && _farm.Placed.IdAt(tile.x, tile.y) != null) { TakeDown(tile); return; }
            if (_farm.CropFor(Session.Held) >= 0) { Plant(tile); return; }
            Place(tile);
        }

        /// <summary>ถอนสิ่งที่ผู้เล่นวางไว้คืนเข้ากระเป๋า</summary>
        void TakeDown(Vector2Int tile)
        {
            if (_built == (tile.x, tile.y)) return;
            _built = (tile.x, tile.y);

            string taken = _farm.Placed.IdAt(tile.x, tile.y), problem;
            bool ok = _farm.Placed.TryRemove(tile.x, tile.y, Session.Items, out problem, Session.Drops);
            PlayerLog.Received("surface build", new { tile, taken, problem }, PlayerChunk);
            Session.Message = ok ? "Took the " + taken + " back into your bag" : "Cannot take the " + taken + ": " + problem;
            if (ok) _view.RefreshBuilds();
        }

        /// <summary>วางของที่ถือเป็นกำแพง ทางเดิน หรือโต๊ะงานบนดิน</summary>
        void Place(Vector2Int tile)
        {
            if (_built == (tile.x, tile.y)) return;
            _built = (tile.x, tile.y);

            string held = Session.Held;
            if (held == null)
            {
                Session.Message = "Nothing in your hand. Hold a seed to plant or a block to place (1-9 or Tab).";
                return;
            }
            if (!TargetInReach)
            {
                Session.Message = "Too far away";
                return;
            }

            string problem;
            if (_farm.Placed == null) problem = "There is no block list, so nothing can be placed on the ground";
            else
            {
                bool occupied = TileMovement.Overlaps(Player.X, Player.Y, PlayerBody.HalfSize, (bx, by) => bx == tile.x && by == tile.y);
                bool built = _farm.Placed.TryPlace(tile.x, tile.y, _map.At(tile.x, tile.y), occupied, MustStayOpen, Session.Items, out problem);
                if (!built && problem == null) problem = "nothing happened";
            }
            PlayerLog.Received("surface build", new { tile, held, problem }, PlayerChunk);
            Session.Message = problem ?? "Placed " + held + " at " + tile.x + "," + tile.y;
            if (problem == null) _view.RefreshBuilds();
        }

        /// <summary>ช่องที่ห้ามวางของทับ ไม่งั้นอาจเข้าบ้านหรือลงอุโมงค์ไม่ได้</summary>
        bool MustStayOpen(int x, int y)
        {
            return AtDoor(_map.WayDown, x, y) || AtDoor(_map.Home, x, y);
        }

        static bool AtDoor(SurfaceBuilding building, int x, int y)
        {
            return building != null && building.DoorX == x && building.DoorY == y;
        }

        void Plant(Vector2Int tile)
        {
            if (_planted == tile) return;

            _planted = tile;
            int chosen = _farm.CropFor(Session.Held);
            string crop = chosen < 0 ? Session.HeldLabel : _farm.Config.crops[chosen].id;
            PlayerLog.Received("plant input", new { tile.x, tile.y, crop, held = Session.Held, chosen, inReach = TargetInReach }, PlayerChunk);
            if (!TargetInReach)
            {
                Session.Message = "Too far away";
                return;
            }

            if (chosen < 0)
            {
                Session.Message = "Hold a seed to plant it (1-9 or Tab)";
                return;
            }

            if (_farm.TryPlant(tile.x, tile.y, chosen, Session.Items, out string problem))
            {
                _view.Refresh(tile.x, tile.y);
                Session.Award("farm:plant", PlayerChunk);
                Session.Message = "Planted " + crop;
            }
            else
            {
                Session.Message = "Cannot plant " + crop + ": " + problem;
            }
        }

        /// <summary>บนดินยังสร้างอะไรไม่ได้</summary>
        public override bool IsNear(string block)
        {
            return false;
        }

        /// <summary>เดินไม่ได้ตามตาราง tile รวมถึงน้ำ กำแพงบ้าน และสิ่งที่ผู้เล่นวางไว้</summary>
        public override bool IsBlocked(int x, int y)
        {
            return !_map.At(x, y).Walkable || (_farm.Placed != null && _farm.Placed.IsSolid(x, y));
        }

        int DistanceTo(SurfaceBuilding building)
        {
            return Mathf.FloorToInt(TileMovement.DistanceToArea(Player.X, Player.Y, building.X, building.Y, building.Size, building.Size));
        }

        string Describe(int x, int y)
        {
            string text = "(" + x + ", " + y + ")  ";
            if (_farm.Placed != null && _farm.Placed.IdAt(x, y) != null) return text + "your " + _farm.Placed.IdAt(x, y);
            foreach (SurfaceBuilding building in _map.Buildings)
                if (building.Covers(x, y, 0)) return text + (building.Kind == BuildingKind.WayDown ? "way down" : building.Kind == BuildingKind.Home ? "your home" : "villager's house");

            Soil soil = _farm.SoilAt(x, y);
            if (!soil.Tilled) return text + (_farm.Picked.ContainsKey((x, y)) ? "gathered, it grows back" : _map.At(x, y).Tile.Id);

            FarmingConfig.Crop crop = _farm.CropAt(x, y);
            return text + (crop == null ? "tilled soil" : _farm.IsRipe(x, y) ? "ripe " + crop.id : crop.id + ", day " + soil.Growth + " of " + crop.days)
                + (soil.Watered ? ", watered" : ", dry");
        }
    }
}
