using System;
using System.Diagnostics;
using HollowChoir.Logging;
using HollowChoir.World;
using UnityEngine;

namespace HollowChoir.Game
{
    /// <summary>
    /// เล่นแผนที่ใต้ดิน: โหลด chunk รอบตัวละคร เดินด้วย WASD หรือลูกศร กล้อง isometric และกรอบช่องที่เมาส์ชี้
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
        const int MaxPendingChunks = 4;
        const int MaxChunksPerFrame = 1;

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

        UndergroundWorld _world;
        ChunkStreamer<LoadedChunk> _chunks;
        Camera _camera;
        Material _material;
        Transform _player;
        Transform _outline;
        float _x = 0.5f, _y = 0.5f; // ทางไปบอสทุกเส้นเริ่มที่ช่อง (0, 0) ช่องนี้จึงเดินได้เสมอ
        Vector2Int _input;
        Vector2Int? _target;

        sealed class LoadedChunk
        {
            public UndergroundChunk Data;
            public MeshData MeshData;
            public Mesh Mesh;
            public GameObject View;
        }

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
            if (!UndergroundLoader.TryCreateWorld(worldSeed, out _world)) return false;

            _material = new Material(shader);
            _chunks = new ChunkStreamer<LoadedChunk>(loadRadius, MaxPendingChunks, _world.Contains, BuildChunk);
            _player = CreateView("Player", PlaceholderMeshes.Player().ToMesh("Player")).transform;
            _outline = CreateView("Target outline", PlaceholderMeshes.TargetOutline().ToMesh("Target outline")).transform;
            _camera.orthographic = true;
            _camera.nearClipPlane = 0.1f;
            _camera.farClipPlane = CameraDistance * 2;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color32(12, 11, 16, 255);
            Log.Info("Underground ready", new { worldSeed, milliseconds = watch.ElapsedMilliseconds });
            return true;
        }

        void Update()
        {
            Walk(ReadMoveInput());
            _chunks.Update(PlayerChunk(), MaxChunksPerFrame, ShowChunk, HideChunk);
            PlaceCamera();
            FindTarget();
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
                if (TryGetTile(x, y, out _, out _)) _target = new Vector2Int(x, y);
            }

            _outline.gameObject.SetActive(_target.HasValue);
            if (_target is Vector2Int tile) _outline.position = new Vector3(tile.x, HeightAt(tile.x, tile.y), tile.y);
        }

        void OnGUI()
        {
            if (!showInfo) return;

            int tileX = Mathf.FloorToInt(_x), tileY = Mathf.FloorToInt(_y);
            string text = "WASD / arrows: walk     Seed " + worldSeed
                + "\nPlayer " + Describe(tileX, tileY) + "  chunk " + PlayerChunk()
                + "\nMouse  " + (_target is Vector2Int target ? Describe(target.x, target.y) : "-")
                + "\nChunks loaded " + _chunks.LoadedCount;
            GUI.Box(new Rect(8, 8, 430, 78), GUIContent.none);
            GUI.Label(new Rect(16, 12, 420, 74), text);
        }

        string Describe(int x, int y)
        {
            string text = "(" + x + ", " + y + ")";
            if (!TryGetTile(x, y, out MacroTile macro, out TileVariant tile)) return text + " loading";
            if (macro.Terrain == TerrainKind.Bedrock) return text + " edge of the world";
            return text + "  " + tile.Id + (macro.Ore == MacroTile.None ? "" : " + " + _world.Config.ores[macro.Ore].id)
                + "  " + _world.Config.zones[macro.Zone].id + " / " + _world.Config.biomes[macro.Biome].id;
        }

        /// <summary>ทำงานบน thread อื่น ห้ามแตะ object ของ Unity</summary>
        LoadedChunk BuildChunk(ChunkCoord coord)
        {
            UndergroundChunk data = _world.GenerateChunk(coord);
            return new LoadedChunk { Data = data, MeshData = PlaceholderMeshes.Chunk(_world, data) };
        }

        void ShowChunk(ChunkCoord coord, LoadedChunk chunk)
        {
            chunk.Mesh = chunk.MeshData.ToMesh("Chunk " + coord);
            chunk.MeshData = null;
            chunk.View = CreateView(chunk.Mesh.name, chunk.Mesh);
            chunk.View.transform.position = new Vector3(coord.X * _world.Config.chunkSize, 0, coord.Y * _world.Config.chunkSize);
        }

        static void HideChunk(ChunkCoord coord, LoadedChunk chunk)
        {
            Destroy(chunk.View);
            Destroy(chunk.Mesh); // Unity ไม่ลบ mesh ให้เองเมื่อลบ GameObject
        }

        GameObject CreateView(string viewName, Mesh mesh)
        {
            var view = new GameObject(viewName);
            view.transform.SetParent(transform, false);
            view.AddComponent<MeshFilter>().sharedMesh = mesh;
            view.AddComponent<MeshRenderer>().sharedMaterial = _material;
            return view;
        }

        ChunkCoord PlayerChunk()
        {
            return ChunkCoord.Containing(Mathf.FloorToInt(_x), Mathf.FloorToInt(_y), _world.Config.chunkSize);
        }

        /// <summary>chunk ที่ยังโหลดไม่เสร็จถือว่าเดินเข้าไม่ได้</summary>
        bool IsBlocked(int x, int y)
        {
            return !TryGetTile(x, y, out MacroTile macro, out TileVariant tile) || !UndergroundWorld.IsWalkable(macro, tile);
        }

        float HeightAt(int x, int y)
        {
            return TryGetTile(x, y, out MacroTile macro, out TileVariant tile) ? PlaceholderLook.HeightOf(macro, tile.Solid) : 0;
        }

        bool TryGetTile(int x, int y, out MacroTile macro, out TileVariant tile)
        {
            int size = _world.Config.chunkSize;
            ChunkCoord coord = ChunkCoord.Containing(x, y, size);
            macro = default;
            tile = null;
            if (!_chunks.TryGet(coord, out LoadedChunk chunk)) return false;

            int index = (y - coord.Y * size) * size + x - coord.X * size;
            macro = chunk.Data.Macro[index];
            tile = _world.Tiles[chunk.Data.Tiles[index]];
            return true;
        }
    }
}
