using System;
using System.Collections.Generic;
using System.Linq;
using HollowChoir.Survival;

namespace HollowChoir.World
{
    /// <summary>ของที่ถืออยู่ในมือทำอะไรได้บ้าง</summary>
    public enum ItemKind
    {
        Material,
        Tool,
        Seed,
        Food,
        Fuel,
        Placeable
    }

    /// <summary>รูปแบบของไฟล์ items.json (หัวข้อ 10 ขั้น E)</summary>
    [Serializable]
    public sealed class ItemConfig
    {
        [Serializable]
        public sealed class Entry
        {
            public string id;
            /// <summary>ชื่อที่แสดงบนแถบของ ว่าง = ใช้ id</summary>
            public string label;
            /// <summary>ซ้อนกันได้มากที่สุดกี่ชิ้นในหนึ่งช่อง</summary>
            public int stack = 99;
        }

        /// <summary>จำนวนช่อง แถบล่างจอ</summary>
        public int hotbar = 10;
        /// <summary>จำนวนแถวของกระเป๋าที่เปิดด้วย Tab</summary>
        public int rows = 3;
        /// <summary>ซ้อนกี่ชิ้นสำหรับของที่ไม่ได้อยู่ในรายการ</summary>
        public int defaultStack = 99;
        public Entry[] items = new Entry[0];
        /// <summary>ของที่โลกใหม่ให้เลย เช่นสิ่วหนึ่งด้าม หัวข้อ 10 ขั้น E</summary>
        [Serializable]
        public sealed class Grant
        {
            public string item;
            public int count = 1;
        }

        public Grant[] starting = new Grant[0];
    }

    /// <summary>
    /// ทะเบียนของทุกชนิด: ซ้อนได้กี่ชิ้น และถือแล้วเกมทำอะไร
    /// ชนิดของไม่ได้เขียนซ้ำในไฟล์ แต่ derive จาก digging, crafting, farming, survival
    /// </summary>
    public sealed class ItemRules
    {
        /// <summary>ใช้ตอนที่ยังไม่มีไฟล์ หรือในเทสต์ที่ไม่สนชนิดของ</summary>
        public static readonly ItemRules Bare = new ItemRules(new ItemConfig());

        readonly Dictionary<string, ItemConfig.Entry> _entries = new Dictionary<string, ItemConfig.Entry>(StringComparer.Ordinal);
        readonly Dictionary<string, ItemKind> _kinds = new Dictionary<string, ItemKind>(StringComparer.Ordinal);

        public ItemConfig Config { get; }

        /// <exception cref="ArgumentException">items.json ใช้ไม่ได้</exception>
        public ItemRules(ItemConfig config)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            List<string> problems = ShapeProblems(config);
            if (problems.Count > 0) throw new ArgumentException("Invalid item config: " + string.Join("; ", problems));

            Config = config;
            foreach (ItemConfig.Entry entry in config.items)
            {
                _entries[entry.id] = entry;
                _kinds[entry.id] = ItemKind.Material;
            }
        }

        public int HotbarSlots => Config.hotbar;

        public int StorageSlots => Config.hotbar * Math.Max(0, Config.rows);

        public int TotalSlots => HotbarSlots + StorageSlots;

        public bool IsKnown(string id)
        {
            return id != null && _entries.ContainsKey(id);
        }

        public IEnumerable<string> KnownIds => _entries.Keys.OrderBy(id => id, StringComparer.Ordinal);

        /// <summary>ซ้อนได้กี่ชิ้น ต่อให้ไม่รู้จักของชิ้นนั้นก็ตาม</summary>
        public int StackOf(string id)
        {
            ItemConfig.Entry entry;
            return id != null && _entries.TryGetValue(id, out entry) ? entry.stack : Math.Max(1, Config.defaultStack);
        }

        /// <summary>ชื่อที่แสดงบนแถบของ</summary>
        public string LabelOf(string id)
        {
            ItemConfig.Entry entry;
            if (id == null) return "";
            return _entries.TryGetValue(id, out entry) && !string.IsNullOrEmpty(entry.label) ? entry.label : id.Replace('_', ' ');
        }

        public ItemKind KindOf(string id)
        {
            ItemKind kind;
            return id != null && _kinds.TryGetValue(id, out kind) ? kind : ItemKind.Material;
        }

