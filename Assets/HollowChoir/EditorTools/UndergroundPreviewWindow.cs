using System;
using System.Diagnostics;
using HollowChoir.Game;
using HollowChoir.Logging;
using HollowChoir.World;
using UnityEditor;
using UnityEngine;

namespace HollowChoir.EditorTools
{
    /// <summary>หน้าต่างดูแผนที่ใต้ดินจาก seed ทั้งใบหรือระยะใกล้ ใช้ได้โดยไม่ต้องกด Play</summary>
    sealed class UndergroundPreviewWindow : EditorWindow
    {
        const int TextureSize = 512;
        const int TilePixels = 8;

        static readonly ModuleLog Log = GameLog.For("WorldPreview");

        [SerializeField] long _seed = 20261223;
        [SerializeField] Vector2Int _chunk;
        UndergroundWorld _world;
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
            using (new EditorGUI.DisabledScope(_world == null))
            {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Show tiles at this chunk")) clicked = ShowTiles;
                if (GUILayout.Button("Show whole world")) clicked = ShowWorld;
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.HelpBox(_message, _messageType);
            if (_world != null)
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

            Stopwatch timer = Stopwatch.StartNew();
            if (!UndergroundLoader.TryCreateWorld(_seed, out _world))
            {
                Show("The underground files cannot be used. See the ERROR in the log.", MessageType.Error);
                return;
            }

            ShowWorld();
            Log.Info("Preview ready", new { seed = _seed, ms = timer.ElapsedMilliseconds, summary = _message });
        }

        void ShowWorld()
        {
            SetPixels(UndergroundPreview.RenderWorld(_world, TextureSize, out string summary));
            Show(summary, MessageType.Info);
        }

        void ShowTiles()
        {
            LogBootstrap.EnsureStarted();
            var chunk = new ChunkCoord(_chunk.x, _chunk.y);
            Log.Received("Show tiles button", new { seed = _world.WorldSeed }, chunk);
            try
            {
                _world.GenerateChunk(chunk);
            }
            catch (ArgumentOutOfRangeException ex)
            {
                // GenerateChunk เขียน ERROR พร้อม seed และ chunk ไว้แล้ว
                Show(ex.Message, MessageType.Error);
                return;
            }

            SetPixels(UndergroundPreview.RenderTiles(_world, chunk, TextureSize, TilePixels, out string summary));
            Show(summary, MessageType.Info);
        }

        void SetPixels(Color32[] pixels)
        {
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
        }

        void DrawLegend()
        {
            for (int i = 0; i < _world.Config.biomes.Length; i++) DrawSwatch(UndergroundPreview.BiomeColor(i), _world.Config.biomes[i].id);
            for (int i = 0; i < _world.Config.ores.Length; i++) DrawSwatch(UndergroundPreview.OreColor(i), "ore: " + _world.Config.ores[i].id);
            DrawSwatch(UndergroundPreview.Route, "route to a boss");
            DrawSwatch(UndergroundPreview.Arena, "boss arena");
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
