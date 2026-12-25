using System.Linq;
using HollowChoir.Logging;
using HollowChoir.World;
using UnityEngine;

namespace HollowChoir.Game
{
    /// <summary>เล่นใต้ดิน: ขุด สร้าง และบันไดกลับขึ้นหมู่บ้าน</summary>
    sealed class UndergroundPlay : PlayMap
    {
        /// <summary>กลางช่อง (0, 0) ทางไปบอสทุกเส้นเริ่มที่นี่ และห้ามสร้างกำแพงทับ จึงยืนได้เสมอ บันไดอยู่ที่นี่ด้วย</summary>
        public const float StartPosition = 0.5f;

        const float CameraDistance = 50f;
        const float PlayerCenterHeight = 0.5f;
        /// <summary>ตะเกียงอยู่สูงจากพื้นเท่าไร</summary>
        const float LanternHeight = 0.8f;
        const float SeeThroughRadius = 1.5f;
        /// <summary>บันไดอยู่ริมด้านหลังของช่อง ตัวละครที่ยืนกลางช่องจึงบังบันได ไม่ใช่กลับกัน</summary>
        const float LadderPosition = 0.95f;
        /// <summary>ครึ่งช่องบนจอเท่ากับ 16 พิกเซลของภาพ</summary>
        const float SpriteScale = 0.70710678f;

        static readonly ModuleLog Log = GameLog.For("Underground");
        static readonly ModuleLog PlayerLog = GameLog.For("Player");

        readonly EditedUnderground _ground;
        readonly UndergroundView _view;
        readonly MeshFilter _outline;
        readonly Mesh _outlineNear;
        readonly Mesh _outlineFar;
        readonly Transform _progress;

        bool _positionChecked;
        bool _snapCamera;
        Vector2Int? _digging;
        float _digSeconds;
        int _block;

        public override string Name => "Underground";

        public override string Help => "WASD: walk     Hold left click: dig     Right click: build";

        public override string Choices => "Tool: " + Session.Crafting.BestTool(Session.Items).id
            + "\nBuild: " + string.Join("  ", _ground.Config.blocks.Select((block, i) => (i == _block ? "> " : "   ") + (i + 1) + " " + block.id + " (" + block.cost + " " + block.item + ")"));

        public override int ChoiceCount => _ground.Config.blocks.Length;

        public override string Details => "Way up: " + Mathf.FloorToInt(TileMovement.DistanceToTile(Player.X, Player.Y, 0, 0)) + " tiles away, at (0, 0)"
            + "\nPlayer " + Describe(Mathf.FloorToInt(Player.X), Mathf.FloorToInt(Player.Y)) + "  chunk " + PlayerChunk
            + "\nMouse  " + (Target is Vector2Int target ? Describe(target.x, target.y) + (TargetInReach ? "" : "  (too far)") : "-")
            + "\nChunks loaded " + _view.LoadedCount;

        public override UseKind UseHere => TileMovement.DistanceToTile(Player.X, Player.Y, 0, 0) <= 1 ? UseKind.GoUp : UseKind.None;

        public override ChunkCoord PlayerChunk => ChunkCoord.Containing(Mathf.FloorToInt(Player.X), Mathf.FloorToInt(Player.Y), _ground.World.Config.chunkSize);

        Quaternion SpriteRotation => Quaternion.Euler(0, Session.Iso.Config.yaw, 0);

        /// <summary>ภาพยืนตั้งฉากกับพื้น กล้องที่ก้มลงมองจึงเห็นเตี้ยกว่าจริง ต้องยืดกลับตามมุมก้ม</summary>
        Vector3 SpriteSize => new Vector3(SpriteScale, SpriteScale * Session.Iso.UprightStretch, 1);

        public UndergroundPlay(PlaySession session, EditedUnderground ground, int loadRadius, Material blocks, Material sprites, Transform parent)
            : base(session, "Underground", parent)
        {
            _ground = ground;
            _view = new UndergroundView(ground, loadRadius, blocks, Root);
            _outlineNear = PlaceholderMeshes.TargetOutline(true).ToMesh("Target in reach");
            _outlineFar = PlaceholderMeshes.TargetOutline(false).ToMesh("Target too far");
            _outline = UndergroundView.CreateObject("Target outline", _outlineNear, blocks, Root);
            _progress = UndergroundView.CreateObject("Dig progress", PlaceholderMeshes.DigProgress().ToMesh("Dig progress"), blocks, Root).transform;

            var ladder = new MeshData();
            ladder.Sprite(PixelArt.Ladder, Vector3.zero, false);
            Transform ladderView = UndergroundView.CreateObject("Way up", ladder.ToMesh("Way up"), sprites, Root).transform;
            ladderView.SetPositionAndRotation(new Vector3(LadderPosition, 0, LadderPosition), SpriteRotation);
            ladderView.localScale = SpriteSize;
        }

