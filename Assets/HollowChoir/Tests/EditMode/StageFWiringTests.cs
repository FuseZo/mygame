using System;
using System.IO;
using System.Linq;
using HollowChoir.Game;
using HollowChoir.Logging;
using HollowChoir.World;
using NUnit.Framework;
using UnityEngine;

namespace HollowChoir.Tests
{
    /// <summary>
    /// หัวข้อ 10 ขั้น F ส่วนที่ต่อกันระหว่างไฟล์: ระบบสุ่มและของตกพื้นต้องมีคนเรียกใช้จริง
    /// เทสต์กลุ่มนี้อ่านไฟล์ source ของชั้นเกม เพราะถ้าลืมต่อสาย ของจะหายไปเงียบ ๆ เหมือนเดิม
    /// </summary>
    public class StageFWiringTests
    {
        static string Source(string file)
        {
            string path = Path.GetFullPath(Path.Combine(Application.streamingAssetsPath, "..", "HollowChoir", "Game", file));
            Assert.That(File.Exists(path), Is.True, "หาไฟล์ไม่พบ: " + path);
            return File.ReadAllText(path);
        }

        [Test]
        public void TheGameLoadsTheLootFileWithTheWorld()
        {
            string loader = Source("UndergroundLoader.cs");
            Assert.That(loader, Does.Contain("TryRead(\"loot.json\", out LootConfig loot)"), "loot.json ต้องถูกโหลดพร้อมแผนที่");
            Assert.That(loader, Does.Contain("new EditedUnderground(world, digging, new LootRules(loot))"), "ตารางของต้องส่งเข้าไปใช้จริง");
        }

        [Test]
        public void DiggingUndergroundHandsTheGroundBagToTheWorld()
        {
            string play = Source("UndergroundPlay.cs");
            Assert.That(play, Does.Contain("_ground.Dig(tile.x, tile.y, ground, tool.tier, Session.Items, Session.Drops)"));
            Assert.That(play, Does.Not.Contain("leave room for"), "กระเป๋าเต็มต้องไม่ห้ามขุดอีก ของต้องตกพื้นแทน");
            Assert.That(play, Does.Contain("RefreshDrops()"), "ของที่ตกพื้นต้องมีคนวาด");
        }

        [Test]
        public void TheSurfaceUsesTheSameGroundForHarvestAndTearingDown()
        {
            string play = Source("SurfacePlay.cs");
            Assert.That(play, Does.Contain("_farm.Do(tile.x, tile.y, Session.Items, Session.Held ?? \"\", Session.Drops)"));
            Assert.That(play, Does.Contain("TryRemove(tile.x, tile.y, Session.Items, out problem, Session.Drops)"));
        }

        [Test]
        public void ThePlayerPicksUpWhatIsOnTheFloor()
        {
            string game = Source("HollowGame.cs");
            Assert.That(game, Does.Contain("_map.CollectDrops()"), "เดินทับแล้วต้องเก็บ");
            Assert.That(game, Does.Contain("_drops = new GroundDrops(_itemRules)"));
            Assert.That(game, Does.Contain("new PlayerBody(spriteMaterial, transform), _drops)"), "สองแผนที่ต้องใช้ของตกพื้นกองเดียวกัน");
            Assert.That(game, Does.Contain("_progress, _survival, _drops)"), "เซฟต้องเก็บของตกพื้นด้วย");
        }

        [Test]
        public void TheOldMagentaFallbackIsStillImpossibleForBlocks()
        {
            // หัวข้อ 10 (playtest) ก้อนที่วางได้ทุก id ใน digging.json ต้องมีสีจริง ไม่ใช่สีของที่ไม่รู้จัก
            DiggingConfig digging = SurfaceTests.Read<DiggingConfig>("digging.json");
            foreach (DiggingConfig.Block block in digging.blocks)
                Assert.That(PlaceholderMeshes.HasLook(block.id), Is.True, "block " + block.id + " ไม่มีสี");

            foreach (ItemKind kind in (ItemKind[])Enum.GetValues(typeof(ItemKind)))
            {
                Color32 tint = PlaceholderMeshes.TintOf(kind);
                Assert.That(tint.g > 0, Is.True, kind + " ได้สีชมพู (magenta) ซึ่งแปลว่า shader หรือตารางสีขาด");
            }
        }
    }
}
