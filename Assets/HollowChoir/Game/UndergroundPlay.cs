using System.Collections.Generic;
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
        /// <summary>หากว้างจากตัวผู้เล่นกี่ช่องจึงหยุดหาฝั่ง หัวข้อ 9 ขั้น D</summary>
        const int ShoreSearch = 8;
        /// <summary>ครึ่งช่องบนจอเท่ากับ 16 พิกเซลของภาพ</summary>
        const float SpriteScale = 0.70710678f;

        static readonly ModuleLog Log = GameLog.For("Underground");
        static readonly ModuleLog PlayerLog = GameLog.For("Player");

        readonly EditedUnderground _ground;
        readonly UndergroundView _view;
        readonly MeshFilter _outline;
        /// <summary>ก้อนของที่ตกอยู่บนพื้น โผล่เมื่อรายการของเปลี่ยน หัวข้อ 10 ขั้น F</summary>
        readonly MeshFilter _drops;
        int _drawnDrops = -1;
        readonly Mesh _outlineNear;
        readonly Mesh _outlineFar;
        readonly Transform _progress;

        bool _positionChecked;
        bool _snapCamera;
        Vector2Int? _digging;
        float _digSeconds;

        public override string Name => "Underground";

        public override string Help => PlayText.UndergroundHelp;

        /// <summary>สิ่งที่ถืออยู่กำหนดว่าคลิกซ้ายและคลิกขวาทำอะไร หัวข้อ 10 ขั้น E</summary>
        public override string Choices
        {
            get
            {
                CraftingConfig.Tool tool = Session.Crafting.ToolInHand(Session.Items);
                if (tool != null) return "Hand: " + tool.id + "  tier " + tool.tier + "  speed " + tool.speed + "x";

                string held = Session.Held;
                string blocks = string.Join(" or ", _ground.Config.blocks
                    .Where(block => block.buildable && block.item == held)
                    .Select(block => block.id + " (" + block.cost + " " + block.item + ")"));
                if (blocks != "") return "Hand: " + Session.HeldLabel + "\nPlace: " + blocks;

                // มือเปล่าขุดอะไรไม่ได้ จึงต้องบอกว่าถืออะไรอยู่ถึงจะขุดได้ หัวข้อ 10 (playtest รอบสอง)
                if (!Session.Crafting.HasAnyTool(Session.Items)) return "Hand: " + Session.HeldLabel + "\nNo pickaxe in the bag, craft one (C) near a workbench";
                CraftingConfig.Tool best = Session.Crafting.BestTool(Session.Items);
                return "Hand: " + Session.HeldLabel + (held == best.id ? "" : "\nHold " + best.id + " (1-9), hands dig nothing");
            }
        }

        public override string Details => "Way up: " + Mathf.FloorToInt(TileMovement.DistanceToTile(Player.X, Player.Y, 0, 0)) + " tiles away, at (0, 0)"
            + "\nPlayer " + Describe(Mathf.FloorToInt(Player.X), Mathf.FloorToInt(Player.Y)) + "  chunk " + PlayerChunk
            + "\nMouse  " + (Target is Vector2Int target ? Describe(target.x, target.y) + (TargetInReach ? "" : "  (too far)") : "-")
            + "\nChunks loaded " + _view.LoadedCount
            + "\nLight " + LightOnPlayer.ToString("0.00") + " (place " + PlaceLightAtDepth.ToString("0.00") + ")  depth " + Depth.ToString("0.00")
            + "\nGround " + (Session.Drops == null ? "-" : Session.Drops.Near(false, Mathf.FloorToInt(Player.X), Mathf.FloorToInt(Player.Y)).Sum(stack => stack.count) + " pieces near hand")
            + "\nLamp " + (Session.LocalLamp == null ? "-" : ((int)Mathf.Round(Session.LocalLamp.Fraction * 100)) + "%")
            + "  dread " + (Session.LocalDarkness == null ? "-" : ((int)Mathf.Round(Session.LocalDarkness.Dread)).ToString())
            + "  air " + (Session.LocalBreath == null ? "-" : ((int)Mathf.Round(Session.LocalBreath.Air)) + "s");

        public override UseKind UseHere => TileMovement.DistanceToTile(Player.X, Player.Y, 0, 0) <= 1 ? UseKind.GoUp : UseKind.None;

        public override ChunkCoord PlayerChunk => ChunkCoord.Containing(Mathf.FloorToInt(Player.X), Mathf.FloorToInt(Player.Y), _ground.World.Config.chunkSize);

        /// <summary>ใต้ดินมีแต่แสงจาก camera.json เท่านั้น หัวข้อ 9</summary>
        public override float PlaceLight
        {
            get
            {
                CameraConfig.Light dark = Session.Iso.Config.underground;
                return (dark.red + dark.green + dark.blue) / 3f;
            }
        }

        /// <summary>ยิ่งไกลจุดกลางยิ่งลึก ตามเขตใน underground.json หัวข้อ 8</summary>
        public override float Depth
        {
            get
            {
                float radius = _ground.World.Config.worldRadius;
                return radius <= 0 ? 0 : Mathf.Clamp01(TileMovement.DistanceToTile(Player.X, Player.Y, 0, 0) / radius);
            }
        }

        public override bool InWater
        {
            get
            {
                return _view.TryGetTile(Mathf.FloorToInt(Player.X), Mathf.FloorToInt(Player.Y), out GroundTile tile) && tile.Macro.Terrain == TerrainKind.Water;
            }
        }

        /// <summary>ล้มในน้ำ: น้ำพัดกลับขึ้นช่องแห้งที่ใกล้ที่สุด หัวข้อ 9 ขั้น D</summary>
        public override bool RescueFromWater()
        {
            int px = Mathf.FloorToInt(Player.X), py = Mathf.FloorToInt(Player.Y);
            for (int ring = 1; ring <= ShoreSearch; ring++)
            {
                for (int dy = -ring; dy <= ring; dy++)
                {
                    for (int dx = -ring; dx <= ring; dx++)
                    {
                        if (Mathf.Abs(dx) != ring && Mathf.Abs(dy) != ring) continue; // ดูเฉพาะขอบวง
                        int x = px + dx, y = py + dy;
                        if (!_view.TryGetTile(x, y, out GroundTile tile) || !tile.Walkable) continue;
                        Log.Info("The water pushed the player ashore", new { from = Describe(px, py), to = Describe(x, y), ring }, PlayerChunk);
                        Player.X = x + 0.5f;
                        Player.Y = y + 0.5f;
                        _snapCamera = true;
                        return true;
                    }
                }
            }

            Log.Warn("No dry tile found within the search", new { at = Describe(px, py), ShoreSearch }, null, PlayerChunk);
            return false;
        }

        Quaternion SpriteRotation => Quaternion.Euler(0, Session.Iso.Config.yaw, 0);

        /// <summary>ภาพยืนตั้งฉากกับพื้น กล้องที่ก้มลงมองจึงเห็นเตี้ยกว่าจริง ต้องยืดกลับตามมุมก้ม</summary>
        Vector3 SpriteSize => new Vector3(SpriteScale, SpriteScale * Session.Iso.UprightStretch, 1);

        public UndergroundPlay(PlaySession session, EditedUnderground ground, int loadRadius, Material blocks, Material sprites, Transform parent)
            : base(session, "Underground", parent)
        {
            _ground = ground;
            // ภาพยืนใต้ดินต้องรู้แกนขวาของจอและมุมก้ม จึงส่งกรอบจากกล้องจริงลงไปให้ layer ของ chunk
            _view = new UndergroundView(ground, loadRadius, blocks, sprites, Standing.From(Session.Iso.Config.yaw, SpriteScale, Session.Iso.UprightStretch), Root);
            _outlineNear = PlaceholderMeshes.TargetOutline(true).ToMesh("Target in reach");
            _outlineFar = PlaceholderMeshes.TargetOutline(false).ToMesh("Target too far");
            _outline = UndergroundView.CreateObject("Target outline", _outlineNear, blocks, Root);
            _progress = UndergroundView.CreateObject("Dig progress", PlaceholderMeshes.DigProgress().ToMesh("Dig progress"), blocks, Root).transform;
            _drops = UndergroundView.CreateObject("Ground drops", new MeshData().ToMesh("Ground drops"), blocks, Root);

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
            Session.Camera.backgroundColor = new Color32(6, 6, 10, 255);
            PlaceLightAndLantern(new Vector3(Player.X, 0, Player.Y));
        }

        protected override bool OnSurfaceMap => false;

        public override void Update()
        {
            if (!_positionChecked) CheckPosition();
            _view.Update(PlayerChunk);
            RefreshDrops();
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

            Vector3 target = feet + Vector3.up * PlayerCenterHeight + DreadShake();
            Quaternion rotation = Session.Iso.Rotation;
            Session.Camera.orthographicSize = Session.CameraSize;
            Session.Camera.transform.SetPositionAndRotation(CameraCenter(target) - rotation * Vector3.forward * CameraDistance, rotation);
            Shader.SetGlobalVector(PlayerProperty, new Vector4(target.x, target.y, target.z, SeeThroughRadius));
            PlaceLightAndLantern(feet);
        }

        /// <summary>กล้องตามผู้เล่นแบบหน่วง แต่ตอนเพิ่งลงมาหรือเซฟย้ายที่ต้องอยู่ที่ตัวละครทันที</summary>
        /// <summary>หัวข้อ 9 ขั้น C+D: ใต้ดินมืดลงตามความลึก และดับจริงเมื่อเชื้อเพลิงหมด</summary>
        void PlaceLightAndLantern(Vector3 feet)
        {
            CameraConfig.Light dark = Session.Iso.Config.underground;
            float scale = PlaceLight <= 0 ? 0 : AmbientToDraw / PlaceLight;
            Color tint = new Color(dark.red * scale, dark.green * scale, dark.blue * scale);
            HollowChoir.Survival.Darkness.PlayerDarkness dread = Session.LocalDarkness;
            if (dread != null && dread.Shake > 0)
                tint = Color.Lerp(tint, new Color(tint.b * 0.8f, tint.r * 0.7f, tint.b * 1.1f), dread.Shake * 0.5f);

            Shader.SetGlobalVector(LightProperty, new Vector4(tint.r, tint.g, tint.b, 1));
            SetLantern(new Vector3(feet.x, LanternHeight, feet.z), LanternRadius(Session.Iso.Config.lantern.radius));
        }

        /// <summary>ความระแวงทำให้ภาพสั่น (หัวข้อ 9 ขั้น D: มีผลต่อการรับรู้เท่านั้น)</summary>
        Vector3 DreadShake()
        {
            HollowChoir.Survival.Darkness.PlayerDarkness dread = Session.LocalDarkness;
            if (dread == null || dread.Shake <= 0) return Vector3.zero;

            float amount = dread.Shake * 0.06f;
            return new Vector3(Mathf.Sin(Time.time * 9) * amount, Mathf.Sin(Time.time * 13) * amount * 0.7f, 0);
        }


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
            if (Session.MouseOnUi)
            {
                _digging = null;
                _progress.gameObject.SetActive(false);
                return;
            }

            DiggingConfig.Dig rule = null;
            GroundTile ground = default;
            Vector2Int tile = Target.GetValueOrDefault();
            if (Input.GetMouseButton(0) && TargetInReach && _view.TryGetTile(tile.x, tile.y, out ground))
            {
                rule = _ground.RuleFor(tile.x, tile.y, ground);
                // หัวข้อ 13.1: ผนังไม่ใช่สิ่งที่ทุบได้ บอกตรง ๆ ว่าทำไม ไม่ใช่เงียบ ๆ แล้วผู้เล่นนึกว่าเกมค้าง
                if (rule != null && _ground.BreakProblem(ground) != null)
                {
                    rule = null;
                    Session.Message = _ground.BreakProblem(ground);
                }
            }
            if (rule != null && ground.Macro.Terrain == TerrainKind.Water && Player.IsStandingOn(tile))
            {
                rule = null; // ถ้าขุดทางใต้เท้าออก จะยืนอยู่ในน้ำแล้วเดินไปทางไหนไม่ได้
                Session.Message = "Step off it first";
            }

            // มือเปล่าขุดอะไรไม่ได้เลย ต้องถือเครื่องมือในมือ หัวข้อ 10 (playtest รอบสอง)
            CraftingConfig.Tool tool = Session.Crafting.ToolOrHands(Session.Items);
            string cannotDig = rule == null ? null : Session.Crafting.DigProblem(rule, Session.Items);
            bool strongEnough = rule != null && cannotDig == null;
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
                Session.Message = cannotDig;
                return;
            }
            // ถือของที่ไม่ใช่เครื่องมืออยู่ แต่ในกระเป๋ามีสิ่ว = ขุดไม่ได้ บอกให้กด 1-9
            if (Input.GetMouseButtonDown(0))
            {
                string slow = Session.Crafting.SlowHandsHint(Session.Items);
                if (slow != null) Session.Message = slow;
            }

            Session.TrackTime("dig:" + rule.id, Time.deltaTime, PlayerChunk);
            _digSeconds += Time.deltaTime * tool.speed * (Session.Mine?.DigSpeed() ?? 1);
            float done = Mathf.Min(1, _digSeconds / rule.seconds);
            _progress.position = new Vector3(tile.x + 0.5f, PlaceholderLook.DrawnHeightOf(ground), tile.y + 0.5f);
            _progress.localScale = new Vector3(done, 1, done);
            if (done < 1) return;

            // หัวข้อ 10 ขั้น F: ของที่สุ่มได้และใส่กระเป๋าไม่ลงจะตกบนช่องที่ขุด จึงไม่ต้องห้ามขุดเพราะกระเป๋าเต็มอีก
            List<(int x, int y)> changed = _ground.Dig(tile.x, tile.y, ground, tool.tier, Session.Items, Session.Drops);
            HollowChoir.Progression.Skills.XpResult xp = Session.Award("dig:" + rule.id, PlayerChunk);
            int bonus = xp.Known && Session.RollsExtra(xp.Path) ? ExtraItem(rule.item, tile.x, tile.y) : 0;
            Session.Message = DescribeGrant(_ground.LastGrant, bonus, rule.item);

            _view.Refresh(CollapseIfNeeded(tile, changed));
            _digging = null;
        }

        /// <summary>
        /// โพรงถล่ม หัวข้อ 4 และ 9 ขั้น D: การขุดช่องที่รอบข้างโล่งหมดคือความเสี่ยง
        /// ครั้งแรกได้แค่เสียงร้าว ถ้าขุดต่อใกล้ ๆ เดิม หินจะพังทลายลงมาปิดทางและทำร้ายผู้เล่น
        /// </summary>
        List<(int x, int y)> CollapseIfNeeded(Vector2Int dug, List<(int x, int y)> changed)
        {
            HollowChoir.Survival.SurvivalState survival = Session.Survival;
            if (survival == null) return changed;

            HollowChoir.Survival.CaveIn.Outcome outcome = survival.CaveIn.Check(dug.x, dug.y, Depth, IsOpenTile, (Mathf.FloorToInt(Player.X), Mathf.FloorToInt(Player.Y)));
            if (outcome.Kind == HollowChoir.Survival.CaveIn.CaveInKind.Warning)
            {
                Session.Message = "You hear cracking above the new hole. Digging here again is a bad idea";
                return changed;
            }

            if (!outcome.IsCollapse) return changed;

            List<(int x, int y)> rubble = _ground.Collapse(outcome.Rubble, survival.Config.caveIn.block, Session.Items);
            float distance = TileMovement.DistanceToTile(Player.X, Player.Y, outcome.At.x, outcome.At.y);
            if (distance > survival.Config.caveIn.hitDistance)
            {
                Session.Message = "The ceiling came down further away";
                return Merge(changed, rubble);
            }

            HollowChoir.Survival.Vitals.Harm harm = Session.Local.Hurt(survival.Config.caveIn.damage, "cave-in", PlayerChunk);
            Session.Message = harm.Downed ? "The ceiling came down and you blacked out" : "Buried: -" + survival.Config.caveIn.damage + " health";
            return Merge(changed, rubble);
        }

        /// <summary>ช่องที่หินถล่มทับต้องถูกวาดใหม่เป็นลำดับสุดท้าย</summary>
        static List<(int x, int y)> Merge(List<(int x, int y)> changed, List<(int x, int y)> rubble)
        {
            return changed.Where(entry => !rubble.Contains(entry)).Concat(rubble).ToList();
        }

        /// <summary>ช่องนี้ว่างเดินได้อยู่แล้วหรือยัง ใช้ดูว่าโพรงมีอะไรค้ำ</summary>
        bool IsOpenTile(int x, int y)
        {
            return _view.TryGetTile(x, y, out GroundTile tile) && tile.Walkable;
        }


        /// <summary>ความสามารถที่เลือกทำให้ได้ของเพิ่มหนึ่งชิ้น กระเป๋าเต็มก็ให้ได้ แต่จะตกอยู่ตรงนั้น</summary>
        int ExtraItem(string item, int x, int y)
        {
            int left = Session.Items.Add(item, 1);
            if (left > 0 && Session.Drops != null) Session.Drops.Drop(false, x, y, item, left, PlayerChunk);
            return 1;
        }

        /// <summary>ข้อความว่าได้อะไรบ้างจากการขุดครั้งนี้ หัวข้อ 10 ขั้น F</summary>
        static string DescribeGrant(List<KeyValuePair<string, int>> grant, int bonus, string fallbackItem)
        {
            var parts = new List<KeyValuePair<string, int>>(grant ?? new List<KeyValuePair<string, int>>());
            if (bonus > 0) parts.Add(new KeyValuePair<string, int>(fallbackItem, bonus));
            if (parts.Count == 0) return "+" + fallbackItem;
            return string.Join("  ", parts.GroupBy(pair => pair.Key)
                .Select(group => "+" + group.Sum(pair => pair.Value) + " " + group.Key));
        }

        /// <summary>รายการของตกพื้นเปลี่ยนจึงต้องวาดใหม่ หัวข้อ 10 ขั้น F</summary>
        void RefreshDrops()
        {
            GroundDrops drops = Session.Drops;
            if (_drops == null || drops == null || drops.Version == _drawnDrops) return;
            _drawnDrops = drops.Version;

            var mesh = new MeshData();
            foreach (GroundDrops.Stack stack in drops.Stacks)
                if (!stack.onSurface) GroundDropArt.Under(mesh, stack.x, stack.y, GroundDropArt.TintOf(Session.Items.Rules, stack.item), stack.count);

            Object.Destroy(_drops.sharedMesh); // Unity ไม่ลบ mesh ให้เอง
            _drops.sharedMesh = mesh.ToMesh(_drops.name);
        }

        public override bool IsNear(string block)
        {
            float reach = Session.Reach;
            for (int y = Mathf.FloorToInt(Player.Y - reach); y <= Mathf.FloorToInt(Player.Y + reach); y++)
                for (int x = Mathf.FloorToInt(Player.X - reach); x <= Mathf.FloorToInt(Player.X + reach); x++)
                    if (_view.TryGetTile(x, y, out GroundTile tile) && tile.Block?.id == block && TileMovement.DistanceToTile(Player.X, Player.Y, x, y) <= reach) return true;
            return false;
        }

        /// <summary>คลิกขวาวางของที่ถืออยู่ในมือ หัวข้อ 10 ขั้น E</summary>
        void Build()
        {
            if (Session.MouseOnUi) return;
            if (!Input.GetMouseButtonDown(1) || !(Target is Vector2Int tile) || !_view.TryGetTile(tile.x, tile.y, out GroundTile ground)) return;

            int choice = _ground.BlockFor(Session.Held, ground);
            string block = choice < 0 ? Session.HeldLabel : _ground.Config.blocks[choice].id;
            PlayerLog.Received("build input", new { tile.x, tile.y, block, held = Session.Held, choice, inReach = TargetInReach }, PlayerChunk);
            if (!TargetInReach)
            {
                Session.Message = "Too far away";
                return;
            }

            if (choice < 0)
            {
                Session.Message = "Cannot place " + block + " here, pick stone or a workbench (1-9)";
                return;
            }

            if (_ground.TryBuild(tile.x, tile.y, ground, choice, Player.IsStandingOn(tile), Session.Items, out string problem))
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

        /// <summary>chunk ที่ยังโหลดไม่เสร็จถือว่าเดินเข้าไม่ได้ ช่องน้ำว่ายเข้าได้แต่จะหมดลม หัวข้อ 9 ขั้น D</summary>
        public override bool IsBlocked(int x, int y)
        {
            return !_view.TryGetTile(x, y, out GroundTile tile) || !(tile.Walkable || CanSwim(tile));
        }

        /// <summary>ว่ายได้เฉพาะเมื่อระบบลมเปิดอยู่ใน survival.json</summary>
        bool CanSwim(GroundTile tile)
        {
            return tile.Macro.Terrain == TerrainKind.Water && Session.Survival != null && Session.Survival.Config.breath.maxSeconds > 0;
        }

        float HeightAt(int x, int y)
        {
            return _view.TryGetTile(x, y, out GroundTile tile) ? PlaceholderLook.DrawnHeightOf(tile) : 0;
        }
    }
}
