using System;

namespace HollowChoir.Logging
{
    /// <summary>
    /// ระดับ log เรียงจากละเอียดไปร้ายแรง
    /// ไม่มีระดับ "ปิดทั้งหมด" โดยตั้งใจ เพราะ ERROR ต้องไม่ถูกปิดเงียบ
    /// </summary>
    public enum LogLevel
    {
        Debug = 0,
        Info = 1,
        Warn = 2,
        Error = 3
    }

    public static class LogLevels
    {
        public static string Name(LogLevel level)
        {
            switch (level)
            {
                case LogLevel.Debug: return "DEBUG";
                case LogLevel.Info: return "INFO";
                case LogLevel.Warn: return "WARN";
                default: return "ERROR";
            }
        }

        public static bool TryParse(string text, out LogLevel level)
        {
            foreach (LogLevel candidate in new[] { LogLevel.Debug, LogLevel.Info, LogLevel.Warn, LogLevel.Error })
            {
                if (string.Equals(text?.Trim(), Name(candidate), StringComparison.OrdinalIgnoreCase))
                {
                    level = candidate;
                    return true;
                }
            }

            level = LogLevel.Debug;
            return false;
        }
    }
}
