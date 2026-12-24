using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HollowChoir.Logging;
using HollowChoir.World;
using UnityEngine;

namespace HollowChoir.Game
{
    /// <summary>
    /// เล่นแผนที่ใต้ดิน: เดิน ขุด สร้าง คราฟต์ และเซฟอัตโนมัติ
    /// ใส่บน GameObject หนึ่งตัวในฉากที่มี Main Camera
    /// </summary>
    public sealed class UndergroundGame : MonoBehaviour
    {
        /// <summary>มุมก้มของกล้องแบบ isometric แท้ แกนทั้งสามจะยาวเท่ากันบนจอ</summary>
        const float CameraPitch = 35.264f;
        const float CameraYaw = 45f;
        const float CameraDistance = 50f;
        const float PlayerHalfSize = 0.3f;
        const float PlayerCenterHeight = 0.5f;
        const float SeeThroughRadius = 1.5f;
        const float AutosaveSeconds = 60f;
        /// <summary>กลางช่อง (0, 0) ทางไปบอสทุกเส้นเริ่มที่นี่ และห้ามสร้างกำแพงทับ จึงยืนได้เสมอ</summary>
        const float StartPosition = 0.5f;

        static readonly ModuleLog Log = GameLog.For("Underground");
        static readonly ModuleLog PlayerLog = GameLog.For("Player");
        static readonly int PlayerProperty = Shader.PropertyToID("_HollowPlayer");

        [SerializeField] long worldSeed = 20261223;
        [SerializeField, Min(0.1f)] float walkSpeed = 5;
        [Tooltip("ครึ่งหนึ่งของความสูงจอ หน่วยเป็นช่อง")]
        [SerializeField, Range(3, 16)] float cameraSize = 7;
        [Tooltip("โหลดรอบตัวละครออกไปกี่ chunk")]
        [SerializeField, Range(1, 6)] int loadRadius = 2;
        [SerializeField] bool showInfo = true;

        readonly Inventory _items = new Inventory();
        EditedUnderground _ground;
        Crafting _crafting;
        UndergroundView _view;
        UndergroundSaves _saves;
        string _mapVersion;
        float _nextSave;

        Camera _camera;
        Transform _player;
        MeshFilter _outline;
        Mesh _outlineNear;
        Mesh _outlineFar;
        Transform _progress;

        float _x = StartPosition, _y = StartPosition;
        bool _positionChecked;
        Vector2Int _input;
        Vector2Int? _target;
        bool _targetInReach;
        Vector2Int? _digging;
        float _digSeconds;
        int _block;
        bool _craftingOpen;
        string _message = "";

        void Start()
        {
            GameLog.SetWorldSeed(worldSeed);
            Log.Received("start underground", new { worldSeed, walkSpeed, cameraSize, loadRadius });
            enabled = TryStart();
        }

        bool TryStart()
        {
            _camera = Camera.main;
            if (_camera == null)
            {
                Log.Error("The scene has no camera with the tag MainCamera", new { scene = gameObject.scene.path });
                return false;
            }

            try
            {
                Input.GetKey(KeyCode.W);
            }
            catch (InvalidOperationException ex)
            {
                Log.Error("Keyboard input is off, set Project Settings > Player > Active Input Handling to Input Manager (Old)", null, ex);
                return false;
            }

            var shader = Resources.Load<Shader>("HollowChoirPlaceholder");
            if (shader == null)
            {
                Log.Error("Cannot load the placeholder shader", new { path = "Resources/HollowChoirPlaceholder" });
                return false;
            }

            Stopwatch watch = Stopwatch.StartNew();
            if (!UndergroundLoader.TryCreateGround(worldSeed, out EditedUnderground ground, out _mapVersion)) return false;
            if (!UndergroundLoader.TryCreateCrafting(ground.Config, out _crafting)) return false;
            _saves = new UndergroundSaves(UndergroundSaves.DefaultDirectory);
            if (!TryRestore(ground)) return false;

            var material = new Material(shader);
            _view = new UndergroundView(ground, loadRadius, material, transform);
            _player = UndergroundView.CreateObject("Player", PlaceholderMeshes.Player().ToMesh("Player"), material, transform).transform;
            _outlineNear = PlaceholderMeshes.TargetOutline(true).ToMesh("Target in reach");
            _outlineFar = PlaceholderMeshes.TargetOutline(false).ToMesh("Target too far");
            _outline = UndergroundView.CreateObject("Target outline", _outlineNear, material, transform);
            _progress = UndergroundView.CreateObject("Dig progress", PlaceholderMeshes.DigProgress().ToMesh("Dig progress"), material, transform).transform;
            _camera.orthographic = true;
            _camera.nearClipPlane = 0.1f;
            _camera.farClipPlane = CameraDistance * 2;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color32(12, 11, 16, 255);
            _nextSave = Time.time + AutosaveSeconds;
            _ground = ground; // ตั้งเป็นอย่างสุดท้าย: OnDestroy เซฟเฉพาะโลกที่โหลดครบแล้ว
            Log.Info("Underground ready", new { worldSeed, milliseconds = watch.ElapsedMilliseconds });
            return true;
        }

