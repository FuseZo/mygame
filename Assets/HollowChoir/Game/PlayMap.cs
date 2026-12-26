using System.Collections.Generic;
using System.Linq;
using HollowChoir.Survival;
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
        /// <summary>ทุกระบบเอาตัวรอดของโลกนี้ หัวข้อ 9 (เลือด ความหิว ตะเกียง ความมืด จมน้ำ โพรงถล่ม)</summary>
        public readonly HollowChoir.Survival.SurvivalState Survival;
        /// <summary>เครื่องนี้เล่นเป็นผู้เล่นหมายเลขไหน คนเดียวเสมอคือ 0</summary>
        public const int LocalPlayer = 0;
        public readonly WorldClock Clock;
        public readonly Inventory Items;
        public readonly Crafting Crafting;
        public readonly PlayerBody Player;
        /// <summary>ของที่ตกอยู่บนพื้นของทั้งสองแผนที่ หัวข้อ 10 ขั้น F</summary>
        public readonly GroundDrops Drops;
        /// <summary>ข้อความล่าสุดที่แสดงให้ผู้เล่นเห็น</summary>
        public string Message = "";

        readonly float _baseReach;

        public PlaySession(Camera camera, GameCamera iso, HollowChoir.Progression.Skills skills, HollowChoir.Survival.SurvivalState survival, float cameraSize, float reach, WorldClock clock, Inventory items, Crafting crafting, PlayerBody player, GroundDrops drops = null)
        {
            Camera = camera;
            Skills = skills;
            Survival = survival;
            Iso = iso;
            CameraSize = cameraSize;
            _baseReach = reach;
            Clock = clock;
            Items = items;
            Crafting = crafting;
            Player = player;
            Drops = drops;
        }

        /// <summary>เมาส์อยู่เหนือแถบของหรือแผง UI เกมจะไม่ขุด วาง ปลูก ให้ UI กินคลิกก่อน</summary>
        public bool MouseOnUi { get; set; }

        public HollowChoir.Progression.Skills.PlayerSkills Mine => Skills?.Of(LocalPlayer);

        /// <summary>เลือดของเครื่องนี้</summary>
        public HollowChoir.Survival.Vitals.PlayerVitals Local => Survival?.Vitals.Of(LocalPlayer);

        /// <summary>ความหิวของเครื่องนี้</summary>
        public HollowChoir.Survival.Hunger.PlayerHunger LocalHunger => Survival?.Hunger.Of(LocalPlayer);

        /// <summary>ตะเกียงของเครื่องนี้ หัวข้อ 9 ขั้น C</summary>
        public HollowChoir.Survival.Lamp.PlayerLamp LocalLamp => Survival?.Lamp.Of(LocalPlayer);

        /// <summary>ผลของความมืดต่อเครื่องนี้ หัวข้อ 9 ขั้น D</summary>
        public HollowChoir.Survival.Darkness.PlayerDarkness LocalDarkness => Survival?.Darkness.Of(LocalPlayer);

        /// <summary>ลมของเครื่องนี้ หัวข้อ 9 ขั้น D</summary>
        public HollowChoir.Survival.Breath.PlayerBreath LocalBreath => Survival?.Breath.Of(LocalPlayer);

        /// <summary>id ของที่อยู่ในมือ ช่องที่เลือกในแถบของ null = มือเปล่า หัวข้อ 10 ขั้น E</summary>
        public string Held => Items == null ? null : Items.Held;

        /// <summary>ชื่อของที่อยู่ในมือพร้อมจำนวน ใช้พิมพ์บนจอ</summary>
        public string HeldLabel
        {
            get
            {
                string held = Held;
                return held == null ? "empty hand" : Items.Rules.LabelOf(held) + (Items.HeldCount > 1 ? " x" + Items.HeldCount : "");
            }
        }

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
            HollowChoir.Progression.Skills.XpResult result = mine.Award(action, chunk, Survival?.XpBonus(LocalPlayer) ?? 1);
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

        /// <summary>ของที่ถืออยู่ในมือทำอะไรได้กับแผนที่นี้ หัวข้อ 10 ขั้น E</summary>
        public abstract string Choices { get; }

        /// <summary>ตำแหน่งและช่องที่ชี้ ใช้ตอนตรวจบัก</summary>
        public abstract string Details { get; }

        public abstract UseKind UseHere { get; }

        public abstract ChunkCoord PlayerChunk { get; }

        /// <summary>0-1 แสงของสถานที่นี้ตามเวลาและสีแสงใน camera.json ยังไม่รวมตะเกียงของผู้เล่น</summary>
        public abstract float PlaceLight { get; }

        /// <summary>0-1 ว่าอยู่ลึกแค่ไหน 0 = บนดิน หัวข้อ 9 ขั้น D</summary>
        public virtual float Depth => 0;

        /// <summary>ตัวละครยืนอยู่ในช่องน้ำไหม</summary>
        public virtual bool InWater => false;

        /// <summary>ล้มในน้ำ: พาผู้เล่นกลับขึ้นฝั่ง คืน false = หาฝั่งไม่ได้</summary>
        public virtual bool RescueFromWater()
        {
            return false;
        }

        /// <summary>แสงของสถานที่รวมความลึกแล้ว แต่ยังไม่รวมตะเกียงที่ผู้เล่นถือ</summary>
        public float PlaceLightAtDepth
        {
            get
            {
                SurvivalState survival = Session.Survival;
                if (survival == null) return PlaceLight;
                return PlaceLight * (1 - Depth * (1 - survival.Config.darkness.deepFactor));
            }
        }

        /// <summary>ต้องเปิดตะเกียงตรงที่ผู้เล่นอยู่</summary>
        public bool NeedsLamp
        {
            get
            {
                SurvivalState survival = Session.Survival;
                return survival != null && survival.NeedsLight(PlaceLightAtDepth);
            }
        }

        /// <summary>แสงที่ควรส่งให้ shader จริง ๆ: ดับตะเกียงในที่มืดคือมืดจริง หัวข้อ 9 ขั้น C+D</summary>
        public float AmbientToDraw
        {
            get
            {
                SurvivalState survival = Session.Survival;
                if (survival == null) return PlaceLightAtDepth;
                bool lit = survival.Lamp.Of(PlaySession.LocalPlayer).Lit;
                float place = PlaceLightAtDepth;
                return !lit && survival.NeedsLight(place) ? survival.Config.darkness.blackout : place;
            }
        }

        /// <summary>แสงที่ตัวผู้เล่นได้ รวมวงแสงของตะเกียงที่ถืออยู่แล้ว ใช้ตัดสินว่ามืดจัดหรือยัง</summary>
        public float LightOnPlayer
        {
            get
            {
                SurvivalState survival = Session.Survival;
                return survival == null ? PlaceLightAtDepth : survival.LightOf(PlaySession.LocalPlayer, PlaceLightAtDepth);
            }
        }

        /// <summary>รัศมีตะเกียงที่ควรใช้ตอนนี้ ดับแล้วได้ 0 ซึ่งคือมืดจริง</summary>
        public float LanternRadius(float full)
        {
            SurvivalState survival = Session.Survival;
            return survival == null ? full : survival.LanternRadius(PlaySession.LocalPlayer, full);
        }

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

        /// <summary>แผนที่นี้คือข้างบนหรือข้างล่าง ใช้กำกับตำแหน่งของที่ตกพื้น หัวข้อ 10 ขั้น F</summary>
        protected abstract bool OnSurfaceMap { get; }

        int _pickupTileX = int.MinValue;
        int _pickupTileY = int.MinValue;
        int _pickupVersion = -1;

        /// <summary>
        /// เดินทับของที่ตกอยู่ในรัศมีแล้วเก็บเข้ากระเป๋า หัวข้อ 10 ขั้น F เรียกทุกเฟรมหลังตัวละครเดิน
        /// ทำเฉพาะตอนที่ย้ายช่องหรือมีของตกใหม่ จึงไม่ต้องไล่ดูทั้งรายการทุกเฟรม
        /// </summary>
        public void CollectDrops()
        {
            GroundDrops drops = Session.Drops;
            if (drops == null) return;

            int x = Mathf.FloorToInt(Player.X), y = Mathf.FloorToInt(Player.Y);
            if (x == _pickupTileX && y == _pickupTileY && drops.Version == _pickupVersion) return;
            _pickupTileX = x;
            _pickupTileY = y;
            _pickupVersion = drops.Version;
            if (drops.Count == 0) return;

            List<KeyValuePair<string, int>> taken = drops.Pickup(OnSurfaceMap, x, y, Session.Items, PlayerChunk);
            if (taken.Count == 0) return;
            _pickupVersion = drops.Version;
            Session.Message = "Picked up " + string.Join(", ", taken.Select(pair => "+" + pair.Value + " " + pair.Key));
        }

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
