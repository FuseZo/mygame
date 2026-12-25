using System;

namespace HollowChoir.Survival
{
    /// <summary>ความหิวของผู้เล่นหนึ่งคนในไฟล์เซฟ เก็บเป็นจำนวนเต็มเพื่อไม่ให้ไฟล์ขยับทุกเฟรม</summary>
    [Serializable]
    public sealed class HungerSave
    {
        public int player;
        /// <summary>ค่าที่เหลือ 0 = หิวจัด</summary>
        public int hunger;
        /// <summary>เหลือเวลาบัฟอิ่มกี่วินาที</summary>
        public int fedSeconds;
    }
}