        public override void Enter()
        {
            _positionChecked = false;
            _snapCamera = true;
            _digging = null;
            CameraConfig.Light dark = Session.Iso.Config.underground;
            CameraConfig.Lantern lantern = Session.Iso.Config.lantern;
            Session.Camera.backgroundColor = new Color32(12, 11, 16, 255);
            // ใต้ดินมืด และสว่างเฉพาะรอบตะเกียงที่ผู้เล่นถือ
            Shader.SetGlobalVector(LightProperty, new Vector4(dark.red, dark.green, dark.blue, 1));
            SetLantern(new Vector3(Player.X, LanternHeight, Player.Y), lantern.radius);
        }

        public override void Update()
        {
            if (!_positionChecked) CheckPosition();
            _view.Update(PlayerChunk);
            PlaceCamera();
            FindTarget();
            Dig();
            Build();
        }

        /// <summary>ตำแหน่งในเซฟอาจกลายเป็นกำแพง ถ้าไฟล์แผนที่ถูกแก้หลังเซฟ</summary>
        void CheckPosition()
        {
            if (!_view.TryGetTile(Mathf.FloorToInt(Player.X), Mathf.FloorToInt(Player.Y), out GroundTile tile)) return;

            _positionChecked = true;
            if (tile.Walkable) return;
            Log.Warn("The saved position is inside a wall, moving to the start", new { x = Player.X, y = Player.Y }, null, PlayerChunk);
            Player.X = Player.Y = StartPosition;
        }

        void PlaceCamera()
        {
            var feet = new Vector3(Player.X, 0, Player.Y);
            Player.Place(feet, SpriteRotation, SpriteSize);

            Vector3 target = feet + Vector3.up * PlayerCenterHeight;
            Quaternion rotation = Session.Iso.Rotation;
            Session.Camera.orthographicSize = Session.CameraSize;
            Session.Camera.transform.SetPositionAndRotation(CameraCenter(target) - rotation * Vector3.forward * CameraDistance, rotation);
            Shader.SetGlobalVector(PlayerProperty, new Vector4(target.x, target.y, target.z, SeeThroughRadius));
            SetLantern(new Vector3(feet.x, LanternHeight, feet.z), Session.Iso.Config.lantern.radius);
        }

        /// <summary>กล้องตามผู้เล่นแบบหน่วง แต่ตอนเพิ่งลงมาหรือเซฟย้ายที่ต้องอยู่ที่ตัวละครทันที</summary>
        Vector3 CameraCenter(Vector3 target)
        {
            if (!_snapCamera) return Session.Iso.Follow(target, Time.deltaTime);

            _snapCamera = false;
            Session.Iso.Snap(target);
            return target;
        }

        void FindTarget()
        {
            SetTarget(null);
            Camera camera = Session.Camera;
            if (camera.pixelRect.Contains(Input.mousePosition))
            {
                Ray ray = camera.ScreenPointToRay(Input.mousePosition);
                Vector3 slope = ray.direction / -ray.direction.y;
                Vector3 start = ray.origin + slope * (ray.origin.y - PlaceholderLook.RockHeight);
                (int x, int y) = TilePicker.Pick(start.x, start.z, slope.x, slope.z, PlaceholderLook.RockHeight, HeightAt);
                if (_view.TryGetTile(x, y, out _)) SetTarget(new Vector2Int(x, y));
            }

            _outline.gameObject.SetActive(Target.HasValue);
            if (!(Target is Vector2Int tile)) return;

            _outline.sharedMesh = TargetInReach ? _outlineNear : _outlineFar;
            _outline.transform.position = new Vector3(tile.x, HeightAt(tile.x, tile.y), tile.y);
        }

