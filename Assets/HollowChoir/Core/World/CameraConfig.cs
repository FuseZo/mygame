using System;
using System.Collections.Generic;

namespace HollowChoir.World
{
    /// <summary>รูปแบบของไฟล์ camera.json (ชื่อ field ต้องตรงกับ key ใน JSON) ตัวเลขกล้องตามหัวข้อ 7.1 ของเอกสารออกแบบ</summary>
    [Serializable]
    public sealed class CameraConfig
    {
        /// <summary>สีของแสง ค่า 1 = สว่างเต็มที่เหมือนกลางวัน</summary>
        [Serializable]
        public sealed class Light
        {
            public float red = 1;
            public float green = 1;
            public float blue = 1;
        }

        /// <summary>ตะเกียงที่ผู้เล่นถือ</summary>
        [Serializable]
        public sealed class Lantern
        {
            /// <summary>สว่างออกไปไกลกี่ช่อง 0 = ไม่มีตะเกียง</summary>
            public float radius = 7;
            public float red = 1;
            public float green = 0.88f;
            public float blue = 0.66f;
        }

        /// <summary>สเปกกำหนดให้ช่องบนพื้นกว้างเป็น 2 เท่าของความสูงบนจอ</summary>
        public const float RequiredTileAspect = 2f;

        /// <summary>กล้องหมุนรอบแกนตั้งกี่องศา</summary>
        public float yaw = 45;
        /// <summary>กล้องก้มลงกี่องศา 30 ทำให้ช่องบนพื้นเป็นข้าวหลามตัดกว้าง 2 เท่าของสูง</summary>
        public float pitch = 30;
        /// <summary>กล้องตามผู้เล่นแบบหน่วงกี่วินาที 0 = ตามทันที</summary>
        public float followSeconds = 0.15f;
        /// <summary>แสงของใต้ดินก่อนรวมแสงตะเกียง</summary>
        public Light underground = new Light { red = 0.38f, green = 0.40f, blue = 0.50f };
        public Lantern lantern = new Lantern();
        /// <summary>บนดินถือตะเกียงด้วยเมื่อมืด</summary>
        public bool lanternAtNight = true;

        /// <summary>คืนรายการปัญหาทั้งหมด ว่าง = ใช้ได้</summary>
        public List<string> Validate()
        {
            var problems = new List<string>();
            void Range(string name, float value, float min, float max)
            {
                if (!(value >= min && value <= max)) problems.Add(name + " must be " + min + " to " + max);
            }

            Range("yaw", yaw, -180, 180);
            Range("pitch", pitch, 10, 80); // ต่ำกว่า 10 มองแทบไม่เห็นพื้น สูงกว่า 80 กล้องเกือบตั้งฉาก
            Range("followSeconds", followSeconds, 0, 2);
            Range("lantern.radius", lantern?.radius ?? -1, 0, 32);
            Range("lantern.red", lantern?.red ?? -1, 0, 4);
            Range("lantern.green", lantern?.green ?? -1, 0, 4);
            Range("lantern.blue", lantern?.blue ?? -1, 0, 4);
            Range("underground.red", underground?.red ?? -1, 0, 1);
            Range("underground.green", underground?.green ?? -1, 0, 1);
            Range("underground.blue", underground?.blue ?? -1, 0, 1);
            return problems;
        }

        /// <summary>ช่องหนึ่งช่องบนพื้นกว้างกี่เท่าของความสูงบนจอ</summary>
        public double TileAspect => 1.0 / Math.Sin(pitch * Math.PI / 180.0);

        /// <summary>ภาพที่ตั้งฉากกับพื้นต้องยืดขึ้นกี่เท่า กล้องที่ก้มลงมองจึงเห็นสูงเท่าพิกเซลต้นฉบับ</summary>
        public double UprightStretch => 1.0 / Math.Cos(pitch * Math.PI / 180.0);

        /// <summary>มุมก้มนี้ให้ไทล์พื้นเป็น 2:1 ตามสเปกหรือไม่</summary>
        public bool TileIsTwoToOne => Math.Abs(TileAspect - RequiredTileAspect) < 0.01;
    }
}
