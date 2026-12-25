using System;
using System.IO;
using System.Linq;
using HollowChoir.Game;
using HollowChoir.Logging;
using HollowChoir.World;
using NUnit.Framework;
using UnityEngine;

namespace HollowChoir.Tests
{
    /// <summary>กล้องตามหัวข้อ 7.1 ของเอกสารออกแบบ: isometric ไทล์พื้น 2:1 และตามผู้เล่นแบบหน่วง</summary>
    public class CameraTests
    {
        const long Seed = 20261223;

        sealed class MemorySink : ILogSink
        {
            public readonly System.Collections.Generic.List<LogEntry> Entries = new System.Collections.Generic.List<LogEntry>();

            public void Write(LogEntry entry)
            {
                lock (Entries) Entries.Add(entry);
            }

            public void Dispose()
            {
            }
        }

        static CameraConfig Config()
        {
            return new CameraConfig();
        }

        static LogSettings Settings()
        {
            var problems = new System.Collections.Generic.List<string>();
            return LogSettings.FromFile(new LogSettingsFile(), problems);
        }

        /// <summary>ขนาดของช่องหนึ่งช่องบนจอ เมื่อฉายด้วยแกนของกล้องที่หมุนแล้ว</summary>
        static (float width, float height) TileOnScreen(Quaternion rotation)
        {
            Vector3 right = rotation * new Vector3(1, 0, 0), up = rotation * new Vector3(0, 1, 0);
            var corners = new[] { new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(0, 0, 1), new Vector3(1, 0, 1) };
            float[] across = corners.Select(corner => Vector3.Dot(corner, right)).ToArray();
            float[] high = corners.Select(corner => Vector3.Dot(corner, up)).ToArray();
            return (across.Max() - across.Min(), high.Max() - high.Min());
        }

        [Test]
        public void GroundTile_IsTwiceAsWideAsItIsTall()
        {
            // หัวข้อ 7.1: ไทล์พื้นสัดส่วน 2:1
            (float width, float height) = TileOnScreen(new GameCamera(Config()).Rotation);
            Assert.That(width / height, Is.EqualTo(2f).Within(0.001f), "width " + width + " height " + height);
        }

        [Test]
        public void GroundTile_WasNotTwoToOneAtTheOldIsometricPitch()
        {
            // มุมก้ม 35.264° แบบ isometric แท้ที่ใต้ดินเคยใช้ ให้ช่องกว้างประมาณ 1.73 เท่าของสูง ไม่ใช่ 2
            var config = new CameraConfig { pitch = 35.264f };
            (float width, float height) = TileOnScreen(new GameCamera(config).Rotation);
            Assert.That(width / height, Is.EqualTo(Math.Sqrt(3)).Within(0.001));
            Assert.That(config.TileIsTwoToOne, Is.False);
        }

        [Test]
        public void UprightPicture_KeepsItsHeightWhenTheCameraLooksDown()
        {
            // ภาพตัวละครตั้งฉากกับพื้น ต้องยืดขึ้นตามมุมก้ม แล้วความสูงบนจอจึงเท่ากับความสูงจริง
            var camera = new GameCamera(Config());
            Vector3 up = camera.Rotation * new Vector3(0, 1, 0);
            float onScreen = Vector3.Dot(new Vector3(0, camera.UprightStretch, 0), up);
            Assert.That(onScreen, Is.EqualTo(1f).Within(0.001f), "stretch " + camera.UprightStretch);
        }

        [Test]
        public void Camera_EasesTowardsThePlayer()
        {
            var camera = new GameCamera(Config());
            camera.Snap(Vector3.zero);
            float elapsed = 0, step = 1f / 60;
            while (elapsed < 0.15f)
            {
                camera.Follow(new Vector3(10, 0, 0), step);
                elapsed += step;
            }

            // หน่วง 0.15 วินาที แปลว่าผ่านไป 0.15 วินาทีต้องได้ราว 1 - 1/e ของทาง
            Assert.That(camera.Center.x, Is.EqualTo(10 * (1 - Math.Exp(-1))).Within(0.05));
            Assert.That(camera.Center.x, Is.LessThan(10f), "must not overshoot");
        }

        [Test]
        public void Camera_ArrivesWhenThePlayerStandsStill()
        {
            var camera = new GameCamera(Config());
            camera.Snap(Vector3.zero);
            for (int i = 0; i < 120; i++) camera.Follow(new Vector3(4, 0, 7), 1f / 60);
            Assert.That(camera.Center.x, Is.EqualTo(4f).Within(0.001f));
            Assert.That(camera.Center.z, Is.EqualTo(7f).Within(0.001f));
        }

        [Test]
        public void Camera_MovesTheSameDistanceAtAnyFrameRate()
        {
            var target = new Vector3(5, 0, -3);
            var fast = new GameCamera(Config());
            var slow = new GameCamera(Config());
            fast.Snap(Vector3.zero);
            slow.Snap(Vector3.zero);
            for (int i = 0; i < 18; i++) fast.Follow(target, 1f / 60); // 0.3 วินาที
            for (int i = 0; i < 9; i++) slow.Follow(target, 1f / 30);
            Assert.That(slow.Center.x, Is.EqualTo(fast.Center.x).Within(0.0001f));
            Assert.That(slow.Center.z, Is.EqualTo(fast.Center.z).Within(0.0001f));
        }

