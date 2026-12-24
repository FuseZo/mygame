using System;
using System.Collections.Generic;

namespace HollowChoir.World
{
    /// <summary>รูปแบบของไฟล์ surface.json (ชื่อ field ต้องตรงกับ key ใน JSON) ระยะทั้งหมดมีหน่วยเป็นช่อง</summary>
    [Serializable]
    public sealed class SurfaceConfig
    {
        [Serializable]
        public sealed class Village
        {
            public int radius;
            /// <summary>บ้านของชาวบ้าน ไม่รวมบ้านของผู้เล่น</summary>
            public int houses;
            /// <summary>ระยะห่างน้อยสุดระหว่างบ้าน</summary>
            public int gap;
        }

        [Serializable]
        public sealed class Field
        {
            public int width;
            public int height;
        }

        /// <summary>ค่ายิ่งสูงทางเดินยิ่งเลี่ยงพื้นแบบนั้น</summary>
        [Serializable]
        public sealed class Path
        {
            public int grassCost;
            public int forestCost;
            public int waterCost;
        }

        public const int HouseSize = 4;
        public const int WayDownSize = 2;

        /// <summary>แผนที่กว้างและสูงกี่ช่อง</summary>
        public int size;
        /// <summary>ความกว้างของป่าที่ล้อมขอบแผนที่</summary>
        public int border;
        /// <summary>ป่าขอบหนาขึ้นได้อีกกี่ช่องตาม noise</summary>
        public int borderWobble;
        public UndergroundConfig.Noise forestNoise;
        public UndergroundConfig.Noise waterNoise;
        /// <summary>สัดส่วนพื้นที่ป่า 0 ถึง 1 ไม่รวมป่าที่ขอบ</summary>
        public double forest;
        /// <summary>สัดส่วนพื้นที่น้ำ 0 ถึง 1</summary>
        public double water;
        public Village village;
        public Field field;
        public Path path;

        /// <summary>คืนรายการปัญหาทั้งหมด ว่าง = ใช้ได้</summary>
        public List<string> Validate()
        {
            var problems = new List<string>();
            void Range(string name, double value, double min, double max)
            {
                if (!(value >= min && value <= max)) problems.Add(name + " must be " + min + " to " + max);
            }

            Range("size", size, 48, 512);
            Range("border", border, 2, 64);
            Range("borderWobble", borderWobble, 0, 64);
            Range("forest", forest, 0, 0.9);
            Range("water", water, 0, 0.5);
            foreach ((string name, UndergroundConfig.Noise noise) in new[] { ("forestNoise", forestNoise), ("waterNoise", waterNoise) })
            {
                Range(name + ".scale", noise?.scale ?? 0, 1, 4096);
                Range(name + ".octaves", noise?.octaves ?? 0, 1, 8);
            }

            Range("village.radius", village?.radius ?? 0, 8, 128);
            Range("village.houses", village?.houses ?? -1, 0, 64);
            Range("village.gap", village?.gap ?? 0, 1, 16);
            Range("field.width", field?.width ?? 0, HouseSize, 64);
            Range("field.height", field?.height ?? 0, 1, 64);
            Range("path.grassCost", path?.grassCost ?? 0, 1, 1000);
            Range("path.forestCost", path?.forestCost ?? 0, 1, 1000);
            Range("path.waterCost", path?.waterCost ?? 0, 1, 1000);
            if (problems.Count > 0) return problems;

            int needed = 2 * (border + borderWobble) + 2 * village.radius + Math.Max(field.width, field.height + HouseSize + 1) + 4;
            if (size < needed) problems.Add("size must be at least " + needed + " to fit the border, the village and the farm next to each other");
            return problems;
        }
    }
}
