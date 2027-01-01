using HollowChoir.Game;
using HollowChoir.World;
using NUnit.Framework;
using UnityEngine;

namespace HollowChoir.Tests
{
    /// <summary>
    /// ขั้น C1 หัวข้อ 13.7: ตัวเลขที่ควบคุมการวาดต้องอยู่ใน view.json ไม่ใช่ฝังในโค้ด
    /// เทสต์ต้องพิสูจน์ว่า mesh เปลี่ยนตามค่าในไฟล์จริง ไม่ใช่แค่เช็กว่ามีไฟล์อยู่
    /// </summary>
    public class ViewConfigTests
    {
        const long Seed = 20261223;

        ViewConfig _before;

        [SetUp]
        public void SetUp()
        {
            _before = ViewSettings.Config;
        }

        [TearDown]
        public void TearDown()
        {
            ViewSettings.Use(_before);
        }

        // ---------- ค่าที่ตั้งไว้กับไฟล์ที่ shipped ----------

        [Test]
        public void TheDefaultsAreTheNumbersTheGameUsedBefore()
        {
            ViewConfig fresh = new ViewConfig();
            // ถ้าใครแก้ค่าเหล่านี้โดยไม่มีเหตุผล ภาพที่เคยเทสต์ไว้ในเกมจะเปลี่ยนเงียบ ๆ
            Assert.That(fresh.wallHeight, Is.EqualTo(1f), "ความสูงผนังเดิมคือ PlaceholderLook.RockHeight");
            Assert.That(fresh.objectHeight, Is.EqualTo(0.6f), "ความสูงวัตถุเดิมคือ PlaceholderLook.ObjectHeight");
            Assert.That(fresh.detailLift, Is.EqualTo(0.01f));
            Assert.That(fresh.lineHalfWidth, Is.EqualTo(0.09f));
            Assert.That(fresh.outlineWidth, Is.EqualTo(0.08f));
            Assert.That(fresh.progressRadius, Is.EqualTo(0.42f));
            Assert.That(fresh.shading.left, Is.EqualTo(0.72f));
            Assert.That(fresh.shading.right, Is.EqualTo(0.52f));
            Assert.That(fresh.shading.floor, Is.EqualTo(0.42f));
            Assert.That(fresh.shading.checker, Is.EqualTo(0.94f));
            Assert.That(fresh.shading.wallShadow, Is.EqualTo(0.35f));
            Assert.That(fresh.Validate(), Is.Empty);
        }

        [Test]
        public void TheShippedFileLoadsAndTheRendererUsesIt()
        {
            Assert.That(ViewSettings.TryLoad(), Is.True, "view.json ต้องอ่านได้จาก StreamingAssets/Config");
            Assert.That(ViewSettings.Config.Validate(), Is.Empty);
            Assert.That(PlaceholderLook.RockHeight, Is.EqualTo(ViewSettings.Config.wallHeight));
            Assert.That(PlaceholderLook.ObjectHeight, Is.EqualTo(ViewSettings.Config.objectHeight));
        }

        [Test]
        public void BadNumbersFallBackInsteadOfBreakingThePicture()
        {
            Assert.That(ViewSettings.Use(new ViewConfig { wallHeight = -3f }), Is.False, "ความสูงติดลบใช้ไม่ได้");
            Assert.That(ViewSettings.Config.wallHeight, Is.EqualTo(new ViewConfig().wallHeight), "ต้องกลับมาใช้ค่า default");

            Assert.That(ViewSettings.Use(new ViewConfig { lineHalfWidth = 0f }), Is.False, "แนวที่กว้างศูนย์วาดไม่ได้");
            Assert.That(ViewSettings.Use(new ViewConfig { shading = new ViewConfig.Shading { left = 1.8f } }), Is.False, "ตัวคูณแสงมากกว่า 1 คือสีขาวตัน");
            Assert.That(ViewSettings.Use(null), Is.False, "ไม่มี config ก็ต้องวาดต่อได้ด้วยค่า default");
            Assert.That(ViewSettings.Config.shading.left, Is.EqualTo(new ViewConfig().shading.left));
        }

        [Test]
        public void EveryFieldHasABound()
        {
            Assert.That(Problems(new ViewConfig { wallHeight = 40f }), Does.Contain("wallHeight"));
            Assert.That(Problems(new ViewConfig { objectHeight = -1f }), Does.Contain("objectHeight"));
            Assert.That(Problems(new ViewConfig { detailLift = 0.9f }), Does.Contain("detailLift"));
            Assert.That(Problems(new ViewConfig { outlineWidth = 2f }), Does.Contain("outlineWidth"));
            Assert.That(Problems(new ViewConfig { progressRadius = 0f }), Does.Contain("progressRadius"));
            Assert.That(Problems(new ViewConfig { shading = new ViewConfig.Shading { checker = 0f } }), Does.Contain("shading.checker"));
            Assert.That(Problems(new ViewConfig { shading = new ViewConfig.Shading { wallShadow = -1f } }), Does.Contain("shading.wallShadow"));
        }

        // ---------- ตัวเลขต้องขับ mesh จริง ----------

