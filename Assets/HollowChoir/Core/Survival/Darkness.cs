using System;
using System.Collections.Generic;
using System.Linq;
using HollowChoir.Logging;
using HollowChoir.World;

namespace HollowChoir.Survival
{
    /// <summary>
    /// ความมืดทำร้ายร่างกายและความระแวงจากความลึก หัวข้อ 9 ขั้น D
    /// เกมเป็นฝ่ายวัดว่าตรงที่ยืนสว่างแค่ไหน (ตะเกียง + แสงแวดล้อมตามความลึก) คลาสนี้เป็นฝ่ายตัดสินผล
    /// ความระแวงมีผลต่อการรับรู้เท่านั้น ตามที่ตกลงไว้ว่าต้องไม่กลบดราม่าในหมู่บ้าน (หัวข้อ 4)
    /// </summary>
    public sealed class Darkness
    {
        static readonly ModuleLog Log = GameLog.For("Survival");

        public SurvivalConfig Config { get; }
        public Vitals Vitals => _vitals;
        readonly Vitals _vitals;
        readonly Dictionary<int, PlayerDarkness> _players = new Dictionary<int, PlayerDarkness>();

        /// <exception cref="ArgumentException">survival.json ใช้ไม่ได้</exception>
        public Darkness(SurvivalConfig config, Vitals vitals)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (vitals == null) throw new ArgumentNullException(nameof(vitals));
            List<string> problems = config.Validate();
            if (problems.Count > 0) throw new ArgumentException("Invalid survival config: " + string.Join("; ", problems));

            Config = config;
            _vitals = vitals;
            Log.Info("Darkness ready", new
            {
                config.darkness.lightSafe,
                config.darkness.graceSeconds,
                config.darkness.damagePerSecond,
                config.darkness.deepFactor,
                config.dread.perMinute,
                config.dread.calmPerMinute,
                mode = vitals.Mode.id
            }, null);
        }

        public PlayerDarkness Of(int player)
        {
            if (!_players.TryGetValue(player, out PlayerDarkness darkness))
            {
                darkness = new PlayerDarkness(this, player);
                _players.Add(player, darkness);
                Log.Info("New darkness record", new { player }, null);
            }
            return darkness;
        }

        /// <param name="light">0-1 แสงที่ตัวผู้เล่นรวมตะเกียงแล้ว</param>
        /// <param name="depth">0-1 ว่าอยู่ลึกแค่ไหน 0 = หมู่บ้าน 1 = ก้นของโลก</param>
        public void Advance(int player, float seconds, float light, float depth, ChunkCoord chunk)
        {
            if (seconds <= 0) return;
            Of(player).Advance(seconds, light, depth, chunk);
        }

        /// <summary>ความระแวงทำให้เก็บ xp ช้าลงไหม ค่าในไฟล์เป็น 0 จึงไม่กระทบการเล่น</summary>
        public float XpBonus(int player)
        {
            float penalty = Config.dread.xpPenalty;
            return penalty <= 0 ? 1 : 1 - penalty * Of(player).Fraction;
        }

        public void Restore(int player, DarknessSave save)
        {
            PlayerDarkness darkness = Of(player);
            if (save == null) return;

            int max = Config.dread.max;
            if (save.dread < 0 || save.dread > max)
                throw new FormatException("dread of player " + save.player + ": " + save.dread + " is outside 0 to " + max);

            darkness.SetSaved(save.dread);
            Log.Received("dread of player " + player, new { save.dread }, null);
        }

        public DarknessSave[] Save()
        {
            return _players.Values.OrderBy(darkness => darkness.Player).Select(darkness => darkness.ToSave()).ToArray();
        }

        /// <summary>ผลของความมืดต่อผู้เล่นหนึ่งคน</summary>
        public sealed class PlayerDarkness
        {
            readonly Darkness _owner;
            float _damage;
            bool _shook, _whispered, _dimmed;

            public int Player { get; }
            /// <summary>0-1 แสงล่าสุดที่วัดได้</summary>
            public float Light { get; private set; }
            /// <summary>0-1 ลึกแค่ไหน</summary>
            public float Depth { get; private set; }
            /// <summary>อยู่ในความมืดต่อเนื่องมากี่วินาที</summary>
            public float SecondsInDark { get; private set; }
            /// <summary>ความระแวงที่สะสมไว้</summary>
            public float Dread { get; private set; }

