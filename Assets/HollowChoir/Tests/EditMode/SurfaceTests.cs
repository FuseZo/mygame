using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HollowChoir.Game;
using HollowChoir.Logging;
using HollowChoir.World;
using NUnit.Framework;
using UnityEngine;

namespace HollowChoir.Tests
{
    /// <summary>แผนที่บนดินและภาพของมัน</summary>
    public class SurfaceTests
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
        const int Seeds = 12;

        // แผนที่ไม่เปลี่ยนหลังสร้างเสร็จ จึงใช้ร่วมกันทุกเทสต์ได้
        static SurfaceMap _map;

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

        internal static T Read<T>(string file)
        {
            return JsonUtility.FromJson<T>(File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "Config", file)));
        }

        internal static Farm NewFarm(FarmingConfig config = null)
        {
            _map = _map ?? Map(Seed);
            return new Farm(_map, config ?? Read<FarmingConfig>("farming.json"), Read<CraftingConfig>("crafting.json"));
        }

        static SurfaceMap Map(long seed, SurfaceConfig config = null)
        {
            return new SurfaceMap(config ?? Read<SurfaceConfig>("surface.json"), Read<TileSetConfig>("surface_tiles.json"), seed);
        }

        /// <summary>ทุกช่องที่เดินถึงจากลานหน้าทางลง ซึ่งเป็นจุดที่ผู้เล่นขึ้นมาจากใต้ดิน</summary>
        static HashSet<(int x, int y)> Reachable(SurfaceMap map)
        {
            var start = (map.WayDown.X - 1, map.WayDown.Y - 1);
            var seen = new HashSet<(int x, int y)> { start };
            var open = new Queue<(int x, int y)>(seen);
            while (open.Count > 0)
            {
                (int x, int y) = open.Dequeue();
                foreach ((int dx, int dy) in new[] { (0, 1), (1, 0), (0, -1), (-1, 0) })
                    if (map.At(x + dx, y + dy).Walkable && seen.Add((x + dx, y + dy))) open.Enqueue((x + dx, y + dy));
            }

            return seen;
        }

        // ---------- แผนที่ ----------

        [Test]
        public void SameSeed_GivesTheSameSurface_OnEveryMachine()
        {
            // ค่านี้คำนวณบน .NET (Linux) ถ้าใน Unity ได้ค่าอื่น แปลว่าเครื่องคนละแบบจะเห็นหมู่บ้านไม่ตรงกันใน co-op
            // ถ้าตั้งใจเปลี่ยนวิธีสร้างแผนที่ ให้แก้ค่านี้ และรู้ไว้ว่าหมู่บ้านในเซฟเดิมจะเปลี่ยนด้วย
            uint Hash(long seed)
            {
                SurfaceMap map = Map(seed);
                uint hash = 0;
                for (int y = 0; y < map.Size; y++)
                    for (int x = 0; x < map.Size; x++)
                        foreach (char letter in map.At(x, y).Tile.Id) hash = StableHash.At(hash, letter, (int)map.At(x, y).Kind);
                return hash;
            }

            // ค่านี้เปลี่ยนใน playtest รอบสอง (หัวข้อ 10) เมื่อขยายหมู่บ้าน radius 18->24, houses 6->12, field 14x9->20x12
            Assert.That(Hash(Seed), Is.EqualTo(3266946364u));
            Assert.That(Hash(Seed + 1), Is.Not.EqualTo(Hash(Seed)));
        }

        [Test]
        public void EverySeed_HasAVillageWhereEveryDoorCanBeReached()
        {
            var problems = new List<string>();
            for (long seed = Seed; seed < Seed + Seeds; seed++)
            {
                SurfaceMap map = Map(seed);
                HashSet<(int x, int y)> reachable = Reachable(map);
                if (map.Buildings.Count(building => building.Kind == BuildingKind.House) != map.Config.village.houses) problems.Add(seed + ": houses are missing");
                foreach (SurfaceBuilding building in map.Buildings)
                {
                    if (building.Kind != BuildingKind.WayDown && !reachable.Contains((building.DoorX, building.DoorY))) problems.Add(seed + ": no way to the door of " + building.Kind);
                    if (reachable.Any(tile => building.Covers(tile.x, tile.y, 0))) problems.Add(seed + ": the player can walk through " + building.Kind);
                }

                for (int y = 0; y < map.Config.field.height; y++)
                    for (int x = 0; x < map.Config.field.width; x++)
                        if (!reachable.Contains((map.FieldX + x, map.FieldY + y))) problems.Add(seed + ": no way to the field at " + x + ", " + y);
                if (reachable.Any(tile => tile.x < 0 || tile.y < 0 || tile.x >= map.Size || tile.y >= map.Size)) problems.Add(seed + ": the player can leave the map");
                foreach (FarmingConfig.Wild plant in Read<FarmingConfig>("farming.json").wild)
                    if (reachable.Count(tile => map.At(tile.x, tile.y).Tile.Id == plant.id) < 5) problems.Add(seed + ": too few " + plant.id);
            }

            Assert.That(problems, Is.Empty);
        }

        [Test]
        public void EveryTile_FollowsTheRules_AndFitsItsNeighbours()
        {
            int broken = 0;
            for (long seed = Seed; seed < Seed + Seeds; seed++)
            {
                SurfaceMap map = Map(seed);
                for (int y = -1; y <= map.Size; y++)
                {
                    for (int x = -1; x <= map.Size; x++)
                    {
                        if (!map.FollowsRules(x, y)) broken++;
                        for (int direction = 0; direction < 4; direction++)
                            if (!map.FitsNeighbour(x, y, direction)) broken++;
                    }
                }
            }

            Assert.That(broken, Is.Zero);
            Assert.That(_log.Entries.Where(e => e.Level >= LogLevel.Warn).Select(LogFormatter.Format), Is.Empty);
        }

        [Test]
        public void InvalidSurfaceFile_IsRejectedWithEveryProblemListed()
        {
            SurfaceConfig config = Read<SurfaceConfig>("surface.json");
            config.forest = 2;
            config.village.radius = 0;
            config.waterNoise.scale = 0;
            string error = Assert.Throws<ArgumentException>(() => Map(Seed, config)).Message;
            Assert.That(error, Does.Contain("forest must be 0 to 0.9"));
            Assert.That(error, Does.Contain("village.radius must be 8 to 128"));
            Assert.That(error, Does.Contain("waterNoise.scale must be 1 to 4096"));

            config = Read<SurfaceConfig>("surface.json");
            config.village.radius = 40;
            Assert.That(Assert.Throws<ArgumentException>(() => Map(Seed, config)).Message, Does.Contain("size must be at least"));
        }

        [Test]
        public void VillageWithoutRoomForEveryHouse_IsLogged()
        {
            SurfaceConfig config = Read<SurfaceConfig>("surface.json");
            config.village.houses = 60;
            Assert.That(Map(Seed, config).Buildings.Count, Is.LessThan(60));
            Assert.That(LogFormatter.Format(_log.Entries.Single(e => e.Level == LogLevel.Warn)), Does.Contain("Not every house fits in the village"));
        }

        // ---------- ภาพ ----------

        [Test]
        public void ShippedFiles_HaveAPictureForEveryTileAndCrop()
        {
            Farm farm = NewFarm();
            Assert.That(Enumerable.Range(0, farm.Map.Tiles.Count).Select(i => farm.Map.Tiles[i].Id).Where(id => !PixelArt.HasTile(id)), Is.Empty);
            Assert.That(farm.Config.crops.Select(crop => crop.id).Where(id => !PixelArt.HasCrop(id)), Is.Empty);
        }

        [Test]
        public void Atlas_IsImportedAsSharpPixelArt()
        {
            var atlas = Resources.Load<Texture2D>(PixelArt.AtlasName);
            Assert.That(atlas != null, Is.True);
            Assert.That((atlas.width, atlas.height), Is.EqualTo((PixelArt.AtlasSize, PixelArt.AtlasSize)));
            Assert.That(atlas.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(atlas.mipmapCount, Is.EqualTo(1));
            Assert.That(atlas.format, Is.EqualTo(TextureFormat.RGBA32));
        }

        [Test]
        public void PointOnScreen_LeadsBackToItsTile()
        {
            foreach ((float x, float y) in new[] { (0.1f, 0.1f), (0.9f, 0.1f), (40.5f, 3.9f), (3.1f, 70.99f), (-0.5f, 5.5f) })
            {
                Vector3 point = SurfaceView.ToScene(x, y);
                Assert.That(SurfaceView.TileAt(point.x, point.y), Is.EqualTo(new Vector2Int(Mathf.FloorToInt(x), Mathf.FloorToInt(y))));
            }
        }

        [Test]
        public void PlayerPicture_FacesTheWalkingDirection()
        {
            // เริ่มที่ -x แล้วหมุนตามเข็มนาฬิกาเมื่อมองจากด้านบน
            var turns = new[] { (-1, 0), (-1, 1), (0, 1), (1, 1), (1, 0), (1, -1), (0, -1), (-1, -1) };
            Assert.That(turns.Select(turn => PixelArt.PlayerDirection(turn.Item1, turn.Item2)), Is.EqualTo(Enumerable.Range(0, 8)));
        }
    }
}
