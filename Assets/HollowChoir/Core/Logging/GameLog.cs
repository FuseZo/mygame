using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace HollowChoir.Logging
{
    /// <summary>
    /// ตัวกลาง Logger ของทั้งเกม ทุกระบบต้องเขียน log ผ่านที่นี่ เรียกจาก thread ใดก็ได้
    /// ใช้งาน: static readonly ModuleLog Log = GameLog.For("WorldGen");
    /// </summary>
    public static class GameLog
    {
        sealed class SinkSlot
        {
            public ILogSink Sink;
            public int Failures;
        }

        const int MaxEarlyEntries = 256;
        const int MaxSinkFailures = 3;

        // ล็อกนี้ถือไว้สั้น ๆ และห้ามเรียก sink ขณะถืออยู่ เพราะ Unity Console อาจเรียกกลับเข้ามาจาก thread อื่น
        static readonly object Gate = new object();
        static readonly List<LogEntry> EarlyEntries = new List<LogEntry>();

        static LogThrottle _throttle = new LogThrottle();
        static SinkSlot[] _sinks = new SinkSlot[0];
        static volatile LogSettings _settings;
        static int _droppedEarlyEntries;
        static long? _worldSeed;
        static string _peer = "solo";

        /// <summary>เปลี่ยนได้เฉพาะในเทสต์</summary>
        internal static Func<DateTime> Clock = () => DateTime.UtcNow;

        /// <summary>false = ยังไม่มีปลายทาง log จะถูกพักไว้ก่อน</summary>
        public static bool IsConfigured => _settings != null;

        public static ModuleLog For(string module)
        {
            if (string.IsNullOrWhiteSpace(module)) throw new ArgumentException("Module name is required", nameof(module));
            return new ModuleLog(module);
        }

        /// <summary>เริ่มใช้งาน log ที่เกิดก่อนหน้านี้จะถูกเก็บไว้และเขียนย้อนหลังให้</summary>
        public static void Configure(LogSettings settings, params ILogSink[] sinks)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));

            LogEntry[] early;
            int dropped;
            lock (Gate)
            {
                _sinks = Array.ConvertAll(sinks, sink => new SinkSlot { Sink = sink });
                _settings = settings;
                early = EarlyEntries.ToArray();
                dropped = _droppedEarlyEntries;
                EarlyEntries.Clear();
                _droppedEarlyEntries = 0;
            }

            foreach (LogEntry entry in early)
            {
                if (entry.Level >= settings.LevelFor(entry.Module)) Submit(entry);
            }

            if (dropped > 0)
                For("Log").Warn("Logs written before Configure were dropped", new { dropped, kept = early.Length });
        }

        /// <summary>เขียนสรุปที่ค้าง ปิดทุกปลายทาง และกลับไปสถานะก่อน Configure</summary>
        public static void Shutdown()
        {
            CollectSuppressed(true);

            SinkSlot[] sinks;
            lock (Gate)
            {
                sinks = _sinks;
                _sinks = new SinkSlot[0];
                _settings = null;
                _throttle = new LogThrottle();
                _worldSeed = null;
                _peer = "solo";
            }

            foreach (SinkSlot slot in sinks)
            {
                try
                {
                    slot.Sink.Dispose();
                }
                catch (Exception ex)
                {
                    // ถูกเก็บไว้เขียนตอน Configure ครั้งถัดไป และพิมพ์ออก stderr ทันที
                    For("Log").Error("Closing log sink failed", slot.Sink.GetType().Name, ex);
                    Console.Error.WriteLine("Closing log sink failed: " + ex);
                }
            }
        }

        /// <summary>เรียกเมื่อโหลดหรือออกจากโลก (null = ไม่ได้อยู่ในโลก)</summary>
        public static void SetWorldSeed(long? seed)
        {
            lock (Gate) _worldSeed = seed;
        }

        /// <summary>ระบุเครื่องใน co-op เช่น solo, host, client:2 ใช้เทียบ log จากหลายเครื่อง</summary>
        public static void SetPeer(string peer)
        {
            if (string.IsNullOrWhiteSpace(peer)) throw new ArgumentException("Peer name is required", nameof(peer));
            lock (Gate) _peer = peer;
        }

        /// <summary>เรียกเป็นระยะ เพื่อเขียนสรุปของ log ที่ถูกตัดหลังจากมันหยุดเกิดแล้ว</summary>
        public static void Tick()
        {
            CollectSuppressed(false);
        }

        /// <summary>เขียนสรุปทั้งหมดที่ค้างอยู่ทันที ใช้ตอนกำลังปิดเกม</summary>
        public static void FlushSuppressed()
        {
            CollectSuppressed(true);
        }

        /// <summary>รับ log ที่ไม่ได้มาจาก ModuleLog เช่น exception ที่ไม่มีใครจับ ตำแหน่งอ่านจาก stack trace</summary>
        public static void WriteExternal(LogLevel level, string module, string message, string stackTrace, bool fromEngine)
        {
            if (!IsEnabled(module, level)) return;

            SourceLocation location = SourceLocation.FromStackTrace(stackTrace);
            Submit(new LogEntry
            {
                Level = level,
                Module = module,
                File = location.File,
                Member = location.Member,
                Line = location.Line,
                Message = message,
                StackTrace = level == LogLevel.Error ? stackTrace : null,
                FromEngine = fromEngine
            });
        }

        internal static bool IsEnabled(string module, LogLevel level)
        {
            LogSettings settings = _settings;
            return settings == null || level >= settings.LevelFor(module);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Write(LogLevel level, string module, string message, object input, Exception exception,
            ChunkCoord? chunk, string file, string member, int line)
        {
            if (!IsEnabled(module, level)) return;

            string stackTrace = exception?.ToString();
            if (level == LogLevel.Error && exception?.StackTrace == null)
            {
                // ไม่มี exception หรือยังไม่เคยถูก throw จึงไม่มี stack trace ในตัว ใช้ของจุดที่เรียก log แทน
                string callStack = new StackTrace(2, true).ToString();
                stackTrace = stackTrace == null ? callStack : stackTrace + "\n" + callStack;
            }

            Submit(new LogEntry
            {
                Level = level,
                Module = module,
                File = SourceLocation.ProjectPath(file),
                Member = member,
                Line = line,
                Message = message,
                Input = LogFormatter.Describe(input),
                StackTrace = stackTrace,
                Chunk = chunk
            });
        }

        static void Submit(LogEntry entry)
        {
            var output = new List<LogEntry>(1);
            SinkSlot[] sinks;
            lock (Gate)
            {
                // รายการที่ Configure เขียนย้อนหลังมีค่าเหล่านี้แล้ว ต้องคงเวลาเดิมไว้
                if (entry.Peer == null)
                {
                    entry.Utc = Clock();
                    entry.WorldSeed = _worldSeed;
                    entry.Peer = _peer;
                }

                if (_settings == null)
                {
                    if (EarlyEntries.Count < MaxEarlyEntries) EarlyEntries.Add(entry);
                    else _droppedEarlyEntries++;
                    return;
                }

                sinks = _sinks;
                if (_throttle.Allow(entry, _settings.MaxPerSecondPerCallSite, output)) output.Add(entry);
            }

            Deliver(output, sinks);
        }

        static void CollectSuppressed(bool all)
        {
            var summaries = new List<LogEntry>();
            SinkSlot[] sinks;
            lock (Gate)
            {
                sinks = _sinks;
                _throttle.Collect(Clock(), all, summaries);
            }

            Deliver(summaries, sinks);
        }

        static void Deliver(List<LogEntry> entries, SinkSlot[] sinks)
        {
            foreach (LogEntry entry in entries)
            {
                foreach (SinkSlot slot in sinks)
                {
                    try
                    {
                        slot.Sink.Write(entry);
                        slot.Failures = 0;
                    }
                    catch (Exception ex)
                    {
                        ReportSinkFailure(slot, ex, entry);
                    }
                }
            }
        }

        /// <summary>ปลายทางหนึ่งเสีย (เช่นดิสก์เต็ม) เกมต้องเล่นต่อได้ และต้องแจ้งทางปลายทางที่เหลือ</summary>
        static void ReportSinkFailure(SinkSlot failed, Exception ex, LogEntry lost)
        {
            SinkSlot[] others;
            bool removed;
            lock (Gate)
            {
                failed.Failures++;
                removed = failed.Failures >= MaxSinkFailures;
                others = Array.FindAll(_sinks, slot => slot != failed);
                if (removed) _sinks = others;
            }

            SourceLocation location = SourceLocation.FromStackTrace(ex.StackTrace);
            var report = new LogEntry
            {
                Utc = lost.Utc,
                Level = LogLevel.Error,
                Module = "Log",
                File = location.File,
                Member = location.Member,
                Line = location.Line,
                Message = failed.Sink.GetType().Name + " failed to write" + (removed ? " and was disabled" : ""),
                Input = LogFormatter.Format(lost),
                StackTrace = ex.ToString(),
                WorldSeed = lost.WorldSeed,
                Chunk = lost.Chunk,
                Peer = lost.Peer
            };

            bool delivered = false;
            foreach (SinkSlot slot in others)
            {
                try
                {
                    slot.Sink.Write(report);
                    delivered = true;
                }
                catch (Exception second)
                {
                    Console.Error.WriteLine("Log sink failed while reporting another failure: " + second);
                }
            }

            if (!delivered) Console.Error.WriteLine(LogFormatter.Format(report));
        }
    }
}
