using System;

namespace HollowChoir.World
{
    /// <summary>
    /// Perlin Noise 2 มิติ ซ้อนหลายชั้น (octave) ค่าที่ได้อยู่ในช่วง -1 ถึง 1
    /// ใช้เฉพาะ + - * และ Floor กับ double เพื่อให้ผลตรงกันทุกเครื่อง และเรียกจากหลาย thread ได้
    /// </summary>
    public sealed class PerlinNoise
    {
        const double Diagonal = 0.70710678118654757;
        const double ToUnitRange = 1.4142135623730951;
        const int ThresholdSamples = 16384;

        readonly uint[] _seeds;
        readonly double[] _offsetsX;
        readonly double[] _offsetsY;
        readonly double _frequency;
        readonly double _normalize;

        /// <param name="scale">ขนาดของลวดลายใหญ่สุด หน่วยเป็นช่อง</param>
        /// <param name="octaves">จำนวนชั้น แต่ละชั้นละเอียดขึ้นสองเท่าและมีผลลดลงครึ่งหนึ่ง</param>
        public PerlinNoise(uint seed, double scale, int octaves)
        {
            if (!(scale > 0)) throw new ArgumentOutOfRangeException(nameof(scale), scale, "Must be greater than 0");
            if (octaves < 1) throw new ArgumentOutOfRangeException(nameof(octaves), octaves, "Must be at least 1");

            _frequency = 1 / scale;
            _seeds = new uint[octaves];
            _offsetsX = new double[octaves];
            _offsetsY = new double[octaves];

            double total = 0, amplitude = 1;
            for (int i = 0; i < octaves; i++)
            {
                _seeds[i] = StableHash.At(seed, i, 0);
                // Perlin เป็น 0 ทุกจุดตัดของตาราง จึงเลื่อนแต่ละชั้นไม่ให้จุดเหล่านั้นซ้อนกันเป็นลายตาราง
                _offsetsX[i] = StableHash.At(seed, i, 1) / 4294967296.0 * 1024;
                _offsetsY[i] = StableHash.At(seed, i, 2) / 4294967296.0 * 1024;
                total += amplitude;
                amplitude *= 0.5;
            }

            _normalize = ToUnitRange / total;
        }

        public double Sample(double x, double y)
        {
            double sum = 0, amplitude = 1, frequency = _frequency;
            for (int i = 0; i < _seeds.Length; i++)
            {
                sum += amplitude * Single(_seeds[i], x * frequency + _offsetsX[i], y * frequency + _offsetsY[i]);
                amplitude *= 0.5;
                frequency *= 2;
            }

            return sum * _normalize;
        }

        /// <summary>
        /// หาค่าที่ทำให้พื้นที่ประมาณ share (0 ถึง 1) มี noise สูงกว่าค่านั้น
        /// ทำให้ไฟล์ข้อมูลเขียนว่า "หิน 0.6" แล้วได้หินราว 60% จริง โดยไม่ต้องเดาตัวเลข noise
        /// </summary>
        public double ThresholdFor(double share)
        {
            if (share <= 0) return double.PositiveInfinity;
            if (share >= 1) return double.NegativeInfinity;

            // สุ่มจากพื้นที่กว้างกว่าโลกมาก จึงได้ค่ากลางของ noise ไม่ใช่ค่าเฉพาะบริเวณ
            double spread = 4096 / _frequency / 4294967296.0;
            var samples = new double[ThresholdSamples];
            for (int i = 0; i < samples.Length; i++)
                samples[i] = Sample(StableHash.At(1, i, 0) * spread, StableHash.At(1, i, 1) * spread);

            Array.Sort(samples);
            return samples[(int)((1 - share) * samples.Length)];
        }

        static double Single(uint seed, double x, double y)
        {
            double floorX = Math.Floor(x), floorY = Math.Floor(y);
            int cellX = (int)floorX, cellY = (int)floorY;
            double dx = x - floorX, dy = y - floorY;
            double u = Fade(dx), v = Fade(dy);

            double bottom = Lerp(Corner(seed, cellX, cellY, dx, dy), Corner(seed, cellX + 1, cellY, dx - 1, dy), u);
            double top = Lerp(Corner(seed, cellX, cellY + 1, dx, dy - 1), Corner(seed, cellX + 1, cellY + 1, dx - 1, dy - 1), u);
            return Lerp(bottom, top, v);
        }

        /// <summary>ผลคูณจุดของระยะจากมุม กับทิศสุ่ม 1 ใน 8 ทิศของมุมนั้น</summary>
        static double Corner(uint seed, int cellX, int cellY, double dx, double dy)
        {
            switch (StableHash.At(seed, cellX, cellY) & 7u)
            {
                case 0: return dx;
                case 1: return -dx;
                case 2: return dy;
                case 3: return -dy;
                case 4: return (dx + dy) * Diagonal;
                case 5: return (dx - dy) * Diagonal;
                case 6: return (dy - dx) * Diagonal;
                default: return (-dx - dy) * Diagonal;
            }
        }

        static double Fade(double t)
        {
            return t * t * t * (t * (t * 6 - 15) + 10);
        }

        static double Lerp(double a, double b, double t)
        {
            return a + (b - a) * t;
        }
    }
}
