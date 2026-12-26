using System;
using HollowChoir.Logging;
using HollowChoir.World;

namespace HollowChoir.Survival
{
    /// <summary>
    /// ระบบเอาตัวรอดของโลกหนึ่งใบ: เลือด ความหิว เชื้อเพลิงตะเกียง ความมืด ความระแวง การจมน้ำ และโพรงถล่ม
    /// ทุกอย่างใช้แกน Vitals เดียวกัน จึงมีทางตายทางเดียวที่เกมต้องจัดการ (หัวข้อ 9)
    /// เกมเป็นฝ่ายวัดว่าตรงที่ยืนมืดหรืออยู่ในน้ำแค่ไหน คลาสนี้เป็นฝ่ายตัดสินผล
    /// </summary>
    public sealed class SurvivalState
    {
        static readonly ModuleLog Log = GameLog.For("Survival");

        public SurvivalConfig Config { get; }
        public Vitals Vitals { get; }
        public Hunger Hunger { get; }
        public Lamp Lamp { get; }
        public Darkness Darkness { get; }
        public Breath Breath { get; }
        /// <summary>โพรงถล่มต้องใช้ world seed จึงสุ่มเหมือนเดิมทุกครั้ง</summary>
        public CaveIn CaveIn { get; }

        /// <exception cref="ArgumentException">survival.json ใช้ไม่ได้ ข้อความมีปัญหาทุกข้อ</exception>
        public SurvivalState(SurvivalConfig config, long worldSeed)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));

            Config = config;
            Vitals = new Vitals(config);
            Hunger = new Hunger(config, Vitals);
            Lamp = new Lamp(config, Vitals);
            Darkness = new Darkness(config, Vitals);
            Breath = new Breath(config, Vitals);
            CaveIn = new CaveIn(config.caveIn, worldSeed);
            Log.Info("Survival systems ready", new { mode = Vitals.Mode.id, config.lamp.oilItem, config.caveIn.block, minutes = Math.Round(Lamp.MinutesFull, 1) }, null);
        }

        /// <summary>แสงที่ตัวผู้เล่นได้จริง รวมวงแสงของตะเกียงที่ถืออยู่แล้ว 0-1</summary>
        public float LightOf(int player, float placeLight)
        {
            return Math.Max(placeLight, Lamp.Of(player).Light);
        }

        /// <summary>ต้องเปิดตะเกียงตรงที่ผู้เล่นอยู่ไหม ใช้ทั้งเผาเชื้อเพลิงและตัดสินความมืด</summary>
        public bool NeedsLight(float placeLight)
        {
            return placeLight < Config.darkness.lightSafe;
        }

        /// <summary>เดินเวลาทุกระบบที่เดินเองต่อหนึ่งเฟรม</summary>
        /// <param name="needsLight">แสงของสถานที่นี้ต่ำพอที่ต้องเปิดตะเกียง</param>
        /// <param name="light">0-1 แสงที่ตัวผู้เล่นได้ รวมตะเกียงแล้ว</param>
        /// <param name="depth">0-1 ว่าอยู่ลึกแค่ไหน 0 = บนดิน</param>
        /// <param name="inWater">ยืนอยู่ในช่องน้ำ</param>
        public void Advance(int player, float seconds, bool needsLight, float light, float depth, bool inWater, ChunkCoord chunk)
        {
            if (seconds <= 0) return;

            Hunger.Advance(player, seconds, chunk);
            // อ่อนแรงจาก ความหิว = ตะเกียงเผาเร็วขึ้น หัวข้อ 12.2
            Lamp.Advance(player, seconds * Hunger.Of(player).BurnFactor, needsLight, chunk);
            Darkness.Advance(player, seconds, light, depth, chunk);
            Breath.Advance(player, seconds, inWater, chunk);
        }

        /// <summary>ตัวคูณ xp รวมท้องอิ่มกับความระแวง (dread.xpPenalty = 0 จึงไม่กระทบโดยค่าตั้งต้น)</summary>
        public float XpBonus(int player)
        {
            return Hunger.XpBonus(player) * Darkness.XpBonus(player);
        }

        /// <summary>ตัวคูณความเร็วเดินของโหมดนี้ อ่อนแรงเพราะหิวคือเดินช้าลง (หัวข้อ 12.2)</summary>
        public float WalkSpeed(int player)
        {
            return Hunger.Of(player).SpeedFactor;
        }

        /// <summary>true = ล้มอยู่ในน้ำ เกมต้องพาขึ้นฝั่ง</summary>
        public bool NeedsRescue(int player)
        {
            return Breath.Of(player).NeedsRescue;
        }

        /// <summary>รัศมีตะเกียงที่ควรใช้กับ shader ตอนนี้ รวมผลของความระแวงด้วย</summary>
        public float LanternRadius(int player, float full)
        {
            return Lamp.Of(player).Radius(full, Darkness.Of(player).Dim);
        }

        /// <summary>เขียนลงเซฟ: เก็บเฉพาะสิ่งที่อยู่ข้ามรอบการเล่น</summary>
        public void WriteTo(WorldSave save)
        {
            if (save == null) return;
            save.mode = Vitals.Mode.id;
            save.vitals = Vitals.Save();
            save.hunger = Hunger.Save();
            save.lamp = Lamp.Save();
            save.dread = Darkness.Save();
            // ลมหายใจไม่เก็บ เพราะขึ้นฝั่งแล้วกลับเต็มภายใน breath.refillSeconds
        }

        /// <summary>อ่านจากเซฟ เซฟรุ่นเก่าที่ไม่มีรายการเหล่านี้ปล่อยให้ใช้ค่าตั้งต้นของไฟล์</summary>
        public void ReadFrom(WorldSave save)
        {
            if (save == null) return;
            Vitals.LoadMode(save.mode);
            if (save.version > WorldSave.BeforeSurvival) foreach (VitalsSave record in save.vitals ?? new VitalsSave[0]) Vitals.Restore(record?.player ?? 0, record);
            if (save.version > WorldSave.BeforeHunger) foreach (HungerSave record in save.hunger ?? new HungerSave[0]) Hunger.Restore(record?.player ?? 0, record);
            if (save.version > WorldSave.BeforeLamp) foreach (LampSave record in save.lamp ?? new LampSave[0]) Lamp.Restore(record?.player ?? 0, record);
            if (save.version > WorldSave.BeforeLamp) foreach (DarknessSave record in save.dread ?? new DarknessSave[0]) Darkness.Restore(record?.player ?? 0, record);
        }
    }
}
