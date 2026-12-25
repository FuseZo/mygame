using System;
using HollowChoir.Logging;
using HollowChoir.World;
using UnityEngine;

namespace HollowChoir.Game
{
    /// <summary>อ่านค่ากล้องจาก StreamingAssets/Config/camera.json</summary>
    public static class CameraLoader
    {
        static readonly ModuleLog Log = GameLog.For("Camera");

        /// <returns>false = ไฟล์ใช้ไม่ได้ (log แล้ว) ห้ามเล่นต่อด้วยค่าอื่น เพราะภาพจะไม่ตรงกับที่ออกแบบไว้</returns>
        public static bool TryCreateCamera(out CameraConfig config)
        {
            config = null;
            if (!UndergroundLoader.TryRead("camera.json", out CameraConfig read)) return false;

            var problems = read.Validate();
            if (problems.Count > 0)
            {
                Log.Error("Cannot use camera.json", new { problems, camera = JsonUtility.ToJson(read) });
                return false;
            }

            if (!read.TileIsTwoToOne)
                Log.Warn("The ground tiles are not 2:1 on screen, the design document asks for pitch 30 with yaw 45",
                    new { read.pitch, read.yaw, aspect = read.TileAspect, wanted = CameraConfig.RequiredTileAspect });

            Log.Received("camera.json", new { read.yaw, read.pitch, read.followSeconds, read.lantern.radius, read.lanternAtNight });
            config = read;
            return true;
        }
    }
}
