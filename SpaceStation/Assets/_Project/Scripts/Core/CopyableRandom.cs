using System;

namespace SpaceStation.Core
{
    /// <summary>
    /// <see cref="System.Random"/>과 같은 수열 + 지금 상태를 복사할 수 있는 난수 (연구 화면 ⑩-2 다음 위험 예고, 2026-11-30).
    /// - 수열: .NET 참조 구현 (Mono · .NET Framework · 씨앗을 준 .NET Core가 모두 쓰는 Knuth 빼기 생성기)을 그대로 옮김 → 같은 씨앗이면
    ///   Next · Next(n) · Next(a, b) · NextDouble · NextBytes 값이 System.Random과 하나하나 같음. 씨앗 없는 생성자도 System.Random()처럼 Environment.TickCount.
    /// - 복사 (<see cref="Copy"/> · <see cref="CopyFrom"/>): 내부 사고가 다음에 뽑을 수를 복사본으로 미리 굴려 봄 — 원래 수열은 한 번도 건드리지 않아
    ///   예고를 켜든 끄든 사고 시각 · 종류 · 난수 순서가 같음 (예고는 보이기만).
    /// 시험: IncidentForecastTests.CopyableRandom_SameAsSystemRandom_CopyDoesNotDisturb.
    /// </summary>
    public sealed class CopyableRandom : Random
    {
        private const int MBig = int.MaxValue;
        private const int MSeed = 161803398;

        private readonly int[] _seeds = new int[56];
        private int _next, _nextP;

        public CopyableRandom() : this(Environment.TickCount)
        {
        }

        public CopyableRandom(int seed) : base(0) // 바탕 클래스 상태는 쓰지 않음 (모든 뽑기를 아래에서 덮어씀)
        {
            int subtraction = seed == int.MinValue ? int.MaxValue : Math.Abs(seed);
            int mj = MSeed - subtraction;
            _seeds[55] = mj;
            int mk = 1;
            for (int i = 1; i < 55; i++)
            {
                int ii = 21 * i % 55;
                _seeds[ii] = mk;
                mk = mj - mk;
                if (mk < 0)
                    mk += MBig;
                mj = _seeds[ii];
            }
            for (int k = 1; k < 5; k++)
            {
                for (int i = 1; i < 56; i++)
                {
                    _seeds[i] -= _seeds[1 + (i + 30) % 55];
                    if (_seeds[i] < 0)
                        _seeds[i] += MBig;
                }
            }
            _next = 0;
            _nextP = 21;
        }

        /// <summary>지금 상태 그대로의 복사본 (이 난수는 그대로).</summary>
        public CopyableRandom Copy()
        {
            var copy = new CopyableRandom(0);
            copy.CopyFrom(this);
            return copy;
        }

        /// <summary>other의 지금 상태로 덮어씀 (복사본을 다시 쓸 때 — 새로 만들지 않게).</summary>
        public void CopyFrom(CopyableRandom other)
        {
            if (other == null)
                throw new ArgumentNullException(nameof(other));
            Array.Copy(other._seeds, _seeds, _seeds.Length);
            _next = other._next;
            _nextP = other._nextP;
        }

        private int InternalSample()
        {
            int next = _next;
            int nextP = _nextP;
            if (++next >= 56)
                next = 1;
            if (++nextP >= 56)
                nextP = 1;
            int value = _seeds[next] - _seeds[nextP];
            if (value == MBig)
                value--;
            if (value < 0)
                value += MBig;
            _seeds[next] = value;
            _next = next;
            _nextP = nextP;
            return value;
        }

        protected override double Sample() => InternalSample() * (1.0 / MBig);

        private double LargeRangeSample()
        {
            int result = InternalSample();
            bool negative = InternalSample() % 2 == 0;
            if (negative)
                result = -result;
            double d = result;
            d += int.MaxValue - 1;
            d /= 2 * (uint)int.MaxValue - 1;
            return d;
        }

        public override int Next() => InternalSample();

        public override int Next(int maxValue)
        {
            if (maxValue < 0)
                throw new ArgumentOutOfRangeException(nameof(maxValue));
            return (int)(Sample() * maxValue);
        }

        public override int Next(int minValue, int maxValue)
        {
            if (minValue > maxValue)
                throw new ArgumentOutOfRangeException(nameof(minValue));
            long range = (long)maxValue - minValue;
            if (range <= int.MaxValue)
                return (int)(Sample() * range) + minValue;
            return (int)((long)(LargeRangeSample() * range) + minValue);
        }

        public override double NextDouble() => Sample();

        public override void NextBytes(byte[] buffer)
        {
            if (buffer == null)
                throw new ArgumentNullException(nameof(buffer));
            for (int i = 0; i < buffer.Length; i++)
                buffer[i] = (byte)(InternalSample() % (byte.MaxValue + 1));
        }
    }
}
