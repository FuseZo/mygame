using System;

namespace HollowChoir.World
{
    /// <summary>เวลาในเกม เดินพร้อมกันทั้งบนดินและใต้ดิน วันใหม่เริ่มตอน 6 โมงเช้า</summary>
    public sealed class WorldClock
    {
        public const int MinutesPerDay = 24 * 60;
        public const int MorningMinute = 6 * 60;

        readonly double _minutesPerSecond;

        /// <summary>นาทีในเกมนับจากเที่ยงคืนก่อนวันแรก</summary>
        public double TotalMinutes { get; private set; } = MorningMinute;

        /// <summary>ผ่านตอนเช้ามาแล้วกี่ครั้ง เช้าวันแรกคือ 0 พืชโตตามค่านี้</summary>
        public int Mornings => (int)((TotalMinutes - MorningMinute) / MinutesPerDay);

        /// <summary>วันที่แสดงให้ผู้เล่นเห็น เริ่มที่ 1 หลังเที่ยงคืนยังเป็นวันเดิมจนถึงเช้า</summary>
        public int Day => Mornings + 1;

        public int Hour => MinuteOfDay / 60;

        public int Minute => MinuteOfDay % 60;

        /// <summary>0 = กลางคืน, 1 = กลางวัน</summary>
        public float Daylight
        {
            get
            {
                float hour = (float)(TotalMinutes % MinutesPerDay) / 60;
                float light = hour < 12 ? (hour - 4) / 2 : (20 - hour) / 2.5f; // สว่างเต็มที่ตอน 6 โมง ซึ่งเป็นเวลาที่ผู้เล่นตื่น
                return Math.Max(0, Math.Min(1, light));
            }
        }

        int MinuteOfDay => (int)(TotalMinutes % MinutesPerDay);

        /// <param name="dayMinutes">หนึ่งวันในเกมนานกี่นาทีจริง</param>
        public WorldClock(float dayMinutes)
        {
            _minutesPerSecond = MinutesPerDay / (dayMinutes * 60.0);
        }

        public void Advance(float seconds)
        {
            TotalMinutes += seconds * _minutesPerSecond;
        }

        public void SkipToMorning()
        {
            TotalMinutes = MorningMinute + (Mornings + 1.0) * MinutesPerDay;
        }

        /// <summary>เซฟจากก่อนมีเวลาในเกมมีค่าเป็น 0 ให้เริ่มที่เช้าวันแรก</summary>
        public void Restore(double totalMinutes)
        {
            TotalMinutes = Math.Max(MorningMinute, totalMinutes);
        }
    }
}
