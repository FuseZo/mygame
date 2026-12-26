using System;
using System.Collections.Generic;
using System.Linq;
using HollowChoir.Logging;
using HollowChoir.World;

namespace HollowChoir.Survival
{
    /// <summary>
    /// เลือดและความตายของผู้เล่นหนึ่งคนขึ้นไป เก็บแยกต่อผู้เล่นเหมือนทักษะ
    /// host เป็นฝ่ายคำนวณแล้วส่งผลให้ทุกเครื่องตรงกัน (หัวข้อ 7.4)
    /// </summary>
    public sealed class Vitals
    {
        static readonly ModuleLog Log = GameLog.For("Survival");

        public SurvivalConfig Config { get; }
        /// <summary>โหมดของโลกนี้ ล็อกไว้ในไฟล์เซฟ เปลี่ยนไม่ได้กลางคัน</summary>
        public SurvivalConfig.Mode Mode { get; private set; }

        readonly Dictionary<int, PlayerVitals> _players = new Dictionary<int, PlayerVitals>();

        /// <exception cref="ArgumentException">survival.json ใช้ไม่ได้ ข้อความมีปัญหาทุกข้อ</exception>
        public Vitals(SurvivalConfig config)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            List<string> problems = config.Validate();
            if (problems.Count > 0) throw new ArgumentException("Invalid survival config: " + string.Join("; ", problems));

            Config = config;
            Mode = config.Find(config.defaultMode);
            Log.Info("Survival ready", new { mode = Mode.id, Mode.name, Mode.lethal, Mode.reviveByFriend, Mode.loseItemsOnDeath, config.maxHealth }, null);
        }

        /// <summary>ตอนสร้างโลกใหม่: ใช้โหมดที่เจ้าของเลือกไว้ใน Inspector เว้นว่าง = defaultMode ในไฟล์</summary>
        public bool UseMode(string requested, out string problem)
        {
            problem = null;
            if (string.IsNullOrEmpty(requested)) return true;

            SurvivalConfig.Mode mode = Config.Find(requested);
            if (mode == null)
            {
                problem = "survival.json has no mode '" + requested + "'";
                Log.Warn("Unknown difficulty mode, using the one from the file", new { requested, keeping = Mode.id }, null, null);
                return false;
            }

            Mode = mode;
            Log.Info("World difficulty", new { mode = mode.id, mode.name, mode.lethal, mode.loseItemsOnDeath, from = "new world" }, null);
            return true;
        }

        /// <summary>ตอนเปิดไฟล์เซฟ: โลกหนึ่งใบมีโหมดเดียว เก็บไว้ตั้งแต่วันแรกที่สร้าง</summary>
        public bool LoadMode(string saved)
        {
            if (string.IsNullOrEmpty(saved))
            {
                Log.Info("This save was made before difficulty modes, using " + Mode.id, new { saved }, null);
                return true;
            }

            SurvivalConfig.Mode mode = Config.Find(saved);
            if (mode == null)
            {
                Log.Warn("The save names a mode that no longer exists, keeping " + Mode.id, new { saved }, null, null);
                return false;
            }

            Mode = mode;
            Log.Info("World difficulty", new { mode = mode.id, mode.name, mode.lethal, mode.loseItemsOnDeath, from = "save" }, null);
            return true;
        }

        public PlayerVitals Of(int player)
        {
            if (!_players.TryGetValue(player, out PlayerVitals vitals))
            {
                vitals = new PlayerVitals(this, player);
                _players.Add(player, vitals);
                Log.Info("New vitals record", new { player, health = vitals.Health }, null);
            }
            return vitals;
        }

        /// <summary>เพื่อนที่มายืนข้าง ๆ ปลุกให้ลุกได้ หัวข้อ 7.4 co-op</summary>
        public bool TryRevive(int player, ChunkCoord chunk, out string problem)
        {
            return Of(player).Revive(chunk, out problem);
        }

        public void Restore(int player, VitalsSave save)
        {
            PlayerVitals vitals = Of(player);
            if (save == null) return;

            if (save.health < 0 || save.health > Config.maxHealth)
                throw new FormatException("vitals of player " + save.player + ": health " + save.health + " is outside 0 to " + Config.maxHealth);
            if (save.downed && save.health > 0)
                Log.Warn("A saved player is downed but still has health, treating them as downed", new { player = save.player, save.health }, null, null);

            vitals.SetSaved(save.health, save.downed);
            Log.Received("vitals of player " + player, new { save.health, save.downed }, null);
        }

        public VitalsSave[] Save()
        {
            return _players.Values.OrderBy(vitals => vitals.Player).Select(vitals => vitals.ToSave()).ToArray();
        }

        /// <summary>สุขภาพของผู้เล่นหนึ่งคน</summary>
        public sealed class PlayerVitals
        {
            readonly Vitals _owner;

            public int Player { get; }
            public int Health { get; private set; }
            /// <summary>true = ล้มอยู่ เดินไม่ได้ ต้องให้เพื่อนปลุก หรือกลับฐานถ้าเล่นคนเดียว</summary>
            public bool Down { get; private set; }
            /// <summary>กี่ครั้งที่ล้มลง ใช้เป็นสัญญาณให้เกมพาผู้เล่นกลับฐาน</summary>
            public int Downs { get; private set; }
            /// <summary>สาเหตุล่าสุดที่ล้ม ใช้เขียนข้อความให้ผู้เล่นเห็น</summary>
            public string LastCause { get; private set; } = "";

