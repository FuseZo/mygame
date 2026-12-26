using System;
using System.Collections.Generic;
using System.Linq;
using HollowChoir.Logging;
using HollowChoir.World;

namespace HollowChoir.Survival
{
    /// <summary>
    /// ความหิวตามหัวข้อ 9 เดินตามเวลาจริงทั้งสองแผนที่ กินแล้วอิ่มและเก็บ xp ได้เร็วขึ้น
    /// คำนวณจาก Vitals ของโหมดเดียวกัน จึงรู้ว่าหิวจัดแล้วต้องทำร้ายร่างกายเท่าไร
    /// </summary>
    public sealed class Hunger
    {
        static readonly ModuleLog Log = GameLog.For("Survival");

        public SurvivalConfig Config { get; }
        /// <summary>โหมดและเลือดที่ความหิวไปทำร้ายได้</summary>
        public Vitals Vitals => _vitals;
        readonly Vitals _vitals;
        readonly Dictionary<int, PlayerHunger> _players = new Dictionary<int, PlayerHunger>();

        public Hunger(SurvivalConfig config, Vitals vitals)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (vitals == null) throw new ArgumentNullException(nameof(vitals));
            List<string> problems = config.Validate();
            if (problems.Count > 0) throw new ArgumentException("Invalid survival config: " + string.Join("; ", problems));

            Config = config;
            _vitals = vitals;
            Log.Info("Hunger ready", new { config.hunger.max, config.hunger.perMinute, foods = config.hunger.foods.Length, mode = vitals.Mode.id }, null);
        }

        public PlayerHunger Of(int player)
        {
            if (!_players.TryGetValue(player, out PlayerHunger hunger))
            {
                hunger = new PlayerHunger(this, player);
                _players.Add(player, hunger);
                Log.Info("New hunger record", new { player, hunger = hunger.Value }, null);
            }
            return hunger;
        }

        /// <summary>กินของที่อิ่มที่สุดในกระเป๋า</summary>
        public bool TryEat(int player, Inventory items, ChunkCoord chunk, out SurvivalConfig.Food ate, out string problem)
        {
            problem = null;
            ate = null;
            PlayerHunger hunger = Of(player);
            SurvivalConfig.Food food = Config.Edible(items);

            if (food == null) problem = "nothing to eat in your bag";
            else if (hunger.Full) problem = "you are not hungry";

            if (problem != null)
            {
                Log.Info("Cannot eat: " + problem, new { player, has = items == null ? "" : string.Join(", ", items.Items.Select(item => item.Key + " " + item.Value)) }, chunk);
                return false;
            }

            items.TryTake(food.item, 1);
            hunger.Eat(food, chunk);
            ate = food;
            return true;
        }

        /// <summary>เดินเวลา ความหิวลด และถ้าหิวจัดจะเสียเลือด</summary>
        public void Advance(int player, float seconds, ChunkCoord chunk)
        {
            if (seconds <= 0) return;
            Of(player).Advance(seconds, chunk);
        }

        public void Restore(int player, HungerSave save)
        {
            PlayerHunger hunger = Of(player);
            if (save == null) return;

            int max = Config.hunger.max;
            if (save.hunger < 0 || save.hunger > max)
                throw new FormatException("hunger of player " + save.player + ": " + save.hunger + " is outside 0 to " + max);
            if (save.fedSeconds < 0)
                throw new FormatException("hunger of player " + save.player + ": fedSeconds " + save.fedSeconds + " is negative");

            hunger.SetSaved(save.hunger, save.fedSeconds);
            Log.Received("hunger of player " + player, new { save.hunger, save.fedSeconds }, null);
        }

        public HungerSave[] Save()
        {
            return _players.Values.OrderBy(hunger => hunger.Player).Select(hunger => hunger.ToSave()).ToArray();
        }

        /// <summary>บัฟอิ่มมีผลต่อ xp ของผู้เล่นนี้ไหม อ่อนแรงจากหิวคือลดกลับ (หัวข้อ 12.2)</summary>
        public float XpBonus(int player)
        {
            PlayerHunger mine = Of(player);
            return (mine.Fed ? 1 + Config.hunger.fedXpBonus : 1) * mine.XpFactor;
        }

