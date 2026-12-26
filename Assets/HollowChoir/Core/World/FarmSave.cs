using System;
using System.Linq;

namespace HollowChoir.World
{
    /// <summary>ส่วนของเซฟที่เก็บฟาร์ม พืชอ้างด้วย id และตำแหน่งนับจากมุมแปลง จึงแก้ไฟล์แผนที่ได้โดยพืชยังอยู่ในแปลง</summary>
    [Serializable]
    public sealed class FarmSave
    {
        /// <summary>ช่องที่พรวนแล้ว</summary>
        [Serializable]
        public sealed class Plot
        {
            public int x;
            public int y;
            public bool watered;
            /// <summary>ลำดับใน crops เริ่มที่ 1, 0 = ไม่ได้ปลูก</summary>
            public int crop;
            public int growth;
        }

        /// <summary>สิ่งที่ผู้เล่นวางไว้บนแผนที่บนดิน หัวข้อ 10</summary>
        [Serializable]
        public sealed class Placed
        {
            public int x;
            public int y;
            /// <summary>id ของ block ใน digging.json</summary>
            public string block;
        }

        /// <summary>พืชป่าที่เก็บไปแล้ว</summary>
        [Serializable]
        public sealed class Pick
        {
            public int x;
            public int y;
            public int morning;
        }

        public string[] crops = new string[0];
        public Plot[] soil = new Plot[0];
        public Pick[] picked = new Pick[0];
        /// <summary>กำแพง ทางเดิน และโต๊ะงานที่ผู้เล่นวางไว้บนดิน เซฟก่อนหน้าจะว่าง</summary>
        public Placed[] placed = new Placed[0];

        /// <exception cref="FormatException">ใช้กับฟาร์มนี้ไม่ได้</exception>
        internal void Check(Farm farm)
        {
            SurfaceConfig.Field field = farm.Map.Config.field;
            if (crops == null || soil == null || picked == null || placed == null || placed.Contains(null)
                || placed.Any(entry => entry.x < 0 || entry.y < 0 || entry.x >= farm.Map.Size || entry.y >= farm.Map.Size)
                || soil.Contains(null) || picked.Contains(null)
                || soil.Any(plot => plot.crop < 0 || plot.crop > crops.Length || plot.growth < 0 || plot.growth > byte.MaxValue))
                throw new FormatException("Cannot use this save: the farm is damaged");

            foreach (Plot plot in soil)
            {
                if (plot.x < 0 || plot.y < 0 || plot.x >= field.width || plot.y >= field.height)
                    throw new FormatException("Cannot use this save: soil (" + plot.x + ", " + plot.y + ") is outside the field, make the field in surface.json as large as before");
                if (plot.crop > 0 && farm.Config.crops.All(crop => crop.id != crops[plot.crop - 1]))
                    throw new FormatException("Cannot use this save: farming.json no longer has crop '" + crops[plot.crop - 1] + "'");
            }
        }
    }
}
