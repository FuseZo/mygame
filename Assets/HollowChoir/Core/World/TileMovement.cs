using System;

namespace HollowChoir.World
{
    /// <summary>เดินบนตารางช่องแบบไม่ทะลุกำแพง ช่อง (x, y) กินพื้นที่ x ถึง x+1 และ y ถึง y+1</summary>
    public static class TileMovement
    {
        /// <summary>แบ่งการเดินไกลเป็นก้าวย่อย เฟรมที่กระตุกจึงไม่ทำให้ทะลุกำแพง</summary>
        const float MaxStep = 0.4f;
        /// <summary>เว้นจากกำแพงเล็กน้อย การปัดเศษจึงไม่ทำให้นับว่าอยู่ในช่องกำแพง</summary>
        const float Skin = 0.001f;

        /// <summary>เลื่อนตัวละครสี่เหลี่ยมจัตุรัส ถ้าชนกำแพงด้านหนึ่งจะไถลไปตามอีกด้าน</summary>
        /// <param name="halfSize">ครึ่งหนึ่งของความกว้างตัวละคร ต้องน้อยกว่า 0.5 จึงลอดช่องกว้างหนึ่งช่องได้</param>
        public static void Move(ref float x, ref float y, float moveX, float moveY, float halfSize, Func<int, int, bool> isBlocked)
        {
            int steps = Math.Max(1, (int)Math.Ceiling(Math.Max(Math.Abs(moveX), Math.Abs(moveY)) / MaxStep));
            for (int i = 0; i < steps; i++)
            {
                x = MoveAxis(x, moveX / steps, y, halfSize, isBlocked, false);
                y = MoveAxis(y, moveY / steps, x, halfSize, isBlocked, true);
            }
        }

        /// <summary>ตัวละครที่ตำแหน่งนี้ทับช่องที่ isBlocked หรือไม่</summary>
        public static bool Overlaps(float x, float y, float halfSize, Func<int, int, bool> isBlocked)
        {
            for (int tileY = Floor(y - halfSize); tileY <= Floor(y + halfSize); tileY++)
                for (int tileX = Floor(x - halfSize); tileX <= Floor(x + halfSize); tileX++)
                    if (isBlocked(tileX, tileY)) return true;
            return false;
        }

        /// <summary>ระยะจากจุดถึงขอบที่ใกล้ที่สุดของช่อง 0 = อยู่ในช่อง</summary>
        public static float DistanceToTile(float x, float y, int tileX, int tileY)
        {
            return DistanceToArea(x, y, tileX, tileY, 1, 1);
        }

        /// <summary>ระยะจากจุดถึงขอบที่ใกล้ที่สุดของพื้นที่สี่เหลี่ยม 0 = อยู่ในพื้นที่</summary>
        public static float DistanceToArea(float x, float y, int areaX, int areaY, int width, int height)
        {
            float dx = Math.Max(0, Math.Max(areaX - x, x - areaX - width)), dy = Math.Max(0, Math.Max(areaY - y, y - areaY - height));
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        static float MoveAxis(float position, float move, float side, float halfSize, Func<int, int, bool> isBlocked, bool vertical)
        {
            if (move == 0) return position;

            float target = position + move;
            int ahead = Floor(move > 0 ? target + halfSize : target - halfSize);
            int first = Floor(side - halfSize), last = Floor(side + halfSize);
            for (int i = first; i <= last; i++)
            {
                if (!(vertical ? isBlocked(i, ahead) : isBlocked(ahead, i))) continue;

                float edge = move > 0 ? ahead - halfSize - Skin : ahead + 1 + halfSize + Skin;
                // ถ้าซ้อนอยู่ในกำแพงแล้ว ให้หยุดเฉย ๆ ไม่ดีดกลับไปอีกฝั่ง
                return move > 0 ? Math.Max(position, edge) : Math.Min(position, edge);
            }

            return target;
        }

        static int Floor(float value)
        {
            return (int)Math.Floor(value);
        }
    }
}
