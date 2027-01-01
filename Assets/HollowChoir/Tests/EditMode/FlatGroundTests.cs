using System.Collections.Generic;
using System.IO;
using HollowChoir.Game;
using HollowChoir.World;
using NUnit.Framework;
using UnityEngine;

namespace HollowChoir.Tests
{
    /// <summary>
    /// ขั้น C1 หัวข้อ 13.1 และ 13.10: โลกต้องไม่ถูกประกอบจากก้อน
    /// พื้นหนึ่งช่อง = แผ่นราบแผ่นเดียว วัตถุที่ทุบได้ (boulder, แร่) ยืนเป็นภาพประกอบ ไม่ใช่กล่องที่ยกขึ้น
    /// ผนังถ้ำยังเป็นผืนที่ยกขึ้นได้ แต่ต้องเรียบเป็นผืนเดียว ไม่เป็นตารางก้อน
    /// </summary>
    public class FlatGroundTests
    {
        const long Seed = 20261223;
        const int PackRows = 256; // ครึ่งบนของ atlas คือช่องของแพ็ก ครึ่งล่างคือภาพที่ปั้นเองใน build_atlas.py
        static readonly Standing Frame = Standing.From(45f, 1f, 1f);
        /// <summary>วัตถุหนึ่งช่องที่เจ้าของเลือกภาพไว้แล้ว (docs/proposals/object-tiles.md)</summary>
        static readonly string[] Sprited = { "boulder", "copper", "iron", "echo_crystal" };
        /// <summary>วัตถุที่ยังไม่มีภาพ จึงยังเป็นกล่องสี ต้องเสนอภาพก่อนถึงจะย้ายมาได้</summary>
        static readonly string[] StillBoxes = { "supply_crate", "choir_statue", "tank_wreck", "sunken_bell", "giant_mushroom", "rift_eye", "hanging_house" };

        ViewConfig _before;

        [SetUp]
        public void SetUp()
        {
            _before = ViewSettings.Config;
            ViewSettings.Use(new ViewConfig());
        }

        [TearDown]
        public void TearDown()
        {
            ViewSettings.Use(_before);
        }

        // ---------- ตารางภาพ ----------

        [Test]
        public void EveryObjectInTheShippedTileSetHasAChosenLook()
        {
            // หัวข้อ 13.1: สิ่งที่ทุบได้ต้องมองออกจากระยะว่าเป็นอะไร ตกตารางทั้งภาพยืนและสีไม่ได้
            UndergroundWorld world = UndergroundPlayTests.ShippedWorld(Seed);
            var missing = new List<string>();
            var checkedIds = new HashSet<string>();
            for (int i = 0; i < world.Tiles.Count; i++)
            {
                TileVariant tile = world.Tiles[i];
                if (!tile.IsObject || !checkedIds.Add(tile.Id)) continue;
                if (!PlaceholderMeshes.HasObjectLook(tile.Id)) missing.Add(tile.Id);
            }

            Assert.That(missing, Is.Empty, "วัตถุที่ไม่มีทั้งภาพยืนและสี: " + string.Join(",", missing));
            Assert.That(checkedIds.Count, Is.GreaterThan(1), "ต้องตรวจเจอวัตถุในไฟล์จริง");
        }

        [Test]
        public void TheApprovedObjectsStandAsSprites()
        {
            foreach (string id in Sprited)
            {
                Assert.That(PixelArt.HasUndergroundObject(id), Is.True, id + " ต้องมีภาพยืนตามตารางที่เจ้าของยืนยันไว้");
                PixelSprite? sprite = PixelArt.UndergroundObject(id);
                Assert.That(sprite.HasValue, Is.True, id);
                Assert.That(sprite.Value.AnchorX * 2, Is.EqualTo(sprite.Value.Width), id + " ต้องวางกึ่งกลางก้อนไว้บนกลางช่อง");
                Assert.That(sprite.Value.AnchorY * 4, Is.EqualTo(sprite.Value.Height * 3), id + " ต้องวัดจุดอ้างอิงที่กลางฐานของก้อน");
            }
        }

