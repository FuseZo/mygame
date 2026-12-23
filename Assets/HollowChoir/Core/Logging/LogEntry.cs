using System;

namespace HollowChoir.Logging
{
    /// <summary>ข้อมูลของ log หนึ่งรายการ ก่อนถูกแปลงเป็นข้อความ</summary>
    public sealed class LogEntry
    {
        public DateTime Utc;
        public LogLevel Level;
        public string Module;
        public string File;
        public string Member;
        public int Line;
        public string Message;
        /// <summary>ค่าที่รับเข้ามา แปลงเป็นข้อความแล้ว (null = ไม่มี)</summary>
        public string Input;
        public string StackTrace;
        public long? WorldSeed;
        public ChunkCoord? Chunk;
        /// <summary>เครื่องที่เขียน log เช่น solo, host, client:2</summary>
        public string Peer;
        /// <summary>true = มาจาก Unity Console อยู่แล้ว จึงไม่ต้องพิมพ์กลับไปซ้ำ</summary>
        public bool FromEngine;
    }
}
