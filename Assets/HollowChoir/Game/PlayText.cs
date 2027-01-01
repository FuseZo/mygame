namespace HollowChoir.Game
{
    /// <summary>
    /// ข้อความสอนผู้เล่นที่แสดงบนจอ แยกไว้เป็นคลาส public เพราะสองแผนที่จริง (PlayMap) เป็น internal
    /// จึงต้องอ้างอิงข้อความจากเทสต์ได้ และเพราะข้อความเหล่านี้คือข้อมูล: มันต้องตรงกับกติกาในไฟล์ config
    /// ไม่อย่างนั้นเกมจะสอนอย่างหนึ่งแล้วตอบอีกอย่างหนึ่ง (เคยเกิดจริงกับคำว่า dig หลังหัวข้อ 13.1)
    /// </summary>
    public static class PlayText
    {
        /// <summary>บรรทัดช่วยของแผนที่บนดิน หัวข้อ 7</summary>
        public const string SurfaceHelp = "WASD: walk     Left click: gather, till, water, harvest     Right click: plant, place, or take back     1-9 or wheel: hand     Tab: bag";

        /// <summary>
        /// บรรทัดช่วยของแผนที่ใต้ดิน ต้องใช้กริยาเดียวกับที่เกมตอบตอนปฏิเสธ (หัวข้อ 13.1)
        /// มีเทสต์คุมใน StageS1Tests: ห้ามมีคำว่า dig และต้องบอกว่าทุบของที่ตั้งบนพื้น
        /// </summary>
        public const string UndergroundHelp = "WASD: walk     Hold left click: smash what stands on the floor, walls are solid rock     Right click: place or remove     1-9 or wheel: hand     Tab: bag";
    }
}
