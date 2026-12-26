using System.Collections.Generic;
using System.Linq;
using HollowChoir.World;
using UnityEngine;

namespace HollowChoir.Game
{
    /// <summary>
    /// วาดของที่ตกอยู่บนพื้น (หัวข้อ 10 ขั้น F) เป็นก้อนเล็กกลางช่อง สีเดียวกับที่แถบของใช้
    /// สองแผนที่ใช้ระบบพิกัดต่างกัน จึงมีสองคำสั่งวาด แต่ใช้ขนาดและสีชุดเดียวกัน
    /// </summary>
    public static class GroundDropArt
    {
        /// <summary>ครึ่งความกว้างของกองของเป็นจำนวนช่อง เกินครึ่งช่องจะดูเหมือนปิดทางเดิน</summary>
        public const float MaxHalfSize = 0.24f;

        /// <summary>ความสูงของกองของ เตี้ยกว่าก้อนที่ผู้เล่นวางไว้เสมอ จึงไม่สับสนกัน</summary>
        public const float Height = 0.22f;

        /// <summary>ยิ่งมีหลายชิ้นในกองยิ่งโตขึ้น แต่ไม่เกินครึ่งช่อง</summary>
        public static float WidthOf(int count)
        {
            return Mathf.Min(MaxHalfSize, 0.1f + Mathf.Max(1, count) * 0.02f);
        }

        /// <summary>ก้อนของในพิกัดช่องของแผนที่ใต้ดิน หนึ่งหน่วยฉากเท่ากับหนึ่งช่อง</summary>
        public static void Under(MeshData mesh, int x, int y, Color32 tint, int count)
        {
            float g = WidthOf(count);
            float x0 = x + 0.5f - g, x1 = x + 0.5f + g, y0 = y + 0.5f - g, y1 = y + 0.5f + g;
            mesh.Flat(x0, y0, x1, y1, Height, tint);
            mesh.SideX(x0, y0, y1, 0, Height, Shade(tint, 0.7f));
            mesh.SideZ(y0, x0, x1, 0, Height, Shade(tint, 0.58f));
        }

        /// <summary>ก้อนของในฉาก iso ของแผนที่บนดิน ใช้กล่องเดียวกับก้อนที่วางไว้ แต่เล็กและเตี้ยกว่า</summary>
        public static void Over(MeshData mesh, int x, int y, Color32 tint, int count)
        {
            float g = WidthOf(count);
            SurfaceView.Box(mesh, x + 0.5f - g, y + 0.5f - g, x + 0.5f + g, y + 0.5f + g, Height, Shade(tint, 0.86f));
        }

        /// <summary>กองของทั้งสองแผนที่เรียกใช้: คืนสีของ id นี้ตามชนิดใน items.json</summary>
        public static Color32 TintOf(ItemRules rules, string item)
        {
            return PlaceholderMeshes.TintOf(rules == null ? ItemKind.Material : rules.KindOf(item));
        }

        /// <summary>นับกองที่มีของจริง ใช้ตรวจในเทสต์ว่าวาดครบทุกกอง</summary>
        public static int CountOf(IEnumerable<GroundDrops.Stack> stacks)
        {
            return (stacks ?? Enumerable.Empty<GroundDrops.Stack>()).Count(stack => stack != null && stack.count > 0);
        }

        static Color32 Shade(Color32 color, float light)
        {
            return new Color32((byte)Mathf.Min(255, color.r * light), (byte)Mathf.Min(255, color.g * light), (byte)Mathf.Min(255, color.b * light), 255);
        }
    }
}
