using HollowChoir.World;
using UnityEngine;

namespace HollowChoir.Game
{
    /// <summary>สิ่งที่ทั้งสองแผนที่ใช้ร่วมกัน</summary>
    sealed class PlaySession
    {
        public readonly Camera Camera;
        /// <summary>มุมกล้องและการตามผู้เล่น จาก camera.json ใช้ร่วมกันทั้งสองแผนที่</summary>
        public readonly GameCamera Iso;
        /// <summary>ครึ่งหนึ่งของความสูงจอ หน่วยเป็นช่อง</summary>
        public readonly float CameraSize;
        /// <summary>ทำงานได้ไกลจากตัวละครกี่ช่อง</summary>
        public readonly float Reach;
        public readonly WorldClock Clock;
        public readonly Inventory Items;
        public readonly Crafting Crafting;
        public readonly PlayerBody Player;
        /// <summary>ข้อความล่าสุดที่แสดงให้ผู้เล่นเห็น</summary>
        public string Message = "";

        public PlaySession(Camera camera, GameCamera iso, float cameraSize, float reach, WorldClock clock, Inventory items, Crafting crafting, PlayerBody player)
        {
            Camera = camera;
            Iso = iso;
            CameraSize = cameraSize;
            Reach = reach;
            Clock = clock;
            Items = items;
            Crafting = crafting;
            Player = player;
        }
    }

    /// <summary>สิ่งที่ปุ่ม E ทำตรงที่ยืนอยู่</summary>
    enum UseKind
    {
        None,
        GoDown,
        GoUp,
        Sleep
    }

    /// <summary>การเล่นบนแผนที่หนึ่งใบ ใบที่ผู้เล่นไม่ได้อยู่จะถูกซ่อนและไม่ถูกเรียก Update</summary>
    abstract class PlayMap
    {
        protected static readonly int PlayerProperty = Shader.PropertyToID("_HollowPlayer");
        /// <summary>xyz = ตำแหน่งตะเกียง w = รัศมีเป็นช่อง 0 = ไม่มีตะเกียง</summary>
        protected static readonly int LanternProperty = Shader.PropertyToID("_HollowLantern");
        /// <summary>rgb = สีของแสงตะเกียง</summary>
        protected static readonly int LanternColorProperty = Shader.PropertyToID("_HollowLanternColor");
        protected static readonly int LightProperty = Shader.PropertyToID("_HollowLight");

        readonly GameObject _root;

        protected PlaySession Session { get; }

        protected PlayerBody Player => Session.Player;

        /// <summary>object ทุกตัวของแผนที่นี้อยู่ใต้ตัวนี้</summary>
        protected Transform Root => _root.transform;

        /// <summary>ช่องที่เมาส์ชี้ null = ไม่ได้ชี้ช่องไหน</summary>
        protected Vector2Int? Target { get; private set; }

        protected bool TargetInReach { get; private set; }

        public abstract string Name { get; }

        /// <summary>คำอธิบายปุ่ม</summary>
        public abstract string Help { get; }

        /// <summary>รายการที่เลือกด้วยปุ่มตัวเลข</summary>
        public abstract string Choices { get; }

        public abstract int ChoiceCount { get; }

        /// <summary>ตำแหน่งและช่องที่ชี้ ใช้ตอนตรวจบัก</summary>
        public abstract string Details { get; }

        public abstract UseKind UseHere { get; }

        public abstract ChunkCoord PlayerChunk { get; }

        protected PlayMap(PlaySession session, string rootName, Transform parent)
        {
            Session = session;
            _root = new GameObject(rootName);
            _root.transform.SetParent(parent, false);
        }

        public void SetVisible(bool visible)
        {
            _root.SetActive(visible);
        }

        /// <summary>เรียกหลังผู้เล่นมาถึงแผนที่นี้</summary>
        public abstract void Enter();

        /// <summary>เรียกทุกเฟรมหลังตัวละครเดินแล้ว</summary>
        public abstract void Update();

        public abstract void Choose(int choice);

        /// <summary>มีสิ่งก่อสร้าง id นี้อยู่ในระยะเอื้อมหรือไม่</summary>
        public abstract bool IsNear(string block);

        public abstract bool IsBlocked(int x, int y);

        /// <summary>วางตะเกียงที่ตำแหน่งนี้ รัศมี 0 = ดับ สีมาจาก camera.json</summary>
        protected void SetLantern(Vector3 position, float radius)
        {
            CameraConfig.Lantern lantern = Session.Iso.Config.lantern;
            Shader.SetGlobalVector(LanternProperty, new Vector4(position.x, position.y, position.z, radius));
            Shader.SetGlobalVector(LanternColorProperty, new Vector4(lantern.red, lantern.green, lantern.blue, 1));
        }

        protected void SetTarget(Vector2Int? tile)
        {
            Target = tile;
            TargetInReach = tile is Vector2Int target && TileMovement.DistanceToTile(Player.X, Player.Y, target.x, target.y) <= Session.Reach;
        }
    }
}
