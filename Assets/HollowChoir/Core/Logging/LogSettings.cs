using System;
using System.Collections.Generic;

namespace HollowChoir.Logging
{
    /// <summary>รูปแบบของไฟล์ logging.json (ชื่อ field ต้องตรงกับ key ใน JSON)</summary>
    [Serializable]
    public sealed class LogSettingsFile
    {
        [Serializable]
        public sealed class ModuleLevel
        {
            public string name;
            public string level;
        }

        public string defaultLevel = "DEBUG";
        public string consoleLevel = "INFO";
        public int maxPerSecondPerCallSite = 20;
        public long maxFileBytes = 5 * 1024 * 1024;
        public int maxFiles = 10;
        public ModuleLevel[] modules = new ModuleLevel[0];
    }

    /// <summary>ค่าตั้งของ Logger ที่ตรวจแล้ว แก้ไขไม่ได้หลังสร้าง จึงอ่านจากหลาย thread ได้</summary>
    public sealed class LogSettings
    {
        readonly Dictionary<string, LogLevel> _moduleLevels =
            new Dictionary<string, LogLevel>(StringComparer.OrdinalIgnoreCase);

        public LogLevel DefaultLevel { get; private set; }
        public LogLevel ConsoleLevel { get; private set; }
        public int MaxPerSecondPerCallSite { get; private set; }
        public long MaxFileBytes { get; private set; }
        public int MaxFiles { get; private set; }

        LogSettings()
        {
        }

        /// <summary>แปลงจากไฟล์ ค่าที่ผิดจะใช้ค่าเริ่มต้นแทน และเพิ่มคำอธิบายลงใน problems ให้ผู้เรียก log</summary>
        public static LogSettings FromFile(LogSettingsFile file, List<string> problems)
        {
            var defaults = new LogSettingsFile();
            var settings = new LogSettings
            {
                DefaultLevel = ParseLevel("defaultLevel", file.defaultLevel, LogLevel.Debug, problems),
                ConsoleLevel = ParseLevel("consoleLevel", file.consoleLevel, LogLevel.Info, problems),
                MaxPerSecondPerCallSite = (int)Positive("maxPerSecondPerCallSite", file.maxPerSecondPerCallSite,
                    defaults.maxPerSecondPerCallSite, problems),
                MaxFileBytes = Positive("maxFileBytes", file.maxFileBytes, defaults.maxFileBytes, problems),
                MaxFiles = (int)Positive("maxFiles", file.maxFiles, defaults.maxFiles, problems)
            };

            foreach (LogSettingsFile.ModuleLevel module in file.modules ?? defaults.modules)
            {
                if (string.IsNullOrWhiteSpace(module?.name))
                {
                    problems.Add("modules: entry without a name was ignored");
                    continue;
                }

                settings._moduleLevels[module.name.Trim()] =
                    ParseLevel("modules." + module.name, module.level, settings.DefaultLevel, problems);
            }

            return settings;
        }

        public LogLevel LevelFor(string module)
        {
            return _moduleLevels.TryGetValue(module, out LogLevel level) ? level : DefaultLevel;
        }

        static LogLevel ParseLevel(string key, string text, LogLevel fallback, List<string> problems)
        {
            if (LogLevels.TryParse(text, out LogLevel level)) return level;

            problems.Add(key + ": '" + text + "' is not DEBUG, INFO, WARN or ERROR; using " + LogLevels.Name(fallback));
            return fallback;
        }

        static long Positive(string key, long value, long fallback, List<string> problems)
        {
            if (value > 0) return value;

            problems.Add(key + ": " + value + " must be greater than 0; using " + fallback);
            return fallback;
        }
    }
}
