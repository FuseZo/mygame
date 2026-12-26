using System.Collections.Generic;
using HollowChoir.World;
using UnityEngine;

namespace HollowChoir.Game
{
    /// <summary>
    /// วาดแผนที่บนดินทั้งใบเป็นภาพ 2 มิติ หนึ่งหน่วยเท่ากับ 16 พิกเซลของภาพ
    /// ใช้แกน z เรียงว่าอะไรบังอะไร: ยิ่งน้อยยิ่งใกล้จอ
    /// </summary>
    public sealed class SurfaceView
    {
        const int ChunkSize = 16;
        /// <summary>พื้นทุกช่องอยู่หลังวัตถุทุกชิ้น</summary>
        const float GroundDepth = 1000;
        /// <summary>กรอบเป้าหมายอยู่บนพื้นแต่หลังวัตถุ</summary>
        public const float MarkDepth = 700;

        readonly Farm _farm;

        /// <summary>ใช้เลือกสีของกองของที่ตกพื้น เทียบกับแถบของ ต้องตั้งก่อนเรียก RefreshBuilds</summary>
        public ItemRules Rules { get; set; }
        readonly Dictionary<ChunkCoord, MeshFilter> _chunks = new Dictionary<ChunkCoord, MeshFilter>();
        /// <summary>ก้อนที่ผู้เล่นวางไว้ วาดด้วยสีล้วนจึงต้องใช้ material ของบล็อก ไม่ใช่ของภาพ</summary>
        MeshFilter _builds;
        readonly Material _blocks;

        public SurfaceView(Farm farm, Material material, Material blocks, Transform parent)
        {
            _blocks = blocks;
            _farm = farm;
            int first = -SurfaceMap.Scenery / ChunkSize, last = (farm.Map.Size + SurfaceMap.Scenery - 1) / ChunkSize;
            for (int y = first; y <= last; y++)
            {
                for (int x = first; x <= last; x++)
                {
                    var chunk = new ChunkCoord(x, y);
                    _chunks.Add(chunk, UndergroundView.CreateObject("Surface " + chunk, Chunk(farm, chunk).ToMesh("Surface " + chunk), material, parent));
                }
            }

            UndergroundView.CreateObject("Buildings", Buildings(farm.Map).ToMesh("Buildings"), material, parent);
            if (_blocks != null) _builds = UndergroundView.CreateObject("Surface builds", Builds(farm, null, Rules).ToMesh("Surface builds"), _blocks, parent);
        }

        /// <summary>วาดใหม่หลังวางหรือรื้อก้อนบนดิน ซึ่งไม่ได้อยู่เป็น chunk เดียวกับพื้น</summary>
        /// <summary>ของที่ตกอยู่บนแผนที่บนดิน เจ้าของตั้งจาก HollowGame</summary>
        public GroundDrops Drops { get; set; }

        /// <summary>ให้วาด mesh ก้อนที่วางไว้ใหม่เมื่อมีการวาง รื้อ หรือของตกพื้นเปลี่ยน</summary>
        public void RefreshBuilds()
        {
            if (_builds == null) return;
            Object.Destroy(_builds.sharedMesh); // Unity ไม่ลบ mesh ให้เอง
            _builds.sharedMesh = Builds(_farm, Drops, Rules).ToMesh(_builds.name);
        }

        /// <summary>
        /// ก้อนที่วางไว้บนดินเป็นสี่เหลี่ยม iso สีล้วน เหมือนกำแพงใต้ดินแต่อยู่ในมุมมองของแผนที่บนดิน
        /// หนึ่งช่องกว้าง 1 หน่วย ฝาบนยกขึ้นตามความสูงของ block
        /// </summary>
        public static MeshData Builds(Farm farm, GroundDrops drops = null, ItemRules rules = null)
        {
            var mesh = new MeshData();
            SurfaceBuilds builds = farm.Placed;
            if (builds != null)

            foreach ((int x, int y) in builds.Positions)
            {
                string id = builds.IdAt(x, y);
                DiggingConfig.Block type = builds.TypeAt(x, y);
                Cube(mesh, x, y, type != null && type.solid ? 0.8f : 0.18f, PlaceholderMeshes.LookOf(id));
            }

            // ของที่ตกอยู่บนพื้นโลก โผล่ใน mesh เดียวกับก้อนที่วางไว้ เพราะใช้สีล้วนเหมือนกัน
            if (drops != null)
                foreach (GroundDrops.Stack stack in drops.Stacks)
                    if (stack.onSurface) GroundDropArt.Over(mesh, stack.x, stack.y, GroundDropArt.TintOf(rules, stack.item), stack.count);
            return mesh;
        }