        bool TryRestore(EditedUnderground ground)
        {
            if (!_saves.TryRead(worldSeed, out UndergroundSave save)) return false;
            if (save == null) return true;

            try
            {
                save.Restore(ground, _items);
            }
            catch (FormatException ex)
            {
                UndergroundSaves.LogUnusable(_saves.PathFor(worldSeed), new { save.version, save.worldSeed, chunks = save.chunks?.Length, items = save.items?.Length }, ex);
                return false;
            }

            if (save.mapVersion != _mapVersion)
            {
                Log.Warn("The map files changed after this save. Digging and building stay at the same tiles, but the map around them may differ",
                    new { saved = save.mapVersion, now = _mapVersion });
            }

            _x = save.playerX;
            _y = save.playerY;
            return true;
        }

        void OnDestroy()
        {
            if (_ground != null) Save();
        }

        void Save()
        {
            _nextSave = Time.time + AutosaveSeconds;
            _saves.TryWrite(UndergroundSave.Create(_ground, _mapVersion, _items, _x, _y));
        }

        void Update()
        {
            if (!_positionChecked) CheckPosition();
            Walk(ReadMoveInput());
            _view.Update(PlayerChunk());
            PlaceCamera();
            FindTarget();
            Dig();
            ReadNumberKeys();
            Build();
            if (Time.time >= _nextSave) Save();
        }

        /// <summary>ตำแหน่งในเซฟอาจกลายเป็นกำแพง ถ้าไฟล์แผนที่ถูกแก้หลังเซฟ</summary>
        void CheckPosition()
        {
            if (!_view.TryGetTile(Mathf.FloorToInt(_x), Mathf.FloorToInt(_y), out GroundTile tile)) return;

            _positionChecked = true;
            if (tile.Walkable) return;
            Log.Warn("The saved position is inside a wall, moving to the start", new { x = _x, y = _y }, null, PlayerChunk());
            _x = _y = StartPosition;
        }

        /// <summary>x = ขวาบนจอ, y = ขึ้นบนจอ</summary>
        Vector2Int ReadMoveInput()
        {
            int Axis(KeyCode plus, KeyCode plusArrow, KeyCode minus, KeyCode minusArrow) =>
                (Input.GetKey(plus) || Input.GetKey(plusArrow) ? 1 : 0) - (Input.GetKey(minus) || Input.GetKey(minusArrow) ? 1 : 0);

            var input = new Vector2Int(
                Axis(KeyCode.D, KeyCode.RightArrow, KeyCode.A, KeyCode.LeftArrow),
                Axis(KeyCode.W, KeyCode.UpArrow, KeyCode.S, KeyCode.DownArrow));
            if (input != _input)
            {
                _input = input;
                PlayerLog.Received("move input", new { right = input.x, up = input.y, x = _x, y = _y }, PlayerChunk());
            }

            return input;
        }

        void Walk(Vector2Int input)
        {
            if (input != Vector2Int.zero)
            {
                Vector3 direction = Quaternion.Euler(0, CameraYaw, 0) * new Vector3(input.x, 0, input.y).normalized;
                Vector3 move = direction * (walkSpeed * Time.deltaTime);
                TileMovement.Move(ref _x, ref _y, move.x, move.z, PlayerHalfSize, IsBlocked);
                _player.rotation = Quaternion.LookRotation(direction);
            }

            _player.position = new Vector3(_x, 0, _y);
        }

        void PlaceCamera()
        {
            Vector3 center = _player.position + Vector3.up * PlayerCenterHeight;
            Quaternion rotation = Quaternion.Euler(CameraPitch, CameraYaw, 0);
            _camera.orthographicSize = cameraSize;
            _camera.transform.SetPositionAndRotation(center - rotation * Vector3.forward * CameraDistance, rotation);
            Shader.SetGlobalVector(PlayerProperty, new Vector4(center.x, center.y, center.z, SeeThroughRadius));
        }

