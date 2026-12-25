using System.Linq;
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
        /// <summary>ทำงานได้ไกลจากตัวละครกี่ช่อง รวมผลของความสามารถที่เลือกไว้</summary>
        public float Reach => _baseReach + (Skills == null ? 0 : Skills.Of(LocalPlayer).ReachBonus());
        /// <summary>เลเวลทักษะตามหัวข้อ 4 เก็บแยกต่อผู้เล่น co-op จึงเก่งคนละอย่างกันได้</summary>
        public readonly HollowChoir.Progression.Skills Skills;
        /// <summary>เลือดและความตายตามหัวข้อ 7.4 โหมดความยากเลือกตอนสร้างโลก</summary>
        public readonly HollowChoir.Survival.Vitals Vitals;
        /// <summary>ความหิวตามหัวข้อ 9 กินแล้วอิ่มและเก็บ xp เร็วขึ้น</summary>
        public readonly HollowChoir.Survival.Hunger Hunger;
        /// <summary>เครื่องนี้เล่นเป็นผู้เล่นหมายเลขไหน คนเดียวเสมอคือ 0</summary>
        public const int LocalPlayer = 0;
        public readonly WorldClock Clock;
        public readonly Inventory Items;
        public readonly Crafting Crafting;
        public readonly PlayerBody Player;
        /// <summary>ข้อความล่าสุดที่แสดงให้ผู้เล่นเห็น</summary>
        public string Message = "";

        readonly float _baseReach;

        public PlaySession(Camera camera, GameCamera iso, HollowChoir.Progression.Skills skills, HollowChoir.Survival.Vitals vitals, HollowChoir.Survival.Hunger hunger, float cameraSize, float reach, WorldClock clock, Inventory items, Crafting crafting, PlayerBody player)
        {
            Camera = camera;
            Skills = skills;
            Vitals = vitals;
            Hunger = hunger;
            Iso = iso;
            CameraSize = cameraSize;
            _baseReach = reach;
            Clock = clock;
            Items = items;
            Crafting = crafting;
            Player = player;
        }

        public HollowChoir.Progression.Skills.PlayerSkills Mine => Skills?.Of(LocalPlayer);

        /// <summary>เลือดของเครื่องนี้</summary>
        public HollowChoir.Survival.Vitals.PlayerVitals Local => Vitals?.Of(LocalPlayer);

        /// <summary>ความหิวของเครื่องนี้</summary>
        public HollowChoir.Survival.Hunger.PlayerHunger LocalHunger => Hunger?.Of(LocalPlayer);

        /// <summary>กี่ครั้งที่เลเวลขึ้น ใช้เป็นสัญญาณให้ไปตรวจเงื่อนไขบอสใหม่</summary>
        public int LevelChanges { get; private set; }

        /// <summary>เลเวลสูงสุดของทุกสาย เรียงตามที่กำหนดใน skills.json สำหรับแสดงมุมซ้ายบน</summary>
        public string SkillSummary()
        {
            HollowChoir.Progression.Skills.PlayerSkills mine = Mine;
            if (mine == null) return "";
            return "Skills " + string.Join("  ", Skills.Config.lines.Select(line => line.name + " " + mine.HighestInLine(line.id)));
        }

        /// <summary>ให้ xp จากสิ่งที่ผู้เล่นเพิ่งทำ แล้วบอกข้อความถ้าเลเวลขึ้น</summary>
        public HollowChoir.Progression.Skills.XpResult Award(string action, ChunkCoord chunk)
        {
            HollowChoir.Progression.Skills.PlayerSkills mine = Mine;
            if (mine == null) return default;

            // ท้องอิ่ม = เรียนรู้เร็วกว่า (survival.json)
            HollowChoir.Progression.Skills.XpResult result = mine.Award(action, chunk, Hunger?.XpBonus(LocalPlayer) ?? 1);
            if (result.LeveledUp)
            {
                LevelChanges++;
                Message = "Level up: " + PathName(result.Path) + " " + result.LevelAfter;
            }
            return result;
        }

        /// <summary>นับเวลาที่ใช้กับสายหนึ่ง เก็บ log ไว้ปรับค่าใน skills.json</summary>
        public void TrackTime(string action, float seconds, ChunkCoord chunk)
        {
            HollowChoir.Progression.SkillConfig.Award award = Skills?.AwardFor(action);
            if (award != null) Mine?.Spend(award.path, seconds, chunk);
        }

        /// <summary>ความสามารถทำให้ได้ของเพิ่มหรือไม่ ใช้ผลของทางย่อยที่ xp เพิ่งมา</summary>
        public bool RollsExtra(string pathId)
        {
            HollowChoir.Progression.Skills.PlayerSkills mine = Mine;
            return mine != null && mine.Rolls(mine.ExtraItemChance(pathId));
        }

        public string PathName(string pathId)
        {
            HollowChoir.Progression.SkillConfig.Path path = Skills?.Config.AllPaths().FirstOrDefault(entry => entry.id == pathId);
            return path == null ? pathId : path.name;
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
