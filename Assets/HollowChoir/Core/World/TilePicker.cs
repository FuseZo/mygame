using System;

namespace HollowChoir.World
{
    /// <summary>หาช่องที่เมาส์ชี้ โดยคิดความสูงของกำแพงด้วย: ชี้ที่หน้ากำแพงต้องได้กำแพง ไม่ใช่พื้นที่อยู่ข้างหลัง</summary>
    public static class TilePicker
    {
        const float SampleDistance = 0.02f;

        /// <summary>เดินตามเส้นจากกล้องลงมา หยุดที่ช่องแรกที่สูงถึงเส้น</summary>
        /// <param name="x">จุดที่เส้นตัดระดับ top หน่วยเป็นช่อง</param>
        /// <param name="slopeX">ลงมาหนึ่งหน่วยแล้ว x เลื่อนไปเท่าไร</param>
        /// <param name="top">ความสูงของสิ่งที่สูงที่สุด</param>
        /// <param name="heightAt">ความสูงของช่อง (x, y) พื้น = 0</param>
        public static (int x, int y) Pick(float x, float y, float slopeX, float slopeY, float top, Func<int, int, float> heightAt)
        {
            float length = top * (float)Math.Sqrt(1 + slopeX * slopeX + slopeY * slopeY);
            int samples = Math.Max(1, (int)Math.Ceiling(length / SampleDistance));
            for (int i = 0; i < samples; i++)
            {
                float down = top * i / samples;
                int tileX = Floor(x + slopeX * down), tileY = Floor(y + slopeY * down);
                if (heightAt(tileX, tileY) >= top - down) return (tileX, tileY);
            }

            return (Floor(x + slopeX * top), Floor(y + slopeY * top));
        }

        static int Floor(float value)
        {
            return (int)Math.Floor(value);
        }
    }
}