        /// <summary>กดเมาส์ซ้ายค้าง เลื่อนไปช่องอื่นแล้วเริ่มนับใหม่</summary>
        void Dig()
        {
            DiggingConfig.Dig rule = null;
            GroundTile ground = default;
            Vector2Int tile = Target.GetValueOrDefault();
            if (Input.GetMouseButton(0) && TargetInReach && _view.TryGetTile(tile.x, tile.y, out ground))
                rule = _ground.RuleFor(tile.x, tile.y, ground);
            if (rule != null && ground.Macro.Terrain == TerrainKind.Water && Player.IsStandingOn(tile))
            {
                rule = null; // ถ้าขุดทางใต้เท้าออก จะยืนอยู่ในน้ำแล้วเดินไปทางไหนไม่ได้
                Session.Message = "Step off it first";
            }

            CraftingConfig.Tool tool = Session.Crafting.BestTool(Session.Items);
            bool strongEnough = rule != null && tool.tier >= rule.tier;
            _progress.gameObject.SetActive(strongEnough);
            if (rule == null)
            {
                _digging = null;
                return;
            }

            if (_digging != tile)
            {
                _digging = tile;
                _digSeconds = 0;
                PlayerLog.Received("dig input", new { tile.x, tile.y, rule.id, rule.tier, rule.seconds, tool = tool.id }, PlayerChunk);
            }

            if (!strongEnough)
            {
                Session.Message = "Digging " + rule.id + " needs a " + Session.Crafting.WeakestToolFor(rule.tier).id;
                return;
            }

            Session.TrackTime("dig:" + rule.id, Time.deltaTime, PlayerChunk);
            _digSeconds += Time.deltaTime * tool.speed * (Session.Mine?.DigSpeed() ?? 1);
            float done = Mathf.Min(1, _digSeconds / rule.seconds);
            _progress.position = new Vector3(tile.x + 0.5f, PlaceholderLook.HeightOf(ground), tile.y + 0.5f);
            _progress.localScale = new Vector3(done, 1, done);
            if (done < 1) return;

            _view.Refresh(_ground.Dig(tile.x, tile.y, ground, tool.tier, Session.Items));
            HollowChoir.Progression.Skills.XpResult xp = Session.Award("dig:" + rule.id, PlayerChunk);
            int extra = xp.Known && Session.RollsExtra(xp.Path) ? ExtraItem(rule.item) : 0;
            Session.Message = "+" + (rule.amount + extra) + " " + rule.item;
            _digging = null;
        }

        /// <summary>ความสามารถที่เลือกทำให้ได้ของเพิ่มหนึ่งชิ้น</summary>
        int ExtraItem(string item)
        {
            Session.Items.Add(item, 1);
            return 1;
        }

        public override void Choose(int choice)
        {
            _block = choice;
            PlayerLog.Received("choose block", new { _ground.Config.blocks[choice].id }, PlayerChunk);
        }

        public override bool IsNear(string block)
        {
            float reach = Session.Reach;
            for (int y = Mathf.FloorToInt(Player.Y - reach); y <= Mathf.FloorToInt(Player.Y + reach); y++)
                for (int x = Mathf.FloorToInt(Player.X - reach); x <= Mathf.FloorToInt(Player.X + reach); x++)
                    if (_view.TryGetTile(x, y, out GroundTile tile) && tile.Block?.id == block && TileMovement.DistanceToTile(Player.X, Player.Y, x, y) <= reach) return true;
            return false;
        }

        /// <summary>คลิกขวาวางสิ่งก่อสร้างที่เลือกไว้</summary>
        void Build()
        {
            if (!Input.GetMouseButtonDown(1) || !(Target is Vector2Int tile) || !_view.TryGetTile(tile.x, tile.y, out GroundTile ground)) return;

            string block = _ground.Config.blocks[_block].id;
            PlayerLog.Received("build input", new { tile.x, tile.y, block, inReach = TargetInReach }, PlayerChunk);
            if (!TargetInReach)
            {
                Session.Message = "Too far away";
                return;
            }

            if (_ground.TryBuild(tile.x, tile.y, ground, _block, Player.IsStandingOn(tile), Session.Items, out string problem))
            {
                _view.Refresh(new[] { (tile.x, tile.y) });
                Session.Award("build:" + block, PlayerChunk);
                Session.Message = "Built " + block;
            }
            else
            {
                Session.Message = "Cannot build " + block + ": " + problem;
            }
        }

        string Describe(int x, int y)
        {
            string text = "(" + x + ", " + y + ")";
            if (!_view.TryGetTile(x, y, out GroundTile ground)) return text + " loading";

            MacroTile macro = ground.Macro;
            if (macro.Terrain == TerrainKind.Bedrock) return text + " edge of the world";
            return text + "  " + (ground.Block != null ? ground.Block.id : ground.Tile.Id)
                + (macro.Ore == MacroTile.None ? "" : " + " + _ground.World.Config.ores[macro.Ore].id)
                + "  " + _ground.World.Config.zones[macro.Zone].id + " / " + _ground.World.Config.biomes[macro.Biome].id;
        }

        /// <summary>chunk ที่ยังโหลดไม่เสร็จถือว่าเดินเข้าไม่ได้</summary>
        public override bool IsBlocked(int x, int y)
        {
            return !_view.TryGetTile(x, y, out GroundTile tile) || !tile.Walkable;
        }

        float HeightAt(int x, int y)
        {
            return _view.TryGetTile(x, y, out GroundTile tile) ? PlaceholderLook.HeightOf(tile) : 0;
        }
    }
}
