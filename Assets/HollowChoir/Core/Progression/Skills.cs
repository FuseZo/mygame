using System;
using System.Collections.Generic;
using System.Linq;
using HollowChoir.Logging;
using HollowChoir.World;

namespace HollowChoir.Progression
{
    /// <summary>
    /// เลเวลทักษะตามหัวข้อ 4: 4 สาย 12 ทางย่อย เลเวล 1-20 ทุก 5 เลเวลเลือกความสามารถ 1 จาก 2
    /// เก็บแยกต่อผู้เล่นหนึ่งคน จึงใช้ได้ทั้งคนเดียวและ co-op โดย host เป็นฝ่ายคำนวณ
    /// </summary>
    public sealed class Skills
    {
        static readonly ModuleLog Log = GameLog.For("Skills");

        public SkillConfig Config { get; }

        readonly Dictionary<int, PlayerSkills> _players = new Dictionary<int, PlayerSkills>();

        /// <exception cref="ArgumentException">skills.json ใช้ไม่ได้ ข้อความมีปัญหาทุกข้อ</exception>
        public Skills(SkillConfig config)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            List<string> problems = config.Validate();
            if (problems.Count > 0) throw new ArgumentException("Invalid skill config: " + string.Join("; ", problems));

            Config = config;
            Log.Info("Skills ready", new { lines = config.lines.Length, paths = config.AllPaths().Length, awards = config.awards.Length, abilities = config.abilities.Length, maxLevel = config.maxLevel }, null);
        }

        /// <summary>ผู้เล่นหนึ่งคน หมายเลข 0 คือคนเดียวที่เหลือคือ co-op</summary>
        public PlayerSkills Of(int player)
        {
            if (!_players.TryGetValue(player, out PlayerSkills skills))
            {
                skills = new PlayerSkills(this, player);
                _players.Add(player, skills);
                Log.Info("New skill record", new { player }, null);
            }
            return skills;
        }

        public SkillConfig.Award AwardFor(string action)
        {
            // หา "dig:copper" ไม่เจอจึงถอยไปใช้ทั้งหมวด "dig"
            SkillConfig.Award award = Config.awards.FirstOrDefault(entry => entry.action == action);
            if (award != null) return award;
            int colon = action.IndexOf(':');
            return colon > 0 ? Config.awards.FirstOrDefault(entry => entry.action == action.Substring(0, colon)) : null;
        }

        public SkillConfig.Ability[] OptionsFor(string pathId, int level)
        {
            return Config.abilities.Where(ability => ability.path == pathId && ability.level == level).ToArray();
        }

        /// <summary>จำนวนทั้งหมดที่ทำได้จากความสามารถของผู้เล่นนี้ ค่าที่ไม่มี = ผล neutral</summary>
        public static float Combine(IEnumerable<float> values, float neutral)
        {
            return values.Sum() == 0 ? neutral : neutral + values.Sum();
        }

        public void Restore(int player, SkillsSave save)
        {
            PlayerSkills skills = Of(player);
            if (save == null) return;

            var known = new HashSet<string>(Config.AllPaths().Select(path => path.id), StringComparer.Ordinal);
            string[] paths = save.paths ?? new string[0];
            int[] xp = save.xp ?? new int[0];
            if (paths.Length != xp.Length) throw new FormatException("skills of player " + save.player + ": paths and xp do not line up");
            for (int i = 0; i < paths.Length; i++)
            {
                if (!known.Contains(paths[i])) throw new FormatException("skills of player " + save.player + ": path '" + paths[i] + "' is no longer in skills.json");
                if (xp[i] < 0) throw new FormatException("skills of player " + save.player + ": negative xp in path '" + paths[i] + "'");
                skills.SetXp(paths[i], xp[i]);
            }

            foreach (string id in save.abilities ?? new string[0])
            {
                SkillConfig.Ability ability = Config.abilities.FirstOrDefault(entry => entry.id == id);
                if (ability == null) throw new FormatException("skills of player " + save.player + ": ability '" + id + "' is no longer in skills.json");
                if (skills.Level(ability.path) < ability.level)
                {
                    Log.Warn("A saved ability is above its path level and is not counted", new { player = save.player, id, level = skills.Level(ability.path), needs = ability.level }, null);
                    continue;
                }
                skills.Chosen.Add(id);
            }
            skills.SetRoll(save.roll);
            Log.Received("skills of player " + player, new { paths = paths.Length, abilities = skills.Chosen.Count, roll = save.roll }, null);
        }

