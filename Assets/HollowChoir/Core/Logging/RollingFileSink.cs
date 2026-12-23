using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace HollowChoir.Logging
{
    /// <summary>
    /// เขียน log ลงไฟล์ ขึ้นไฟล์ใหม่เมื่อใหญ่เกินกำหนด และลบไฟล์เก่าสุดเมื่อเกินจำนวน
    /// ชื่อไฟล์ไม่ซ้ำกันต่อการเปิดเกมหนึ่งครั้ง จึงเปิดสองหน้าต่างเพื่อทดสอบ co-op ในเครื่องเดียวได้
    /// </summary>
    public sealed class RollingFileSink : ILogSink
    {
        const string Prefix = "hollow-choir_";

        static readonly ModuleLog Log = GameLog.For("Log");

        readonly object _gate = new object();
        readonly string _directory;
        readonly string _session;
        readonly long _maxFileBytes;
        readonly int _maxFiles;
        FileStream _stream;
        int _part;

        public RollingFileSink(string directory, long maxFileBytes, int maxFiles)
        {
            _directory = directory;
            _maxFileBytes = maxFileBytes;
            _maxFiles = maxFiles;
            _session = Prefix + DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmssfff", CultureInfo.InvariantCulture)
                              + "_" + Guid.NewGuid().ToString("N").Substring(0, 6);

            Directory.CreateDirectory(directory);
            LogDeleteFailures(OpenNextPart());
        }

        public string CurrentPath { get; private set; }

        public void Write(LogEntry entry)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(LogFormatter.Format(entry) + "\n");
            List<KeyValuePair<string, Exception>> deleteFailures = null;
            lock (_gate)
            {
                if (_stream == null) throw new ObjectDisposedException(nameof(RollingFileSink));
                if (_stream.Length > 0 && _stream.Length + bytes.Length > _maxFileBytes) deleteFailures = OpenNextPart();

                _stream.Write(bytes, 0, bytes.Length);
                // ส่งให้ระบบปฏิบัติการทันที เพื่อให้บรรทัดสุดท้ายยังอยู่แม้เกมแครช
                _stream.Flush();
            }

            // ต้องอยู่นอกล็อก เพราะ log นี้วนกลับไปเรียกปลายทางอื่นด้วย
            LogDeleteFailures(deleteFailures);
        }

        public void Dispose()
        {
            lock (_gate)
            {
                _stream?.Dispose();
                _stream = null;
            }
        }

        List<KeyValuePair<string, Exception>> OpenNextPart()
        {
            string path = Path.Combine(_directory,
                _session + "_" + (_part + 1).ToString("D4", CultureInfo.InvariantCulture) + ".log");
            var next = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read);

            _stream?.Dispose();
            _stream = next;
            _part++;
            CurrentPath = path;
            return DeleteOldFiles();
        }

        List<KeyValuePair<string, Exception>> DeleteOldFiles()
        {
            var failures = new List<KeyValuePair<string, Exception>>();
            string[] files = Directory.GetFiles(_directory, Prefix + "*.log");
            // ชื่อไฟล์ขึ้นต้นด้วยเวลา เรียงตามชื่อจึงเท่ากับเรียงจากเก่าไปใหม่
            Array.Sort(files, StringComparer.Ordinal);

            for (int i = 0; i < files.Length - _maxFiles; i++)
            {
                if (files[i] == CurrentPath) continue;
                try
                {
                    File.Delete(files[i]);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    failures.Add(new KeyValuePair<string, Exception>(files[i], ex));
                }
            }

            return failures;
        }

        static void LogDeleteFailures(List<KeyValuePair<string, Exception>> failures)
        {
            if (failures == null) return;

            // มักเกิดเมื่อเกมอีกหน้าต่างยังเปิดไฟล์นี้อยู่ จะลองใหม่ตอนขึ้นไฟล์ถัดไป
            foreach (KeyValuePair<string, Exception> failure in failures)
                Log.Warn("Could not delete old log file", failure.Key, failure.Value);
        }
    }
}
