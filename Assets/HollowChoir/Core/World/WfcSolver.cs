using System;
using System.Collections.Generic;

namespace HollowChoir.World
{
    /// <summary>
    /// Wave Function Collapse ของพื้นที่สี่เหลี่ยมจัตุรัสหนึ่งบล็อก
    /// แต่ละช่องเริ่มจากไทล์ทุกแบบที่วางได้ เลือกช่องที่เหลือตัวเลือกน้อยสุด สุ่มหนึ่งแบบตามน้ำหนัก แล้วตัดตัวเลือกของเพื่อนบ้านที่ต่อกันไม่ได้
    /// </summary>
    sealed class WfcSolver
    {
        readonly TileSet.Palette[] _palettes;
        readonly int _side;
        readonly uint _seed;
        readonly int _attempt;
        readonly ulong[] _options;
        readonly Stack<int> _changed = new Stack<int>();
        /// <summary>ช่องที่เหลือตัวเลือก n แบบ อยู่ใน _waiting[n]</summary>
        readonly List<int>[] _waiting = new List<int>[65];
        int _rolls;

        WfcSolver(TileSet.Palette[] palettes, int side, uint seed, int attempt)
        {
            _palettes = palettes;
            _side = side;
            _seed = seed;
            _attempt = attempt;
            _options = new ulong[palettes.Length];
        }

        /// <param name="palettes">ไทล์ที่วางได้ในแต่ละช่อง เรียงตามแถว</param>
        /// <param name="tiles">ไทล์เดิมทั้งพื้นที่ ช่องขอบนอกคงเดิมเสมอ ช่องข้างในถูกแทนที่เมื่อสำเร็จเท่านั้น</param>
        /// <returns>false = ขัดแย้ง และ tiles ไม่เปลี่ยน</returns>
        public static bool TrySolve(TileSet.Palette[] palettes, ushort[] tiles, int side, uint seed, int attempt)
        {
            var solver = new WfcSolver(palettes, side, seed, attempt);
            return solver.Start(tiles) && solver.CollapseAll() && solver.Write(tiles);
        }

        bool Start(ushort[] tiles)
        {
            for (int cell = 0; cell < _options.Length; cell++)
            {
                int x = cell % _side, y = cell / _side;
                bool border = x == 0 || y == 0 || x == _side - 1 || y == _side - 1;
                TileSet.Palette palette = _palettes[cell];
                SetOptions(cell, border ? 1UL << Array.IndexOf(palette.Tiles, tiles[cell]) : palette.All);
            }

            return Propagate();
        }

        bool CollapseAll()
        {
            while (TryTakeNextCell(out int cell))
            {
                SetOptions(cell, 1UL << ChooseTile(cell));
                if (!Propagate()) return false;
            }

            return true;
        }

        /// <summary>สุ่มหนึ่งช่องจากช่องที่เหลือตัวเลือกน้อยสุด</summary>
        bool TryTakeNextCell(out int cell)
        {
            for (int count = 2; count < _waiting.Length; count++)
            {
                List<int> cells = _waiting[count];
                while (cells?.Count > 0)
                {
                    int pick = (int)(Roll() % (uint)cells.Count);
                    cell = cells[pick];
                    cells[pick] = cells[cells.Count - 1];
                    cells.RemoveAt(cells.Count - 1);
                    if (CountBits(_options[cell]) == count) return true; // ไม่ตรง = รายการเก่า ช่องนี้ย้ายไปกลุ่มที่น้อยกว่าแล้ว
                }
            }

            cell = -1;
            return false;
        }

        bool Write(ushort[] tiles)
        {
            for (int cell = 0; cell < tiles.Length; cell++)
                tiles[cell] = _palettes[cell].Tiles[CountBits(_options[cell] - 1)];
            return true;
        }

        void SetOptions(int cell, ulong options)
        {
            _options[cell] = options;
            _changed.Push(cell);
            int count = CountBits(options);
            if (count < 2) return;
            if (_waiting[count] == null) _waiting[count] = new List<int>();
            _waiting[count].Add(cell);
        }

        int ChooseTile(int cell)
        {
            ulong options = _options[cell];
            int[] weights = _palettes[cell].Weights;
            int total = 0;
            for (int i = 0; i < weights.Length; i++)
                if ((options >> i & 1) != 0) total += weights[i];

            int roll = (int)(Roll() % (uint)total);
            int choice = -1;
            while (roll >= 0)
            {
                choice++;
                if ((options >> choice & 1) != 0) roll -= weights[choice];
            }

            return choice;
        }

        bool Propagate()
        {
            while (_changed.Count > 0)
            {
                int cell = _changed.Pop();
                int x = cell % _side, y = cell / _side;
                if (y < _side - 1 && !Limit(cell, 0, cell + _side)) return false;
                if (x < _side - 1 && !Limit(cell, 1, cell + 1)) return false;
                if (y > 0 && !Limit(cell, 2, cell - _side)) return false;
                if (x > 0 && !Limit(cell, 3, cell - 1)) return false;
            }

            return true;
        }

        /// <summary>ตัดตัวเลือกของเพื่อนบ้านที่ต่อกับตัวเลือกที่เหลือของช่องนี้ไม่ได้</summary>
        bool Limit(int cell, int direction, int neighbour)
        {
            ulong options = _options[cell], allowed = 0;
            int palette = _palettes[neighbour].Index;
            foreach (TileSet.EdgeGroup group in _palettes[cell].Edges[direction])
                if ((options & group.Tiles) != 0) allowed |= group.Neighbours[palette];

            ulong left = _options[neighbour] & allowed;
            if (left == 0) return false;
            if (left != _options[neighbour]) SetOptions(neighbour, left);
            return true;
        }

        uint Roll()
        {
            return StableHash.At(_seed, _attempt, _rolls++);
        }

        static int CountBits(ulong bits)
        {
            bits -= (bits >> 1) & 0x5555555555555555UL;
            bits = (bits & 0x3333333333333333UL) + ((bits >> 2) & 0x3333333333333333UL);
            bits = (bits + (bits >> 4)) & 0x0F0F0F0F0F0F0F0FUL;
            return (int)unchecked(bits * 0x0101010101010101UL >> 56);
        }
    }
}
