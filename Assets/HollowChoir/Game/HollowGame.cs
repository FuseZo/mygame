using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HollowChoir.Logging;
using HollowChoir.World;
using UnityEngine;

namespace HollowChoir.Game
{
    /// <summary>
    /// เกมทั้งเกมในฉากเดียว: เวลา กระเป๋า การคราฟต์ เซฟ และการสลับระหว่างหมู่บ้านกับใต้ดิน
    /// ใส่บน GameObject หนึ่งตัวในฉากที่มี Main Camera
    /// </summary>
    public sealed class HollowGame : MonoBehaviour
    {
        const float AutosaveSeconds = 60f;
        const float CameraRange = 2000f;

        static readonly ModuleLog Log = GameLog.For("Game");
        static readonly ModuleLog PlayerLog = GameLog.For("Player");

        [SerializeField] long worldSeed = 20261223;
        [SerializeField, Min(0.1f)] float walkSpeed = 5;
        [Tooltip("ครึ่งหนึ่งของความสูงจอ หน่วยเป็นช่อง")]
        [SerializeField, Range(3, 16)] float cameraSize = 7;
        [Tooltip("ใต้ดินโหลดรอบตัวละครออกไปกี่ chunk")]
        [SerializeField, Range(1, 6)] int loadRadius = 2;
        [SerializeField] bool showInfo = true;
        [Tooltip("โหมดความยากของโลกใหม่ เว้นว่าง = ใช้ defaultMode ใน survival.json เมื่อสร้างโลกแล้วจะเปลี่ยนไม่ได้")]
        [SerializeField] string difficulty = "";
        [Tooltip("ปุ่ม F9 ลดเลือดเท่ายนี้ ใช้ตอนทดสอบว่าแถบเลือดและการกลับฐานทำงาน")]
        [SerializeField, Range(1, 100)] int testHitDamage = 25;

        PlaySession _session;
        SurfacePlay _surface;
        UndergroundPlay _underground;
        PlayMap _map;
        EditedUnderground _ground;
        Farm _farm;
        WorldSaves _saves;
        string _mapVersion;
        float _nextSave;
        Vector2Int _input;
        bool _craftingOpen;
        bool _skillsOpen;

        /// <summary>กระเป๋าทั้งใบที่เปิดด้วย Tab หัวข้อ 10 ขั้น E</summary>
        bool _bagOpen;
        /// <summary>ช่องที่ยกของขึ้นมาเพื่อวางลงช่องอื่น -1 = ไม่มี</summary>
        int _grabbed = -1;
        /// <summary>ข้อที่ชี้ไว้ในรายการความสามารถที่ยังไม่ได้เลือก</summary>
        int _abilityCursor;
        /// <summary>พื้นที่ UI ที่วาดในเฟรมก่อน ใช้กันคลิกบนแถบของไปถูกแผนที่</summary>
        readonly List<Rect> _uiRects = new List<Rect>();

        const int SlotPixels = 54;
        const int SlotGap = 4;
        HollowChoir.Progression.Skills _progress;
        HollowChoir.Survival.SurvivalState _survival;
        ItemRules _itemRules;
        /// <summary>ของที่ตกอยู่บนพื้นของทั้งสองแผนที่ หัวข้อ 10 ขั้น F</summary>
        GroundDrops _drops;
        int _downsSeen;
        string _bossGates = "";
        int _levelsSeen;

        void Start()
        {
            GameLog.SetWorldSeed(worldSeed);
            Log.Received("start game", new { worldSeed, walkSpeed, cameraSize, loadRadius });
            enabled = TryStart();
        }

        bool TryStart()
        {
            Camera camera = Camera.main;
            if (camera == null)
            {
                Log.Error("The scene has no camera with the tag MainCamera", new { scene = gameObject.scene.path });
                return false;
            }

            try
            {
                Input.GetKey(KeyCode.W);
            }
            catch (InvalidOperationException ex)
            {
                Log.Error("Keyboard input is off, set Project Settings > Player > Active Input Handling to Input Manager (Old)", null, ex);
                return false;
            }

            if (!TryLoad("HollowChoirPlaceholder", out Shader blocks) || !TryLoad("HollowChoirSprite", out Shader sprites) || !TryLoad(PixelArt.AtlasName, out Texture2D atlas)) return false;
            if (!CameraLoader.TryCreateCamera(out CameraConfig cameraConfig)) return false;
            if (!SkillLoader.TryCreateSkills(out _progress)) return false;

            Stopwatch watch = Stopwatch.StartNew();
            ViewSettings.TryLoad(); // ภาพไม่ใช่ข้อมูลของโลก อ่านไม่พบก็ยังวาดต่อด้วยค่า default
            if (!UndergroundLoader.TryCreateGround(worldSeed, out _ground, out _mapVersion)) return false;
            // โพรงถล่มต้องรู้จัก block ที่จะใช้ใน digging.json จึงสร้างระบบเอาตัวรอดหลังโหลดแผนที่
            if (!SurvivalLoader.TryCreateState(worldSeed, _ground.Config, out _survival)) return false;
            if (!UndergroundLoader.TryRead("farming.json", out FarmingConfig crops)) return false;
            if (!UndergroundLoader.TryCreateCrafting(_ground.Config, crops, out Crafting crafting)) return false;
            if (!SurfaceLoader.TryCreateFarm(worldSeed, crafting.Config, _ground.Config, out _farm)) return false;
            if (!UndergroundLoader.TryCreateItems(out _itemRules)) return false;
            if (!UndergroundLoader.TryClassifyItems(_itemRules, _ground.Config, crafting.Config, crops, _survival.Config)) return false;

            var clock = new WorldClock(_farm.Config.dayMinutes);
            var items = new Inventory(_itemRules);
            _drops = new GroundDrops(_itemRules);
            _saves = new WorldSaves(WorldSaves.DefaultDirectory);
            if (!TryRestore(clock, items, out WorldSave save)) return false;
            if (save == null) GiveStartingKit(items);


            camera.orthographic = true;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = CameraRange;
            camera.clearFlags = CameraClearFlags.SolidColor;
            var spriteMaterial = new Material(sprites) { mainTexture = atlas };
            var blockMaterial = new Material(blocks);
            _session = new PlaySession(camera, new GameCamera(cameraConfig), _progress, _survival, cameraSize, _ground.Config.reach, clock, items, crafting, new PlayerBody(spriteMaterial, transform), _drops);
            _surface = new SurfacePlay(_session, _farm, spriteMaterial, blockMaterial, transform);
            _underground = new UndergroundPlay(_session, _ground, loadRadius, blockMaterial, spriteMaterial, transform);
            _underground.SetVisible(false);
            _map = _surface;
            if (save != null) MoveTo(save.onSurface ? (PlayMap)_surface : _underground, save.playerX, save.playerY);
            else MoveTo(_surface, _farm.Map.Home.DoorX + 0.5f, _farm.Map.Home.DoorY + 0.5f);

            RefreshBossGates();
            _nextSave = Time.time + AutosaveSeconds;
            Log.Info("Game ready", new { worldSeed, map = _map.Name, day = clock.Day, milliseconds = watch.ElapsedMilliseconds });
            return true;
        }

