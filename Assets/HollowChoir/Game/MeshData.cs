using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HollowChoir.Game
{
    /// <summary>ข้อมูล mesh ที่เตรียมบน thread อื่นได้ แล้วค่อยเปลี่ยนเป็น Mesh บน main thread</summary>
    public sealed class MeshData
    {
        public readonly List<Vector3> Vertices = new List<Vector3>();
        /// <summary>alpha 255 = โปร่งได้เมื่อบังตัวละคร, 0 = ทึบเสมอ</summary>
        public readonly List<Color32> Colors = new List<Color32>();
        public readonly List<int> Triangles = new List<int>();
        /// <summary>ว่าง = mesh ที่ไม่ใช้ภาพ</summary>
        public readonly List<Vector2> Uvs = new List<Vector2>();

        /// <summary>สี่เหลี่ยมหนึ่งแผ่น จุดเรียงตามเข็มนาฬิกาเมื่อมองจากด้านหน้า</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 color)
        {
            int first = Vertices.Count;
            Vertices.Add(a);
            Vertices.Add(b);
            Vertices.Add(c);
            Vertices.Add(d);
            for (int i = 0; i < 4; i++) Colors.Add(color);
            Triangles.Add(first);
            Triangles.Add(first + 1);
            Triangles.Add(first + 2);
            Triangles.Add(first);
            Triangles.Add(first + 2);
            Triangles.Add(first + 3);
        }

        /// <summary>ภาพจาก atlas บนระนาบ xy ที่ด้านหน้าหันไปทาง -z ห้ามปนกับแผ่นที่ไม่มีภาพใน mesh เดียวกัน</summary>
        /// <param name="position">ตำแหน่งในฉากของจุดอ้างอิงของภาพ</param>
        /// <param name="canFade">true = โปร่งได้เมื่อบังตัวละคร</param>
        public void Sprite(PixelSprite sprite, Vector3 position, bool canFade)
        {
            const float unit = PixelArt.PixelsPerUnit;
            float left = position.x - sprite.AnchorX / unit, right = left + sprite.Width / unit;
            float top = position.y + sprite.AnchorY / unit, bottom = top - sprite.Height / unit;
            Quad(new Vector3(left, bottom, position.z), new Vector3(left, top, position.z), new Vector3(right, top, position.z), new Vector3(right, bottom, position.z), sprite, canFade);
        }

        /// <summary>
        /// ภาพยืนที่ตั้งฉากกับพื้นในโลกสามมิติ กล้อง iso มองมาจากทาง -x, -z จึงต้องวางตามแนวขวาของจอ
        /// เรียงจุดตามเข็มนาฬิกาเมื่อมองจากด้านหน้าเหมือน Sprite ไม่อย่างนั้น Unity จะ cull ทิ้ง
        /// </summary>
        /// <param name="position">จุดที่จุดอ้างอิงของภาพจะไปวาง</param>
        /// <param name="right">แกนไปทางขวาของจอในแนวราบ ตั้งฉากกับทิศที่กล้องมอง</param>
        /// <param name="width">ความกว้างจริงของภาพ เท่านี้คูณกับอัตราส่วนภาพ</param>
        /// <param name="height">ความสูงจริงของภาพ รวมการยืดชดเชยมุมก้มของกล้องแล้ว</param>
        public void Billboard(PixelSprite sprite, Vector3 position, Vector3 right, float width, float height, bool canFade)
        {
            if (width <= 0 || height <= 0 || sprite.Width <= 0 || sprite.Height <= 0) return;
            // จุดอ้างอิงวัดจากมุมบนซ้ายของภาพ ลากกรอบภาพออกมาจากตำแหน่งที่จุดอ้างอิงไปยืน
            Vector3 side = right * (sprite.AnchorX / (float)sprite.Width * width);
            Vector3 bottom = position - side + Vector3.up * (sprite.AnchorY / (float)sprite.Height * height - height);
            Vector3 top = bottom + Vector3.up * height;
            Quad(bottom, top, top + right * width, bottom + right * width, sprite, canFade);
        }

        /// <summary>แผ่นภาพสี่เหลี่ยม จุดเรียงตามเข็มนาฬิกาเมื่อมองจากด้านหน้า</summary>
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, PixelSprite sprite, bool canFade)
        {
            const float atlas = PixelArt.AtlasSize;
            // หดเข้าเล็กน้อย ขอบภาพจึงไม่ดึงพิกเซลของภาพข้าง ๆ มา
            const float inset = 1 / 64f;
            float u0 = (sprite.X + inset) / atlas, u1 = (sprite.X + sprite.Width - inset) / atlas;
            float v0 = 1 - (sprite.Y + sprite.Height - inset) / atlas, v1 = 1 - (sprite.Y + inset) / atlas;

            Quad(a, b, c, d, new Color32(255, 255, 255, canFade ? (byte)255 : (byte)0));
            Uvs.Add(new Vector2(u0, v0));
            Uvs.Add(new Vector2(u0, v1));
            Uvs.Add(new Vector2(u1, v1));
            Uvs.Add(new Vector2(u1, v0));
        }

        /// <summary>แผ่นราบหงายขึ้น</summary>
        public void Flat(float x0, float z0, float x1, float z1, float y, Color32 color)
        {
            Quad(new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0), color);
        }

        /// <summary>แผ่นตั้งหันไปทาง -x</summary>
        public void SideX(float x, float z0, float z1, float y0, float y1, Color32 color)
        {
            Quad(new Vector3(x, y0, z1), new Vector3(x, y1, z1), new Vector3(x, y1, z0), new Vector3(x, y0, z0), color);
        }

        /// <summary>แผ่นตั้งหันไปทาง -z</summary>
        public void SideZ(float z, float x0, float x1, float y0, float y1, Color32 color)
        {
            Quad(new Vector3(x0, y0, z), new Vector3(x0, y1, z), new Vector3(x1, y1, z), new Vector3(x1, y0, z), color);
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 }; // chunk ใหญ่มีจุดเกิน 65535 ได้
            mesh.SetVertices(Vertices);
            mesh.SetColors(Colors);
            if (Uvs.Count > 0) mesh.SetUVs(0, Uvs);
            mesh.SetTriangles(Triangles, 0);
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
