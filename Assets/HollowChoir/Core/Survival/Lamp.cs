using System;
using System.Collections.Generic;
using System.Linq;
using HollowChoir.Logging;
using HollowChoir.World;

namespace HollowChoir.Survival
{
    /// <summary>
    /// เชื้อเพลิงตะเกียงตามหัวข้อ 9 ขั้น C: แสงไม่ได้มีไม่จำกัด ต้องคราฟต์น้ำมันตะเกียงเติม
    /// ตะเกียงเผาเฉพาะตอนที่ต้องใช้แสง (ใต้ดิน หรือกลางคืนบนดิน) ตามที่ตกลงกับเจ้าของโปรเจกต์
    /// ดับแล้วคือมืดจริง ซึ่งไปต่อกับ Darkness ในขั้น D
    /// </summary>
    public sealed class Lamp
    {
        static readonly ModuleLog Log = GameLog.For("Survival");

        /// <summary>รัศมีลดลงเหลือเท่านี้ของค่าใน camera.json เมื่อเชื้อเพลิงใกล้หมด</summary>
        public const float SmallestScale = 0.45f;

        public SurvivalConfig Config { get; }
        public Vitals Vitals => _vitals;
        readonly Vitals _vitals;
        readonly Dictionary<int, PlayerLamp> _lamps = new Dictionary<int, PlayerLamp>();

        /// <exception cref="ArgumentException">survival.json ใช้ไม่ได้</exception>
        public Lamp(SurvivalConfig config, Vitals vitals)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (vitals == null) throw new ArgumentNullException(nameof(vitals));
            List<string> problems = config.Validate();
            if (problems.Count > 0) throw new ArgumentException("Invalid survival config: " + string.Join("; ", problems));

            Config = config;
            _vitals = vitals;
            Log.Info("Lamp ready", new { config.lamp.max, config.lamp.burnPerMinute, minutes = MinutesFull, oil = config.lamp.oilItem, config.lamp.oilFuel, mode = vitals.Mode.id }, null);
        }

        /// <summary>ตะเกียงเต็มหนึ่งถังอยู่ได้กี่นาทีจริง ใช้เขียนข้อความและตั้งสมดุล</summary>
        public double MinutesFull
        {
            get { return Config.lamp.burnPerMinute <= 0 ? double.PositiveInfinity : Config.lamp.max / (double)Config.lamp.burnPerMinute; }
        }

        public PlayerLamp Of(int player)
        {
            if (!_lamps.TryGetValue(player, out PlayerLamp lamp))
            {
                lamp = new PlayerLamp(this, player);
                _lamps.Add(player, lamp);
                Log.Info("New lamp record", new { player, fuel = lamp.Fuel }, null);
            }
            return lamp;
        }

        /// <summary>เดินเวลาให้ตะเกียงของผู้เล่นนี้ needsLight = ตรงที่ยืนมืดพอต้องเปิดไฟ</summary>
        public void Advance(int player, float seconds, bool needsLight, ChunkCoord chunk)
        {
            if (seconds <= 0 || !needsLight) return;
            Of(player).Burn(seconds, chunk);
        }

        /// <summary>เทน้ำมันหนึ่งขวดลงตะเกียง กดปุ่ม G</summary>
        /// <param name="used">ชื่อน้ำมันที่ใช้</param>
        /// <param name="problem">เหตุผลที่เติมไม่ได้ ใช้แสดงให้ผู้เล่นเห็น</param>
        public bool TryRefuel(int player, Inventory items, ChunkCoord chunk, out string used, out string problem)
        {
            used = null;
            PlayerLamp lamp = Of(player);
            string oil = Config.lamp.oilItem;

            if (items == null || items.Count(oil) <= 0) problem = "no " + oil + " in your bag";
            else if (lamp.Full) problem = "the lamp is already full";
            else problem = null;

            if (problem != null)
            {
                Log.Info("Cannot refuel: " + problem, new { player, has = items == null ? 0 : items.Count(oil), fuel = (int)lamp.Fuel }, chunk);
                return false;
            }

            items.TryTake(oil, 1);
            used = oil;
            lamp.Fill(Config.lamp.oilFuel, chunk);
            return true;
        }

