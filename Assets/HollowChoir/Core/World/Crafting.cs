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

        /// <summary>เครื่องมือขุดที่ดีที่สุดในกระเป๋า ไม่มีเลย = มือเปล่า</summary>
        public CraftingConfig.Tool BestTool(Inventory items)
        {
            return Config.tools.Where(tool => items.Count(tool.id) > 0).OrderByDescending(tool => tool.tier).ThenByDescending(tool => tool.speed).FirstOrDefault() ?? BareHands;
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
            return missing.Length == 0 ? null : "needs " + string.Join(" and ", missing);
        }
    }
}
