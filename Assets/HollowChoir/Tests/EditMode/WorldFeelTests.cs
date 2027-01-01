using System;
using System.Collections.Generic;
using System.Linq;
using HollowChoir.Survival;
using HollowChoir.World;
using NUnit.Framework;
using UnityEngine;

namespace HollowChoir.Tests
{
    /// <summary>
    /// หัวข้อ 10 playtest รอบสอง: หมู่บ้านต้องใหญ่พอ และใต้ดินต้องเป็นโพรงแคบ ๆ ที่มืด ไม่ใช่ลานโล่ง
    /// เทสต์นี้วัดจากไฟล์ config จริงที่เกมใช้ generate โลก เพื่อไม่ให้ใครปรับค่าแล้วทำให้โลก "จืด" กลับมาโดยไม่รู้ตัว
    /// </summary>
    public class WorldFeelTests
    {
        const long FirstSeed = 20261223;

        static SurfaceConfig Land()
        {
            return SurfaceTests.Read<SurfaceConfig>("surface.json");
        }

        static UndergroundConfig Cave()
        {
            return SurfaceTests.Read<UndergroundConfig>("underground.json");
        }

        static CameraConfig Cam()
        {
            return SurfaceTests.Read<CameraConfig>("camera.json");
        }

        static SurvivalConfig Alive()
        {
            return SurfaceTests.Read<SurvivalConfig>("survival.json");
        }

        static SurfaceMap Village(long seed)
        {
            return new SurfaceMap(Land(), SurfaceTests.Read<TileSetConfig>("surface_tiles.json"), seed);
        }

        // ---- หมู่บ้าน ----

        [Test]
        public void TheShippedVillage_HoldsEveryHouseItPromises()
        {
            SurfaceConfig config = Land();
            for (long seed = 0; seed < 6; seed++)
            {
                SurfaceMap map = Village(seed);
                int houses = map.Buildings.Count(building => building.Kind == BuildingKind.House);
                Assert.That(houses, Is.EqualTo(config.village.houses), "seed " + seed + ": generate ไม่พอบ้านครบตาม config คือหมู่บ้านเล็กลงเงียบ ๆ");
                Assert.That(map.Buildings.Count(building => building.Kind == BuildingKind.Home), Is.EqualTo(1));
                Assert.That(map.Buildings.Count(building => building.Kind == BuildingKind.WayDown), Is.EqualTo(1));
            }
        }

        [Test]
        public void EveryDoorConnectsToEveryOtherDoor()
        {
            for (long seed = 0; seed < 4; seed++)
            {
                SurfaceMap map = Village(seed);
                List<SurfaceBuilding> from = map.Buildings.ToList();
                HashSet<(int x, int y)> reach = WalkFrom(map, from[0].DoorX, from[0].DoorY);
                foreach (SurfaceBuilding building in from.Skip(1))
                    Assert.That(reach, Does.Contain((building.DoorX, building.DoorY)), "seed " + seed + ": ประตูที่ " + building.Kind + " เดินไม่ถึง");
            }
        }

        /// <summary>เดินสี่ทิศบนช่องที่ Walkable เท่านั้น (น้ำคือกำแพงสำหรับคนเดิน)</summary>
        static HashSet<(int x, int y)> WalkFrom(SurfaceMap map, int x, int y)
        {
            var seen = new HashSet<(int x, int y)> { (x, y) };
            var next = new Queue<(int x, int y)>(seen);
            while (next.Count > 0)
            {
                (int x, int y) at = next.Dequeue();
                foreach ((int x, int y) step in new[] { (at.x + 1, at.y), (at.x - 1, at.y), (at.x, at.y + 1), (at.x, at.y - 1) })
                {
                    bool inside = step.x >= 0 && step.y >= 0 && step.x < map.Size && step.y < map.Size;
                    if (inside && map.At(step.x, step.y).Walkable && seen.Add(step)) next.Enqueue(step);
                }
            }

            return seen;
        }

        [Test]
        public void TheVillageIsALargePartOfTheMap_NotASpeck()
        {
            SurfaceConfig config = Land();
            SurfaceMap map = Village(FirstSeed);
            int village = 0;
            for (int y = 0; y < map.Size; y++)
                for (int x = 0; x < map.Size; x++)
                    if (map.IsInVillage(x, y)) village++;

            double share = village / (double)(map.Size * map.Size);
            Assert.That(share, Is.GreaterThanOrEqualTo(0.19), "รัศมีหมู่บ้านให้ที่น้อยเกินไป ผู้เล่นบอกว่าหมู่บ้านเล็ก");
            Assert.That(config.village.houses, Is.GreaterThanOrEqualTo(8), "บ้านชาวบ้านต้องมากพอให้หมู่บ้านมีเรื่องเล่า");
            Assert.That(config.field.width * config.field.height, Is.GreaterThanOrEqualTo(150), "แปลงผักต้องใหญ่พอกับบ้านสิบหลัง");
        }

        // ---- ใต้ดิน: ต้องเป็นโพรงในหิน ไมใช่ลานโล่ง ----

