// ส่วนของ UnityEditor ที่เทสต์ต้องใช้: เปิดฉากเป็นข้อความแล้วอ่านว่ามี GameObject อะไรบ้าง
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UnityEditor.SceneManagement
{
    public static class EditorSceneManager
    {
        public static Scene OpenPreviewScene(string path)
        {
            string full = Path.IsPathRooted(path) ? path : Path.Combine(UnityHost.ProjectRoot ?? ".", path);
            return new Scene { path = path, roots = SceneFile.RootObjects(full) };
        }

        public static void ClosePreviewScene(Scene scene)
        {
        }
    }

    /// <summary>อ่านฉาก .unity เฉพาะที่เทสต์ถาม: GameObject ไหนเป็นราก ติด tag อะไร มี component อะไร</summary>
    public static class SceneFile
    {
        sealed class Block
        {
            public long id;
            public int type;
            public string body;
        }

        public static GameObject[] RootObjects(string path)
        {
            List<Block> blocks = ReadBlocks(path);
            string folder = Path.Combine(UnityHost.ProjectRoot ?? ".", "Assets");
            Dictionary<string, string> scriptNames = ScriptNames(folder);

            var objects = new Dictionary<long, GameObject>();
            foreach (Block block in blocks.Where(b => b.type == 1))
            {
                var gameObject = new GameObject(Value(block.body, "m_Name"));
                gameObject.Tag = Value(block.body, "m_TagString");
                objects[block.id] = gameObject;
            }

            // Transform ระบุว่าอยู่ใต้ GameObject ไหน และมีพ่อหรือไม่
            var father = new Dictionary<long, long>();
            foreach (Block block in blocks.Where(b => b.type == 4))
            {
                long owner = Reference(block.body, "m_GameObject");
                long parent = Reference(block.body, "m_Father");
                if (objects.ContainsKey(owner)) father[owner] = parent;
            }

            foreach (Block block in blocks)
            {
                if (block.type == 1 || block.type == 4) continue;
                long owner = Reference(block.body, "m_GameObject");
                if (!objects.TryGetValue(owner, out GameObject gameObject)) continue;

                if (block.type == 20) // Camera
                {
                    gameObject.AddComponent<Camera>();
                    continue;
                }

                if (block.type != 114) continue; // MonoBehaviour
                Match guid = Regex.Match(block.body, "m_Script: \\{fileID: \\d+, guid: ([0-9a-f]{32})");
                if (!guid.Success || !scriptNames.TryGetValue(guid.Groups[1].Value, out string script)) continue;
                gameObject.AddComponent(ScriptType(script));
            }

            return objects.Where(pair => !father.TryGetValue(pair.Key, out long parent) || parent == 0).Select(pair => pair.Value).ToArray();
        }

        /// <summary>
        /// ชนิดของสคริปต์ในเกม ต้องไล่ทุก assembly ที่โหลดอยู่ เพราะโค้ดเกมแยกเป็น HollowChoir.Core กับ
        /// HollowChoir.Game คนละ assembly กับ shim เหมือนที่ Unity ทำ (เดิมหาไม่เจอแล้วได้ Transform มาแทน)
        /// </summary>
        static Type ScriptType(string script)
        {
            string fullName = "HollowChoir.Game." + script;
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type found = assembly.GetType(fullName, false, false);
                if (found != null && typeof(Component).IsAssignableFrom(found)) return found;
            }

            return typeof(Transform);
        }

        static Dictionary<string, string> ScriptNames(string assetsFolder)
        {
            var names = new Dictionary<string, string>();
            if (!Directory.Exists(assetsFolder)) return names;
            foreach (string meta in Directory.GetFiles(assetsFolder, "*.cs.meta", SearchOption.AllDirectories))
            {
                Match guid = Regex.Match(File.ReadAllText(meta), "guid: ([0-9a-f]{32})");
                if (guid.Success) names[guid.Groups[1].Value] = Path.GetFileNameWithoutExtension(Path.GetFileNameWithoutExtension(meta));
            }

            return names;
        }

        static List<Block> ReadBlocks(string path)
        {
            var blocks = new List<Block>();
            if (!File.Exists(path)) return blocks;

            string[] lines = File.ReadAllLines(path);
            for (int i = 0; i < lines.Length; i++)
            {
                Match header = Regex.Match(lines[i], @"^--- !u!(\d+) &(\d+)");
                if (!header.Success) continue;
                var block = new Block { type = int.Parse(header.Groups[1].Value, CultureInfo.InvariantCulture), id = long.Parse(header.Groups[2].Value, CultureInfo.InvariantCulture) };
                int start = ++i;
                while (i < lines.Length && !lines[i].StartsWith("--- !u!", StringComparison.Ordinal)) i++;
                block.body = string.Join("\n", lines.Skip(start).Take(i - start));
                i--;
                blocks.Add(block);
            }

            return blocks;
        }

        static string Value(string body, string key)
        {
            Match match = Regex.Match(body, "^\\s*" + key + ": (.*)$", RegexOptions.Multiline);
            return match.Success ? match.Groups[1].Value.Trim() : "";
        }

        static long Reference(string body, string key)
        {
            Match match = Regex.Match(body, "^\\s*" + key + ": \\{fileID: (-?\\d+)", RegexOptions.Multiline);
            return match.Success ? long.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) : 0;
        }
    }
}