            internal PlayerDarkness(Darkness owner, int player)
            {
                _owner = owner;
                Player = player;
                Light = 1;
            }

            public int Max => _owner.Config.dread.max;

            /// <summary>0-1 ความระแวงที่เหลือ ใช้วาดแถบและตั้งค่าภาพ</summary>
            public float Fraction
            {
                get
                {
                    int max = Max;
                    return max <= 0 ? 0 : Math.Max(0, Math.Min(1, Dread / max));
                }
            }

            /// <summary>true = มืดกว่าที่กติกาถือว่าปลอดภัย</summary>
            public bool Dark => Light < _owner.Config.darkness.lightSafe;

            /// <summary>true = มืดนานพอแล้ว จึงกำลังเสียเลือด</summary>
            public bool Damaging => Dark && SecondsInDark >= _owner.Config.darkness.graceSeconds;

            public bool Shakes => Fraction >= _owner.Config.dread.shakeFraction;
            public bool Whispers => Fraction >= _owner.Config.dread.whisperFraction;
            public bool Dims => Fraction >= _owner.Config.dread.dimFraction;

            /// <summary>0-1 ว่าควรสั่นภาพแค่ไหน ใช้ตั้ง camera และสีแสง</summary>
            public float Shake
            {
                get
                {
                    float at = _owner.Config.dread.shakeFraction;
                    if (Fraction < at) return 0;
                    return (Fraction - at) / (1 - at);
                }
            }

            /// <summary>ตัวคูณรัศมีตะเกียงตอนระแวงจัด เห็นใกล้ตัวเข้าไปอีก</summary>
            public float Dim => Dims ? 0.7f : 1;

            public void Advance(float seconds, float light, float depth, ChunkCoord chunk)
            {
                SurvivalConfig.DarknessRules dark = _owner.Config.darkness;
                SurvivalConfig.DreadRules dread = _owner.Config.dread;
                bool wasDark = Dark;
                Light = Math.Max(0, Math.Min(1, light));
                Depth = Math.Max(0, Math.Min(1, depth));

                if (Dark)
                {
                    if (!wasDark) Log.Warn("The dark closes in", new { player = Player, Light, Depth = (float)Math.Round(Depth, 2), grace = dark.graceSeconds }, null, chunk);
                    SecondsInDark += seconds;
                    Dread = Math.Min(Max, Dread + seconds * dread.perMinute / 60f * (0.5f + 0.5f * (float)Depth));
                }
                else
                {
                    if (SecondsInDark > 0) Log.Info("Into the light", new { player = Player, SecondsInDark = (int)SecondsInDark }, chunk);
                    SecondsInDark = 0;
                    Dread = Math.Max(0, Dread - seconds * dread.calmPerMinute / 60f);
                }

                ReportThresholds(dread, chunk);

                if (!Damaging) { _damage = 0; return; }
                if (SecondsInDark - seconds < dark.graceSeconds)
                    Log.Warn("The dark starts to hurt", new { player = Player, dark.graceSeconds, dark.damagePerSecond, mode = _owner._vitals.Mode.id }, null, chunk);

                _damage += seconds * dark.damagePerSecond * _owner._vitals.Mode.darkRate;
                int whole = (int)_damage;
                if (whole < 1) return;

                _damage -= whole;
                _owner._vitals.Of(Player).Hurt(whole, "darkness", chunk);
            }

            /// <summary>เขียน log ครั้งเดียวตอนความระแวงข้ามแต่ละเกณฑ์</summary>
            void ReportThresholds(SurvivalConfig.DreadRules dread, ChunkCoord chunk)
            {
                float fraction = Fraction;
                WarnOnce(ref _shook, fraction >= dread.shakeFraction, "The view begins to shake", chunk);
                WarnOnce(ref _whispered, fraction >= dread.whisperFraction, "Whispers start", chunk);
                WarnOnce(ref _dimmed, fraction >= dread.dimFraction, "The lantern feels small", chunk);
            }

            void WarnOnce(ref bool flag, bool now, string message, ChunkCoord chunk)
            {
                if (flag == now) return;
                flag = now;
                if (now) Log.Warn(message, new { player = Player, dread = (int)Dread, max = Max }, null, chunk);
            }

            internal void SetSaved(float dread)
            {
                Dread = dread;
                _damage = 0;
            }

            public DarknessSave ToSave()
            {
                return new DarknessSave { player = Player, dread = (int)Math.Round(Dread) };
            }
        }
    }
}