        [Test]
        public void TheUndergroundIsMostlyRockWithPassages()
        {
            UndergroundConfig config = Cave();
            for (long seed = 0; seed < 3; seed++)
            {
                var map = new UndergroundMap(config, seed);
                int blocked = 0, total = 0;
                for (int y = -120; y <= 120; y += 2)
                    for (int x = -120; x <= 120; x += 2)
                    {
                        double distance = Math.Sqrt((double)x * x + (double)y * y);
                        if (distance < config.safeRadius + 4 || distance > 120) continue;
                        total++;
                        MacroTile tile = map.TileAt(x, y);
                        // หัวข้อ 13.1: ก้อนแร่บนพื้นก็เดินผ่านไม่ได้ จึงนับรวมกับผนัง
                        if (tile.Terrain == TerrainKind.Rock || tile.Ore != MacroTile.None) blocked++;
                    }

                Assert.That(blocked / (double)total, Is.GreaterThanOrEqualTo(0.52), "seed " + seed + ": ทึบไปน้อยไป ใต้ดินจะกลายเป็นลานโล่ง");
            }
        }

        [Test]
        public void TheClearingAtTheStairsIsSmallAndPassagesAreNarrow()
        {
            UndergroundConfig config = Cave();
            Assert.That(config.safeRadius, Is.LessThanOrEqualTo(5), "ลานโล่งรอบบันไดต้องเล็กพอกับห้องเดียว ไม่งั้นลงมาแล้วรู้สึกปลอดภัยทันที");
            Assert.That(config.route.halfWidth, Is.EqualTo(1), "ทางเดินหลักต้องแคบ กล้องถึงจะอึดอัดและเสียงจากมุมเดิมยังทำงานได้");

            var map = new UndergroundMap(config, FirstSeed);
            Assert.That(map.TileAt(0, 0).Terrain, Is.EqualTo(TerrainKind.Floor));
            Assert.That(map.TileAt(config.safeRadius + 2, 0).Terrain != TerrainKind.Floor || map.TileAt(0, config.safeRadius + 2).Terrain != TerrainKind.Floor, Is.True,
                "เกินลานปลอดภัยแล้วต้องมีหินมาบังสายตา");
        }

        [Test]
        public void TheCaveIsDarkAndTheLanternReachesOnlyAFewTiles()
        {
            CameraConfig camera = Cam();
            float ambient = (camera.underground.red + camera.underground.green + camera.underground.blue) / 3f;
            Assert.That(ambient, Is.LessThan(0.4f), "แสงพื้นฐานของโพรงต้องต่ำกว่า 0.4 ผู้เล่นถึงจะบอกว่ามันมืด");
            Assert.That(ambient, Is.GreaterThan(camera.lantern.radius * 0f + Alive().darkness.blackout), "ตะเกียงยังต้องสว่างกว่าตอนไฟดับ");
            Assert.That(camera.lantern.radius, Is.LessThanOrEqualTo(6f), "ตะเกียงส่องไกลเกิน 6 ช่องจะเห็นทั้งห้อง แล้วไม่เหลืออะไรให้กลัว");
            Assert.That(camera.lanternAtNight, Is.True, "กลางคืนบนดินก็ต้องใช้ตะเกียงเหมือนกัน");
        }

        [Test]
        public void DepthStealsTheLightAndTheLampBurns()
        {
            SurvivalConfig config = Alive();
            Assert.That(config.darkness.deepFactor, Is.GreaterThanOrEqualTo(0.4), "ยิ่งลึกต้องมืดลงอย่างน้อย 40% ของแสงพื้นฐาน");
            Assert.That(config.lamp.burnPerMinute, Is.GreaterThan(12), "เชื้อเพลิงต้องหมดเร็วพอให้ผู้เล่นนับทางกลับ");
            Assert.That(config.darkness.blackout, Is.LessThan(config.darkness.lightSafe), "ไฟดับต้องต่ำกว่าเส้นที่เกมถือว่าปลอดภัย ไม่งั้นไม่มีอะไรกดดัน");
            Assert.That(config.dread.perMinute, Is.GreaterThan(config.dread.calmPerMinute * 0.6f), "ความระแวงต้องสะสมทันพอที่ผู้เล่นรู้สึกก่อนจะมืดจัด");
        }

        /// <summary>สูตรเดียวกับ PlayMap.PlaceLightAtDepth ใน Game layer วางไว้ที่นี่เพื่อวัดว่า config ให้ผลจริง</summary>
        static float LightAtDepth(CameraConfig camera, SurvivalConfig config, float depth)
        {
            float ambient = (camera.underground.red + camera.underground.green + camera.underground.blue) / 3f;
            return ambient * (1 - depth * (1 - config.darkness.deepFactor));
        }

        [Test]
        public void ADeepCornerIsDarkerThanTheStairsAndEventuallyNeedsALamp()
        {
            CameraConfig camera = Cam();
            SurvivalConfig config = Alive();

            Assert.That(LightAtDepth(camera, config, 0f), Is.GreaterThan(LightAtDepth(camera, config, 0.9f)), "ก้นโพรงต้องมืดกว่าปากโพรง");
            Assert.That(LightAtDepth(camera, config, 0.5f), Is.LessThan(config.darkness.lightSafe),
                "แค่ครึ่งทางก็เข้าเงื่อนไขมืดจัดแล้ว ผู้เล่นต้องพึ่งตะเกียง ไม่ใช่พึ่งตา");
            Assert.That(LightAtDepth(camera, config, 1f), Is.GreaterThan(config.darkness.blackout), "มืดสุดก็ยังต้องมีแสงเหลือให้มองเห็นก้อนหิน");
        }
    }
}
