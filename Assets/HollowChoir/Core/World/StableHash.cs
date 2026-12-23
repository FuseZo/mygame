namespace HollowChoir.World
{
    /// <summary>
    /// hash ที่ให้ผลเท่ากันทุกเครื่องและทุกครั้งที่เปิดเกม
    /// ห้ามใช้ string.GetHashCode หรือ System.Random แทน เพราะผลเปลี่ยนตาม runtime ทำให้แผนที่ใน co-op ไม่ตรงกัน
    /// </summary>
    public static class StableHash
    {
        /// <summary>สร้าง seed ย่อยของแต่ละชั้นจาก world seed เพิ่มชั้นใหม่แล้วชั้นเดิมไม่เปลี่ยน</summary>
        public static uint Seed(long worldSeed, string name)
        {
            unchecked
            {
                uint hash = 2166136261u; // FNV-1a
                foreach (char c in name) hash = (hash ^ c) * 16777619u;
                hash = Mix(hash ^ (uint)worldSeed);
                return Mix(hash ^ (uint)(worldSeed >> 32));
            }
        }

        public static uint At(uint seed, int x, int y)
        {
            unchecked
            {
                uint hash = Mix(seed ^ ((uint)x * 0x85EBCA77u));
                return Mix(hash ^ ((uint)y * 0xC2B2AE3Du));
            }
        }

        static uint Mix(uint h)
        {
            unchecked
            {
                h ^= h >> 16;
                h *= 0x85EBCA6Bu;
                h ^= h >> 13;
                h *= 0xC2B2AE35u;
                return h ^ (h >> 16);
            }
        }
    }
}