        [Test]
        public void TheWallHeightInTheFileIsTheHeightInTheMesh()
        {
            EditedUnderground ground = ShippedGround();
            var coord = new ChunkCoord(0, 0);
            GroundTile[] tiles = ground.Apply(ground.World.GenerateChunk(coord));

            ViewSettings.Use(new ViewConfig());
            MeshData shipped = PlaceholderMeshes.Chunk(ground, coord, tiles);
            float raised = HighestPoint(shipped);
            Assert.That(raised, Is.GreaterThan(0f), "chunk ของโลกจริงต้องมีผนังหินที่ยกขึ้น");
            Assert.That(raised, Is.EqualTo(1f), "ไฟล์ shipped ตั้งผนังไว้หนึ่งช่อง");

            ViewSettings.Use(new ViewConfig { wallHeight = raised * 2f });
            MeshData taller = PlaceholderMeshes.Chunk(ground, coord, tiles);
            Assert.That(HighestPoint(taller), Is.EqualTo(raised * 2f).Within(0.001f), "ความสูงผนังต้องมาจากไฟล์ ไม่ใช่ const ในโค้ด");
            Assert.That(taller.Vertices.Count, Is.EqualTo(shipped.Vertices.Count), "เปลี่ยนความสูงไม่ควรมีแผ่นเพิ่มหรือหาย");
        }

        [Test]
        public void TheShadingNumbersDriveTheSideColours()
        {
            EditedUnderground ground = ShippedGround();
            var coord = new ChunkCoord(0, 0);
            GroundTile[] tiles = ground.Apply(ground.World.GenerateChunk(coord));

            ViewSettings.Use(new ViewConfig { shading = new ViewConfig.Shading { left = 1f, right = 1f, floor = 1f, checker = 1f, wallShadow = 1f } });
            MeshData bright = PlaceholderMeshes.Chunk(ground, coord, tiles);
            ViewSettings.Use(new ViewConfig { shading = new ViewConfig.Shading { left = 0.2f, right = 0.1f, floor = 0.3f, checker = 0.4f, wallShadow = 0.5f } });
            MeshData dim = PlaceholderMeshes.Chunk(ground, coord, tiles);

            Assert.That(dim.Colors, Is.Not.EqualTo(bright.Colors), "ต้องไม่มีการคูณแสงฝังอยู่ในโค้ด");
            Assert.That(Distinct(dim.Colors), Is.GreaterThan(1), "ถ้าทุกด้านสว่างเท่ากันหมด จะไม่เหลือความลึกในภาพเลย");
        }

        [Test]
        public void TheRaisedSurfaceDoesNotUseTheFloorChecker()
        {
            // ผิวที่ยกขึ้นต้องเรียบเป็นผืนเดียว ไม่งั้นกำแพงถ้ำอ่านเป็นก้อนสี่เหลี่ยมเรียงกัน ซึ่งเป็นสิ่งที่ขั้น C1 จะแก้
            EditedUnderground ground = ShippedGround();
            var coord = new ChunkCoord(0, 0);
            GroundTile[] tiles = ground.Apply(ground.World.GenerateChunk(coord));

            ViewSettings.Use(new ViewConfig { shading = new ViewConfig.Shading { checker = 0.2f } });
            MeshData strong = PlaceholderMeshes.Chunk(ground, coord, tiles);
            ViewSettings.Use(new ViewConfig { shading = new ViewConfig.Shading { checker = 1f } });
            MeshData none = PlaceholderMeshes.Chunk(ground, coord, tiles);

            float height = HighestPoint(none);
            Assert.That(RaisedTopColours(strong, height), Is.EqualTo(RaisedTopColours(none, height)), "ลายตารางต้องใช้กับพื้นเท่านั้น");
            Assert.That(Distinct(strong.Colors), Is.Not.EqualTo(Distinct(none.Colors)), "ลายตารางต้องยังทำงานอยู่กับพื้น");
        }

        // ---------- ของช่วยเทสต์ ----------

        static string Problems(ViewConfig config)
        {
            return string.Join(" | ", config.Validate());
        }

        static EditedUnderground ShippedGround()
        {
            return DiggingTests.Ground(SurfaceTests.Read<DiggingConfig>("digging.json"));
        }

        static float HighestPoint(MeshData mesh)
        {
            float top = 0f;
            foreach (Vector3 point in mesh.Vertices) top = Mathf.Max(top, point.y);
            return top;
        }

        static int Distinct(System.Collections.Generic.List<Color32> colours)
        {
            var seen = new System.Collections.Generic.HashSet<Color32>();
            for (int i = 0; i < colours.Count; i += 4) seen.Add(colours[i]);
            return seen.Count;
        }

        /// <summary>สีของฝาบนที่ยกขึ้น (แผ่นราบที่มุมทั้งสี่อยู่สูงเท่ากันที่ความสูงของผนัง)</summary>
        static string RaisedTopColours(MeshData mesh, float height)
        {
            var seen = new System.Collections.Generic.HashSet<Color32>();
            for (int quad = 0; quad * 4 + 3 < mesh.Vertices.Count; quad++)
            {
                Vector3 a = mesh.Vertices[quad * 4], b = mesh.Vertices[quad * 4 + 1], c = mesh.Vertices[quad * 4 + 2], d = mesh.Vertices[quad * 4 + 3];
                if (Mathf.Abs(a.y - height) > 0.001f || b.y != a.y || c.y != a.y || d.y != a.y) continue;
                if (a.x == b.x || a.z == b.z) continue; // แผ่นตั้ง ไม่ใช่ฝาบน
                seen.Add(mesh.Colors[quad * 4]);
            }

            var sorted = new System.Collections.Generic.List<int>();
            foreach (Color32 colour in seen) sorted.Add(colour.r * 65536 + colour.g * 256 + colour.b);
            sorted.Sort();
            return string.Join(",", sorted);
        }
    }
}