        [Test]
        public void ObjectsWithoutArtAreStillBoxesForNow()
        {
            // จดไว้ให้ชัดว่ายังไม่เสร็จ: วัตถุที่ยังไม่มีภาพต้องคงเป็นกล่องสีไว้ ไม่ใช่หายไปจากฉาก
            foreach (string id in StillBoxes)
            {
                Assert.That(PixelArt.UndergroundObject(id), Is.Null, id + " ยังไม่มีภาพยืน ถ้าจะเพิ่มต้องเสนอเจ้าของก่อน");
                Assert.That(PlaceholderMeshes.HasObjectLook(id), Is.True, id + " ต้องยังเลือกสีกล่องไว้ ไม่งั้นจะได้สีชมพูไม่รู้จัก");
                Assert.That(PlaceholderMeshes.StandsAsSprite(new GroundTile(new MacroTile(TerrainKind.Floor, 0, 0, MacroTile.None), FindTile(id), null)), Is.False, id);
            }
        }

        [Test]
        public void SpriteCellsDoNotCollideAndComeFromThePackRows()
        {
            var rects = new List<PixelSprite>();
            foreach (string id in Sprited)
            {
                PixelSprite sprite = PixelArt.UndergroundObject(id).Value;
                Assert.That(sprite.X, Is.GreaterThanOrEqualTo(0), id);
                Assert.That(sprite.Y, Is.GreaterThanOrEqualTo(0), id);
                Assert.That(sprite.X + sprite.Width, Is.LessThanOrEqualTo(PixelArt.AtlasSize), id);
                Assert.That(sprite.Y + sprite.Height, Is.LessThanOrEqualTo(PackRows), id + " ต้องอยู่ในช่องของแพ็ก ไม่ใช่พื้นที่ภาพที่ปั้นเอง");
                rects.Add(sprite);
            }

            for (int i = 0; i < rects.Count; i++)
                for (int j = i + 1; j < rects.Count; j++)
                    Assert.That(Overlaps(rects[i], rects[j]), Is.False, "ภาพยืนสองชนิดทับกันใน atlas: " + Sprited[i] + " กับ " + Sprited[j]);
        }

        [Test]
        public void TheRecolouredOresDoNotReuseTheirSourceTile()
        {
            // ช่อง 82-84 คือไทล์ 64, 62, 68 ของแพ็กที่ recolor แล้ว ถ้าเขียนทับไทล์ต้นฉบับ พื้นกับกำแพงที่ใช้ช่องนั้นจะพัง
            Assert.That(CellOf("copper"), Is.Not.EqualTo(64));
            Assert.That(CellOf("iron"), Is.Not.EqualTo(62));
            Assert.That(CellOf("echo_crystal"), Is.Not.EqualTo(68));
            Assert.That(CellOf("boulder"), Is.EqualTo(65), "boulder ใช้สีเดิมของแพ็ก คือช่อง 65");
        }

        // ---------- ผลต่อ mesh ----------

        [Test]
        public void OneCellIsOneFlatSheetEvenForAnObject()
        {
            GroundTile[] tiles;
            MeshData floor = Chunk(out tiles);
            List<(int x, int y)> cells = StandingCells(tiles);
            Assert.That(cells, Is.Not.Empty, "chunk (0,0) ของ seed นี้ต้องมีวัตถุที่กลายเป็นภาพยืน ไม่งั้นเทสต์ไม่ได้อะไร");
            foreach ((int x, int y) in cells)
                Assert.That(TopHeight(floor, x, y), Is.EqualTo(0f), "ช่องวัตถุที่ (" + x + ", " + y + ") ต้องราบกับพื้น");
        }

        [Test]
        public void RaisingTheObjectHeightInTheFileNoLongerExtrudesObjects()
        {
            // พิสูจน์ว่าความแบนเป็นเรื่องโครงสร้าง ไม่ใช่เพราะไฟล์ตั้งวัตถุไว้เตี้ย
            GroundTile[] tiles;
            Chunk(out tiles);
            List<(int x, int y)> cells = StandingCells(tiles);
            EditedUnderground ground = ShippedGround();
            var coord = new ChunkCoord(0, 0);

            ViewSettings.Use(new ViewConfig { objectHeight = 5f });
            MeshData floor = PlaceholderMeshes.Chunk(ground, coord, tiles);
            foreach ((int x, int y) in cells)
                Assert.That(TopHeight(floor, x, y), Is.EqualTo(0f), "objectHeight ต้องไม่ยกพื้นของช่องที่มีภาพยืนอีก");
        }

