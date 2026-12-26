using System;
using System.Collections.Generic;
using System.Linq;
using HollowChoir.Logging;

namespace HollowChoir.World
{
    /// <summary>ทำของจากวัสดุในกระเป๋า และบอกว่าตอนนี้ขุดด้วยเครื่องมืออะไร</summary>
    public sealed class Crafting
    {
        static readonly ModuleLog Log = GameLog.For("Crafting");
        static readonly CraftingConfig.Tool BareHands = new CraftingConfig.Tool { id = "bare hands", tier = 0, speed = 1 };

        public CraftingConfig Config { get; }

        /// <exception cref="ArgumentException">crafting.json ใช้ไม่ได้ ข้อความมีปัญหาทุกข้อ</exception>
        public Crafting(CraftingConfig config, DiggingConfig digging, FarmingConfig farming = null)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            List<string> problems = config.Validate(digging, farming);
            if (problems.Count > 0) throw new ArgumentException("Invalid crafting config: " + string.Join("; ", problems));

            Config = config;
        }

        /// <summary>เครื่องมือขุดที่ดีที่สุดในกระเป๋า ใช้บอกผู้เล่นว่าคราฟต์อะไรต่อได้</summary>
        public CraftingConfig.Tool BestTool(Inventory items)
        {
            return Config.tools.Where(tool => items.Count(tool.id) > 0).OrderByDescending(tool => tool.tier).ThenByDescending(tool => tool.speed).FirstOrDefault() ?? BareHands;
        }

        /// <summary>เครื่องมือที่ดีที่สุดในกระเป๋าที่ถืออยู่จริง ๆ หัวข้อ 10 ขั้น E</summary>
        /// <returns>null = ช่องที่เลือกไม่ใช่เครื่องมือ</returns>
        public CraftingConfig.Tool ToolInHand(Inventory items)
        {
            if (items == null) return null;
            string held = items.Held;
            return Config.tools.FirstOrDefault(tool => string.Equals(tool.id, held, StringComparison.Ordinal));
        }

        /// <summary>ถืออะไรอยู่ก็ขุดด้วยอย่างนั้น ถือของที่ไม่ใช่เครื่องมือ = มือเปล่า</summary>
        public CraftingConfig.Tool ToolOrHands(Inventory items)
        {
            return ToolInHand(items) ?? BareHands;
        }

        /// <summary>
        /// ถือของในช่องที่เลือกแล้วขุด rule นี้ได้ไหม หัวข้อ 10 (playtest รอบสอง)
        /// มือเปล่าขุดอะไรไม่ได้เลย เหมือน Minecraft กับ Terraria ที่ต้องมีสิ่วในมือก่อน
        /// tier ใน digging.json ยังใช้ตัดสินว่าสิ่วอันไหนแข็งพอ
        /// </summary>
        /// <returns>null = ขุดได้, ไม่งั้นคือเหตุผลที่บอกผู้เล่น</returns>
        public string DigProblem(DiggingConfig.Dig rule, Inventory items)
        {
            if (rule == null) return null;

            CraftingConfig.Tool held = ToolInHand(items);
            if (held == null) return items != null && HasAnyTool(items)
                ? "hold a pickaxe to dig " + rule.id + " (1-9 or Tab), hands dig nothing"
                : "you have no pickaxe, craft one (C) near a workbench";
            if (held.tier >= rule.tier) return null;

            CraftingConfig.Tool needs = Config.tools.Where(tool => tool.tier >= rule.tier).OrderBy(tool => tool.tier).FirstOrDefault();
            return rule.id + " needs " + (needs == null ? "a stronger tool" : "a " + needs.id) + ", the " + held.id + " in your hand is too soft";
        }

        /// <summary>มีเครื่องมืออยู่ในกระเป๋าไหม แม้จะไม่ได้ถือ</summary>
        public bool HasAnyTool(Inventory items)
        {
            return items != null && items.Items.Any(stack => stack.Value > 0 && IsTool(stack.Key));
        }

        /// <summary>ในกระเป๋าถือมีสิ่ว แต่ไม่ได้ถืออยู่ = ขุดไม่ได้ ต้องเตือนให้กด 1-9</summary>
        public string SlowHandsHint(Inventory items)
        {
            if (ToolInHand(items) != null) return null;
            CraftingConfig.Tool best = BestTool(items);
            return best == BareHands ? null : "Hands dig nothing here, hold the " + best.id + " (1-9)";
        }

        /// <summary>id นี้คือเครื่องมือที่ขุดหรือทำไร่ได้ไหม</summary>
        public bool IsTool(string id)
        {
            return id != null && Config.tools.Any(tool => tool.id == id);
        }

        /// <summary>เครื่องมือขั้นต่ำสุดที่ขุดของ tier นี้ได้ ใช้บอกผู้เล่นว่าต้องทำอะไร</summary>
        public CraftingConfig.Tool WeakestToolFor(int tier)
        {
            return Config.tools.Where(tool => tool.tier >= tier).OrderBy(tool => tool.tier).First();
        }

        /// <param name="recipe">ลำดับใน Config.recipes</param>
        /// <param name="isNear">สิ่งก่อสร้าง id นี้อยู่ใกล้ผู้เล่นหรือไม่</param>
        /// <param name="problem">เหตุผลที่ทำไม่ได้ ใช้แสดงให้ผู้เล่นเห็น</param>
        public bool TryCraft(int recipe, Func<string, bool> isNear, Inventory items, ChunkCoord chunk, out string problem)
        {
            CraftingConfig.Recipe type = Config.recipes[recipe];
            Log.Received("craft", new { type.item, has = string.Join(", ", type.needs.Select(need => need.item + " " + items.Count(need.item) + "/" + need.amount)) }, chunk);

            problem = ProblemWith(type, isNear, items);
            if (problem != null)
            {
                Log.Info("Cannot craft", new { type.item, problem }, chunk);
                return false;
            }

            foreach (CraftingConfig.Ingredient need in type.needs) items.TryTake(need.item, need.amount); // ProblemWith ตรวจแล้วว่ามีพอ
            items.Add(type.item, type.amount);
            Log.Info("Crafted", new { type.item, type.amount, total = items.Count(type.item) }, chunk);
            return true;
        }

        string ProblemWith(CraftingConfig.Recipe recipe, Func<string, bool> isNear, Inventory items)
        {
            // เครื่องมือชิ้นที่สองไม่มีประโยชน์ และแร่ที่เสียไปเอาคืนไม่ได้
            if (items.Count(recipe.item) > 0 && (recipe.unique || Config.tools.Any(tool => tool.id == recipe.item))) return "you already have one";
            if (!string.IsNullOrEmpty(recipe.station) && !isNear(recipe.station)) return "stand near a " + recipe.station;

            string[] missing = recipe.needs.Where(need => items.Count(need.item) < need.amount).Select(need => need.amount - items.Count(need.item) + " more " + need.item).ToArray();
            if (missing.Length > 0) return "needs " + string.Join(" and ", missing);

            // วัสดุถูกกินไปแล้วแต่ที่ทำมายัดไม่ลง คือของหายโดยที่ผู้เล่นไม่ได้ตัดสินใจ
            return items.CanFit(recipe.item, recipe.amount) ? null : "your bag has no room for " + recipe.item;
        }
    }
}
