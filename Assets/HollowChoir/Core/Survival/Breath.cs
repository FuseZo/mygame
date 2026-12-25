using System;
using System.Collections.Generic;
using System.Linq;
using HollowChoir.Logging;
using HollowChoir.World;

namespace HollowChoir.Survival
{
    /// <summary>
    /// การจมน้ำตามหัวข้อ 9 ขั้น D: ยืนในช่องน้ำคือกลั้นหายใจ หมดลมแล้วเสียเลือด
    /// เมื่อ NeedsRescue เป็น true เกมจะพาน้ำพัดผู้เล่นกลับขึ้นฝั่ง เพราะไม่ต้องการให้ตายคาที่ใต้น้ำ
    /// </summary>
    public sealed class Breath
    {
        static readonly ModuleLog Log = GameLog.For("Survival");

        public SurvivalConfig Config { get; }
        public Vitals Vitals => _vitals;
        readonly Vitals _vitals;
        readonly Dictionary<int, PlayerBreath> _players = new Dictionary<int, PlayerBreath>();

        /// <exception cref="ArgumentException">survival.json ใช้ไม่ได้</exception>
        public Breath(SurvivalConfig config, Vitals vitals)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (vitals == null) throw new ArgumentNullException(nameof(vitals));
            List<string> problems = config.Validate();
            if (problems.Count > 0) throw new ArgumentException("Invalid survival config: " + string.Join("; ", problems));

            Config = config;
            _vitals = vitals;
            Log.Info("Breath ready", new { config.breath.maxSeconds, config.breath.damagePerSecond, config.breath.refillSeconds, config.breath.swimSpeed }, null);
        }

        public PlayerBreath Of(int player)
        {
            if (!_players.TryGetValue(player, out PlayerBreath breath))
            {
                breath = new PlayerBreath(this, player);
                _players.Add(player, breath);
                Log.Info("New breath record", new { player }, null);
            }
            return breath;
        }

        /// <summary>เดินเวลาให้ลมของผู้เล่นนี้ inWater = ยืนอยู่ในช่องน้ำ</summary>
        public void Advance(int player, float seconds, bool inWater, ChunkCoord chunk)
        {
            if (seconds <= 0) return;
            Of(player).Advance(seconds, inWater, chunk);
        }

        /// <summary>เกมพาผู้เล่นขึ้นฝั่งแล้ว บอกให้หยุดขอความช่วยเหลือ</summary>
        public void Rescued(int player, ChunkCoord chunk)
        {
            Of(player).Rescued(chunk);
        }

        /// <summary>ว่ายน้ำช้าลงกี่เท่าของความเร็วเดิน ใช้ตอนเดินของผู้เล่น</summary>
        public float SpeedOf(int player)
        {
            return Of(player).InWater ? Config.breath.swimSpeed : 1;
        }

        /// <summary>ลมของผู้เล่นหนึ่งคน ไม่ได้เก็บในไฟล์เซฟ เพราะขึ้นฝั่งแล้วเต็มภายในไม่กี่วินาที</summary>
        public sealed class PlayerBreath
        {
            readonly Breath _owner;
            float _damage;
            bool _told;

            public int Player { get; }
            /// <summary>ลมที่เหลือเป็นวินาที</summary>
            public float Air { get; private set; }
            public bool InWater { get; private set; }
            /// <summary>true = ล้มอยู่ในน้ำ เกมต้องพาขึ้นฝั่ง</summary>
            public bool NeedsRescue { get; private set; }

            internal PlayerBreath(Breath owner, int player)
            {
                _owner = owner;
                Player = player;
                Air = owner.Config.breath.maxSeconds;
            }

            public float Max => _owner.Config.breath.maxSeconds;

            /// <summary>0-1 ลมที่เหลือ ใช้วาดแถบ</summary>
            public float Fraction => Max <= 0 ? 0 : Math.Max(0, Math.Min(1, Air / Max));

            /// <summary>true = หมดลมแล้ว กำลังจมน้ำ</summary>
            public bool Drowning => InWater && Air <= 0;

            public void Advance(float seconds, bool inWater, ChunkCoord chunk)
            {
                float max = Max;
                bool was = InWater;
                InWater = inWater;
                if (inWater && !was) Log.Info("Into the water", new { player = Player, air = (int)Air }, chunk);

                if (!inWater)
                {
                    // ขึ้นฝั่งแล้วลมกลับภายใน refillSeconds ไม่ใช่ทันที กันการสลับเข้าออกแบบกินฟรี
                    Air = Math.Min(max, Air + seconds * max / _owner.Config.breath.refillSeconds);
                    _damage = 0;
                    _told = false;
                    if (was && Air >= max) Log.Info("Breathing again", new { player = Player }, chunk);
                    return;
                }

                Air = Math.Max(0, Air - seconds);
                if (Air > 0) return; // ยังกลั้นหายใจได้ ไม่เสียเลือด

                if (!_told)
                {
                    _told = true;
                    Log.Warn("Out of breath", new { player = Player, breath = max, perSecond = _owner.Config.breath.damagePerSecond }, null, chunk);
                }

                _damage += seconds * _owner.Config.breath.damagePerSecond;
                int whole = (int)_damage;
                if (whole >= 1)
                {
                    _damage -= whole;
                    _owner._vitals.Of(Player).Hurt(whole, "drowning", chunk);
                }

                if (!_owner._vitals.Of(Player).Down) return;
                if (!NeedsRescue) Log.Warn("Underwater and down", new { player = Player, cause = _owner._vitals.Of(Player).LastCause }, null, chunk);
                NeedsRescue = true;
            }

            internal void Rescued(ChunkCoord chunk)
            {
                if (!NeedsRescue) return;
                NeedsRescue = false;
                InWater = false;
                Air = Max;
                _told = false;
                Log.Info("The water pushed them back to the shore", new { player = Player }, chunk);
            }
        }
    }
}