        /// <summary>
        /// ของที่โลกใหม่ให้ หัวข้อ 10 ขั้น E ต้องมีสิ่วติดตัว เพราะเกมไม่เลือกเครื่องมือให้อัตโนมัติแล้ว
        /// น้ำมันตะเกียงสองขวดสอนให้กด G ก่อนที่ตะเกียงจะดับกลางโพรง
        /// </summary>
        void GiveStartingKit(Inventory items)
        {
            foreach (KeyValuePair<string, int> grant in _itemRules.StartingItems())
                Log.Info("Starting kit", new { item = grant.Key, wanted = grant.Value, left = items.Add(grant.Key, grant.Value) });

            // เกมนี้ต้องถือเครื่องมือจึงจะขุดได้ โลกใหม่จึงเริ่มโดยถือสิ่วไว้เลย ไม่ใช่่มือเปล่า
            bool held = items.SelectFirstTool(_itemRules.IsTool);
            Log.Info("Starting hand", new { slot = items.Selected, item = items.Held, held }, null);
        }

        static bool TryLoad<T>(string name, out T asset) where T : UnityEngine.Object
        {
            asset = Resources.Load<T>(name);
            if (asset != null) return true;
            Log.Error("Cannot load a file from Resources", new { name, type = typeof(T).Name });
            return false;
        }

        /// <param name="save">null = โลกใหม่</param>
        bool TryRestore(WorldClock clock, Inventory items, out WorldSave save)
        {
            if (!_saves.TryRead(worldSeed, out save)) return false;
            if (save == null)
            {
                _survival.Vitals.UseMode(difficulty, out string modeProblem);
                if (modeProblem != null) Log.Warn("Cannot use the difficulty from the Inspector", new { difficulty, keeping = _survival.Vitals.Mode.id, modeProblem });
                return true;
            }

            try
            {
                save.Restore(_ground, _farm, clock, items, _progress, _survival, _drops);
                if (_survival.Vitals.Of(PlaySession.LocalPlayer).Down)
                {
                    // โลกที่เซฟตอนล้มอยู่ ต้องพา กลับฐานในเฟรมแรก ไม่งั้นจะยืนล้มอยู่อย่างนั้น
                    _downsSeen = -1;
                    Log.Info("This save was left downed, taking the player home", new { mode = _survival.Vitals.Mode.id });
                }
            }
            catch (FormatException ex)
            {
                WorldSaves.LogUnusable(_saves.SourceFor(worldSeed), new { save.version, save.worldSeed, chunks = save.chunks?.Length, items = save.items?.Length, soil = save.farm?.soil?.Length }, ex);
                return false;
            }

            if (save.mapVersion != _mapVersion)
            {
                Log.Warn("The underground files changed after this save. Digging and building stay at the same tiles, but the map around them may differ",
                    new { saved = save.mapVersion, now = _mapVersion });
            }

            return true;
        }

        void OnDestroy()
        {
            if (_map != null) Save(); // เซฟเฉพาะโลกที่โหลดครบแล้ว
        }

        void Save()
        {
            _nextSave = Time.time + AutosaveSeconds;
            PlayerBody player = _session.Player;
            _saves.TryWrite(WorldSave.Create(_ground, _mapVersion, _farm, _session.Clock, _session.Items, _map == _surface, player.X, player.Y, _progress, _survival, _drops));
        }

        void Update()
        {
            // คลิกที่ UI กินไว้แล้วต้องไม่ไปขุดหรือวางของด้วย หัวข้อ 10 ขั้น E
            _session.MouseOnUi = OverUi(new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y));
            _session.Clock.Advance(Time.deltaTime);
            // หัวข้อ 9: เกมวัดว่าตรงที่ยืนมืดแค่ไหน ลึกเท่าไร และอยู่ในน้ำไหม ที่เหลือเป็นกติกาใน survival.json
            _survival.Advance(PlaySession.LocalPlayer, Time.deltaTime, _map.NeedsLamp, _map.LightOnPlayer, _map.Depth, _map.InWater, _map.PlayerChunk);
            PassMorning();

