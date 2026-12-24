using System;
using System.Globalization;
using System.IO;
using HollowChoir.Logging;
using HollowChoir.World;
using UnityEngine;

namespace HollowChoir.Game
{
    /// <summary>อ่านและเขียนไฟล์เซฟ หนึ่งไฟล์ต่อหนึ่ง seed ก่อนเขียนทับจะเก็บของเดิมเป็น .bak</summary>
    public sealed class WorldSaves
    {
        static readonly ModuleLog Log = GameLog.For("Save");

        readonly string _directory;

        public static string DefaultDirectory => Path.Combine(Application.persistentDataPath, "Saves");

        public WorldSaves(string directory)
        {
            _directory = directory;
        }

        public string PathFor(long worldSeed)
        {
            return Path.Combine(_directory, "world_" + worldSeed.ToString(CultureInfo.InvariantCulture) + ".json");
        }

        /// <summary>ไฟล์ที่จะอ่าน เซฟจากก่อนมีแผนที่บนดินใช้ชื่ออื่น อ่านได้แต่ไม่เขียนทับ</summary>
        public string SourceFor(long worldSeed)
        {
            string path = PathFor(worldSeed);
            string old = Path.Combine(_directory, "underground_" + worldSeed.ToString(CultureInfo.InvariantCulture) + ".json");
            return !File.Exists(path) && File.Exists(old) ? old : path;
        }

        /// <param name="save">null = ยังไม่เคยเซฟ</param>
        /// <returns>false = มีไฟล์แต่อ่านไม่ได้ ห้ามเล่นต่อ เพราะการเซฟครั้งถัดไปจะทับของผู้เล่น</returns>
        public bool TryRead(long worldSeed, out WorldSave save)
        {
            string path = SourceFor(worldSeed);
            string json = null;
            save = null;
            try
            {
                if (!File.Exists(path))
                {
                    Log.Info("No save yet, starting fresh", new { path });
                    return true;
                }

                json = File.ReadAllText(path);
                Log.Received("save file", new { path, characters = json.Length });
                save = JsonUtility.FromJson<WorldSave>(json) ?? throw new FormatException("File is empty");
                return true;
            }
            catch (Exception ex)
            {
                LogUnusable(path, new { characters = json?.Length, start = json?.Substring(0, Math.Min(200, json.Length)) }, ex);
                return false;
            }
        }

        /// <summary>ใช้เมื่ออ่านไฟล์ได้แต่ข้อมูลข้างในใช้ไม่ได้ด้วย</summary>
        /// <param name="received">สิ่งที่อ่านได้จากไฟล์</param>
        public static void LogUnusable(string path, object received, Exception ex)
        {
            Log.Error("Cannot use the save file. Nothing was changed. Restore the .bak file next to it, or move the save file away to start fresh",
                new { path, received }, ex);
        }

        /// <returns>false = เขียนไม่ได้ (log แล้ว) ไฟล์เดิมยังอยู่ครบ</returns>
        public bool TryWrite(WorldSave save)
        {
            string path = PathFor(save.worldSeed), temp = path + ".tmp";
            try
            {
                Directory.CreateDirectory(_directory);
                string json = JsonUtility.ToJson(save);
                File.WriteAllText(temp, json); // เขียนไฟล์ใหม่ให้เสร็จก่อน ถ้าไฟดับกลางทางไฟล์เดิมไม่เสีย
                if (File.Exists(path)) File.Replace(temp, path, path + ".bak");
                else File.Move(temp, path);
                Log.Info("Saved", new { path, characters = json.Length, chunks = save.chunks.Length });
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Log.Error("Cannot write the save file", new { path, chunks = save.chunks.Length }, ex);
                return false;
            }
        }
    }
}
