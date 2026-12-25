using System;

namespace HollowChoir.Progression
{
    /// <summary>ส่วนหนึ่งของไฟล์เซฟ ทักษะเก็บแยกต่อผู้เล่นหนึ่งคน co-op จึงมีได้หลายรายการ</summary>
    [Serializable]
    public sealed class SkillsSave
    {
        public int player;
        /// <summary>id ของทางย่อยที่มี xp แล้ว ขนานกับ xp</summary>
        public string[] paths = new string[0];
        public int[] xp = new int[0];
        public string[] abilities = new string[0];
        /// <summary>สถานะของตัวสุ่มผลจากความสามารถ เพื่อให้ทุกเครื่องได้ผลตรงกัน</summary>
        public int roll;
    }
}
