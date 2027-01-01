using System.Collections.Generic;
using HollowChoir.Logging;
using HollowChoir.World;

namespace HollowChoir.Game
{
    /// <summary>
    /// ค่าการวาดจาก view.json ตั้งค่าครั้งเดียวตอนเริ่มเกม
    /// ถ้าไฟล์หายหรือค่าใช้ไม่ได้ เกมยังวาดต่อด้วยค่า default แล้ว log บอกไว้ เพราะภาพไม่ใช่ข้อมูลของโลก
    /// </summary>
    public static class ViewSettings
    {
        static readonly ModuleLog Log = GameLog.For("View");

        static ViewConfig _config = new ViewConfig();

        public static ViewConfig Config => _config;

        /// <summary>อ่าน view.json จริงจาก StreamingAssets คืน false = ใช้ค่า default</summary>
        public static bool TryLoad()
        {
            ViewConfig file;
            if (!UndergroundLoader.TryRead("view.json", out file)) return UseDefaults("Cannot read view.json, drawing with built-in values");

            List<string> problems = file.Validate();
            if (problems.Count > 0)
            {
                Log.Error("Invalid values in view.json; drawing with built-in values", problems);
                return UseDefaults("view.json has invalid values");
            }

            _config = file;
            Log.Info("View ready", new { file.wallHeight, file.objectHeight, file.shading.left, file.shading.right, file.shading.floor });
            return true;
        }

        /// <summary>ใช้ในงานทดสอบและในเครื่องมือของ Editor ที่ไม่ได้กด Play</summary>
        public static bool Use(ViewConfig config)
        {
            if (config == null) return UseDefaults("no view config given");
            List<string> problems = config.Validate();
            if (problems.Count > 0) return UseDefaults("view config has invalid values");
            _config = config;
            return true;
        }

        static bool UseDefaults(string reason)
        {
            _config = new ViewConfig();
            Log.Warn(reason, new { _config.wallHeight, _config.objectHeight }, null);
            return false;
        }
    }
}