        void FindTarget()
        {
            _target = null;
            if (_camera.pixelRect.Contains(Input.mousePosition))
            {
                Ray ray = _camera.ScreenPointToRay(Input.mousePosition);
                Vector3 slope = ray.direction / -ray.direction.y;
                Vector3 start = ray.origin + slope * (ray.origin.y - PlaceholderLook.RockHeight);
                (int x, int y) = TilePicker.Pick(start.x, start.z, slope.x, slope.z, PlaceholderLook.RockHeight, HeightAt);
                if (_view.TryGetTile(x, y, out _)) _target = new Vector2Int(x, y);
            }

            _outline.gameObject.SetActive(_target.HasValue);
            if (!(_target is Vector2Int tile)) return;

            _targetInReach = TileMovement.DistanceToTile(_x, _y, tile.x, tile.y) <= _ground.Config.reach;
            _outline.sharedMesh = _targetInReach ? _outlineNear : _outlineFar;
            _outline.transform.position = new Vector3(tile.x, HeightAt(tile.x, tile.y), tile.y);
        }

        /// <summary>กดเมาส์ซ้ายค้าง เลื่อนไปช่องอื่นแล้วเริ่มนับใหม่</summary>
        void Dig()
        {
            DiggingConfig.Dig rule = null;
            GroundTile ground = default;
            Vector2Int tile = _target.GetValueOrDefault();
            if (Input.GetMouseButton(0) && _target.HasValue && _targetInReach && _view.TryGetTile(tile.x, tile.y, out ground))
                rule = _ground.RuleFor(tile.x, tile.y, ground);
            if (rule != null && ground.Macro.Terrain == TerrainKind.Water && IsStandingOn(tile))
            {
                rule = null; // ถ้าขุดทางใต้เท้าออก จะยืนอยู่ในน้ำแล้วเดินไปทางไหนไม่ได้
                _message = "Step off it first";
            }

            CraftingConfig.Tool tool = _crafting.BestTool(_items);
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
                PlayerLog.Received("dig input", new { tile.x, tile.y, rule.id, rule.tier, rule.seconds, tool = tool.id }, PlayerChunk());
            }

            if (!strongEnough)
            {
                _message = "Digging " + rule.id + " needs a " + _crafting.WeakestToolFor(rule.tier).id;
                return;
            }

            _digSeconds += Time.deltaTime * tool.speed;
            float done = Mathf.Min(1, _digSeconds / rule.seconds);
            _progress.position = new Vector3(tile.x + 0.5f, PlaceholderLook.HeightOf(ground), tile.y + 0.5f);
            _progress.localScale = new Vector3(done, 1, done);
            if (done < 1) return;

            _view.Refresh(_ground.Dig(tile.x, tile.y, ground, tool.tier, _items));
            _message = "+" + rule.amount + " " + rule.item;
            _digging = null;
        }

        /// <summary>ตัวเลขใช้เลือกสิ่งก่อสร้าง หรือทำของถ้าเปิดรายการสูตรอยู่</summary>
        void ReadNumberKeys()
        {
            if (Input.GetKeyDown(KeyCode.C))
            {
                _craftingOpen = !_craftingOpen;
                PlayerLog.Received("crafting list", new { open = _craftingOpen }, PlayerChunk());
            }

            int count = _craftingOpen ? _crafting.Config.recipes.Length : _ground.Config.blocks.Length;
            for (int i = 0; i < count && i < 9; i++)
            {
                if (!Input.GetKeyDown(KeyCode.Alpha1 + i)) continue;
                if (_craftingOpen) Craft(i);
                else ChooseBlock(i);
            }
        }

        void ChooseBlock(int block)
        {
            _block = block;
            PlayerLog.Received("choose block", new { _ground.Config.blocks[block].id }, PlayerChunk());
        }

        void Craft(int recipe)
        {
            string item = _crafting.Config.recipes[recipe].item;
            PlayerLog.Received("craft input", new { item }, PlayerChunk());
            _message = _crafting.TryCraft(recipe, IsNear, _items, PlayerChunk(), out string problem) ? "Made " + item : "Cannot make " + item + ": " + problem;
        }