        public SkillsSave[] Save()
        {
            return _players.Values.OrderBy(skills => skills.Player).Select(skills => skills.ToSave()).ToArray();
        }

        /// <summary>ทักษะของผู้เล่นหนึ่งคน ถ้า host โยนผลมาให้ทุกเครื่องก็คำนวณเหมือนกัน</summary>
        public sealed class PlayerSkills
        {
            readonly Skills _owner;
            readonly Dictionary<string, int> _xp = new Dictionary<string, int>();
            readonly int _maxLevel;
            int _roll;

            public int Player { get; }
            public HashSet<string> Chosen { get; } = new HashSet<string>(StringComparer.Ordinal);

            internal PlayerSkills(Skills owner, int player)
            {
                _owner = owner;
                _maxLevel = owner.Config.maxLevel;
                Player = player;
                _roll = unchecked((int)(0x5f3759df ^ (uint)(player * 7919 + 1)));
            }

            public int Xp(string pathId) => _xp.TryGetValue(pathId, out int value) ? value : 0;

            /// <summary>เลเวล 1 คือยังไม่ได้อะไรเลย หัวข้อ 4 กำหนดทางย่อยไว้ 1-20</summary>
            public int Level(string pathId)
            {
                int xp = Xp(pathId);
                int[] table = _owner.Config.xpToLevel;
                int level = 1;
                for (int i = 0; i < table.Length && level < _maxLevel; i++)
                {
                    if (xp < table[i]) break;
                    xp -= table[i];
                    level++;
                }
                return level;
            }

            /// <summary>xp ของเลเวลปัจจุบันที่เก็บไปแล้ว ใช้แสดงแถบความคืบหน้า</summary>
            public (int have, int need) Progress(string pathId)
            {
                int level = Level(pathId);
                if (level >= _maxLevel) return (0, 0);
                int used = 0;
                for (int i = 0; i < level - 1; i++) used += _owner.Config.xpToLevel[i];
                return (Xp(pathId) - used, _owner.Config.xpToLevel[level - 1]);
            }

            /// <summary>ให้ xp จาก action หนึ่ง เช่น "dig:copper" แล้วกลับผลที่ UI ต้องแสดง</summary>
            public XpResult Award(string action, ChunkCoord chunk, float bonus = 1)
            {
                SkillConfig.Award award = _owner.AwardFor(action);
                if (award == null)
                {
                    Log.Debug("No xp for this action", new { player = Player, action }, chunk);
                    return new XpResult(false, null, 0, 0, 0);
                }

                int before = Level(award.path);
                int gained = (int)Math.Max(1, Math.Round(award.xp * XpBonus(award.path) * bonus));
                _xp[award.path] = Xp(award.path) + gained;
                int after = Level(award.path);

                Log.Info("xp", new { player = Player, action, path = award.path, gained, bonus, total = Xp(award.path), level = after }, chunk);
                if (after > before)
                {
                    Log.Info("Level up", new { player = Player, path = award.path, from = before, to = after, xp = Xp(award.path) }, chunk);
                    if (_owner.Config.ChoiceLevels().Contains(after))
                        Log.Info("Ability choice unlocked", new { player = Player, path = award.path, level = after }, chunk);
                }
                return new XpResult(true, award.path, gained, before, after);
            }

