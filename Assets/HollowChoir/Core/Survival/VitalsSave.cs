using System;

namespace HollowChoir.Survival
{
    /// <summary>เลือดของผู้เล่นหนึ่งคนในไฟล์เซฟ โหมดความยากเก็บไว้ที่ WorldSave เพราะเป็นของทั้งโลก</summary>
    [Serializable]
    public sealed class VitalsSave
    {
        public int player;
        public int health;
        /// <summary>true = ล้มอยู่ ผู้เล่นต้องกลับฐานหรือให้เพื่อนปลุก</summary>
        public bool downed;
    }
}
