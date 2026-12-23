using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using HollowChoir.Logging;
using UnityEngine;

namespace HollowChoir.Game
{
    /// <summary>เปิด Logger อัตโนมัติก่อนโหลดฉากแรก ไม่ต้องวางอะไรในฉาก</summary>
    public static class LogBootstrap
    {
        static readonly ModuleLog Log = GameLog.For("Log");

        public static string LogDirectory => Path.Combine(Application.persistentDataPath, "Logs");

        static string SettingsPath => Path.Combine(Application.streamingAssetsPath, "Config", "logging.json");

        /// <summary>เปิด Logger ถ้ายังไม่เปิด ใช้กับเครื่องมือใน Editor ที่ทำงานโดยไม่ได้กด Play</summary>
        public static void EnsureStarted()
        {
            if (!GameLog.IsConfigured) Boot();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Boot()
        {
            // เคลียร์ของรอบก่อน เพราะ Editor อาจตั้งให้กด Play โดยไม่ล้างค่า static
            Application.logMessageReceivedThreaded -= OnUnityLog;
            Application.quitting -= GameLog.FlushSuppressed;
            TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;
            GameLog.Shutdown();

            LogSettings settings = LoadSettings();
            var sinks = new List<ILogSink> { new UnityConsoleSink(settings.ConsoleLevel) };
            string directory = LogDirectory;
            try
            {
                sinks.Add(new RollingFileSink(directory, settings.MaxFileBytes, settings.MaxFiles));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Log.Error("Cannot create log file; logging to the console only", directory, ex);
            }

            GameLog.Configure(settings, sinks.ToArray());
            Application.logMessageReceivedThreaded += OnUnityLog;
            Application.quitting += GameLog.FlushSuppressed;
            TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

            Log.Info("Logger ready", new { directory, game = Application.version, unity = Application.unityVersion });
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void CreateTicker()
        {
            var ticker = new GameObject("GameLog") { hideFlags = HideFlags.HideInHierarchy };
            UnityEngine.Object.DontDestroyOnLoad(ticker);
            ticker.AddComponent<LogTicker>();
        }

        static LogSettings LoadSettings()
        {
            string path = SettingsPath;
            string json = null;
            var file = new LogSettingsFile();
            try
            {
                json = File.ReadAllText(path);
                Log.Received("logging.json", json);
                file = JsonUtility.FromJson<LogSettingsFile>(json) ?? throw new FormatException("File is empty");
            }
            catch (Exception ex)
            {
                Log.Error("Cannot load log settings; using defaults", new { path, json }, ex);
            }

            var problems = new List<string>();
            LogSettings settings = LogSettings.FromFile(file, problems);
            if (problems.Count > 0) Log.Error("Invalid values in log settings", problems);
            return settings;
        }

        /// <summary>รับ exception ที่ไม่มีใครจับ และข้อความจาก Unity หรือ package อื่น</summary>
        static void OnUnityLog(string message, string stackTrace, LogType type)
        {
            if (UnityConsoleSink.IsWritingOnThisThread) return;

            GameLog.WriteExternal(ToLevel(type), "Unity", message, stackTrace, true);
        }

        /// <summary>exception ใน Task ที่ไม่มีใคร await ปกติ Unity ไม่แสดง จึงต้องดักเอง</summary>
        static void OnUnobservedTaskException(object sender, UnobservedTaskExceptionEventArgs args)
        {
            GameLog.WriteExternal(LogLevel.Error, "Task", "Unobserved task exception: " + args.Exception.Message,
                args.Exception.ToString(), false);
        }

        static LogLevel ToLevel(LogType type)
        {
            switch (type)
            {
                case LogType.Log: return LogLevel.Info;
                case LogType.Warning: return LogLevel.Warn;
                default: return LogLevel.Error;
            }
        }
    }
}