        [Test]
        public void EveryStandingObjectGetsExactlyOneBillboardInItsOwnCell()
        {
            GroundTile[] tiles;
            Chunk(out tiles);
            int size = Side(tiles);
            List<(int x, int y)> cells = StandingCells(tiles);
            MeshData sprites = PlaceholderMeshes.Standing(tiles, size, Frame);

            Assert.That(sprites.Vertices.Count, Is.EqualTo(cells.Count * 4), "ภาพยืนต้องมาครบทุกช่องที่มีวัตถุ");
            Assert.That(sprites.Uvs.Count, Is.EqualTo(cells.Count * 4), "แผ่นภาพต้องมี uv ทุกมุม");
            foreach ((int x, int y) in cells)
            {
                Assert.That(HasSpriteCentre(sprites, x, y), Is.True, "ไม่มีภาพยืนที่กลางช่อง (" + x + ", " + y + ")");
                Assert.That(tiles[y * size + x].Tile.Solid, Is.True, "วัตถุที่ทุบได้ต้องยังเดินผ่านไม่ได้เหมือนเดิม");
            }
        }

        [Test]
        public void BillboardsFaceTheCameraAndStandUp()
        {
            // แกนกว้างของภาพต้องตั้งฉากกับทิศที่กล้อง iso มอง (sin yaw, 0, cos yaw) ไม่งั้นภาพจะเอียงเหมือนถูกบิด
            GroundTile[] tiles;
            Chunk(out tiles);
            MeshData sprites = PlaceholderMeshes.Standing(tiles, Side(tiles), Frame);
            Assert.That(sprites.Vertices.Count, Is.GreaterThan(0));
            Vector3 view = new Vector3(0.7071068f, 0f, 0.7071068f);
            for (int quad = 0; quad * 4 + 3 < sprites.Vertices.Count; quad++)
            {
                Vector3 a = sprites.Vertices[quad * 4], b = sprites.Vertices[quad * 4 + 1], c = sprites.Vertices[quad * 4 + 2], d = sprites.Vertices[quad * 4 + 3];
                float depth = Vector3.Dot(a, view);
                Assert.That(Vector3.Dot(b, view), Is.EqualTo(depth).Within(0.001f), "ภาพต้องอยู่บนระนาบเดียวกันทั้งสี่มุม");
                Assert.That(Vector3.Dot(c, view), Is.EqualTo(depth).Within(0.001f));
                Assert.That(Vector3.Dot(d, view), Is.EqualTo(depth).Within(0.001f));
                Assert.That(b.y, Is.GreaterThan(a.y), "มุมบนต้องอยู่สูงกว่ามุมล่าง");
                Assert.That(b.x, Is.EqualTo(a.x).Within(0.001f), "ขอบข้างของภาพต้องตั้งตรง");
                Assert.That(b.z, Is.EqualTo(a.z).Within(0.001f), "ขอบข้างของภาพต้องตั้งตรง");
                Assert.That(d.y, Is.EqualTo(a.y).Within(0.001f), "ฐานของภาพต้องขนานพื้น");
            }
        }

        [Test]
        public void TheFloorSheetUnderASpriteIsPaintedAsFloorNotAsObject()
        {
            // พื้นใต้ก้อนต้องเป็นสีของถ้ำ ไม่ใช่สีของก้อน ไม่งั้นจะเห็นเป็นฐานสีจตุรัสโผล่ใต้ภาพ
            GroundTile[] tiles;
            Chunk(out tiles);
            List<(int x, int y)> cells = StandingCells(tiles);
            EditedUnderground ground = ShippedGround();
            var coord = new ChunkCoord(0, 0);
            int size = Side(tiles);

            ViewSettings.Use(new ViewConfig { shading = new ViewConfig.Shading { floor = 1f } });
            MeshData bright = PlaceholderMeshes.Chunk(ground, coord, tiles);
            ViewSettings.Use(new ViewConfig { shading = new ViewConfig.Shading { floor = 0.25f } });
            MeshData dim = PlaceholderMeshes.Chunk(ground, coord, tiles);

            foreach ((int x, int y) in cells)
                Assert.That(QuadColourAt(dim, x, y), Is.Not.EqualTo(QuadColourAt(bright, x, y)),
                    "พื้นที่ (" + x + ", " + y + ") ไม่เปลี่ยนตาม shading.floor แปลว่ายังใช้สีของวัตถุอยู่");
        }

