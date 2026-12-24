using System;

namespace HollowChoir.World
{
    /// <summary>รูปแบบของไฟล์ underground_tiles.json และ surface_tiles.json: ไทล์ละเอียดและกฎการต่อกันที่ WFC ใช้</summary>
    [Serializable]
    public sealed class TileSetConfig
    {
        /// <summary>ขอบคนละชื่อที่ยอมให้ต่อกันได้ (ชื่อเดียวกันต่อกันได้เสมอ)</summary>
        [Serializable]
        public sealed class Join
        {
            public string a;
            public string b;
        }

        [Serializable]
        public sealed class Tile
        {
            public string id;
            /// <summary>
            /// วางบนอะไรได้ ใต้ดิน: bedrock, floor, rock, water, route, arena
            /// บนดิน: outside, grass, forest, water, path, field, building
            /// </summary>
            public string[] on;
            /// <summary>ไบโอมที่ใช้ได้ ไม่ใส่ = ทุกไบโอม</summary>
            public string[] biomes;
            /// <summary>ชื่อขอบ เหนือ ตะวันออก ใต้ ตะวันตก ไม่ใส่ = "open" ทั้งสี่ด้าน</summary>
            public string[] edges;
            /// <summary>ยิ่งมากยิ่งพบบ่อย เทียบกับไทล์อื่นที่วางตรงนั้นได้</summary>
            public int weight;
            /// <summary>สร้างแบบหมุน 90, 180, 270 องศาให้ด้วย</summary>
            public bool rotate;
            /// <summary>ไทล์สำรอง ใช้เริ่มต้นและใช้เมื่อ WFC หาคำตอบไม่ได้ ต้องมีหนึ่งแบบต่อพื้นและไบโอม</summary>
            public bool fallback;
            /// <summary>เดินผ่านไม่ได้ เช่น ซากรถถัง ใช้กับ route, arena, path และ field ไม่ได้ เพราะตรงนั้นต้องเดินได้เสมอ</summary>
            public bool solid;
            /// <summary>ขนาดของวัตถุหลายช่อง เช่น ซากรถถัง 3x2 ไม่ใส่ = 1</summary>
            public int width;
            public int height;
        }

        /// <summary>จำนวนครั้งที่ลองใหม่เมื่อ WFC ขัดแย้ง ก่อนใช้ไทล์เดิมแทน</summary>
        public int maxAttempts;
        public Join[] joins = new Join[0];
        public Tile[] tiles = new Tile[0];
    }
}
