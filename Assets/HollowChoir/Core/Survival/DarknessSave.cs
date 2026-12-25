using System;

namespace HollowChoir.Survival
{
    /// <summary>ความระแวงในไฟล์เซฟ เก็บเฉพาะตัวเลขนี้ เพราะความมืดที่วัดได้เปลี่ยนทุกเฟรม</summary>
    [Serializable]
    public sealed class DarknessSave
    {
        public int player;
        public int dread;
    }
}
