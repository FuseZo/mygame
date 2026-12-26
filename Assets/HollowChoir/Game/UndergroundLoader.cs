using System;
using System.IO;
using HollowChoir.Logging;
using HollowChoir.World;
using UnityEngine;

namespace HollowChoir.Game
{
    /// <summary>สร้างแผนที่ใต้ดินจากไฟล์ใน StreamingAssets/Config</summary>
    public static class UndergroundLoader
    {
        static readonly ModuleLog Log = GameLog.For("WorldGen");

        /// <summary>แผนที่ตั้งต้นจาก underground.json และ underground_tiles.json</summary>
        /// <returns>false = ไฟล์ใช้ไม่ได้ (log แล้ว) ห้ามสร้างโลกต่อด้วยค่าอื่น เพราะจะไม่ตรงกับเซฟเดิม</returns>
        public static bool TryCreateWorld(long worldSeed, out UndergroundWorld world)
        {
            return TryCreateWorld(worldSeed, out world, out _);
        }

        /// <summary>แผนที่ตั้งต้น พร้อมกฎการขุดและสร้างจาก digging.json</summary>
        /// <param name="mapVersion">เปลี่ยนเมื่อไฟล์ที่ใช้สร้างแผนที่ถูกแก้ เก็บไว้ในเซฟ</param>
        /// <returns>false = ไฟล์ใช้ไม่ได้ (log แล้ว)</returns>
        public static bool TryCreateGround(long worldSeed, out EditedUnderground ground, out string mapVersion)
        {
            ground = null;
            if (!TryCreateWorld(worldSeed, out UndergroundWorld world, out mapVersion)) return false;
            if (!TryRead("digging.json", out DiggingConfig digging)) return false;
            if (!TryRead("loot.json", out LootConfig loot)) return false;

            try
            {
                // ตารางของสุ่มไม่ทำให้แผนที่เปลี่ยน จึงไม่อยู่ใน mapVersion เซฟเดิมยังใช้ได้เมื่อปรับอัตราตก
                ground = new EditedUnderground(world, digging, new LootRules(loot));
                return true;
            }
            catch (Exception ex)
            {
                Log.Error("Cannot use digging.json or loot.json", new { digging = JsonUtility.ToJson(digging), loot = JsonUtility.ToJson(loot) }, ex);
                return false;
            }
        }

        /// <summary>สูตรและเครื่องมือจาก crafting.json</summary>
        /// <returns>false = ไฟล์ใช้ไม่ได้ (log แล้ว)</returns>
        public static bool TryCreateCrafting(DiggingConfig digging, FarmingConfig farming, out Crafting crafting)
        {
            crafting = null;
            if (!TryRead("crafting.json", out CraftingConfig config)) return false;

            try
            {
                // ของจากฟาร์มต้องนับว่าหามาได้ ไม่งั้นสูตรที่ทำจากพืชจะถูกปฏิเสธ
                crafting = new Crafting(config, digging, farming);
                return true;
            }
            catch (Exception ex)
            {
                Log.Error("Cannot use crafting.json", new { crafting = JsonUtility.ToJson(config) }, ex);
                return false;
            }
        }

        /// <summary>ทะเบียนของแต่ละชนิดจาก items.json หัวข้อ 10 ขั้น E</summary>
        /// <returns>false = ไฟล์ใช้ไม่ได้ (log แล้ว)</returns>
        public static bool TryCreateItems(out ItemRules rules)
        {
            rules = null;
            if (!TryRead("items.json", out ItemConfig config)) return false;

            try
            {
                rules = new ItemRules(config);
                return true;
            }
            catch (Exception ex)
            {
                Log.Error("Cannot load items.json", new { items = JsonUtility.ToJson(config) }, ex);
                return false;
            }
        }

        /// <summary>
        /// ดูว่าของที่ทุกไฟล์ config อ้างถึงมีอยู่ใน items.json จริง แล้วสรุปว่าของแต่ละชนิดถือแล้วทำอะไร
        /// </summary>
        /// <returns>false = ไฟล์ไม่ตรงกัน (log แล้ว)</returns>
        public static bool TryClassifyItems(ItemRules rules, DiggingConfig digging, CraftingConfig crafting, FarmingConfig farming, HollowChoir.Survival.SurvivalConfig survival)
        {
            try
            {
                rules.Classified(digging, crafting, farming, survival);
                Log.Info("Items are ready", new { slots = rules.TotalSlots, hotbar = rules.HotbarSlots });
                return true;
            }
            catch (Exception ex)
            {
                Log.Error("The item list does not match the world config", new { digging = digging != null, crafting = crafting != null }, ex);
                return false;
            }
        }

        static bool TryCreateWorld(long worldSeed, out UndergroundWorld world, out string mapVersion)
        {
            world = null;
            mapVersion = null;
            if (!TryRead("underground.json", out UndergroundConfig config)) return false;
            if (!TryRead("underground_tiles.json", out TileSetConfig tiles)) return false;

            string files = JsonUtility.ToJson(config) + JsonUtility.ToJson(tiles); // ไม่ใช้ข้อความในไฟล์ตรง ๆ เพราะเว้นวรรคต่างกันก็ไม่ใช่แผนที่ใหม่
            mapVersion = StableHash.Seed(0, files).ToString("x8");
            try
            {
                world = new UndergroundWorld(config, tiles, worldSeed);
                return true;
            }
            catch (Exception ex)
            {
                Log.Error("Cannot create the underground from these files", new { worldSeed, config = JsonUtility.ToJson(config), tiles = JsonUtility.ToJson(tiles) }, ex);
                return false;
            }
        }

        /// <summary>อ่านไฟล์หนึ่งไฟล์ใน StreamingAssets/Config</summary>
        /// <returns>false = อ่านไม่ได้ (log แล้ว)</returns>
        internal static bool TryRead<T>(string file, out T value) where T : class
        {
            string path = Path.Combine(Application.streamingAssetsPath, "Config", file);
            string json = null;
            value = null;
            try
            {
                json = File.ReadAllText(path);
                Log.Received(file, json);
                value = JsonUtility.FromJson<T>(json) ?? throw new FormatException("File is empty");
                return true;
            }
            catch (Exception ex)
            {
                Log.Error("Cannot load " + file, new { path, json }, ex);
                return false;
            }
        }
    }
}
