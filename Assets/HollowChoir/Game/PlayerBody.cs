using System;
using HollowChoir.World;
using UnityEngine;

namespace HollowChoir.Game
{
    /// <summary>ตำแหน่งและภาพของตัวละคร ใช้ตัวเดียวกันทั้งสองแผนที่</summary>
    sealed class PlayerBody
    {
        public const float HalfSize = 0.3f;
        const float StepsPerTile = 2.5f;
        static readonly int[] WalkFrames = { 1, 0, 2, 0 };

        readonly MeshFilter _view;
        readonly Mesh[] _frames = new Mesh[PixelArt.PlayerDirections * PixelArt.PlayerFrames];
        float _walked;
        int _direction = 7; // หันเข้าหาจอ

        public float X;
        public float Y;

        public PlayerBody(Material material, Transform parent)
        {
            for (int i = 0; i < _frames.Length; i++)
            {
                var mesh = new MeshData();
                mesh.Sprite(PixelArt.Player(i / PixelArt.PlayerFrames, i % PixelArt.PlayerFrames), Vector3.zero, false);
                _frames[i] = mesh.ToMesh("Player " + i);
            }

            _view = UndergroundView.CreateObject("Player", _frames[0], material, parent);
        }

        /// <param name="input">x = ขวาบนจอ, y = ขึ้นบนจอ ทั้งสองแผนที่มองจากมุมเดียวกัน</param>
        public void Walk(Vector2Int input, float distance, Func<int, int, bool> isBlocked)
        {
            if (input == Vector2Int.zero)
            {
                _walked = 0;
            }
            else
            {
                // บนจอแกน x ของแผนที่ชี้ไปขวาบน และแกน y ชี้ไปซ้ายบน
                int x = input.x + input.y, y = input.y - input.x;
                float scale = distance / Mathf.Sqrt(x * x + y * y);
                TileMovement.Move(ref X, ref Y, x * scale, y * scale, HalfSize, isBlocked);
                _direction = PixelArt.PlayerDirection(x, y);
                _walked += distance;
            }

            int frame = input == Vector2Int.zero ? 0 : WalkFrames[Mathf.FloorToInt(_walked * StepsPerTile) % WalkFrames.Length];
            _view.sharedMesh = _frames[_direction * PixelArt.PlayerFrames + frame];
        }

        public void Place(Vector3 position, Quaternion rotation, Vector3 scale)
        {
            _view.transform.SetPositionAndRotation(position, rotation);
            _view.transform.localScale = scale;
        }

        public bool IsStandingOn(Vector2Int tile)
        {
            return TileMovement.Overlaps(X, Y, HalfSize, (x, y) => x == tile.x && y == tile.y);
        }
    }
}
