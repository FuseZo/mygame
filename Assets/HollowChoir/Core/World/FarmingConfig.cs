using System;
using System.Collections.Generic;
using System.Linq;

namespace HollowChoir.World
{
    /// <summary>รูปแบบของไฟล์ farming.json (ชื่อ field ต้องตรงกับ key ใน JSON) แก้ไฟล์นี้ได้โดยแผนที่ไม่เปลี่ยน</summary>
    [Serializable]
    public sealed class FarmingConfig
    {
        /// <summary>พืชป่าที่เก็บเมล็ดได้ id คือชื่อไทล์ใน surface_tiles.json</summary>
        [Serializable]
        public sealed class Wild
        {
            public string id;
            public float seconds;
            public string item;
            public int amount;
        }

        /// <summary>id คือชื่อของที่ได้ตอนเก็บเกี่ยว</summary>
        [Serializable]
        public sealed class Crop
        {
            public string id;
            /// <summary>ของที่ใช้ปลูก หนึ่งเมล็ดต่อหนึ่งช่อง</summary>
            public string seed;
            /// <summary>ต้องรดน้ำกี่วันจึงสุก</summary>
            public int days;
            public int amount;
            /// <summary>เมล็ดที่ได้คืนตอนเก็บเกี่ยว</summary>
            public int seeds;
        }

        const int MaxCrops = 250;

        /// <summary>หนึ่งวันในเกมนานกี่นาทีจริง</summary>
        public float dayMinutes;
        /// <summary>ของที่ต้องมีจึงพรวนดินได้</summary>
        public string hoe;
        /// <summary>ของที่ต้องมีจึงรดน้ำได้</summary>
        public string wateringCan;
        public float tillSeconds;
        public float waterSeconds;
        public float harvestSeconds;
        /// <summary>พืชป่าที่เก็บไปแล้วขึ้นใหม่ในกี่วัน</summary>
        public int wildRegrowDays;
        public Wild[] wild = new Wild[0];
        public Crop[] crops = new Crop[0];

        /// <summary>คืนรายการปัญหาทั้งหมด ว่าง = ใช้ได้</summary>
        /// <param name="crafting">ต้องผ่าน CraftingConfig.Validate มาแล้ว</param>
        public List<string> Validate(SurfaceMap map, CraftingConfig crafting)
        {
            var problems = new List<string>();
            CheckIds("wild", wild?.Select(plant => plant?.id), problems);
            CheckIds("crops", crops?.Select(crop => crop?.id), problems);
            if (problems.Count > 0) return problems;

            if (!(dayMinutes >= 0.1f && dayMinutes <= 1440)) problems.Add("dayMinutes must be 0.1 to 1440");
            CheckSeconds("tillSeconds", tillSeconds, problems);
            CheckSeconds("waterSeconds", waterSeconds, problems);
            CheckSeconds("harvestSeconds", harvestSeconds, problems);
            if (wildRegrowDays < 1 || wildRegrowDays > 999) problems.Add("wildRegrowDays must be 1 to 999");
            foreach ((string key, string tool) in new[] { ("hoe", hoe), ("wateringCan", wateringCan) })
                if (crafting.recipes.All(recipe => recipe.item != tool)) problems.Add(key + ": crafting.json has no recipe for '" + tool + "'");

            var tiles = new HashSet<string>(Enumerable.Range(0, map.Tiles.Count).Where(i => !map.Tiles[i].IsObject).Select(i => map.Tiles[i].Id));
            foreach (Wild plant in wild)
            {
                string key = "wild." + plant.id;
                if (!tiles.Contains(plant.id)) problems.Add(key + ": surface_tiles.json has no walkable 1x1 tile with this id");
                CheckSeconds(key + ".seconds", plant.seconds, problems);
                CheckAmount(key + ".amount", plant.amount, problems);
                if (crops.All(crop => crop.seed != plant.item)) problems.Add(key + ".item: no crop grows from '" + plant.item + "'");
            }

            if (crops.Length > MaxCrops) problems.Add("crops must have at most " + MaxCrops + " entries");
            if (crops.Select(crop => crop.seed).Distinct().Count() != crops.Length) problems.Add("crops: every crop needs its own seed");
            foreach (Crop crop in crops)
            {
                string key = "crops." + crop.id;
                if (crop.days < 1 || crop.days > 200) problems.Add(key + ".days must be 1 to 200");
                CheckAmount(key + ".amount", crop.amount, problems);
                if (crop.seeds < 0 || crop.seeds > 999) problems.Add(key + ".seeds must be 0 to 999");
                if (wild.All(plant => plant.item != crop.seed)) problems.Add(key + ".seed: no wild plant gives '" + crop.seed + "', the player can never start growing it");
            }

            return problems;
        }

        static void CheckIds(string key, IEnumerable<string> ids, List<string> problems)
        {
            string[] list = ids?.ToArray() ?? new string[0];
            if (list.Length == 0) problems.Add(key + " must not be empty");
            if (list.Any(string.IsNullOrWhiteSpace)) problems.Add(key + ": every entry needs an id");
            if (list.Distinct().Count() != list.Length) problems.Add(key + ": ids must be unique");
        }

        static void CheckSeconds(string key, float seconds, List<string> problems)
        {
            if (!(seconds > 0 && seconds <= 60)) problems.Add(key + " must be more than 0 and at most 60");
        }

        static void CheckAmount(string key, int amount, List<string> problems)
        {
            if (amount < 1 || amount > 999) problems.Add(key + " must be 1 to 999");
        }
    }
}