        [Test]
        public void Camera_JumpsToThePlayerTheFirstTime()
        {
            // เพิ่งเข้าแผนที่หรือเปลี่ยนแผนที่ กล้องต้องอยู่ที่ตัวละครเลย ไม่ใช่ไหลตามมาจากที่เดิม
            var camera = new GameCamera(Config());
            camera.Follow(new Vector3(3, 0, 9), 1f / 60);
            Assert.That(camera.Center.x, Is.EqualTo(3f));
            Assert.That(camera.Center.z, Is.EqualTo(9f));

            camera.Snap(new Vector3(-8, 0, 2));
            Assert.That(camera.Center.x, Is.EqualTo(-8f));
        }

        [Test]
        public void Camera_WithoutDelay_FollowsImmediately()
        {
            var camera = new GameCamera(new CameraConfig { followSeconds = 0 });
            camera.Snap(Vector3.zero);
            camera.Follow(new Vector3(2, 0, 2), 1f / 60);
            Assert.That(camera.Center.x, Is.EqualTo(2f));
        }

        // ---------- สองแผนที่ต้องเห็นเท่ากัน ----------

        [Test]
        public void BothMaps_ShowTheSameNumberOfTilesTall()
        {
            // ใต้ดินคิดจากความสูงจอเป็นหน่วยในฉาก ส่วนบนดินคิดเป็นพิกเซลของภาพ หนึ่งช่องสูง 16 พิกเซล
            var camera = new GameCamera(Config());
            const float cameraSize = 7;
            float underground = 2 * cameraSize / camera.TileHeightOnScreen;
            float surface = camera.ScreenHeightInArtPixels(cameraSize, PixelArt.PixelsPerUnit) / PixelArt.PixelsPerUnit;
            Assert.That(surface, Is.EqualTo(underground).Within(0.001f), "surface " + surface + " underground " + underground);
        }

        [Test]
        public void VillageZoom_StayedWhereItWasBeforeTheUndergroundCameraMoved()
        {
            // แผนที่บนดินเคยใช้ค่าคงที่ 0.70710678 ต้องได้ค่าเท่าเดิม หมู่บ้านจึงหน้าตาเหมือนที่ทดสอบไปแล้ว
            var camera = new GameCamera(Config());
            Assert.That(camera.TileHeightOnScreen, Is.EqualTo(0.70710678f).Within(0.0001f));
            Assert.That(camera.ScreenHeightInArtPixels(7, 16), Is.EqualTo(2 * 7 / 0.70710678f * 16).Within(0.01f));
        }

        // ---------- ไฟล์ข้อมูล ----------

        [Test]
        public void ShippedFile_KeepsTheCameraInTheDesignDocument()
        {
            CameraConfig config = LoadShipped();
            Assert.That(config.yaw, Is.EqualTo(45f));
            Assert.That(config.pitch, Is.EqualTo(30f));
            Assert.That(config.followSeconds, Is.EqualTo(0.15f).Within(0.0001f));
            Assert.That(config.TileIsTwoToOne, Is.True);
            Assert.That(config.lantern.radius, Is.GreaterThan(0f), "the underground is dark, the player needs a lantern");
        }

        [Test]
        public void ShippedFile_HasNoProblems()
        {
            Assert.That(LoadShipped().Validate(), Is.Empty);
        }

        [Test]
        public void Problems_AreListedWhenTheValuesAreImpossible()
        {
            var config = new CameraConfig
            {
                pitch = 5,
                yaw = 400,
                followSeconds = -1,
                lantern = new CameraConfig.Lantern { radius = -3, red = 9, green = 1, blue = 1 },
                underground = new CameraConfig.Light { red = 2, green = 0.4f, blue = 0.5f }
            };
            var problems = config.Validate();
            Assert.That(problems, Does.Contain("pitch must be 10 to 80"));
            Assert.That(problems, Does.Contain("yaw must be -180 to 180"));
            Assert.That(problems, Does.Contain("followSeconds must be 0 to 2"));
            Assert.That(problems, Does.Contain("lantern.radius must be 0 to 32"));
            Assert.That(problems, Does.Contain("lantern.red must be 0 to 4"));
            Assert.That(problems, Does.Contain("underground.red must be 0 to 1"));
        }

        [Test]
        public void MissingPartsOfTheFile_AreReportedInsteadOfCrashing()
        {
            // ไฟล์ที่ขาด lantern หรือ underground ต้องกลายเป็นปัญหาที่อ่านรู้เรื่อง ไม่ใช่ NullReferenceException
            var config = new CameraConfig { lantern = null, underground = null };
            var problems = config.Validate();
            Assert.That(problems.Count, Is.EqualTo(7), string.Join(" | ", problems));
            Assert.That(problems.All(problem => problem.Contains("must be")), Is.True);
        }

        static CameraConfig LoadShipped()
        {
            string path = Path.Combine(Application.streamingAssetsPath, "Config", "camera.json");
            Assert.That(File.Exists(path), Is.True, path);
            CameraConfig config = JsonUtility.FromJson<CameraConfig>(File.ReadAllText(path));
            Assert.That(config, Is.Not.Null, "camera.json is empty or broken");
            return config;
        }

        [Test]
        public void Loader_LogsWhatItReadAndRejectsBadFiles()
        {
            var sink = new MemorySink();
            GameLog.Configure(Settings(), sink);
            try
            {
                Assert.That(CameraLoader.TryCreateCamera(out CameraConfig config), Is.True);
                Assert.That(config.pitch, Is.EqualTo(30f));
                Assert.That(sink.Entries.Any(entry => LogFormatter.Format(entry).Contains("camera.json")), Is.True,
                    "the logger rule says every file that is read must be logged");
            }
            finally
            {
                GameLog.Shutdown();
            }
        }
    }
}
