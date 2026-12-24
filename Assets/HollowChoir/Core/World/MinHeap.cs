using System.Collections.Generic;

namespace HollowChoir.World
{
    /// <summary>คิวตามลำดับความสำคัญ (.NET ที่ Unity ใช้ยังไม่มี PriorityQueue) ค่าเท่ากันเรียงตามหมายเลขจุด ผลจึงซ้ำได้</summary>
    sealed class MinHeap
    {
        readonly List<long> _items = new List<long>();

        public int Count => _items.Count;

        public void Push(int priority, int node)
        {
            long item = ((long)priority << 32) | (uint)node;
            int i = _items.Count;
            _items.Add(item);
            for (int parent = (i - 1) / 2; i > 0 && _items[parent] > item; parent = (i - 1) / 2)
            {
                _items[i] = _items[parent];
                i = parent;
            }

            _items[i] = item;
        }

        public int Pop(out int priority)
        {
            long top = _items[0], last = _items[_items.Count - 1];
            _items.RemoveAt(_items.Count - 1);
            if (_items.Count > 0)
            {
                int i = 0;
                while (true)
                {
                    int child = i * 2 + 1;
                    if (child >= _items.Count) break;
                    if (child + 1 < _items.Count && _items[child + 1] < _items[child]) child++;
                    if (_items[child] >= last) break;
                    _items[i] = _items[child];
                    i = child;
                }

                _items[i] = last;
            }

            priority = (int)(top >> 32);
            return (int)(top & 0xFFFFFFFF);
        }
    }
}
