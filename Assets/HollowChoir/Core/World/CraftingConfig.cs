using System;
using System.Collections.Generic;
using System.Linq;

namespace HollowChoir.World
{
    /// <summary>รูปแบบของไฟล์ crafting.json (ชื่อ field ต้องตรงกับ key ใน JSON)</summary>
    [Serializable]
    public sealed class CraftingConfig
    {
        /// <summary>ของที่ใช้ขุดได้ id คือชื่อของในกระเป๋า มือเปล่าคือ tier 0 ความเร็ว 1</summary>
        [Serializable]
        public sealed class Tool
        {
            public string id;
            /// <summary>ขุดสิ่งที่ tier ใน digging.json ไม่เกินค่านี้ได้</summary>
            public int tier;
            /// <summary>ขุดเร็วกว่ามือเปล่ากี่เท่า</summary>
            public float speed;
        }

        [Serializable]
        public sealed class Ingredient
        {
            public string item;
            public int amount;
        }

        [Serializable]
        public sealed class Recipe
        {
            /// <summary>ของที่ได้</summary>
            public string item;
            public int amount;
            /// <summary>id ของสิ่งก่อสร้างที่ต้องอยู่ใกล้ ว่าง = ทำที่ไหนก็ได้</summary>
            public string station;
            /// <summary>มีได้ชิ้นเดียว ที่ขุดใน tools เป็นแบบนี้อยู่แล้วโดยไม่ต้องใส่</summary>
            public bool unique;
            public Ingredient[] needs = new Ingredient[0];
        }

        const int MaxAmount = 999;

        public Tool[] tools = new Tool[0];
        public Recipe[] recipes = new Recipe[0];

        /// <summary>คืนรายการปัญหาทั้งหมด ว่าง = ใช้ได้</summary>
        /// <param name="digging">ต้องผ่าน DiggingConfig.Validate มาแล้ว</param>
        /// <param name="farming">พืชที่ปลูกได้ นับเป็นของหามาได้เหมือนกัน ถ้าไม่ส่งมาจะคิดเฉพาะจากการขุด</param>
        public List<string> Validate(DiggingConfig digging, FarmingConfig farming = null)
        {
            var problems = new List<string>();
            if (tools == null || tools.Any(tool => string.IsNullOrWhiteSpace(tool?.id))) problems.Add("tools: every entry needs an id");
            if (recipes == null || recipes.Any(recipe => string.IsNullOrWhiteSpace(recipe?.item))) problems.Add("recipes: every entry needs an item");
            if (problems.Count > 0) return problems;

            if (tools.Select(tool => tool.id).Distinct().Count() != tools.Length) problems.Add("tools: ids must be unique");
            if (recipes.Select(recipe => recipe.item).Distinct().Count() != recipes.Length) problems.Add("recipes: items must be unique");
            foreach (Tool tool in tools)
            {
                if (tool.tier < 1 || tool.tier > 99) problems.Add("tools." + tool.id + ".tier must be 1 to 99");
                if (!(tool.speed > 0 && tool.speed <= 100)) problems.Add("tools." + tool.id + ".speed must be more than 0 and at most 100");
            }

            foreach (Recipe recipe in recipes)
            {
                string key = "recipes." + recipe.item;
                if (!IsAmount(recipe.amount)) problems.Add(key + ".amount must be 1 to " + MaxAmount);
                if (!string.IsNullOrEmpty(recipe.station) && digging.blocks.All(block => block.id != recipe.station)) problems.Add(key + ".station: no such block '" + recipe.station + "'");
                if (!(recipe.needs?.Length > 0) || recipe.needs.Any(need => string.IsNullOrWhiteSpace(need?.item) || !IsAmount(need.amount)))
                    problems.Add(key + ".needs must list items with amounts of 1 to " + MaxAmount);
                else if (recipe.needs.Select(need => need.item).Distinct().Count() != recipe.needs.Length)
                    problems.Add(key + ".needs lists the same item twice");
            }

            if (problems.Count == 0) CheckNothingIsOutOfReach(digging, farming, problems);
            return problems;
        }

        /// <summary>เริ่มจากมือเปล่า แล้วขุดและคราฟต์ไปเรื่อย ๆ จนไม่มีอะไรใหม่ ที่เหลือคือสิ่งที่ผู้เล่นไม่มีวันได้</summary>
        void CheckNothingIsOutOfReach(DiggingConfig digging, FarmingConfig farming, List<string> problems)
        {
            var items = new HashSet<string>();
            int before;
            do
            {
                before = items.Count;
                int tier = TierOf(items);
                items.UnionWith(digging.dig.Where(dig => dig.tier <= tier).Select(dig => dig.item));
                if (farming != null)
                    items.UnionWith(FarmItems(farming));
                items.UnionWith(recipes.Where(recipe => CanMake(recipe, items, digging)).Select(recipe => recipe.item).ToArray());
            }
            while (items.Count > before);

            int best = TierOf(items);
            foreach (DiggingConfig.Dig dig in digging.dig.Where(dig => dig.tier > best)) problems.Add("dig." + dig.id + ": the player can never get a tool of tier " + dig.tier);
            foreach (Recipe recipe in recipes.Where(recipe => !CanMake(recipe, items, digging))) problems.Add("recipes." + recipe.item + ": the player can never get everything it needs");
            foreach (Tool tool in tools.Where(tool => !items.Contains(tool.id))) problems.Add("tools." + tool.id + ": the player can never get it");
        }

        static bool CanMake(Recipe recipe, HashSet<string> items, DiggingConfig digging)
        {
            return recipe.needs.All(need => items.Contains(need.item))
                && (string.IsNullOrEmpty(recipe.station) || items.Contains(digging.blocks.First(block => block.id == recipe.station).item));
        }

        /// <summary>ของที่ได้จากฟาร์ม: ผลผลิต เมล็ด และพืชป่า</summary>
        static IEnumerable<string> FarmItems(FarmingConfig farming)
        {
            foreach (FarmingConfig.Crop crop in farming.crops ?? new FarmingConfig.Crop[0])
            {
                if (crop == null) continue;
                yield return crop.id;
                if (!string.IsNullOrEmpty(crop.seed)) yield return crop.seed;
            }
            foreach (FarmingConfig.Wild plant in farming.wild ?? new FarmingConfig.Wild[0])
                if (!string.IsNullOrEmpty(plant?.item)) yield return plant.item;
        }

        int TierOf(HashSet<string> items)
        {
            return tools.Where(tool => items.Contains(tool.id)).Select(tool => tool.tier).DefaultIfEmpty(0).Max();
        }

        static bool IsAmount(int amount)
        {
            return amount >= 1 && amount <= MaxAmount;
        }
    }
}
