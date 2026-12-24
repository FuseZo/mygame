using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using HollowChoir.Game;
using HollowChoir.Logging;
using HollowChoir.World;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HollowChoir.Tests
{
    public class UndergroundPlayTests
    {
        sealed class MemorySink : ILogSink
        {
            public readonly List<LogEntry> Entries = new List<LogEntry>();

            public void Write(LogEntry entry)
            {
                lock (Entries) Entries.Add(entry);
            }

            public void Dispose()
            {
            }
        }

        const long Seed = 20261223;
        const float Half = 0.3f;

        MemorySink _log;

        [SetUp]
        public void SetUp()
        {
            GameLog.Shutdown();
            _log = new MemorySink();
            GameLog.Configure(LogSettings.FromFile(new LogSettingsFile(), new List<string>()), _log);
        }

        [TearDown]
        public void TearDown()
        {
            GameLog.Shutdown();
        }

        internal static UndergroundWorld ShippedWorld(long seed)
        {
            string folder = Path.Combine(Application.streamingAssetsPath, "Config");
            return new UndergroundWorld(
                JsonUtility.FromJson<UndergroundConfig>(File.ReadAllText(Path.Combine(folder, "underground.json"))),
                JsonUtility.FromJson<TileSetConfig>(File.ReadAllText(Path.Combine(folder, "underground_tiles.json"))), seed);
        }

        [Test]
        public void ChunkContaining_WorksForNegativeTiles()
        {
            var tiles = new[] { -33, -32, -1, 0, 31, 32 };
            Assert.That(tiles.Select(x => ChunkCoord.Containing(x, -x, 32).X), Is.EqualTo(new[] { -2, -1, -1, 0, 0, 1 }));
            Assert.That(tiles.Select(x => ChunkCoord.Containing(x, -x, 32).Y), Is.EqualTo(new[] { 1, 1, 0, 0, -1, -1 }));
        }

        // ---------- โหลด chunk ----------

        /// <summary>จำว่า chunk ไหนถูกสร้าง แสดง และทิ้ง ตามลำดับ</summary>
        sealed class Streaming
        {
            public readonly List<ChunkCoord> Created = new List<ChunkCoord>();
            public readonly List<ChunkCoord> Shown = new List<ChunkCoord>();
            public readonly List<ChunkCoord> Hidden = new List<ChunkCoord>();
            public readonly HashSet<ChunkCoord> Broken = new HashSet<ChunkCoord>();
            public int MostAtOnce;
            readonly ChunkStreamer<string> _streamer;
            readonly int _mainThread = Thread.CurrentThread.ManagedThreadId;
            int _running;

            public Streaming(int radius, int maxPending, Func<ChunkCoord, bool> exists = null)
            {
                _streamer = new ChunkStreamer<string>(radius, maxPending, exists ?? (chunk => true), Create);
            }

            public int Loaded => _streamer.LoadedCount;

            string Create(ChunkCoord chunk)
            {
                Assert.That(Thread.CurrentThread.ManagedThreadId, Is.Not.EqualTo(_mainThread));
                lock (Created)
                {
                    Created.Add(chunk);
                    MostAtOnce = Math.Max(MostAtOnce, ++_running);
                }

                Thread.Sleep(2);
                lock (Created) _running--;
                if (Broken.Contains(chunk)) throw new InvalidOperationException("broken " + chunk);
                return chunk.ToString();
            }

            public void Update(ChunkCoord center, int maxLoads = 1)
            {
                int before = Shown.Count;
                _streamer.Update(center, maxLoads, (chunk, value) =>
                {
                    Assert.That(value, Is.EqualTo(chunk.ToString()));
                    Assert.That(_streamer.TryGet(chunk, out _), Is.True);
                    Shown.Add(chunk);
                }, (chunk, value) =>
                {
                    Assert.That(_streamer.TryGet(chunk, out _), Is.False);
                    Hidden.Add(chunk);
                });
                Assert.That(Shown.Count - before, Is.LessThanOrEqualTo(maxLoads));
            }

            public void UpdateUntil(ChunkCoord center, Func<bool> done)
            {
                Stopwatch watch = Stopwatch.StartNew();
                while (!done())
                {
                    Assert.That(watch.ElapsedMilliseconds, Is.LessThan(10000), "loaded " + Loaded);
                    Update(center);
                    Thread.Sleep(1);
                }

                for (int i = 0; i < 20; i++) // ต้องไม่มีอะไรโหลดต่อหลังครบแล้ว
                {
                    Update(center);
                    Thread.Sleep(1);
                }
            }
        }

        [Test]
        public void Chunks_LoadNearestFirst_AndUnloadWhenFar()
        {
            var streaming = new Streaming(2, 1);
            streaming.UpdateUntil(new ChunkCoord(5, -3), () => streaming.Loaded == 25);
            var center = new ChunkCoord(5, -3);
            Assert.That(streaming.Shown[0], Is.EqualTo(center));
            Assert.That(streaming.Shown.Take(9).All(c => c.DistanceTo(center) <= 1), Is.True);
            Assert.That(streaming.Shown.Distinct().Count(), Is.EqualTo(25));
            Assert.That(streaming.Hidden, Is.Empty);

            // กระโดดไปไกล: ของเก่าต้องถูกทิ้งครบ
            streaming.UpdateUntil(new ChunkCoord(50, 50), () => streaming.Loaded == 25 && streaming.Shown.Count == 50);
            Assert.That(streaming.Hidden, Is.EquivalentTo(streaming.Shown.Take(25)));
        }

        [Test]
        public void WalkingBackAndForthOverABorder_LoadsNothingTwice()
        {
            var streaming = new Streaming(1, 4);
            for (int i = 0; i < 6; i++)
            {
                int x = i % 2;
                streaming.UpdateUntil(new ChunkCoord(x, 0), () => streaming.Loaded >= (i == 0 ? 9 : 12));
            }

            Assert.That(streaming.Created.Count, Is.EqualTo(12));
            Assert.That(streaming.Hidden, Is.Empty);
        }

        [Test]
        public void Chunks_OutsideTheWorldAreSkipped_AndTheLimitAtOnceIsKept()
        {
            var streaming = new Streaming(2, 1, chunk => chunk.X >= 0);
            streaming.UpdateUntil(new ChunkCoord(0, 0), () => streaming.Loaded == 15);
            Assert.That(streaming.Created.All(c => c.X >= 0), Is.True);
            Assert.That(streaming.MostAtOnce, Is.EqualTo(1));
        }

        [Test]
        public void FailedChunk_IsLoggedOnce_AndTriedAgainAfterReturning()
        {
            var broken = new ChunkCoord(1, 0);
            var streaming = new Streaming(1, 4);
            streaming.Broken.Add(broken);
            streaming.UpdateUntil(new ChunkCoord(0, 0), () => streaming.Loaded == 8);

            LogEntry error = _log.Entries.Single(e => e.Level == LogLevel.Error);
            string text = LogFormatter.Format(error);
            Assert.That(text, Does.Contain("Cannot build chunk"));
            Assert.That(text, Does.Contain("InvalidOperationException: broken (1,0)"));
            Assert.That(streaming.Created.Count(c => c.Equals(broken)), Is.EqualTo(1));

            streaming.Broken.Clear();
            streaming.UpdateUntil(new ChunkCoord(9, 9), () => streaming.Loaded == 9 && streaming.Hidden.Count == 8);
            streaming.UpdateUntil(new ChunkCoord(0, 0), () => streaming.Loaded == 9 && streaming.Hidden.Count == 17);
            Assert.That(streaming.Shown.Contains(broken), Is.True);
        }

        // ---------- เดิน ----------

        [Test]
        public void Walking_NeverEntersAWall_EvenWithLongFrames()
        {
            var random = new System.Random(7);
            bool[] walls = Enumerable.Range(0, 64 * 64).Select(i => random.Next(100) < 35).ToArray();
            walls[0] = false;
            bool Blocked(int x, int y) => walls[(y & 63) * 64 + (x & 63)];

            float px = 0.5f, py = 0.5f;
            int entered = 0;
            var visited = new HashSet<(int, int)>();
            for (int i = 0; i < 200000; i++)
            {
                double angle = random.NextDouble() * Math.PI * 2, distance = random.NextDouble() * (i % 50 == 0 ? 5 : 0.2);
                TileMovement.Move(ref px, ref py, (float)(Math.Cos(angle) * distance), (float)(Math.Sin(angle) * distance), Half, Blocked);
                if (TileMovement.Overlaps(px, py, Half, Blocked)) entered++;
                visited.Add(((int)Math.Floor(px), (int)Math.Floor(py)));
            }

            Assert.That(entered, Is.Zero);
            Assert.That(visited.Count, Is.GreaterThan(20)); // เดินได้จริง ไม่ได้ติดอยู่กับที่
        }

        [Test]
        public void Walking_SlidesAlongWalls_AndFitsAOneTileCorridor()
        {
            // ทางเดินกว้างหนึ่งช่องที่ y = 0 มีกำแพงปิดที่ x = 10
            bool Blocked(int x, int y) => y != 0 || x >= 10;
            float px = 0.5f, py = 0.5f;
            TileMovement.Move(ref px, ref py, 3, 3, Half, Blocked);
            Assert.That(px, Is.EqualTo(3.5f).Within(0.001f));
            Assert.That(py, Is.EqualTo(1 - Half).Within(0.01f));

            TileMovement.Move(ref px, ref py, 100, 0, Half, Blocked);
            Assert.That(px, Is.EqualTo(10 - Half).Within(0.01f));
            TileMovement.Move(ref px, ref py, -4, -9, Half, Blocked);
            Assert.That(px, Is.EqualTo(6 - Half).Within(0.01f));
            Assert.That(py, Is.EqualTo(Half).Within(0.01f));
        }

        [Test]
        public void Reach_IsMeasuredToTheNearestEdgeOfTheTile()
        {
            Assert.That(TileMovement.DistanceToTile(2.5f, 3.5f, 2, 3), Is.Zero);
            Assert.That(TileMovement.DistanceToTile(2.5f, 3.5f, 4, 3), Is.EqualTo(1.5f).Within(0.0001f));
            Assert.That(TileMovement.DistanceToTile(2.5f, 3.5f, -1, -1), Is.EqualTo(Math.Sqrt(2.5 * 2.5 + 3.5 * 3.5)).Within(0.0001));
            Assert.That(TileMovement.Overlaps(0.75f, 0.5f, Half, (x, y) => x == 1 && y == 0), Is.True);
            Assert.That(TileMovement.Overlaps(0.65f, 0.5f, Half, (x, y) => x == 1 && y == 0), Is.False);
        }

        [Test]
        public void StartTile_IsWalkable_InEveryWorld()
        {
            for (long seed = Seed; seed < Seed + 5; seed++)
            {
                UndergroundWorld world = ShippedWorld(seed);
                UndergroundChunk chunk = world.GenerateChunk(new ChunkCoord(0, 0));
                Assert.That(new GroundTile(chunk.Macro[0], world.Tiles[chunk.Tiles[0]], null).Walkable, Is.True, "seed " + seed);
            }
        }

        [Test]
        public void Objects_BlockWalking_ButNeverOnTheWayToABoss()
        {
            UndergroundWorld world = ShippedWorld(Seed);
            var solid = new HashSet<string>();
            int onRoute = 0;
            for (int i = 0; i < 100; i++)
            {
                UndergroundChunk chunk = world.GenerateChunk(new ChunkCoord(i % 10 - 5, i / 10 - 5));
                for (int t = 0; t < chunk.Tiles.Length; t++)
                {
                    TileVariant tile = world.Tiles[chunk.Tiles[t]];
                    if (chunk.Macro[t].Terrain == TerrainKind.Floor && !new GroundTile(chunk.Macro[t], tile, null).Walkable) solid.Add(tile.Id);
                    if (tile.Solid && chunk.Macro[t].Area != AreaKind.Wild) onRoute++;
                }
            }

            Assert.That(solid, Is.SupersetOf(new[] { "supply_crate", "tank_wreck", "sunken_bell" }));
            Assert.That(onRoute, Is.Zero);
        }

        [Test]
        public void SolidTileOnARoute_IsRejected()
        {
            string json = File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "Config", "underground_tiles.json"));
            var tiles = JsonUtility.FromJson<TileSetConfig>(json);
            tiles.tiles.Single(t => t.id == "path_lantern").solid = true;
            var config = JsonUtility.FromJson<UndergroundConfig>(File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "Config", "underground.json")));
            var error = Assert.Throws<ArgumentException>(() => new UndergroundWorld(config, tiles, Seed));
            Assert.That(error.Message, Does.Contain("tiles.path_lantern: a solid tile cannot be on route or arena"));
        }

        // ---------- ช่องที่เมาส์ชี้ ----------

        [Test]
        public void Mouse_PicksTheTileThatIsVisible()
        {
            // ช่อง (3, 3) เป็นกำแพงสูง 1 กล้องมองลงมาทาง +x, +y เลื่อนไปแกนละ 1 ต่อความสูง 1
            float Height(int x, int y) => x == 3 && y == 3 ? 1f : 0f;
            (int, int) Pick(float groundX, float groundY) => TilePicker.Pick(groundX - 1, groundY - 1, 1, 1, 1, Height);

            Assert.That(Pick(2.5f, 2.5f), Is.EqualTo((2, 2)), "floor in front of the wall");
            Assert.That(Pick(3.5f, 3.2f), Is.EqualTo((3, 3)), "face of the wall");
            Assert.That(Pick(4.5f, 4.5f), Is.EqualTo((3, 3)), "top of the wall, the floor behind it is hidden");
            Assert.That(Pick(5.5f, 5.5f), Is.EqualTo((5, 5)), "floor behind the wall");
            Assert.That(Pick(4.5f, 2.5f), Is.EqualTo((4, 2)), "floor beside the wall");
            Assert.That(Pick(-0.5f, -7.5f), Is.EqualTo((-1, -8)), "negative tiles");
        }

        // ---------- ภาพ ----------

        [Test]
        public void ChunkMesh_HasEveryVisibleWall_AlsoAcrossChunkBorders()
        {
            // ขุดและสร้างแบบสุ่มก่อน ผนังต้องถูกแม้ช่องข้างเคียงที่เปลี่ยนไปอยู่คนละ chunk
            EditedUnderground ground = DiggingTests.Ground();
            var random = new System.Random(5);
            for (int i = 0; i < 1500; i++) ground.Edits.Set(random.Next(-40, 70), random.Next(-40, 70), new TileEdit(true, (byte)random.Next(2)));
            int size = ground.World.Config.chunkSize;
            int problems = 0, walls = 0, borderWalls = 0;
            for (int i = 0; i < 9; i++)
            {
                var coord = new ChunkCoord(i % 3 - 1, i / 3 - 1);
                MeshData mesh = PlaceholderMeshes.Chunk(ground, coord, ground.Apply(ground.World.GenerateChunk(coord)));
                Assert.That(mesh.Colors.Count, Is.EqualTo(mesh.Vertices.Count));
                var faces = new HashSet<(int x, int y, bool sideX)>();
                for (int t = 0; t < mesh.Triangles.Count; t += 3)
                {
                    Vector3 a = mesh.Vertices[mesh.Triangles[t]], b = mesh.Vertices[mesh.Triangles[t + 1]], c = mesh.Vertices[mesh.Triangles[t + 2]];
                    Vector3 normal = Vector3.Cross(b - a, c - a);
                    if (Vector3.Dot(normal, new Vector3(1, -1, 1)) >= 0) problems++; // ต้องหันเข้าหากล้อง ไม่อย่างนั้นจะมองไม่เห็น
                    if (normal.y == 0 && Math.Max(a.y, b.y) == PlaceholderLook.RockHeight)
                        faces.Add(((int)Math.Min(a.x, Math.Min(b.x, c.x)), (int)Math.Min(a.z, Math.Min(b.z, c.z)), normal.x != 0));
                }

                bool IsRock(int x, int y)
                {
                    return PlaceholderLook.HeightOf(ground.SurfaceAt(coord.X * size + x, coord.Y * size + y)) == PlaceholderLook.RockHeight;
                }

                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        bool left = IsRock(x, y) && !IsRock(x - 1, y), right = IsRock(x, y) && !IsRock(x, y - 1);
                        if (faces.Contains((x, y, true)) != left) problems++;
                        if (faces.Contains((x, y, false)) != right) problems++;
                        if (left) walls++;
                        if (left && x == 0) borderWalls++;
                    }
                }
            }

            Assert.That(problems, Is.Zero);
            Assert.That(walls, Is.GreaterThan(100));
            Assert.That(borderWalls, Is.GreaterThan(0));
        }

        [Test]
        public void GameScene_HasACameraAndTheGame()
        {
            Scene scene = EditorSceneManager.OpenPreviewScene("Assets/HollowChoir/Scenes/Game.unity");
            try
            {
                GameObject[] roots = scene.GetRootGameObjects();
                Assert.That(roots.Count(r => r.CompareTag("MainCamera") && r.GetComponent<Camera>() != null), Is.EqualTo(1));
                Assert.That(roots.Count(r => r.GetComponent<HollowGame>() != null), Is.EqualTo(1));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void Shaders_Compile()
        {
            foreach (string name in new[] { "HollowChoirPlaceholder", "HollowChoirSprite" })
            {
                var shader = Resources.Load<Shader>(name);
                Assert.That(shader != null, Is.True, name);
                var material = new Material(shader);
                ShaderUtil.CompilePass(material, 0, true); // ปกติ Unity คอมไพล์ตอนวาดครั้งแรก ข้อผิดพลาดจึงอาจยังไม่โผล่
                UnityEngine.Object.DestroyImmediate(material);
                Assert.That(ShaderUtil.GetShaderMessages(shader)
                    .Where(m => m.severity == ShaderCompilerMessageSeverity.Error)
                    .Select(m => m.file + ":" + m.line + " " + m.message), Is.Empty);
                Assert.That(shader.isSupported, Is.True, name);
            }
        }
    }
}
