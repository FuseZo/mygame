using System;

namespace HollowChoir.Survival
{
    /// <summary>เชื้อเพลิงตะเกียงในไฟล์เซฟ ปัดเป็นจำนวนเต็ม ไฟล์จึงไม่ขยับทุกเฟรม</summary>
    [Serializable]
    public sealed class LampSave
    {
        public int player;
        public int fuel;
    }
}