        /// <summary>ของที่โลกใหม่ให้ (id, จำนวน) ทุกชิ้นต้องมีในรายการของ</summary>
        public IEnumerable<KeyValuePair<string, int>> StartingItems()
        {
            if (Config.starting == null) yield break;
            foreach (ItemConfig.Grant grant in Config.starting)
            {
                if (grant == null || string.IsNullOrEmpty(grant.item) || grant.count <= 0) continue;
                yield return new KeyValuePair<string, int>(grant.item, grant.count);
            }
        }

        public bool IsTool(string id)
        {
            return KindOf(id) == ItemKind.Tool;
        }

        /// <summary>ถือของชิ้นนี้แล้วคลิกซ้าย/ขวาจะเกิดอะไร "dig", "place", "plant", "eat", "refuel", null = ถือนิ่ง ๆ</summary>
        public string VerbOf(string id)
        {
            switch (KindOf(id))
            {
                case ItemKind.Tool: return "work";
                case ItemKind.Seed: return "plant";
                case ItemKind.Food: return "eat";
                case ItemKind.Fuel: return "refuel";
                case ItemKind.Placeable: return "place";
                default: return null;
            }
        }

        /// <summary>
        /// ดูว่าของแต่ละชนิดใช้ได้ทำอะไรจาก config ของระบบอื่น แล้วตรวจว่าทุกไฟล์พูดถึงของที่มีจริง
        /// คืนตัวเองเพื่อเขียนต่อกันได้
        /// </summary>
        /// <exception cref="ArgumentException">มีของที่ไฟล์อื่นอ้างถึงแต่ไม่มีใน items.json</exception>
        public ItemRules Classified(DiggingConfig digging, CraftingConfig crafting, FarmingConfig farming, SurvivalConfig survival)
        {
            List<string> problems = CrossProblems(digging, crafting, farming, survival);
            if (problems.Count > 0) throw new ArgumentException("Item list does not match the world: " + string.Join("; ", problems));

            foreach (string id in ToolIds(crafting, farming)) _kinds[id] = ItemKind.Tool;
            if (farming != null) foreach (FarmingConfig.Crop crop in Safe(farming.crops)) if (crop != null) _kinds[crop.seed] = ItemKind.Seed;
            if (survival != null)
            {
                foreach (SurvivalConfig.Food food in Safe(survival.hunger != null ? survival.hunger.foods : null)) if (food != null) _kinds[food.item] = ItemKind.Food;
                if (survival.lamp != null) _kinds[survival.lamp.oilItem] = ItemKind.Fuel;
            }
            if (digging != null) foreach (DiggingConfig.Block block in Safe(digging.blocks)) if (block != null && block.buildable) _kinds[block.item] = ItemKind.Placeable;
            return this;
        }

