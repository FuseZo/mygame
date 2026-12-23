using System;

namespace HollowChoir.Logging
{
    /// <summary>ปลายทางของ log ต้องเรียกจากหลาย thread พร้อมกันได้</summary>
    public interface ILogSink : IDisposable
    {
        void Write(LogEntry entry);
    }
}