        /// <summary>มีสิ่งก่อสร้าง id นี้อยู่ในระยะเอื้อมหรือไม่</summary>
        bool IsNear(string block)
        {
            float reach = _ground.Config.reach;
            for (int y = Mathf.FloorToInt(_y - reach); y <= Mathf.FloorToInt(_y + reach); y++)
                for (int x = Mathf.FloorToInt(_x - reach); x <= Mathf.FloorToInt(_x + reach); x++)
                    if (_view.TryGetTile(x, y, out GroundTile tile) && tile.Block?.id == block && TileMovement.DistanceToTile(_x, _y, x, y) <= reach) return true;
            return false;
        }

        /// <summary>คลิกขวาวางสิ่งก่อสร้างที่เลือกไว้</summary>
        void Build()
        {
            DiggingConfig.Block[] blocks = _ground.Config.blocks;
            if (!Input.GetMouseButtonDown(1) || !(_target is Vector2Int tile) || !_view.TryGetTile(tile.x, tile.y, out GroundTile ground)) return;

            PlayerLog.Received("build input", new { tile.x, tile.y, blocks[_block].id, inReach = _targetInReach }, PlayerChunk());
            if (!_targetInReach)
            {
                _message = "Too far away";
                return;
            }

            if (_ground.TryBuild(tile.x, tile.y, ground, _block, IsStandingOn(tile), _items, out string problem))
            {
                _view.Refresh(new[] { (tile.x, tile.y) });
                _message = "Built " + blocks[_block].id;
            }
            else
            {
                _message = "Cannot build " + blocks[_block].id + ": " + problem;
            }
        }

        void OnGUI()
        {
            if (_craftingOpen) DrawRecipes();
            if (showInfo) DrawInfo();
        }

        void DrawRecipes()
        {
            CraftingConfig.Recipe[] recipes = _crafting.Config.recipes;
            string text = "Press a number to make     C: close     " + _message;
            for (int i = 0; i < recipes.Length; i++)
            {
                text += "\n" + (i + 1) + " " + recipes[i].item + (_items.Count(recipes[i].item) > 0 ? " (have " + _items.Count(recipes[i].item) + ")" : "") + ":  "
                    + string.Join("   ", recipes[i].needs.Select(need => need.item + " " + _items.Count(need.item) + "/" + need.amount))
                    + (string.IsNullOrEmpty(recipes[i].station) ? "" : "   near a " + recipes[i].station);
            }

            float height = 24 + 16 * recipes.Length;
            var box = new Rect((Screen.width - 520) / 2, Screen.height - height - 16, 520, height);
            GUI.Box(box, GUIContent.none);
            GUI.Label(new Rect(box.x + 8, box.y + 4, box.width - 16, box.height), text);
        }

        void DrawInfo()
        {
            string items = string.Join("   ", _items.Items.Select(item => item.Key + " " + item.Value));
            IEnumerable<string> blocks = _ground.Config.blocks.Select((block, i) =>
                (i == _block ? "> " : "   ") + (i + 1) + " " + block.id + " (" + block.cost + " " + block.item + ")");
            string text = "WASD: walk     Hold left click: dig     Right click: build     C: craft"
                + "\nTool: " + _crafting.BestTool(_items).id
                + "\nItems: " + (items == "" ? "-" : items)
                + "\nBuild: " + string.Join("  ", blocks)
                + "\n" + _message
                + "\n\nPlayer " + Describe(Mathf.FloorToInt(_x), Mathf.FloorToInt(_y)) + "  chunk " + PlayerChunk()
                + "\nMouse  " + (_target is Vector2Int target ? Describe(target.x, target.y) + (_targetInReach ? "" : "  (too far)") : "-")
                + "\nSeed " + worldSeed + "     Chunks loaded " + _view.LoadedCount;
            GUI.Box(new Rect(8, 8, 480, 152), GUIContent.none);
            GUI.Label(new Rect(16, 12, 470, 146), text);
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

        ChunkCoord PlayerChunk()
        {
            return ChunkCoord.Containing(Mathf.FloorToInt(_x), Mathf.FloorToInt(_y), _ground.World.Config.chunkSize);
        }

        bool IsStandingOn(Vector2Int tile)
        {
            return TileMovement.Overlaps(_x, _y, PlayerHalfSize, (x, y) => x == tile.x && y == tile.y);
        }

        /// <summary>chunk ที่ยังโหลดไม่เสร็จถือว่าเดินเข้าไม่ได้</summary>
        bool IsBlocked(int x, int y)
        {
            return !_view.TryGetTile(x, y, out GroundTile tile) || !tile.Walkable;
        }

        float HeightAt(int x, int y)
        {
            return _view.TryGetTile(x, y, out GroundTile tile) ? PlaceholderLook.HeightOf(tile) : 0;
        }
    }
}