            /// <summary>ทางย่อยที่ยังไม่ได้เลือกความสามารถ เลเวลต่ำที่สุดก่อน null = ไม่มีค้าง</summary>
            public SkillConfig.Ability[] PendingChoice(out string pathId, out int level)
            {
                pathId = null;
                level = 0;
                foreach (int choice in _owner.Config.ChoiceLevels())
                {
                    foreach (SkillConfig.Path path in _owner.Config.AllPaths())
                    {
                        if (Level(path.id) < choice) continue;
                        if (_owner.OptionsFor(path.id, choice).Length == 0) continue;
                        if (_owner.Config.abilities.Any(ability => ability.path == path.id && ability.level == choice && Chosen.Contains(ability.id))) continue;

                        pathId = path.id;
                        level = choice;
                        return _owner.OptionsFor(path.id, choice);
                    }
                }
                return new SkillConfig.Ability[0];
            }

            /// <summary>เลือกความสามารถหนึ่งจากสองที่ค้างอยู่</summary>
            public bool TryChoose(string abilityId, ChunkCoord chunk, out string problem)
            {
                SkillConfig.Ability[] options = PendingChoice(out string path, out int level);
                problem = null;
                SkillConfig.Ability chosen = _owner.Config.abilities.FirstOrDefault(ability => ability.id == abilityId);
                if (chosen == null) { problem = "no such ability"; }
                else if (options.Length == 0) problem = "nothing to choose right now";
                else if (chosen.path != path || chosen.level != level) problem = "choose one of the abilities at " + path + " level " + level;

                if (problem != null)
                {
                    Log.Info("Cannot choose an ability", new { player = Player, abilityId, problem }, chunk);
                    return false;
                }

                Chosen.Add(chosen.id);
                Log.Info("Chosen an ability", new { player = Player, id = chosen.id, chosen.name, path, level = chosen.level, effect = chosen.effect, chosen.value }, chunk);
                return true;
            }

            /// <summary>ทางย่อยที่สูงสุดของสายนี้ นับตามหัวข้อ 4</summary>
            public int HighestInLine(string lineId)
            {
                SkillConfig.Line line = _owner.Config.lines.FirstOrDefault(entry => entry.id == lineId);
                if (line == null) return 0;
                return line.paths.Max(path => Level(path.id));
            }

            /// <summary>ทางย่อยที่สูงสุดในสายอื่นทั้งหมด ใช้เป็นสายรอง</summary>
            public int HighestOutside(string lineId)
            {
                return _owner.Config.lines.Where(line => line.id != lineId).SelectMany(line => line.paths).Select(path => Level(path.id)).DefaultIfEmpty(0).Max();
            }

            /// <summary>ตรวจเงื่อนไขเปิดบอสตามหัวข้อ 4 และ log ทุกครั้งที่ตรวจ</summary>
            public bool CanFight(string bossId, ChunkCoord chunk, out string problem)
            {
                SkillConfig.BossGate gate = _owner.Config.bosses.FirstOrDefault(entry => entry.id == bossId);
                if (gate == null)
                {
                    problem = "skills.json has no condition for boss '" + bossId + "'";
                    Log.Warn("Cannot check the boss condition", new { player = Player, bossId }, null, chunk);
                    return false;
                }

                bool ok;
                problem = null;
                if (string.IsNullOrEmpty(gate.line)) ok = true; // บอสเปิดเกมไม่มีเงื่อนไข
                else
                {
                    int main = HighestInLine(gate.line);
                    int secondary = HighestOutside(gate.line);
                    ok = main >= gate.main && secondary >= gate.secondary;
                    problem = ok ? null : "needs " + gate.line + " level " + gate.main + " (มี " + main + ") and any other path level " + gate.secondary + " (มี " + secondary + ")";
                }

                Log.Info("Boss condition", new { player = Player, boss = bossId, line = gate.line, main = gate.main, secondary = gate.secondary, ok, problem }, chunk);
                return ok;
            }

            // ---------- ผลของความสามารถ ----------

            /// <summary>คูณเวลาขุด 1 = ปกติ</summary>
            public float DigSpeed() => Combine(Values("dig_speed").Select(ability => ability.value), 1f);

