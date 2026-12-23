using System;
using System.Diagnostics;
using HollowChoir.Game;
using HollowChoir.Logging;
using HollowChoir.World;
using UnityEditor;
using UnityEngine;

namespace HollowChoir.EditorTools
{
    /// <summary>หน้าต่างดูแผนที่ใต้ดินจาก seed ใช้ได้โดยไม่ต้องกด Play</summary>
    sealed class UndergroundPreviewWindow : EditorWindow
    {
        const int TextureSize = 512;

        static readonly ModuleLog Log = GameLog.For("WorldPreview");

        [SerializeField] long _seed = 20261223;
        [SerializeField] Vector2Int _chunk;
        UndergroundConfig _config;
        UndergroundMap _map;
        Texture2D _texture;
        string _message = "Press Generate";
        MessageType _messageType = MessageType.Info;

        [MenuItem("Hollow Choir/World/Underground preview")]
        static void Open()
        {
            GetWindow<UndergroundPreviewWindow>("Underground");
        }

        void OnDisable()
        {
            if (_texture != null) DestroyImmediate(_texture);
        }

        void OnGUI()
        {
            // ทำงานหลังวาดเสร็จเท่านั้น ถ้าเพิ่ม control กลางเฟรมที่กดปุ่ม Unity จะโยน ArgumentException
            Action clicked = null;

            _seed = EditorGUILayout.LongField("World seed", _seed);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Generate")) clicked = Generate;
            if (GUILayout.Button("Next seed")) clicked = GenerateNextSeed;
            EditorGUILayout.EndHorizontal();

            _chunk = EditorGUILayout.Vector2IntField("Chunk", _chunk);
            using (new EditorGUI.DisabledScope(_map == null))
            {
                if (GUILayout.Button("Generate this chunk and log it")) clicked = GenerateChunk;
            }

            EditorGUILayout.HelpBox(_message, _messageType);
            if (_map != null)
            {
                DrawLegend();
                GUI.DrawTexture(GUILayoutUtility.GetRect(100, 4000, 100, 4000), _texture, ScaleMode.ScaleToFit);
            }

            if (clicked == null) return;
            clicked();
            Repaint();
        }

        void GenerateNextSeed()
        {
            _seed = unchecked(_seed + 1);
            Generate();
        }

        void Generate()
        {
            LogBootstrap.EnsureStarted();
            // ขณะ Play ค่านี้เป็นของโลกที่กำลังเล่นอยู่ ห้ามทับ
            if (!Application.isPlaying) GameLog.SetWorldSeed(_seed);
            Log.Received("Generate button", new { seed = _seed });

            _map = null;
            if (!UndergroundConfigLoader.TryLoad(out _config))
            {
                Show("underground.json cannot be used. See the ERROR in the log.", MessageType.Error);
                return;
            }

            Stopwatch timer = Stopwatch.StartNew();
            var map = new UndergroundMap(_config, _seed);
            Color32[] pixels = UndergroundPreview.Render(map, _config, TextureSize, out string summary);
            if (_texture == null)
            {
                _texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Point,
                    hideFlags = HideFlags.HideAndDontSave
                };
            }

            _texture.SetPixels32(pixels);
            _texture.Apply();
            _map = map;
            Log.Info("Preview ready", new { seed = _seed, ms = timer.ElapsedMilliseconds, summary });
            Show(summary, MessageType.Info);
        }

        void GenerateChunk()
        {
            LogBootstrap.EnsureStarted();
            var chunk = new ChunkCoord(_chunk.x, _chunk.y);
            try
            {
                MacroTile[] tiles = _map.GenerateChunk(chunk);
                Show("Chunk " + chunk + ": " + tiles.Length + " tiles. Details are in the log file.", MessageType.Info);
            }
            catch (ArgumentOutOfRangeException ex)
            {
                // GenerateChunk เขียน ERROR พร้อม seed และ chunk ไว้แล้ว
                Show(ex.Message, MessageType.Error);
            }
        }

        void DrawLegend()
        {
            for (int i = 0; i < _config.biomes.Length; i++) DrawSwatch(UndergroundPreview.BiomeColor(i), _config.biomes[i].id);
            for (int i = 0; i < _config.ores.Length; i++) DrawSwatch(UndergroundPreview.OreColor(i), "ore: " + _config.ores[i].id);
        }

        static void DrawSwatch(Color color, string label)
        {
            Rect row = EditorGUILayout.GetControlRect(false, 14);
            EditorGUI.DrawRect(new Rect(row.x, row.y + 1, 12, 12), color);
            GUI.Label(new Rect(row.x + 18, row.y - 2, row.width - 18, 18), label);
        }

        void Show(string message, MessageType type)
        {
            _message = message;
            _messageType = type;
        }
    }
}