        /// <summary>ปัญหาในไฟล์เดียว ยังไม่ต้องมี config ของระบบอื่น</summary>
        public static List<string> ShapeProblems(ItemConfig config)
        {
            var problems = new List<string>();
            if (config == null) return problems;
            if (!(config.hotbar >= 1 && config.hotbar <= 12)) problems.Add("hotbar must be 1 to 12");
            if (!(config.rows >= 0 && config.rows <= 9)) problems.Add("rows must be 0 to 9");
            if (!(config.defaultStack >= 1 && config.defaultStack <= 999)) problems.Add("defaultStack must be 1 to 999");

            foreach (ItemConfig.Grant grant in config.starting ?? new ItemConfig.Grant[0])
            {
                if (grant == null || string.IsNullOrEmpty(grant.item)) { problems.Add("starting: every entry needs an item"); continue; }
                if (!(grant.count >= 1 && grant.count <= 999)) problems.Add("starting." + grant.item + ".count must be 1 to 999");
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (ItemConfig.Entry entry in config.items ?? new ItemConfig.Entry[0])
            {
                if (entry == null || string.IsNullOrEmpty(entry.id)) { problems.Add("items: every entry needs an id"); continue; }
                if (!seen.Add(entry.id)) problems.Add("items: " + entry.id + " is listed twice");
                if (!(entry.stack >= 1 && entry.stack <= 999)) problems.Add("items: " + entry.id + " stack must be 1 to 999");
            }
            return problems;
        }

        /// <summary>ของทุกชิ้นที่ระบบอื่นอ้างถึงต้องมีในรายการนี้ ไม่งั้นแถบของจะวาดของที่ไม่รู้จัก</summary>
        public List<string> CrossProblems(DiggingConfig digging, CraftingConfig crafting, FarmingConfig farming, SurvivalConfig survival)
        {
            var problems = new List<string>();
            foreach (string id in Referenced(digging, crafting, farming, survival).OrderBy(id => id, StringComparer.Ordinal))
                if (!IsKnown(id)) problems.Add("items.json is missing " + id);

            foreach (KeyValuePair<string, int> grant in StartingItems())
                if (!IsKnown(grant.Key)) problems.Add("items.json starting refers to " + grant.Key + " which is not in the list");

            problems.AddRange(ObtainableProblems(digging, crafting));
            return problems;
        }

        /// <summary>
        /// สิ่งก่อสร้างที่ผู้เล่นวางได้ต้องมีที่มา คือขุดแล้วได้ หรือคราฟต์ได้ หัวข้อ 10 ขั้น E
        /// ไม่งั้นปุ่มวางจะกินของที่ไม่หามาจากไหนเลย
        /// </summary>
        public static List<string> ObtainableProblems(DiggingConfig digging, CraftingConfig crafting)
        {
            var problems = new List<string>();
            if (digging?.blocks == null) return problems;

            string[] fromDig = digging.dig == null ? new string[0] : digging.dig.Where(entry => entry != null).Select(entry => entry.item).ToArray();
            string[] fromCraft = crafting?.recipes == null ? new string[0] : crafting.recipes.Where(recipe => recipe != null).Select(recipe => recipe.item).ToArray();
            foreach (DiggingConfig.Block block in digging.blocks.Where(entry => entry != null && entry.buildable))
                if (fromDig.All(item => item != block.item) && fromCraft.All(item => item != block.item))
                    problems.Add("nothing makes " + block.item + ", so " + block.id + " could never be placed");
            return problems;
        }

        /// <summary>เครื่องมือที่ถือแล้วขุดหรือทำไร่ได้</summary>
        public static IEnumerable<string> ToolIds(CraftingConfig crafting, FarmingConfig farming)
        {
            foreach (CraftingConfig.Tool tool in Safe(crafting != null ? crafting.tools : null)) if (tool != null) yield return tool.id;
            if (farming != null)
            {
                if (!string.IsNullOrEmpty(farming.hoe)) yield return farming.hoe;
                if (!string.IsNullOrEmpty(farming.wateringCan)) yield return farming.wateringCan;
            }
        }

        static IEnumerable<string> Referenced(DiggingConfig digging, CraftingConfig crafting, FarmingConfig farming, SurvivalConfig survival)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            if (digging != null)
            {
                foreach (DiggingConfig.Dig d in Safe(digging.dig)) if (d != null) ids.Add(d.item);
                foreach (DiggingConfig.Block b in Safe(digging.blocks)) if (b != null) ids.Add(b.item);
            }
            if (crafting != null)
            {
                foreach (CraftingConfig.Tool t in Safe(crafting.tools)) if (t != null) ids.Add(t.id);
                foreach (CraftingConfig.Recipe r in Safe(crafting.recipes))
                {
                    if (r == null) continue;
                    ids.Add(r.item);
                    foreach (CraftingConfig.Ingredient need in Safe(r.needs)) if (need != null) ids.Add(need.item);
                }
            }
            if (farming != null)
            {
                foreach (FarmingConfig.Crop c in Safe(farming.crops)) if (c != null) { ids.Add(c.id); ids.Add(c.seed); }
                foreach (FarmingConfig.Wild w in Safe(farming.wild)) if (w != null) ids.Add(w.item);
                if (!string.IsNullOrEmpty(farming.hoe)) ids.Add(farming.hoe);
                if (!string.IsNullOrEmpty(farming.wateringCan)) ids.Add(farming.wateringCan);
            }
            if (survival != null)
            {
                if (survival.lamp != null) ids.Add(survival.lamp.oilItem);
                foreach (SurvivalConfig.Food f in Safe(survival.hunger != null ? survival.hunger.foods : null)) if (f != null) ids.Add(f.item);
            }
            ids.Remove(null);
            ids.Remove("");
            return ids;
        }

        static T[] Safe<T>(T[] array)
        {
            return array ?? new T[0];
        }
    }
}