        [Test]
        public void AWallBesideASpriteReachesTheFloor()
        {
            // ถ้าผนังคำนวณจาก "ความสูงที่วาด" ผิด จะเหลือช่องโหว่ระหว่างพื้นกับผนังตรงที่มีวัตถุอยู่ข้าง ๆ
            GroundTile[] tiles;
            MeshData floor = Chunk(out tiles);
            int size = Side(tiles);
            float wall = ViewSettings.Config.wallHeight;
            int found = 0;
            for (int y = 0; y < size; y++)
            {
                for (int x = 1; x < size; x++)
                {
                    if (!PlaceholderMeshes.StandsAsSprite(tiles[y * size + x - 1])) continue;
                    if (PlaceholderLook.DrawnHeightOf(tiles[y * size + x]) <= 0f) continue;
                    found++;
                    Assert.That(WallSideAtFloor(floor, x, y, wall), Is.True,
                        "ผนังที่ (" + x + ", " + y + ") ข้างวัตถุที่กลายเป็นภาพยืน ต้องลงมาแตะพื้น");
                }
            }

            Assert.That(found, Is.GreaterThan(0), "chunk (0,0) ต้องมีผนังติดกับวัตถุที่กลายเป็นภาพยืน ไม่งั้นเทสต์ไม่ได้อะไร");
        }

        [Test]
        public void NoBillboardWithoutAFrame()
        {
            GroundTile[] tiles;
            Chunk(out tiles);
            MeshData sprites = PlaceholderMeshes.Standing(tiles, Side(tiles), new Standing());
            Assert.That(sprites.Vertices.Count, Is.EqualTo(0), "ปิดภาพยืนแล้วต้องไม่เหลือ geometry ของภาพเลย");
        }

        [Test]
        public void TheShippedAtlasIsStillTheSizeTheGameAssumes()
        {
            // uv คำนวณจาก PixelArt.AtlasSize ถ้า atlas ถูกสร้างผิดขนาด ภาพทุกภาพจะเลื่อนไปทั้งแผ่น
            string file = Path.Combine(Application.dataPath, "HollowChoir", "Game", "Resources", "HollowChoirAtlas.png");
            Assert.That(File.Exists(file), Is.True, "atlas ต้องมากับเกม: " + file);
            byte[] head = File.ReadAllBytes(file);
            Assert.That(head.Length, Is.GreaterThan(26));
            Assert.That(head[0], Is.EqualTo(0x89), "ไม่ใช่ไฟล์ PNG");
            Assert.That(ReadInt(head, 16), Is.EqualTo(PixelArt.AtlasSize), "ความกว้างของ atlas");
            Assert.That(ReadInt(head, 20), Is.EqualTo(PixelArt.AtlasSize), "ความสูงของ atlas");
        }

        // ---------- ของช่วยเทสต์ ----------

        static EditedUnderground ShippedGround()
        {
            return DiggingTests.Ground(SurfaceTests.Read<DiggingConfig>("digging.json"));
        }

        /// <summary>mesh พื้นของ chunk (0,0) ในโลก shipped พร้อม tiles ที่ใช้</summary>
        static MeshData Chunk(out GroundTile[] tiles)
        {
            EditedUnderground ground = ShippedGround();
            var coord = new ChunkCoord(0, 0);
            tiles = ground.Apply(ground.World.GenerateChunk(coord));
            return PlaceholderMeshes.Chunk(ground, coord, tiles);
        }

        static int Side(GroundTile[] tiles)
        {
            return (int)Mathf.Round(Mathf.Sqrt(tiles.Length));
        }

        static List<(int x, int y)> StandingCells(GroundTile[] tiles)
        {
            int size = Side(tiles);
            var cells = new List<(int x, int y)>();
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    if (PlaceholderMeshes.StandsAsSprite(tiles[y * size + x])) cells.Add((x, y));
            return cells;
        }