            Vector2Int input = ReadMoveInput();
            // หัวข้อ 12.2: หิวแล้วอ่อนแรง จึงเดินช้าลง (ตัวเลขทั้งหมดอยู่ใน survival.json)
            _session.Player.Walk(input, walkSpeed * Time.deltaTime * SwimSpeed() * _survival.WalkSpeed(PlaySession.LocalPlayer), _map.IsBlocked);
            _map.CollectDrops(); // เดินทับของที่ตกอยู่ = เก็บเข้ากระเป๋า หัวข้อ 10 ขั้น F
            RescueIfDrowning();
            _map.Update();
            ReadKeys();
            CheckSkillChanges();
            CheckVitals();
            if (Time.time >= _nextSave) Save();
        }

        /// <summary>พืชโตแม้ผู้เล่นอยู่ใต้ดิน</summary>
        void PassMorning()
        {
            if (!_farm.AdvanceTo(_session.Clock.Mornings)) return;
            _surface.RefreshAll();
            _session.Message = "Day " + _session.Clock.Day + " begins";
        }

        /// <summary>ว่ายน้ำช้ากว่าเดินตาม breath.swimSpeed หัวข้อ 9 ขั้น D</summary>
        float SwimSpeed()
        {
            return _map.InWater ? _survival.Config.breath.swimSpeed : 1;
        }

        /// <summary>ล้มในน้ำ = น้ำพัดกลับขึ้นฝั่ง ถ้าหาฝั่งไม่ได้ให้ไปเกิดที่ฐานเหมือนเดิม</summary>
        void RescueIfDrowning()
        {
            if (!_survival.NeedsRescue(PlaySession.LocalPlayer)) return;
            if (_map.RescueFromWater()) _survival.Breath.Rescued(PlaySession.LocalPlayer, _map.PlayerChunk);
        }

        /// <summary>x = ขวาบนจอ, y = ขึ้นบนจอ</summary>
        Vector2Int ReadMoveInput()
        {
            int Axis(KeyCode plus, KeyCode plusArrow, KeyCode minus, KeyCode minusArrow) =>
                (Input.GetKey(plus) || Input.GetKey(plusArrow) ? 1 : 0) - (Input.GetKey(minus) || Input.GetKey(minusArrow) ? 1 : 0);

            var input = new Vector2Int(
                Axis(KeyCode.D, KeyCode.RightArrow, KeyCode.A, KeyCode.LeftArrow),
                Axis(KeyCode.W, KeyCode.UpArrow, KeyCode.S, KeyCode.DownArrow));
            if (input != _input)
            {
                _input = input;
                PlayerLog.Received("move input", new { map = _map.Name, right = input.x, up = input.y, x = _session.Player.X, y = _session.Player.Y }, _map.PlayerChunk);
            }

            return input;
        }

        void ReadKeys()
        {
            if (Input.GetKeyDown(KeyCode.E)) Use();
            if (Input.GetKeyDown(KeyCode.C))
            {
                _craftingOpen = !_craftingOpen;
                PlayerLog.Received("crafting list", new { open = _craftingOpen }, _map.PlayerChunk);
            }

            if (Input.GetKeyDown(KeyCode.F)) Eat();
            if (Input.GetKeyDown(KeyCode.G)) Refuel();

            // หัวข้อ 10 ขั้น E: แถบล่างจอยึดปุ่มตัวเลข 1-9 และ 0 ไว้ที่เดียว ล้อเมาส์เลื่อนไปช่องถัดไป
            if (Input.GetKeyDown(KeyCode.Tab))
            {
                _bagOpen = !_bagOpen;
                _grabbed = -1;
                PlayerLog.Received("bag input", new { open = _bagOpen, held = _session.Held }, _map.PlayerChunk);
            }

            for (int slot = 0; slot < _session.Items.HotbarSlots && slot < 10; slot++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + (slot % 10))) SelectSlot(slot);

            float wheel = Input.GetAxis("Mouse ScrollWheel");
            if (wheel > 0.05f) _session.Items.ScrollHotbar(1);
            else if (wheel < -0.05f) _session.Items.ScrollHotbar(-1);

            if (Input.GetKeyDown(KeyCode.F9))
            {
                PlayerLog.Received("test hit input", new { testHitDamage }, _map.PlayerChunk);
                _session.Local.Hurt(testHitDamage, "test key", _map.PlayerChunk);
            }

            if (Input.GetKeyDown(KeyCode.K))
            {
                _skillsOpen = !_skillsOpen;
                PlayerLog.Received("skill list", new { open = _skillsOpen }, _map.PlayerChunk);
            }

            // ความสามารถที่ค้างอยู่เลือกด้วยปุ่มลูกศรกับ Enter หรือคลิกที่ช่องก็ได้
            if (!_skillsOpen) return;
            var choices = _session.Mine.PendingChoice(out _, out _);
            if (choices.Length == 0) return;

