using System;
using HollowChoir.Logging;
using HollowChoir.Game;
using UnityEditor;
using UnityEngine;

namespace HollowChoir.EditorTools
{
    /// <summary>เมนูทดสอบ Logger ด้วยมือ ใช้ได้ขณะกด Play</summary>
    static class LogMenu
    {
        const string Root = "Hollow Choir/Log/";

        static readonly ModuleLog Log = GameLog.For("LogSample");

        [MenuItem(Root + "Write sample logs")]
        static void WriteSamples()
        {
            var chunk = new ChunkCoord(3, -2);
            GameLog.SetWorldSeed(20261223);

            Log.Received("dig", new { x = 50, y = -30, tool = "pickaxe" }, chunk);
            Log.Info("Sample: normal event", new { ore = "copper", amount = 2 }, chunk);
            Log.Warn("Sample: unusual but playable", new { retries = 3 }, null, chunk);

            // จำลอง log ที่เกิดทุกเฟรม ต้องเห็นไม่เกินค่าที่ตั้งไว้ แล้วตามด้วยบรรทัดสรุป
            for (int frame = 0; frame < 500; frame++) Log.Debug("Sample: per-frame log", new { frame });

            try
            {
                throw new InvalidOperationException("Sample: handled exception");
            }
            catch (InvalidOperationException ex)
            {
                Log.Error("Sample: operation failed", new { x = 50, y = -30 }, ex, chunk);
            }

            GameLog.SetWorldSeed(null);
            throw new InvalidOperationException("Sample: uncaught exception (this one is expected)");
        }

        [MenuItem(Root + "Write sample logs", true)]
        static bool CanWriteSamples()
        {
            return Application.isPlaying;
        }

        [MenuItem(Root + "Open log folder")]
        static void OpenFolder()
        {
            EditorUtility.RevealInFinder(LogBootstrap.LogDirectory);
        }
    }
}