        /// <summary>
        /// ก้อนหนึ่งช่องในมุมมอง iso กล้องอยู่ด้าน -z หันขึ้นไปตาม +y ของฉาก
        /// ฝาบนต้อง *ยกขึ้น* ตามความสูง ไม่งั้นจะได้แค่แผ่นแบนติดพื้น (อาการที่เจ้าของโปรเจกต์เห็นใน playtest)
        /// จุดทุกแผ่นเรียงตามเข็มนาฬิกาเมื่อมองจากหน้าจอ เหมือน MeshData.Sprite ไม่อย่างนั้น Unity จะ cull ทิ้ง
        /// </summary>
        public static void Cube(MeshData mesh, int x, int y, float height, Color32 color)
        {
            Box(mesh, x, y, x + 1, y + 1, height, color);
        }

        /// <summary>กล่อง iso ที่กว้างกว่าหนึ่งช่องก็ได้ ใช้วาดกองของบนพื้นซึ่งเล็กกว่าหนึ่งช่อง</summary>
        public static void Box(MeshData mesh, float x0, float y0, float x1, float y1, float height, Color32 color)
        {
            Vector3 low = ToScene(x0, y0), right = ToScene(x1, y0), far = ToScene(x1, y1), left = ToScene(x0, y1);
            Vector3 up = new Vector3(0, height, 0);
            Vector3 high = low + up, highRight = right + up, highFar = far + up, highLeft = left + up;

            mesh.Quad(low, left, far, right, Shade(color, 0.4f)); // ตะกอนที่พื้น กันภาพหญ้าโผล่ใต้ก้อน
            mesh.Quad(low, left, highLeft, high, Shade(color, 0.72f)); // ผนังด้านซ้าย (ขอบล่างซ้ายของช่อง)
            mesh.Quad(low, high, highRight, right, Shade(color, 0.52f)); // ผนังด้านขวา (ขอบล่างขวาของช่อง)
            mesh.Quad(high, highLeft, highFar, highRight, color); // ฝาบนที่ยกขึ้นจริง ๆ
        }

        static Color32 Shade(Color32 color, float light)
        {
            return new Color32((byte)(color.r * light), (byte)(color.g * light), (byte)(color.b * light), 255);
        }

        /// <summary>ตำแหน่งในฉากของจุดบนแผนที่ z ใช้เรียงวัตถุ</summary>
        public static Vector3 ToScene(float x, float y)
        {
            return new Vector3(x - y, (x + y) / 2, x + y);
        }

        /// <summary>ช่องที่อยู่ตรงจุดนี้ของฉาก</summary>
        public static Vector2Int TileAt(float sceneX, float sceneY)
        {
            return new Vector2Int(Mathf.FloorToInt(sceneY + sceneX / 2), Mathf.FloorToInt(sceneY - sceneX / 2));
        }

        /// <summary>วาดใหม่หลังช่องนี้เปลี่ยน</summary>
        public void Refresh(int x, int y)
        {
            Rebuild(ChunkCoord.Containing(x, y, ChunkSize));
        }

        public void RefreshAll()
        {
            foreach (ChunkCoord chunk in _chunks.Keys) Rebuild(chunk);
        }

        void Rebuild(ChunkCoord chunk)
        {
            MeshFilter view = _chunks[chunk];
            Object.Destroy(view.sharedMesh); // Unity ไม่ลบ mesh ให้เอง
            view.sharedMesh = Chunk(_farm, chunk).ToMesh(view.name);
        }

        public static MeshData Chunk(Farm farm, ChunkCoord chunk)
        {
            var mesh = new MeshData();
            for (int y = chunk.Y * ChunkSize; y < (chunk.Y + 1) * ChunkSize; y++)
            {
                for (int x = chunk.X * ChunkSize; x < (chunk.X + 1) * ChunkSize; x++)
                {
                    TileVariant tile = farm.Map.At(x, y).Tile;
                    Soil soil = farm.SoilAt(x, y);
                    Vector3 corner = ToScene(x, y), middle = ToScene(x + 0.5f, y + 0.5f);
                    mesh.Sprite(PixelArt.Ground(tile, soil), new Vector3(corner.x, corner.y, GroundDepth + corner.z), false);

                    // ของบนพื้นวางตามมุมใกล้จอ แต่เรียงหน้าหลังตามกลางช่อง
                    corner.z = middle.z;
                    if (soil.Crop != 0) mesh.Sprite(PixelArt.Crop(farm.CropAt(x, y), soil.Growth), corner, false);
                    if (soil.Tilled || farm.Picked.ContainsKey((x, y))) continue;
                    if (PixelArt.Top(tile) is PixelSprite top) mesh.Sprite(top, corner, false);
                    if (PixelArt.Tall(tile) is PixelSprite tall) mesh.Sprite(tall, middle, true);
                }
            }

            return mesh;
        }

        static MeshData Buildings(SurfaceMap map)
        {
            var mesh = new MeshData();
            foreach (SurfaceBuilding building in map.Buildings)
            {
                Vector3 corner = ToScene(building.X, building.Y);
                corner.z += building.Size;
                mesh.Sprite(PixelArt.Building(building), corner, true);
            }

            return mesh;
        }
    }
}