        /// <summary>ความหิวของผู้เล่นหนึ่งคน</summary>
        public sealed class PlayerHunger
        {
            readonly Hunger _owner;
            float _starveDamage;
            bool _weakLogged;

            public int Player { get; }
            /// <summary>0 = หิวจัด, ค่าเต็ม = อิ่ม</summary>
            public float Value { get; private set; }
            public float FedSeconds { get; private set; }

            internal PlayerHunger(Hunger owner, int player)
            {
                _owner = owner;
                Player = player;
                Value = owner.Config.hunger.max;
            }

            public int Max => _owner.Config.hunger.max;
            public bool Full => Value >= Max;
            /// <summary>true = กำลังอิ่มจากของดีที่กินเข้าไป</summary>
            public bool Fed => FedSeconds > 0;
            /// <summary>true = หิวจนถึงขั้นเสียเลือด มีผลเฉพาะโหมดที่ starveDamages</summary>
            public bool Starving => Value <= Max * _owner.Config.hunger.starveBelow;
            /// <summary>true = หิวจนอ่อนแรง หัวข้อ 12.2 ความหิวเบากว่าความมืด จึงลดกำลัง ไม่ได้ฆ่า</summary>
            public bool Weak => Value <= Max * _owner.Config.hunger.weakBelow;

            /// <summary>ตัวคูณความเร็วเดินเมื่ออ่อนแรง 1 = ปกติ</summary>
            public float SpeedFactor => Weak ? _owner.Config.hunger.weakSpeed : 1f;
            /// <summary>ตัวคูณ xp เมื่ออ่อนแรง 1 = ปกติ</summary>
            public float XpFactor => Weak ? _owner.Config.hunger.weakXp : 1f;
            /// <summary>ตะเกียงเผาเร็วขึ้นกี่เท่าเมื่ออ่อนแรง</summary>
            public float BurnFactor => Weak ? _owner.Config.hunger.weakBurn : 1f;

            /// <summary>0-1 ที่เหลือ ใช้วาดแถบความหิว</summary>
            public float Fraction => Math.Max(0, Math.Min(1, Value / Max));

            public void Advance(float seconds, ChunkCoord chunk)
            {
                float rate = _owner._vitals.Mode.hungerRate * _owner.Config.hunger.perMinute / 60f;
                bool wasStarving = Starving;

                Value = Math.Max(0, Value - seconds * rate);
                if (FedSeconds > 0)
                {
                    FedSeconds = Math.Max(0, FedSeconds - seconds);
                    if (FedSeconds == 0) Log.Info("The meal wore off", new { player = Player }, chunk);
                }

                if (Weak && !_weakLogged)
                {
                    _weakLogged = true;
                    Log.Info("Hunger is slowing the player down", new { player = Player, value = (int)Value, weakBelow = _owner.Config.hunger.weakBelow, speed = _owner.Config.hunger.weakSpeed }, chunk);
                }

                if (!Starving || !_owner._vitals.Mode.starveDamages) { _starveDamage = 0; return; }
                if (!wasStarving) Log.Warn("The player is starving", new { player = Player, value = (int)Value, max = Max }, null, chunk);

                _starveDamage += seconds * _owner.Config.hunger.starveDamagePerSecond;
                int whole = (int)_starveDamage;
                if (whole < 1) return;

                _starveDamage -= whole;
                _owner._vitals.Of(Player).Hurt(whole, "hunger", chunk);
            }

            public void Eat(SurvivalConfig.Food food, ChunkCoord chunk)
            {
                int max = Max;
                int before = (int)Value;
                Value = Math.Min(max, Value + food.hunger);
                if (food.fed) FedSeconds = _owner.Config.hunger.fedMinutes * 60;
                _starveDamage = 0;
                if (!Weak) _weakLogged = false;
                Log.Info("Ate", new { player = Player, food.item, from = before, value = (int)Value, food.fed, FedSeconds = (int)FedSeconds }, chunk);
            }

            internal void SetSaved(float hunger, float fedSeconds)
            {
                Value = hunger;
                FedSeconds = fedSeconds;
                _starveDamage = 0;
                _weakLogged = Weak;
            }

            public HungerSave ToSave()
            {
                return new HungerSave { player = Player, hunger = (int)Math.Round(Value), fedSeconds = (int)Math.Round(FedSeconds) };
            }
        }
    }
}