            if (Input.GetKeyDown(KeyCode.LeftArrow)) _abilityCursor = (_abilityCursor + choices.Length - 1) % choices.Length;
            if (Input.GetKeyDown(KeyCode.RightArrow)) _abilityCursor = (_abilityCursor + 1) % choices.Length;
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) ChooseAbility(choices[Mathf.Clamp(_abilityCursor, 0, choices.Length - 1)]);
        }

        /// <summary>กดตัวเลขเลือกช่องในแถบล่างจอ หัวข้อ 10 ขั้น E</summary>
        void SelectSlot(int slot)
        {
            if (!_session.Items.Select(slot)) return;
            PlayerLog.Received("slot input", new { slot, item = _session.Held }, _map.PlayerChunk);
            _session.Message = _session.Held == null ? "Empty hand" : "Holding " + _session.HeldLabel;
            _grabbed = -1;
        }

        void Use()
        {
            UseKind use = _map.UseHere;
            PlayerLog.Received("use input", new { map = _map.Name, use, x = _session.Player.X, y = _session.Player.Y }, _map.PlayerChunk);
            switch (use)
            {
                case UseKind.GoDown:
                    MoveTo(_underground, UndergroundPlay.StartPosition, UndergroundPlay.StartPosition);
                    break;
                case UseKind.GoUp:
                    // ลานหน้าทางลงเป็นทางเดินเสมอ
                    SurfaceBuilding wayDown = _farm.Map.WayDown;
                    MoveTo(_surface, wayDown.X - 0.5f, wayDown.Y - 0.5f);
                    break;
                case UseKind.Sleep:
                    _session.Clock.SkipToMorning();
                    PassMorning();
                    // นอนพักที่ฐาน ฟื้นเลือดตาม sleepHeal ใน survival.json แต่ความหิวไม่หาย
                    _session.Local.Heal(_survival.Config.hunger.sleepHeal, "sleep", _map.PlayerChunk);
                    Save();
                    break;
            }
        }

        void MoveTo(PlayMap map, float x, float y)
        {
            _map.SetVisible(false);
            _map = map;
            _session.Player.X = x;
            _session.Player.Y = y;
            _session.Message = "";
            map.SetVisible(true);
            map.Enter();
            Log.Info("Player is on a map", new { map = map.Name, x = _session.Player.X, y = _session.Player.Y, day = _session.Clock.Day });
        }

        /// <summary>กินของที่อิ่มที่สุดในกระเป๋า หัวข้อ 9</summary>
        void Eat()
        {
            PlayerLog.Received("eat input", new { items = _session.Items.Items.Count }, _map.PlayerChunk);
            if (!_survival.Hunger.TryEat(PlaySession.LocalPlayer, _session.Items, _map.PlayerChunk, out HollowChoir.Survival.SurvivalConfig.Food ate, out string problem))
            {
                _session.Message = problem;
                return;
            }

            HollowChoir.Progression.Skills.XpResult xp = _session.Award("eat", _map.PlayerChunk);
            HollowChoir.Survival.Hunger.PlayerHunger belly = _session.LocalHunger;
            _session.Message = "Ate " + ate.item
                + (ate.fed ? " (xp bonus for a while)" : "")
                + ", hunger " + (int)Math.Round(belly.Value) + "/" + belly.Max;
        }

        /// <summary>เทน้ำมันตะเกียงลงตะเกียง หัวข้อ 9 ขั้น C</summary>
        void Refuel()
        {
            PlayerLog.Received("refuel input", new { fuel = (int)Mathf.Round(_session.LocalLamp.Fuel), has = _session.Items.Count(_survival.Config.lamp.oilItem) }, _map.PlayerChunk);
            if (!_survival.Lamp.TryRefuel(PlaySession.LocalPlayer, _session.Items, _map.PlayerChunk, out string used, out string problem))
            {
                _session.Message = problem;
                return;
            }

            HollowChoir.Progression.Skills.XpResult xp = _session.Award("refuel", _map.PlayerChunk);
            _session.Message = "Filled the lamp with " + used + ", " + (int)Mathf.Round(_session.LocalLamp.Fraction * 100) + "% left";
        }

        /// <summary>เลือกความสามารถหนึ่งจากสองที่ค้างอยู่ หัวข้อ 4</summary>
        void ChooseAbility(HollowChoir.Progression.SkillConfig.Ability ability)
        {
            if (_session.Mine.TryChoose(ability.id, _map.PlayerChunk, out string problem))
            {
                _session.Message = "Chosen " + ability.name + ": " + ability.text;
                RefreshBossGates();
            }
            else _session.Message = problem;
        }

        /// <summary>เลือดหมด = กลับฐานตามหัวข้อ 7.4 โหมดเสียงเรียกเสียของหนึ่งอย่าง</summary>
        void CheckVitals()
        {
            HollowChoir.Survival.Vitals.PlayerVitals mine = _session.Local;
            if (mine == null || mine.Downs == _downsSeen) return;
            _downsSeen = mine.Downs;

            // เสียงเอาของที่ยังไม่ใช้คืน แต่ไม่เอาเครื่องมือชิ้นเดียวที่ทำให้ขุดต่อได้
            string[] lost = mine.TakeItemsFromDeath(_session.Items, _map.PlayerChunk, id => _itemRules.IsTool(id));
            SurfaceBuilding home = _farm.Map.Home;
            MoveTo(_surface, home.DoorX + 0.5f, home.DoorY + 0.5f);
            mine.Recover(_surface.PlayerChunk, "at home");
            _session.Message = "You wake up at home" + (lost.Length > 0 ? ", and the whisper took your " + lost[0] : "");
        }

        /// <summary>เลเวลขึ้น = ต้องตรวจเงื่อนไขบอสใหม่ และ log ตามกฎระบบเกมข้อ 4</summary>
        void CheckSkillChanges()
        {
            if (_session.LevelChanges == _levelsSeen) return;
            _levelsSeen = _session.LevelChanges;
            RefreshBossGates();
        }

        void RefreshBossGates()
        {
            var text = new System.Text.StringBuilder();
            foreach (HollowChoir.Progression.SkillConfig.BossGate gate in _progress.Config.bosses)
            {
                bool ok = _session.Mine.CanFight(gate.id, _map.PlayerChunk, out string problem);
                text.Append('\n').Append(gate.id).Append(": ").Append(ok ? "พร้อมสู้" : problem);
            }
            _bossGates = text.ToString();
        }

        void Craft(int recipe)
        {
            string item = _session.Crafting.Config.recipes[recipe].item;
            PlayerLog.Received("craft input", new { item }, _map.PlayerChunk);
            if (!_session.Crafting.TryCraft(recipe, _map.IsNear, _session.Items, _map.PlayerChunk, out string problem))
            {
                _session.Message = "Cannot make " + item + ": " + problem;
                return;
            }

            // สายตีเหล็กเก่งขึ้นทุกครั้งที่ทำของสำเร็จ และมีโอกาสได้ของแถมหนึ่งชิ้น
            HollowChoir.Progression.Skills.XpResult xp = _session.Award("craft:" + item, _map.PlayerChunk);
            int bonus = xp.Known && _session.RollsExtra(xp.Path) && _session.Items.CanFit(item, 1) ? 1 : 0;
            if (bonus > 0) _session.Items.Add(item, bonus);

            // ของที่ทำใหม่อยู่ช่องไหน ต้องกดถูกช่องจึงถือได้ จึงบอกไว้ และถ้ายิงมือเปล่าอยู่ก็หยิบให้เลย
            int slot = Enumerable.Range(0, _session.Items.SlotCount).First(i => string.Equals(_session.Items.ItemAt(i), item, StringComparison.Ordinal));
            if (_session.Items.Held == null) _session.Items.Select(slot);
            _session.Message = "Made " + item + (bonus > 0 ? " and one extra" : "") + " in slot " + ((slot + 1) % 10);
        }

        void OnGUI()
        {
            _uiRects.Clear();
            DrawHealth();
            if (_craftingOpen) DrawRecipes();
            if (_skillsOpen) DrawSkills();
            if (showInfo) DrawInfo();
            DrawHotbar();
            if (_bagOpen) DrawBag();
        }

        /// <summary>เมาส์อยู่เหนือแถบของหรือแผงข้อมูลไหม หัวข้อ 10 ขั้น E</summary>
        bool OverUi(Vector2 point)
        {
            for (int i = 0; i < _uiRects.Count; i++) if (_uiRects[i].Contains(point)) return true;
            return false;
        }

        /// <summary> แถบล่างจอ 10 ช่อง ปุ่ม 1-9 และ 0 หรือล้อเมาส์ หัวข้อ 10 ขั้น E</summary>
        void DrawHotbar()
        {
            Inventory items = _session.Items;
            int shown = Math.Max(1, items.HotbarSlots);
            float width = shown * (SlotPixels + SlotGap) - SlotGap;
            var bar = new Rect((Screen.width - width) / 2f, Screen.height - SlotPixels - 10, width, SlotPixels);
            _uiRects.Add(bar);

            var hand = new Rect(bar.x - 138, bar.y - 2, 132, SlotPixels + 2);
            _uiRects.Add(hand);
            if (GUI.Button(hand, new GUIContent("Hand: " + _session.HeldLabel, "Tab opens the whole bag"))) ToggleBag();

            for (int slot = 0; slot < shown; slot++)
                DrawItem(items, slot, new Rect(bar.x + slot * (SlotPixels + SlotGap), bar.y, SlotPixels, SlotPixels));
        }

        void ToggleBag()
        {
            _bagOpen = !_bagOpen;
            _grabbed = -1;
            PlayerLog.Received("bag input", new { open = _bagOpen, held = _session.Held }, _map.PlayerChunk);
        }

        /// <summary>กระเป๋าทั้งใบ: คลิกช่องที่ถืออยู่แล้วอีกครั้งเพื่อยก แล้วคลิกช่องปลายทาง</summary>
        void DrawBag()
        {
            Inventory items = _session.Items;
            int columns = Math.Max(1, items.HotbarSlots);
            int rows = (items.SlotCount + columns - 1) / columns;
            float cell = SlotPixels + SlotGap;
            var panel = new Rect((Screen.width - (columns * cell - SlotGap)) / 2f - 12, Screen.height - (rows * cell + 58) - 12, columns * cell - SlotGap + 24, rows * cell + 52);
            _uiRects.Add(panel);
            GUI.Box(panel, GUIContent.none);

            string hint = _grabbed < 0
                ? "Bag     " + items.FreeSlots + " empty slots     click a held item twice to move it     Tab closes"
                : "Moving " + items.Rules.LabelOf(items.ItemAt(_grabbed)) + "     click the slot it should go to";
            GUI.Label(new Rect(panel.x + 10, panel.y + 4, panel.width - 20, 18), hint);

            for (int slot = 0; slot < items.SlotCount; slot++)
            {
                float x = panel.x + 12 + (slot % columns) * cell;
                float y = panel.y + 26 + (slot / columns) * cell;
                DrawItem(items, slot, new Rect(x, y, SlotPixels, SlotPixels));
            }
        }

        /// <summary>ช่องเดียวของแถบของหรือกระเป๋า คลิกเพื่อยกมาถือ</summary>
        void DrawItem(Inventory items, int slot, Rect box)
        {
            string id = items.ItemAt(slot);
            Color old = GUI.color;
            GUI.color = id == null ? new Color(0.15f, 0.15f, 0.19f) : TintOf(items.Rules.KindOf(id));
            if (GUI.Button(box, GUIContent.none)) ClickSlot(items, slot, id);
            GUI.color = old;

            if (items.Selected == slot)
            {
                GUI.color = new Color(0.96f, 0.86f, 0.52f);
                GUI.Box(new Rect(box.x - 2, box.y - 2, box.width + 4, box.height + 4), GUIContent.none);
                GUI.color = old;
            }
            if (_grabbed == slot)
            {
                GUI.color = new Color(0.4f, 0.8f, 0.5f);
                GUI.Box(new Rect(box.x + 1, box.y + 1, box.width - 2, box.height - 2), GUIContent.none);
                GUI.color = old;
            }
            if (id == null) return;

            if (items.IsHotbar(slot)) GUI.Label(new Rect(box.x + 3, box.y + 1, 26, 12), ((slot + 1) % 10) + "", SlotNumber());
            GUI.Label(new Rect(box.x + 1, box.y + 14, box.width - 2, box.height - 27), Short(items.Rules.LabelOf(id)), SlotName());
            GUI.Label(new Rect(box.x + 1, box.y + box.height - 13, box.width - 4, 12), items.CountAt(slot) + "", SlotCount());
            GUI.Label(box, new GUIContent("", items.Rules.LabelOf(id) + " x" + items.CountAt(slot) + "   " + (items.Rules.VerbOf(id) ?? "carry only")));
        }

        /// <summary>คลิกครั้งแรกคือถือ คลิกซ้ำคือยกไปวางช่องอื่น</summary>
        void ClickSlot(Inventory items, int slot, string id)
        {
            if (_grabbed >= 0 && _grabbed != slot)
            {
                if (!items.MoveOrSwap(_grabbed, slot))
                {
                    _session.Message = "That does not fit in " + (items.ItemAt(slot) == null ? "an empty slot" : items.Rules.LabelOf(items.ItemAt(slot)));
                    return;
                }
                PlayerLog.Received("move item", new { from = _grabbed, to = slot, item = items.ItemAt(slot) }, _map.PlayerChunk);
                _grabbed = -1;
                items.Select(slot);
                return;
            }

            bool wasHeld = items.Selected == slot && id != null;
            items.Select(slot);
            _grabbed = wasHeld ? slot : -1;
            _session.Message = id == null ? "Empty slot"
                : wasHeld ? "Click where to put the " + items.Rules.LabelOf(id)
                : "Holding " + items.Rules.LabelOf(id);
            PlayerLog.Received("slot click", new { slot, id, grabbed = _grabbed }, _map.PlayerChunk);
        }

        /// <summary>สีของในแถบของ ใช้ตารางเดียวกับกองของบนพื้น หัวข้อ 10 ขั้น F</summary>
        static Color TintOf(HollowChoir.World.ItemKind kind)
        {
            Color32 tint = PlaceholderMeshes.TintOf(kind);
            return new Color(tint.r / 255f, tint.g / 255f, tint.b / 255f, 1);
        }

        GUIStyle _slotNumberStyle, _slotNameStyle, _slotCountStyle;

        /// <summary>ตัวเลขนิดเดียวมุมบนซ้าย ต้องไม่กินที่ชื่อของ</summary>
        GUIStyle SlotNumber()
        {
            return _slotNumberStyle ?? (_slotNumberStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 9,
                alignment = TextAnchor.UpperLeft,
                wordWrap = false,
                clipping = TextClipping.Clip
            });
        }

        /// <summary>ชื่อของ 2 บรรทัดกลางช่อง คำเดียวที่ยาวเกินจึงตัดด้วย ... (ชื่อHover ดูที่ tooltip)</summary>
        GUIStyle SlotName()
        {
            return _slotNameStyle ?? (_slotNameStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
                clipping = TextClipping.Clip
            });
        }

        GUIStyle SlotCount()
        {
            return _slotCountStyle ?? (_slotCountStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 10,
                alignment = TextAnchor.LowerRight,
                wordWrap = false,
                clipping = TextClipping.Clip
            });
        }

        /// <summary>ชื่อของตัดเป็น 2 บรรทัด บรรทัดละไม่เกิน 8 ตัวอักษร ให้ลงในช่อง 44 พิกเซล</summary>
        static string Short(string label)
        {
            string[] parts = label.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length <= 1) return Cut(label);
            if (parts.Length == 2) return parts[0] + "\n" + parts[1];
            return parts[0] + "\n" + parts[1] + " " + parts[2];
        }

        /// <summary>คำยาวเกิน 8 ตัวอักษร (เช่น iron_bloom) จึงค่อยตัดต่อท้ายด้วย …</summary>
        static string Cut(string word)
        {
            return word.Length <= 8 ? word : word.Substring(0, 7) + "…";
        }

        /// <summary>ความสูงของกล่องสถานะ ใช้เลื่อนกล่องข้อมูลลงไปข้างล่าง</summary>
        float _statusHeight = 62;

        /// <summary>หัวข้อ 7.2 + 9: มุมซ้ายบนคือเลือด ท้อง ตะเกียง แล้วแต่สถานการณ์จะเพิ่มความระแวงหรือลม</summary>
        void DrawHealth()
        {
            HollowChoir.Survival.Vitals.PlayerVitals mine = _session.Local;
            if (mine == null) return;

            HollowChoir.Survival.Hunger.PlayerHunger belly = _session.LocalHunger;
            HollowChoir.Survival.Lamp.PlayerLamp lamp = _session.LocalLamp;
            HollowChoir.Survival.Breath.PlayerBreath air = _session.LocalBreath;
            HollowChoir.Survival.Darkness.PlayerDarkness dread = _session.LocalDarkness;

            var rows = new List<string>();
            var bars = new List<Color>();
            var parts = new List<float>();

            rows.Add("HP " + mine.Health + "/" + mine.MaxHealth + "     " + _survival.Vitals.Mode.name);
            bars.Add(mine.Down ? new Color(0.45f, 0.45f, 0.5f) : mine.IsLow ? new Color(0.78f, 0.22f, 0.2f) : new Color(0.3f, 0.7f, 0.32f));
            parts.Add(Mathf.Clamp01(mine.Health / (float)mine.MaxHealth));

            if (belly != null)
            {
                rows.Add("Hunger " + (int)Mathf.Round(belly.Value) + "/" + belly.Max
                    + (belly.Fed ? "  fed" : belly.Starving ? "  starving" : belly.Weak ? "  weak" : ""));
                bars.Add(belly.Starving ? new Color(0.82f, 0.55f, 0.18f) : new Color(0.72f, 0.58f, 0.3f));
                parts.Add(belly.Fraction);
            }

            if (lamp != null)
            {
                rows.Add("Lamp " + (int)Mathf.Round(lamp.Fraction * 100) + "%" + (lamp.Out ? "  OUT" : lamp.Low ? "  low" : "") + (_map.NeedsLamp ? "" : "  off"));
                bars.Add(lamp.Out ? new Color(0.5f, 0.42f, 0.3f) : lamp.Low ? new Color(0.85f, 0.45f, 0.2f) : new Color(0.92f, 0.75f, 0.35f));
                parts.Add(lamp.Fraction);
            }

            // ในน้ำสำคัญกว่าความระแวง เพราะผู้เล่นต้องรู้ว่าจะหมดลมเมื่อไร
            if (air != null && air.InWater)
            {
                rows.Add("Air " + (int)Mathf.Round(air.Air) + "s" + (air.Drowning ? "  drowning" : ""));
                bars.Add(air.Drowning ? new Color(0.85f, 0.3f, 0.3f) : new Color(0.35f, 0.62f, 0.85f));
                parts.Add(air.Fraction);
            }
            else if (dread != null && dread.Fraction > 0.02f)
            {
                rows.Add("Dread " + (int)Mathf.Round(dread.Dread) + "/" + dread.Max + (dread.Whispers ? "  whispers" : dread.Shakes ? "  uneasy" : ""));
                bars.Add(new Color(0.5f, 0.38f, 0.62f));
                parts.Add(dread.Fraction);
            }

            float height = 8 + 34 * rows.Count;
            _statusHeight = height;
            GUI.Box(new Rect(8, 8, 232, height), GUIContent.none);
            for (int i = 0; i < rows.Count; i++)
            {
                GUI.Label(new Rect(16, 10 + 34 * i, 220, 16), rows[i]);
                DrawBar(16, 10 + 34 * i + 18, bars[i], parts[i]);
            }
        }

        void DrawBar(float x, float y, Color color, float fraction)
        {
            if (fraction <= 0) return;
            Color old = GUI.color;
            GUI.color = color;
            GUI.Box(new Rect(x, y, 200 * fraction, 10), GUIContent.none);
            GUI.color = old;
        }

        void DrawSkills()
        {
            HollowChoir.Progression.Skills.PlayerSkills mine = _session.Mine;
            var text = new System.Text.StringBuilder("Skills (K: close)\n");
            foreach (HollowChoir.Progression.SkillConfig.Line line in _progress.Config.lines)
            {
                text.Append(line.name).Append(":  ");
                text.Append(string.Join("   ", line.paths.Select(path => path.name + " Lv" + mine.Level(path.id))));
                text.Append('\n');
            }

            text.Append("\nBosses:").Append(_bossGates);
            string panel = text.ToString();
            DrawBox(panel, (Screen.width - 560) / 2, Screen.height - TextHeight(panel, 560) - 16, 560, TextHeight(panel, 560));
            DrawAbilityChoices(mine);
        }

        /// <summary>
        /// ความสามารถที่ยังไม่ได้เลือกเป็นปุ่มแยกกล่อง เพราะปุ่มตัวเลข 1-9 ย้ายไปอยู่แถบของแล้ว หัวข้อ 10 ขั้น E
        /// </summary>
        void DrawAbilityChoices(HollowChoir.Progression.Skills.PlayerSkills mine)
        {
            HollowChoir.Progression.SkillConfig.Ability[] choices = mine.PendingChoice(out string choicePath, out int choiceLevel);
            if (choices.Length == 0)
            {
                _abilityCursor = 0;
                return;
            }
            if (_abilityCursor >= choices.Length) _abilityCursor = 0;

            float width = 500;
            float height = choices.Length * 30 + 46;
            var panel = new Rect((Screen.width - width) / 2f, Screen.height - height - 70, width, height);
            _uiRects.Add(panel);
            GUI.Box(panel, GUIContent.none);
            GUI.Label(new Rect(panel.x + 10, panel.y + 6, width - 20, 18),
                "เลือกความสามารถของ " + _session.PathName(choicePath) + " เลเวล " + choiceLevel + "     คลิก หรือลูกศร + Enter");

            for (int i = 0; i < choices.Length; i++)
            {
                var row = new Rect(panel.x + 10, panel.y + 28 + i * 30, width - 20, 26);
                Color old = GUI.color;
                GUI.color = i == _abilityCursor ? new Color(0.96f, 0.86f, 0.52f) : new Color(0.3f, 0.44f, 0.36f);
                if (GUI.Button(row, choices[i].name + " — " + choices[i].text)) ChooseAbility(choices[i]);
                GUI.color = old;
            }
        }

        /// <summary>รายการคราฟต์คลิกได้ด้วยเมาส์ เพราะปุ่มตัวเลขเป็นของแถบแล้ว หัวข้อ 10</summary>
        void DrawRecipes()
        {
            CraftingConfig.Recipe[] recipes = _session.Crafting.Config.recipes;
            float width = 560;
            float top = (Screen.width - width) / 2f;
            float y = Screen.height - (recipes.Length * 24 + 74) - 66;
            var panel = new Rect(top, y, width, recipes.Length * 24 + 62);
            _uiRects.Add(panel);
            GUI.Box(panel, GUIContent.none);
            GUI.Label(new Rect(panel.x + 10, panel.y + 6, panel.width - 20, 18), "Workbench (C: close)     click a line to make it");
            GUI.Label(new Rect(panel.x + 10, panel.y + 26, panel.width - 20, 18), _session.Message);

            for (int i = 0; i < recipes.Length; i++)
            {
                CraftingConfig.Recipe recipe = recipes[i];
                bool can = CanCraft(recipe);
                var row = new Rect(panel.x + 8, panel.y + 48 + i * 24, panel.width - 16, 22);
                Color old = GUI.color;
                GUI.color = can ? new Color(0.28f, 0.42f, 0.34f) : new Color(0.2f, 0.2f, 0.24f);
                if (GUI.Button(row, GUIContent.none)) Craft(i);
                GUI.color = old;
                GUI.Label(row, Line(recipe));
                GUI.Label(row, new GUIContent("", recipe.item));
            }
        }

        string Line(CraftingConfig.Recipe recipe)
        {
            int have = _session.Items.Count(recipe.item);
            return "   " + recipe.item + (have > 0 ? " (have " + have + ")" : "") + ":  "
                + string.Join("   ", recipe.needs.Select(need => need.item + " " + _session.Items.Count(need.item) + "/" + need.amount))
                + (string.IsNullOrEmpty(recipe.station) ? "" : "   near a " + recipe.station);
        }

        /// <summary>ของครบและกระเป๋าเหลือที่ว่างพอ</summary>
        bool CanCraft(CraftingConfig.Recipe recipe)
        {
            if (!_session.Items.CanFit(recipe.item, recipe.amount)) return false;
            return recipe.needs.All(need => _session.Items.Count(need.item) >= need.amount)
                && (string.IsNullOrEmpty(recipe.station) || _map.IsNear(recipe.station));
        }

        void DrawInfo()
        {
            WorldClock clock = _session.Clock;
            string items = string.Join("   ", _session.Items.Items.Select(item => item.Key + " " + item.Value));
            string use = _map.UseHere == UseKind.GoDown ? "E: go underground" : _map.UseHere == UseKind.GoUp ? "E: climb to the village" : _map.UseHere == UseKind.Sleep ? "E: sleep until morning" : "";
            string text = "Day " + clock.Day + "  " + clock.Hour.ToString("00") + ":" + clock.Minute.ToString("00") + "  " + _map.Name + "     " + use
                + "\n" + _map.Help + "     C: craft     Tab: bag"
                // มือที่ถืออยู่มีปุ่ม Hand และบรรทัด Hand ของแผนที่บอกอยู่แล้ว จึงไม่ต้องพิมพ์ซ้ำ
                + "\nBag: " + (items == "" ? "-" : items)
                + "\n" + _session.SkillSummary() + "     K: skills  F: eat  G: oil"
                + "\n" + _map.Choices
                + "\n" + _session.Message
                + "\n\n" + _map.Details
                + "\nSeed " + worldSeed;
            // เว้นที่ข้างบนไว้ให้แถบเลือดกับแถบความหิว หัวข้อ 7.2
            DrawBox(text, 8, 16 + _statusHeight, 480, TextHeight(text, 480));
        }

        /// <summary>บรรทัดยาวถูกตัดขึ้นบรรทัดใหม่ จึงต้องวัดความสูงจริงทุกครั้ง</summary>
        static float TextHeight(string text, float width)
        {
            return GUI.skin.label.CalcHeight(new GUIContent(text), width - 16) + 8;
        }

        /// <summary>กล่องข้อความทั่วไป นับเป็นพื้นที่ UI ด้วย</summary>
        void DrawBox(string text, float x, float y, float width, float height)
        {
            _uiRects.Add(new Rect(x, y, width, height));
            DrawText(text, x, y, width, height);
        }

        static void DrawText(string text, float x, float y, float width, float height)
        {
            GUI.Box(new Rect(x, y, width, height), GUIContent.none);
            GUI.Label(new Rect(x + 8, y + 4, width - 16, height - 8), text);
        }
    }
}
