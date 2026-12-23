using System;
using HollowChoir.Logging;
using UnityEngine;

namespace HollowChoir.Game
{
    /// <summary>ส่ง log ไปที่ Unity Console</summary>
    public sealed class UnityConsoleSink : ILogSink
    {
        [ThreadStatic] static bool _isWriting;

        readonly LogLevel _minLevel;

        public UnityConsoleSink(LogLevel minLevel)
        {
            _minLevel = minLevel;
        }

        /// <summary>true ขณะ thread นี้กำลังเขียน ใช้กัน log ที่เราเขียนเองวนกลับเข้ามาซ้ำ</summary>
        public static bool IsWritingOnThisThread => _isWriting;

        public void Write(LogEntry entry)
        {
            if (entry.Level < _minLevel || entry.FromEngine) return;

            _isWriting = true;
            try
            {
                // NoStacktrace: ข้อความมีไฟล์ บรรทัด และ stack trace ของเราอยู่แล้ว
                Debug.LogFormat(ToLogType(entry.Level), LogOption.NoStacktrace, null, "{0}", LogFormatter.Format(entry));
            }
            finally
            {
                _isWriting = false;
            }
        }

        public void Dispose()
        {
        }

        static LogType ToLogType(LogLevel level)
        {
            switch (level)
            {
                case LogLevel.Error: return LogType.Error;
                case LogLevel.Warn: return LogType.Warning;
                default: return LogType.Log;
            }
        }
    }
}
