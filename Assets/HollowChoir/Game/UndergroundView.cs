using System;
using System.Collections.Generic;
using HollowChoir.World;
using UnityEngine;

namespace HollowChoir.Game
{
    /// <summary>โหลด วาด และทิ้ง chunk รอบผู้เล่น และวาดใหม่เมื่อมีการขุดหรือสร้าง เรียกจาก main thread เท่านั้น</summary>
    sealed class UndergroundView
    {
        const int MaxPendingChunks = 4;
        const int MaxChunksPerFrame = 1;

        sealed class LoadedChunk
        {
            public ChunkCoord Coord;
            /// <summary>แผนที่ตั้งต้น ไม่รวมการขุดและสร้าง</summary>
            public UndergroundChunk Base;
            public GroundTile[] Tiles;
            /// <summary>รอเปลี่ยนเป็น Mesh บน main thread</summary>
            public MeshData MeshData;
            /// <summary>Edits.Version ตอนที่เตรียม Tiles และ MeshData</summary>
            public int EditsVersion;
            public MeshFilter View;
        }

        readonly EditedUnderground _ground;
        readonly Material _material;
        readonly Transform _parent;
        readonly ChunkStreamer<LoadedChunk> _chunks;
        readonly HashSet<ChunkCoord> _changed = new HashSet<ChunkCoord>();
        readonly int _size;

        public int LoadedCount => _chunks.LoadedCount;

        public UndergroundView(EditedUnderground ground, int loadRadius, Material material, Transform parent)
        {
            _ground = ground;
            _material = material;
            _parent = parent;
            _size = ground.World.Config.chunkSize;
            _chunks = new ChunkStreamer<LoadedChunk>(loadRadius, MaxPendingChunks, ground.World.Contains, Build);
        }

        /// <summary>เรียกทุกเฟรม</summary>
        public void Update(ChunkCoord center)
        {
            _chunks.Update(center, MaxChunksPerFrame, Show, Hide);
        }

        /// <returns>false = chunk ยังไม่โหลด</returns>
        public bool TryGetTile(int x, int y, out GroundTile tile)
        {
            ChunkCoord coord = ChunkCoord.Containing(x, y, _size);
            tile = default;
            if (!_chunks.TryGet(coord, out LoadedChunk chunk)) return false;

            tile = chunk.Tiles[(y - coord.Y * _size) * _size + x - coord.X * _size];
            return true;
        }

        /// <summary>วาดใหม่หลังขุดหรือสร้าง</summary>
        public void Refresh(IEnumerable<(int x, int y)> tiles)
        {
            _changed.Clear();
            foreach ((int x, int y) in tiles)
            {
                _changed.Add(ChunkCoord.Containing(x, y, _size));
                // ช่องทางขวาและด้านบนอาจอยู่อีก chunk และต้องเพิ่มหรือลดผนังที่หันมาทางช่องนี้
                _changed.Add(ChunkCoord.Containing(x + 1, y, _size));
                _changed.Add(ChunkCoord.Containing(x, y + 1, _size));
            }

            foreach (ChunkCoord coord in _changed)
            {
                if (!_chunks.TryGet(coord, out LoadedChunk chunk)) continue;
                Prepare(chunk);
                SetMesh(chunk);
            }
        }

        /// <summary>ทำงานบน thread อื่น ห้ามแตะ object ของ Unity</summary>
        LoadedChunk Build(ChunkCoord coord)
        {
            var chunk = new LoadedChunk { Coord = coord, Base = _ground.World.GenerateChunk(coord) };
            Prepare(chunk);
            return chunk;
        }

        void Prepare(LoadedChunk chunk)
        {
            chunk.EditsVersion = _ground.Edits.Version; // อ่านก่อนเริ่ม ถ้ามีการแก้ระหว่างนี้ Show จะรู้
            chunk.Tiles = _ground.Apply(chunk.Base);
            chunk.MeshData = PlaceholderMeshes.Chunk(_ground, chunk.Coord, chunk.Tiles);
        }

        void Show(ChunkCoord coord, LoadedChunk chunk)
        {
            if (chunk.EditsVersion != _ground.Edits.Version) Prepare(chunk); // มีการขุดระหว่างที่ chunk นี้กำลังโหลด
            chunk.View = CreateObject("Chunk " + coord, null, _material, _parent);
            chunk.View.transform.position = new Vector3(coord.X * _size, 0, coord.Y * _size);
            SetMesh(chunk);
        }

        static void Hide(ChunkCoord coord, LoadedChunk chunk)
        {
            UnityEngine.Object.Destroy(chunk.View.sharedMesh); // Unity ไม่ลบ mesh ให้เองเมื่อลบ GameObject
            UnityEngine.Object.Destroy(chunk.View.gameObject);
        }

        static void SetMesh(LoadedChunk chunk)
        {
            if (chunk.View.sharedMesh != null) UnityEngine.Object.Destroy(chunk.View.sharedMesh);
            chunk.View.sharedMesh = chunk.MeshData.ToMesh(chunk.View.name);
            chunk.MeshData = null;
        }

        public static MeshFilter CreateObject(string name, Mesh mesh, Material material, Transform parent)
        {
            var view = new GameObject(name);
            view.transform.SetParent(parent, false);
            view.AddComponent<MeshRenderer>().sharedMaterial = material;
            var filter = view.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            return filter;
        }
    }
}
