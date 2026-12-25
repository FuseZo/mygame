using HollowChoir.World;
using UnityEngine;

namespace HollowChoir.Game
{
    /// <summary>
    /// มุมกล้องและการตามผู้เล่น ใช้ร่วมกันทั้งแผนที่บนดินและใต้ดิน ค่าทั้งหมดมาจาก camera.json
    /// หัวข้อ 7.1: orthographic หมุน 45° ก้ม 30° ช่องบนพื้นจึงกว้างเป็น 2 เท่าของสูง และตามผู้เล่นแบบหน่วง
    /// </summary>
    public sealed class GameCamera
    {
        readonly CameraConfig _config;
        Vector3 _center;
        bool _placed;

        public CameraConfig Config => _config;

        /// <summary>กลางภาพตอนนี้</summary>
        public Vector3 Center => _center;

        public GameCamera(CameraConfig config)
        {
            _config = config;
        }

        public Quaternion Rotation => Quaternion.Euler(_config.pitch, _config.yaw, 0);

        /// <summary>ภาพที่ตั้งฉากกับพื้นต้องยืดขึ้นกี่เท่า กล้องที่ก้มลงมองจึงเห็นสูงเท่าพิกเซลต้นฉบับ</summary>
        public float UprightStretch => (float)_config.UprightStretch;

        /// <summary>ช่องหนึ่งช่องบนพื้นกว้างกี่หน่วยบนจอ (ไม่ขึ้นกับมุมก้ม)</summary>
        public float TileWidthOnScreen => Mathf.Sqrt(2);

        /// <summary>ช่องหนึ่งช่องบนพื้นสูงกี่หน่วยบนจอ ใต้ดินใช้ค่านี้คิดว่าเห็นกี่ช่อง</summary>
        public float TileHeightOnScreen => Mathf.Sqrt(2) * Mathf.Sin(_config.pitch * Mathf.Deg2Rad);

        /// <summary>
        /// ความสูงของภาพหนึ่งจอ หน่วยเป็นพิกเซลของภาพ ใช้คิดระยะซูมของแผนที่บนดิน
        /// คิดจากความสูงของช่องบนจอ หมู่บ้านกับใต้ดินจึงเห็นจำนวนช่องเท่ากัน
        /// </summary>
        public float ScreenHeightInArtPixels(float cameraSize, float pixelsPerUnit)
        {
            return 2 * cameraSize / TileHeightOnScreen * pixelsPerUnit;
        }

        /// <summary>กล้องอยู่นิ่งที่จุดนี้ทันที ใช้ตอนเปลี่ยนแผนที่หรือเริ่มเกมใหม่</summary>
        public void Snap(Vector3 target)
        {
            _center = target;
            _placed = true;
        }

        /// <summary>เลื่อนกลางภาพเข้าหาผู้เล่นแบบหน่วง ไม่ว่าเฟรมจะเรียงหรือช้าก็ใช้เวลาเท่ากัน</summary>
        public Vector3 Follow(Vector3 target, float deltaTime)
        {
            if (!_placed || _config.followSeconds <= 0)
            {
                Snap(target);
                return _center;
            }

            _center = Vector3.Lerp(_center, target, 1f - Mathf.Exp(-deltaTime / _config.followSeconds));
            return _center;
        }
    }
}
