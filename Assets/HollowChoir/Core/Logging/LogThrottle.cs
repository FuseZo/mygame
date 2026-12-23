using System;
using System.Collections.Generic;

namespace HollowChoir.Logging
{
    /// <summary>
    /// จำกัดจำนวน log ต่อวินาทีของโค้ดแต่ละบรรทัด กัน log ทุกเฟรมท่วม
    /// รายการที่ถูกตัดจะถูกนับและสรุปเสมอ ไม่หายเงียบ (ผู้เรียกต้องล็อกเอง)
    /// </summary>
    sealed class LogThrottle
    {
        sealed class Window
        {
            public DateTime Start;
            public int Count;
            public int Suppressed;
            public LogEntry Last;
        }

        static readonly TimeSpan Period = TimeSpan.FromSeconds(1);

        readonly Dictionary<(string file, int line, string text), Window> _windows =
            new Dictionary<(string file, int line, string text), Window>();

        /// <returns>true = เขียนได้</returns>
        public bool Allow(LogEntry entry, int limit, List<LogEntry> summaries)
        {
            // ถ้าไม่รู้เลขบรรทัด ให้แยกด้วยข้อความ ไม่อย่างนั้น error คนละเรื่องจะถูกนับรวมกัน
            var key = (entry.File, entry.Line, entry.Line > 0 ? null : entry.Message);

            if (_windows.TryGetValue(key, out Window window) && IsExpired(window, entry.Utc))
            {
                Summarize(window, entry.Utc, summaries);
                _windows.Remove(key);
                window = null;
            }

            if (window == null)
            {
                window = new Window { Start = entry.Utc };
                _windows[key] = window;
            }

            if (window.Count < limit)
            {
                window.Count++;
                return true;
            }

            window.Suppressed++;
            window.Last = entry;
            return false;
        }

        /// <summary>เก็บกวาดช่วงเวลาที่หมดแล้ว (all = ทั้งหมด ใช้ตอนปิดเกม)</summary>
        public void Collect(DateTime utcNow, bool all, List<LogEntry> summaries)
        {
            var expired = new List<(string file, int line, string text)>();
            foreach (var pair in _windows)
            {
                if (all || IsExpired(pair.Value, utcNow)) expired.Add(pair.Key);
            }

            foreach (var key in expired)
            {
                Summarize(_windows[key], utcNow, summaries);
                _windows.Remove(key);
            }
        }

        static bool IsExpired(Window window, DateTime utcNow)
        {
            // เผื่อนาฬิกาเครื่องถูกปรับย้อนกลับ
            return utcNow - window.Start >= Period || utcNow < window.Start;
        }

        static void Summarize(Window window, DateTime utcNow, List<LogEntry> summaries)
        {
            if (window.Suppressed == 0) return;

            LogEntry last = window.Last;
            summaries.Add(new LogEntry
            {
                Utc = utcNow,
                Level = last.Level,
                Module = last.Module,
                File = last.File,
                Member = last.Member,
                Line = last.Line,
                Message = "Suppressed " + window.Suppressed + " repeated logs from this line; last: " + last.Message,
                Input = last.Input,
                StackTrace = last.StackTrace,
                WorldSeed = last.WorldSeed,
                Chunk = last.Chunk,
                Peer = last.Peer,
                FromEngine = last.FromEngine
            });
        }
    }
}
