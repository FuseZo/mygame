using System.Globalization;
using System.Text.RegularExpressions;

namespace HollowChoir.Logging
{
    /// <summary>ตำแหน่งในซอร์สโค้ด ใช้กับ log ที่ไม่ได้มาจาก ModuleLog โดยตรง เช่น exception ที่ไม่มีใครจับ</summary>
    public readonly struct SourceLocation
    {
        public const string UnknownFile = "unknown";

        // Unity:  Namespace.Type:Method(Args) (at Assets/Foo.cs:12)
        static readonly Regex UnityFrame = new Regex(@"^\s*(?<m>[^(]+?)\s*\(.*\(at (?<f>.+):(?<l>\d+)\)\s*$");
        // .NET:   at Namespace.Type.Method(Args) in /path/Foo.cs:line 12   (Mono ไม่มีคำว่า line)
        static readonly Regex DotNetFrame = new Regex(@"^\s*at (?<m>[^(]+?)\s*\(.*\sin (?<f>[^<]+):(?:line )?(?<l>\d+)\s*$");

        public readonly string File;
        public readonly string Member;
        public readonly int Line;

        public SourceLocation(string file, string member, int line)
        {
            File = file;
            Member = member;
            Line = line;
        }

        /// <summary>หาเฟรมแรกที่บอกไฟล์และบรรทัด build แบบ release อาจไม่มีข้อมูลนี้</summary>
        public static SourceLocation FromStackTrace(string stackTrace)
        {
            foreach (string line in (stackTrace ?? string.Empty).Split('\n'))
            {
                Match match = UnityFrame.Match(line);
                if (!match.Success) match = DotNetFrame.Match(line);
                if (!match.Success) continue;

                string method = match.Groups["m"].Value;
                return new SourceLocation(
                    ProjectPath(match.Groups["f"].Value),
                    method.Substring(method.LastIndexOfAny(new[] { '.', ':' }) + 1),
                    int.Parse(match.Groups["l"].Value, CultureInfo.InvariantCulture));
            }

            return new SourceLocation(UnknownFile, "unknown", 0);
        }

        /// <summary>ตัด path ของเครื่องที่ build ออก เหลือเฉพาะส่วนในโปรเจกต์ (ไม่ให้ชื่อผู้ใช้หลุดไปใน log)</summary>
        public static string ProjectPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return UnknownFile;

            string normalized = "/" + path.Replace('\\', '/');
            foreach (string root in new[] { "/Assets/", "/Packages/" })
            {
                int index = normalized.LastIndexOf(root, System.StringComparison.Ordinal);
                if (index >= 0) return normalized.Substring(index + 1);
            }

            return normalized.Substring(normalized.LastIndexOf('/') + 1);
        }
    }
}