            internal PlayerVitals(Vitals owner, int player)
            {
                _owner = owner;
                Player = player;
                Health = owner.Config.maxHealth;
            }

            public int MaxHealth => _owner.Config.maxHealth;

            /// <summary>true = แถบเลือดควรเตือนว่าอันตราย</summary>
            public bool IsLow => Health <= (int)Math.Round(MaxHealth * _owner.Config.lowHealthFraction);

            /// <summary>
            /// รับความเสียหาย ถ้าหมดและโหมดไม่ฆ่า จะเหลือเลือด 1 แล้วหมดแรงแทน
            /// </summary>
            public Harm Hurt(int amount, string cause, ChunkCoord chunk)
            {
                if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount), amount, "Use Heal to give health back");
                if (Down) return new Harm(Health, true, false, false);
                if (amount == 0) return new Harm(Health, false, false, false);

                int left = Health - amount;
                bool died = left <= 0;
                if (!died) Health = left;
                else if (_owner.Mode.lethal) Health = 0;
                else Health = 1; // ผ่อนคลาย: ไม่ตาย แค่หมดแรง

                if (!died)
                {
                    Log.Info("Hurt", new { player = Player, amount, cause, health = Health, max = MaxHealth }, chunk);
                    return new Harm(Health, false, false, IsLow);
                }

                Down = true;
                Downs++;
                LastCause = cause ?? "";
                Log.Info(Health == 0 ? "Player died" : "Player is exhausted", new { player = Player, cause, mode = _owner.Mode.id, Health }, chunk);
                return new Harm(Health, true, Health == 0, true);
            }

            public void Heal(int amount, string cause, ChunkCoord chunk)
            {
                if (amount <= 0 || Down) return;
                int before = Health;
                Health = Math.Min(MaxHealth, Health + amount);
                if (Health != before) Log.Info("Healed", new { player = Player, cause, from = before, health = Health }, chunk);
            }

            /// <summary>เพื่อนปลุกให้ลุก หัวข้อ 7.4</summary>
            public bool Revive(ChunkCoord chunk, out string problem)
            {
                problem = null;
                if (!Down) problem = "they are not down";
                else if (!_owner.Mode.reviveByFriend) problem = "nobody can be revived in mode " + _owner.Mode.id;
                else if (Health > 0) problem = null; // หมดแรงแบบโหมดผ่อนคลาย ปลุกได้เสมอ

                if (problem != null)
                {
                    Log.Info("Cannot revive", new { player = Player, problem }, chunk);
                    return false;
                }

                Down = false;
                Health = Math.Max(1, _owner.Config.reviveHealth);
                Log.Info("Revived", new { player = Player, Health, mode = _owner.Mode.id }, chunk);
                return true;
            }

            /// <summary>กลับถึงฐานแล้ว พักจนเต็มเลือด</summary>
            public void Recover(ChunkCoord chunk, string cause)
            {
                if (!Down && Health == MaxHealth) return;
                Down = false;
                Health = MaxHealth;
                Log.Info("Recovered at the base", new { player = Player, cause, Health }, chunk);
            }

            /// <summary>
            /// โหมดเสียงเรียก: เสียงเอาของคืนเมื่อตาย คืนชื่อของที่เสียไปเพื่อให้เกมเขียนบอกผู้เล่นได้
            /// </summary>
            /// <param name="keep">ของที่จะไม่ถูกเอาคืน เช่นเครื่องมือชิ้นเดียวที่มี null = เอาทุกอย่าง</param>
            public string[] TakeItemsFromDeath(Inventory items, ChunkCoord chunk, Func<string, bool> keep = null)
            {
                int count = _owner.Mode.loseItemsOnDeath;
                if (!Down || Health > 0 || count <= 0 || items == null) return new string[0];

                // เรียงชื่อแน่นอนเสมอ host กับเครื่องเพื่อนจึงเสียของชิ้นเดียวกัน
                string[] lost = items.Items
                    .Where(stack => stack.Value > 0 && (keep == null || !keep(stack.Key)))
                    .Select(stack => stack.Key).OrderByDescending(id => id, StringComparer.Ordinal).Take(count).ToArray();
                foreach (string id in lost)
                {
                    int amount = items.Count(id);
                    items.TryTake(id, amount);
                    Log.Info("The whisper took something back", new { player = Player, item = id, amount }, chunk);
                }
                return lost;
            }

            internal void SetSaved(int health, bool downed)
            {
                Health = health;
                Down = downed;
            }

            public VitalsSave ToSave()
            {
                return new VitalsSave { player = Player, health = Health, downed = Down };
            }
        }

        /// <summary>ผลของความเสียหายหนึ่งครั้ง ใช้เลือกข้อความที่จะแสดง</summary>
        public struct Harm
        {
            public int Health { get; }
            public bool Downed { get; }
            /// <summary>false = แค่หมดแรง เพราะโหมดนี้ไม่ฆ่า</summary>
            public bool Died { get; }
            public bool Low { get; }

            internal Harm(int health, bool downed, bool died, bool low)
            {
                Health = health;
                Downed = downed;
                Died = died;
                Low = low;
            }
        }
    }
}