        static TileVariant FindTile(string id)
        {
            UndergroundWorld world = UndergroundPlayTests.ShippedWorld(Seed);
            for (int i = 0; i < world.Tiles.Count; i++)
                if (world.Tiles[i].Id == id) return world.Tiles[i];
            Assert.Fail("ไม่มีวัตถุ " + id + " ใน underground_tiles.json ที่ shipped");
            return null;
        }

        static int CellOf(string id)
        {
            PixelSprite sprite = PixelArt.UndergroundObject(id).Value;
            return sprite.Y / 32 * 16 + sprite.X / 32; // atlas กว้าง 16 ช่อง ช่องละ 32 พิกเซล
        }

        static bool Overlaps(PixelSprite a, PixelSprite b)
        {
            return a.X < b.X + b.Width && b.X < a.X + a.Width && a.Y < b.Y + b.Height && b.Y < a.Y + a.Height;
        }

        /// <summary>ความสูงของฝาบนของช่องนี้ -1 = ไม่มีฝา</summary>
        static float TopHeight(MeshData mesh, int x, int y)
        {
            float found = -1f;
            for (int quad = 0; quad * 4 + 3 < mesh.Vertices.Count; quad++)
            {
                Vector3 a = mesh.Vertices[quad * 4], b = mesh.Vertices[quad * 4 + 1], c = mesh.Vertices[quad * 4 + 2], d = mesh.Vertices[quad * 4 + 3];
                if (a.y != b.y || a.y != c.y || a.y != d.y) continue; // แผ่นตั้ง
                if (a.x != x || a.z != y || c.x != x + 1 || c.z != y + 1) continue; // ไม่ใช่ฝาของช่องนี้
                found = found > a.y ? found : a.y;
            }

            return found;
        }

        /// <summary>มีแผ่นตั้งที่ขอบ x ของช่อง (x, y) ที่ลงมาถึงความสูงศูนย์และยกขึ้นถึง wall หรือเปล่า</summary>
        static bool WallSideAtFloor(MeshData mesh, int x, int y, float wall)
        {
            for (int quad = 0; quad * 4 + 3 < mesh.Vertices.Count; quad++)
            {
                Vector3 a = mesh.Vertices[quad * 4], b = mesh.Vertices[quad * 4 + 1], c = mesh.Vertices[quad * 4 + 2], d = mesh.Vertices[quad * 4 + 3];
                if (a.x != x || b.x != x || c.x != x || d.x != x) continue; // ไม่ใช่แผ่นตั้งที่ขอบนี้
                bool spansRow = (a.z == y && c.z == y + 1) || (a.z == y + 1 && c.z == y);
                if (!spansRow) continue;
                if (Mathf.Min(Mathf.Min(a.y, b.y), Mathf.Min(c.y, d.y)) == 0f && Mathf.Max(a.y, Mathf.Max(b.y, Mathf.Max(c.y, d.y))) >= wall - 0.001f) return true;
            }

            return false;
        }

        static bool HasSpriteCentre(MeshData mesh, int x, int y)
        {
            for (int quad = 0; quad * 4 + 3 < mesh.Vertices.Count; quad++)
            {
                Vector3 a = mesh.Vertices[quad * 4], d = mesh.Vertices[quad * 4 + 3];
                if (Mathf.Abs((a.x + d.x) / 2f - (x + 0.5f)) < 0.001f && Mathf.Abs((a.z + d.z) / 2f - (y + 0.5f)) < 0.001f) return true;
            }

            return false;
        }

        /// <summary>สีของฝาบนที่ราบอยู่กับพื้นของช่องนี้</summary>
        static Color32 QuadColourAt(MeshData mesh, int x, int y)
        {
            for (int quad = 0; quad * 4 + 3 < mesh.Vertices.Count; quad++)
            {
                Vector3 a = mesh.Vertices[quad * 4], c = mesh.Vertices[quad * 4 + 2];
                if (a.y == 0f && a.x == x && a.z == y && c.x == x + 1 && c.z == y + 1) return mesh.Colors[quad * 4];
            }

            return new Color32(0, 0, 0, 0);
        }

        static int ReadInt(byte[] head, int at)
        {
            return (head[at] << 24) | (head[at + 1] << 16) | (head[at + 2] << 8) | head[at + 3];
        }
    }
}
