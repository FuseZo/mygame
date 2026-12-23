using System;
using System.Collections;
using System.Globalization;
using System.Text;

namespace HollowChoir.Logging
{
    /// <summary>แปลง LogEntry เป็นข้อความ และแปลงค่าที่รับเข้ามาเป็นข้อความ</summary>
    public static class LogFormatter
    {
        const int MaxListItems = 16;

        public static string Format(LogEntry e)
        {
            var sb = new StringBuilder(256);

            // InvariantCulture จำเป็น: เครื่องที่ตั้งภาษาไทยใช้ปี พ.ศ. ทำให้เวลาใน log ผิดไป 543 ปี
            sb.Append(e.Utc.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture));
            sb.Append(" | ").Append(LogLevels.Name(e.Level).PadRight(5));
            sb.Append(" | ").Append(SingleLine(e.Module));
            sb.Append(" | ").Append(e.File).Append(':').Append(e.Line.ToString(CultureInfo.InvariantCulture));
            sb.Append(" | ").Append(e.Member);
            sb.Append(" | ").Append(SingleLine(e.Message));

            // ERROR แสดงครบทุกช่องเสมอ เพื่อให้เห็นชัดว่าข้อมูลใดไม่มี
            bool isError = e.Level == LogLevel.Error;
            if (e.Input != null || isError)
                sb.Append(" | input=").Append(SingleLine(e.Input ?? "none"));
            if (e.WorldSeed.HasValue || isError)
                sb.Append(" | seed=").Append(e.WorldSeed?.ToString(CultureInfo.InvariantCulture) ?? "none");
            if (e.Chunk.HasValue || isError)
                sb.Append(" | chunk=").Append(e.Chunk?.ToString() ?? "none");
            sb.Append(" | peer=").Append(SingleLine(e.Peer));

            if (!string.IsNullOrEmpty(e.StackTrace))
            {
                foreach (string line in e.StackTrace.Replace("\r\n", "\n").Split('\n'))
                {
                    if (line.Trim().Length > 0)
                        sb.Append("\n    ").Append(line.Trim());
                }
            }

            return sb.ToString();
        }

        /// <summary>แปลงค่าใด ๆ เป็นข้อความ โดยไม่โยน exception ออกไปหาผู้เรียก</summary>
        public static string Describe(object value)
        {
            try
            {
                switch (value)
                {
                    case null: return null;
                    case string text: return text;
                    case IFormattable formattable: return formattable.ToString(null, CultureInfo.InvariantCulture);
                    case IEnumerable list: return DescribeList(list);
                    default: return value.ToString();
                }
            }
            catch (Exception ex)
            {
                return "<cannot describe " + value.GetType().Name + ": " + ex.GetType().Name + ": " + ex.Message + ">";
            }
        }

        static string DescribeList(IEnumerable list)
        {
            var sb = new StringBuilder("[");
            int count = 0;
            foreach (object item in list)
            {
                if (count == MaxListItems)
                {
                    sb.Append(", ...");
                    break;
                }

                if (count > 0) sb.Append(", ");
                sb.Append(Describe(item) ?? "null");
                count++;
            }

            return sb.Append(']').ToString();
        }

        /// <summary>กันข้อความหลายบรรทัด (เช่นชื่อผู้เล่นใน co-op) ปลอมเป็น log บรรทัดใหม่</summary>
        static string SingleLine(string text)
        {
            return text?.Replace("\r", "\\r").Replace("\n", "\\n");
        }
    }
}
