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
            mesh.SetTriangles(Triangles, 0);
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