        public void Restore(int player, LampSave save)
        {
            PlayerLamp lamp = Of(player);
            if (save == null) return;

            int max = Config.lamp.max;
            if (save.fuel < 0 || save.fuel > max)
                throw new FormatException("lamp of player " + save.player + ": fuel " + save.fuel + " is outside 0 to " + max);

            lamp.SetSaved(save.fuel);
            Log.Received("lamp of player " + player, new { save.fuel }, null);
        }

        public LampSave[] Save()
        {
            return _lamps.Values.OrderBy(lamp => lamp.Player).Select(lamp => lamp.ToSave()).ToArray();
        }

        /// <summary>ตะเกียงของผู้เล่นหนึ่งคน</summary>
        public sealed class PlayerLamp
        {
            readonly Lamp _owner;

            public int Player { get; }
            /// <summary>เชื้อเพลิงที่เหลือ หน่วยเดียวกับ lamp.max</summary>
            public float Fuel { get; private set; }

            internal PlayerLamp(Lamp owner, int player)
            {
                _owner = owner;
                Player = player;
                Fuel = owner.Config.lamp.max;
            }

            public int Max => _owner.Config.lamp.max;

            /// <summary>0-1 ที่เหลือ ใช้วาดแถบและย่อแสง</summary>
            public float Fraction
            {
                get
                {
                    int max = Max;
                    if (max <= 0) return 0;
                    return Math.Max(0, Math.Min(1, Fuel / max));
                }
            }

            public bool Full => Fuel >= Max;

            /// <summary>เหลือต่ำกว่า lamp.diesAtFraction = ดับเอง ต่อให้ยังมีเชื้อเพลิงค้างอยู่</summary>
            public bool Lit => Fuel > Max * _owner.Config.lamp.diesAtFraction;

            public bool Out => !Lit;

            /// <summary>ใกล้หมด ควรเตือนผู้เล่นและให้แสงริบหรี่</summary>
            public bool Low => Lit && Fraction < _owner.Config.lamp.lowFraction;

            /// <summary>แสงที่ตัวผู้เล่นได้ ยืนอยู่กลางวงของตัวเองเสมอ ดับ = 0</summary>
            public float Light => Lit ? 1 : 0;

            /// <summary>รัศมีที่ควรส่งให้ shader ตอนดับได้ 0 ซึ่งคือมืดจริง</summary>
            public float Radius(float full, float dim = 1)
            {
                if (!Lit || full <= 0) return 0;
                return full * (SmallestScale + (1 - SmallestScale) * Fraction) * Math.Max(0, Math.Min(1, dim));
            }

            /// <summary>เผาเชื้อเพลิงตามเวลาที่ใช้ในที่มืด</summary>
            public void Burn(float seconds, ChunkCoord chunk)
            {
                if (seconds <= 0 || !Lit) return;

                bool wasLow = Low;
                float before = Fuel;
                Fuel = Math.Max(0, Fuel - seconds * _owner.Config.lamp.burnPerMinute / 60f);

                if (!wasLow && Low)
                    Log.Warn("The lamp is running low", new { player = Player, fuel = (int)Fuel, max = Max }, null, chunk);
                if (before > 0 && !Lit)
                    Log.Warn("The lamp went out", new { player = Player, fuel = (int)Fuel, needs = _owner.Config.lamp.oilItem }, null, chunk);
            }

            /// <summary>เทเชื้อเพลิงเพิ่ม</summary>
            public void Fill(int units, ChunkCoord chunk)
            {
                int max = Max;
                float before = Fuel;
                Fuel = Math.Min(max, Fuel + units);
                Log.Info("Refuelled", new { player = Player, units, from = (int)before, fuel = (int)Fuel, max }, chunk);
            }

            internal void SetSaved(float fuel)
            {
                Fuel = fuel;
            }

            public LampSave ToSave()
            {
                return new LampSave { player = Player, fuel = (int)Math.Round(Fuel) };
            }
        }
    }
}