            /// <summary>โอกาสได้ของเพิ่มหนึ่งชิ้นต่อครั้งที่เก็บได้ 0 = ไม่มี นับเฉพาะความสามารถของทางย่อยนั้น</summary>
            public float ExtraItemChance(string pathId) => Math.Min(MaxExtraItemChance, Values("extra_item_chance").Where(value => value.path == pathId).Select(value => value.value).Sum());

            /// <summary>บวกระยะเอื้อมเป็นช่อง จำกัดไว้กันวางของข้ามจอ</summary>
            public float ReachBonus() => Math.Min(MaxReachBonus, Values("reach_bonus").Select(value => value.value).Sum());

            /// <summary>เวลาที่ใช้อยู่ในแต่ละสาย หัวข้อ 4 ให้เก็บ log ตอนทดสอบ</summary>
            public float TimeIn(string pathId) => _seconds.TryGetValue(pathId, out float seconds) ? seconds : 0;

            /// <summary>นับเวลาที่ใช้กับสายหนึ่ง log ทุก ๆ LogEverySeconds เพื่อเอาไปปรับความชันของ xpToLevel</summary>
            public void Spend(string pathId, float seconds, ChunkCoord chunk)
            {
                float before = TimeIn(pathId);
                float total = before + seconds;
                _seconds[pathId] = total;
                if ((int)(total / LogEverySeconds) > (int)(before / LogEverySeconds))
                    Log.Info("Time spent in a skill path", new { player = Player, path = pathId, seconds = (int)total }, chunk);
            }

            readonly Dictionary<string, float> _seconds = new Dictionary<string, float>();

            public float XpBonus(string pathId) => Combine(Values("xp_bonus").Where(ability => ability.path == pathId).Select(ability => ability.value), 1f);

            IEnumerable<SkillConfig.Ability> Values(string effect)
            {
                return _owner.Config.abilities.Where(ability => ability.effect == effect && Chosen.Contains(ability.id) && Level(ability.path) >= ability.level);
            }

            /// <summary>โอกาสได้ของเพิ่มสูงสุดต่อทางย่อย</summary>
            const float MaxExtraItemChance = 0.9f;
            /// <summary>ระยะเอื้อมที่เพิ่มได้สูงสุดทั้งตัว</summary>
            const float MaxReachBonus = 3f;
            /// <summary>log เวลาที่ใช้ในแต่ละสายทุกกี่วินาทีที่สะสมไว้</summary>
            const int LogEverySeconds = 30;

            /// <summary>เลขสุ่มที่ทำซ้ำได้เมื่อเริ่มจากค่าเดิม host ส่งค่านี้มาให้ทุกเครื่องจึงตรงกัน</summary>
            public bool Rolls(float chance)
            {
                if (chance <= 0) return false;
                if (chance >= 1) return true;
                _roll = _roll * 1103515245 + 12345;
                double unit = ((_roll >> 8) & 0xffffff) / (double)0x1000000;
                return unit < chance;
            }

            internal void SetXp(string pathId, int xp) => _xp[pathId] = xp;
            internal void SetRoll(int roll) => _roll = roll;

            public SkillsSave ToSave()
            {
                string[] paths = _xp.Keys.OrderBy(id => id, StringComparer.Ordinal).ToArray();
                return new SkillsSave
                {
                    player = Player,
                    paths = paths,
                    xp = Array.ConvertAll(paths, path => _xp[path]),
                    abilities = Chosen.OrderBy(id => id, StringComparer.Ordinal).ToArray(),
                    roll = _roll
                };
            }
        }

        /// <summary>ผลของการให้ xp ครั้งหนึ่ง ใช้เขียนข้อความให้ผู้เล่นเห็น</summary>
        public struct XpResult
        {
            public bool Known { get; }
            public string Path { get; }
            public int Xp { get; }
            public int LevelBefore { get; }
            public int LevelAfter { get; }
            public bool LeveledUp => LevelAfter > LevelBefore;

            internal XpResult(bool known, string path, int xp, int levelBefore, int levelAfter)
            {
                Known = known;
                Path = path;
                Xp = xp;
                LevelBefore = levelBefore;
                LevelAfter = levelAfter;
            }
        }
    }
}
