using System;

namespace SpaceStation.Interior
{
    /// <summary>
    /// 항성 프리즘 미니게임 "연꽃 배 경주" 판 (사용자 결정 2026-12-05 — 은하수 연못 한 바퀴 기록, 떠오는 연잎 피하기). Unity 없이 시험하는 순수 규칙.
    /// 배 길 = 한 바퀴 <c>loop</c> m (s = 선착장에서 잰 거리), 옆 자리 x (+ = 바깥) — 한계는 자리마다 다름 (<c>limits</c>: 선착장 끝 · 백조 쪽은 바깥이 좁음).
    /// 3 · 2 · 1 → 배가 저절로 나아감 (<see cref="Cruise"/>), 방향 (−1 ~ +1)으로 옆으로 비킴. 떠다니는 연잎 (<see cref="PadCount"/>장, 옆으로 천천히 흐름)에 부딪히면
    /// 연잎은 가라앉고 배는 <see cref="BumpSpeed"/>로 느려졌다가 다시 빨라짐. 비켜 선 배 (<see cref="SetAside"/>) 옆은 안쪽이 막힘.
    /// 결승선 (<see cref="FinishS"/>)을 지나면 기록 (초)이 정해지고, 배는 천천히 선착장 (s = loop)까지 와서 섬 (<see cref="Phase.Done"/>).
    /// </summary>
    public sealed class LotusRaceGame
    {
        public enum Phase { Idle, Countdown, Race, Coast, Done }

        public const float CountdownTime = 3f;
        public const float Cruise = 3.4f, BumpSpeed = 1.1f, Accel = 1.3f, SteerSpeed = 1.9f;
        /// <summary>부딪힘 판정 반지름 (배 테 1.12보다 조금 작게 — 스치기는 봐줌) · 연잎 반지름.</summary>
        public const float BoatRadius = 0.85f, PadRadius = 0.45f;
        public const int PadCount = 16;
        /// <summary>연잎이 놓이는 곳 (출발 뒤 · 결승선 앞) · 결승선 = 선착장 6 m 앞 (거기서 천천히 섬).</summary>
        public const float PadStart = 9f, FinishGap = 6f;
        /// <summary>연잎이 옆으로 흐르는 범위 (배가 갈 수 있는 곳보다 조금 넓게).</summary>
        public const float PadInner = -1.6f, PadOuter = 1.5f;
        /// <summary>비켜 선 배의 반지름 (배 테).</summary>
        public const float AsideRadius = 1.12f;

        public struct Pad
        {
            public float S, X, Drift, Bob;
            public bool Hit;
            /// <summary>부딪힌 뒤 지난 초 (가라앉는 연출).</summary>
            public float Sink;
        }

        private readonly float _loop;
        private readonly Func<float, (float Inner, float Outer)> _limits;
        private readonly Pad[] _pads = new Pad[PadCount];
        private Random _random = new Random(1);
        private float _asideS = -1f, _asideX;
        private float _coastFrom;

        public Phase Current { get; private set; }
        /// <summary>배 자리 (배 길 거리 · 옆) · 빠르기 (m/초).</summary>
        public float S { get; private set; }
        public float X { get; private set; }
        public float Speed { get; private set; }
        /// <summary>남은 세기 (초) · 달린 시간 (결승선에서 멈춤).</summary>
        public float CountdownLeft { get; private set; }
        public float Time { get; private set; }
        public int Bumps { get; private set; }
        public float Loop => _loop;
        public float FinishS => _loop - FinishGap;
        public Pad[] Pads => _pads;

        /// <param name="loop">배 길 한 바퀴 (m).</param>
        /// <param name="limits">배 길 s에서 배가 갈 수 있는 옆 자리 (안 · 바깥).</param>
        public LotusRaceGame(float loop, Func<float, (float Inner, float Outer)> limits)
        {
            _loop = loop;
            _limits = limits ?? (_ => (-1.4f, 1.3f));
        }

        /// <summary>시작: 선착장에서 3 · 2 · 1, 연잎을 새로 놓음.</summary>
        public void Begin(int seed)
        {
            _random = new Random(seed);
            Current = Phase.Countdown;
            CountdownLeft = CountdownTime;
            S = 0f;
            X = 0f;
            Speed = 0f;
            Time = 0f;
            Bumps = 0;
            float span = FinishS - 2f - PadStart;
            for (int i = 0; i < PadCount; i++)
            {
                float s = PadStart + span * (i + 0.5f) / PadCount + Range(-0.9f, 0.9f);
                float drift = Range(0.15f, 0.5f) * (_random.Next(2) == 0 ? -1f : 1f);
                _pads[i] = new Pad { S = s, X = Range(-1.3f, 1.2f), Drift = drift, Bob = Range(0f, 6.28f) };
            }
        }

        /// <summary>그만둠 (판 밖으로).</summary>
        public void Stop()
        {
            Current = Phase.Idle;
            Speed = 0f;
        }

        /// <summary>비켜 선 배 (배 길 s · 옆 x) — 그 옆은 안쪽이 막힘. s &lt; 0이면 없음.</summary>
        public void SetAside(float s, float x)
        {
            _asideS = s;
            _asideX = x;
        }

        /// <summary>배 길 s에서 지금 배가 갈 수 있는 옆 자리 (비켜 선 배 옆이면 안쪽을 그 배 밖으로).</summary>
        public (float Inner, float Outer) Limits(float s)
        {
            var (inner, outer) = _limits(s);
            if (_asideS >= 0f)
            {
                float ds = Math.Abs(s - _asideS);
                ds = Math.Min(ds, _loop - ds);
                float reach = AsideRadius + BoatRadius;
                if (ds < reach)   // 두 배 테가 닿지 않는 가장 안쪽 (옆으로 살짝 밀림)
                    inner = Math.Max(inner, Math.Min(_asideX + (float)Math.Sqrt(reach * reach - ds * ds), outer));
            }
            return (inner, outer);
        }

        /// <summary>한 걸음: steer = −1 (안쪽 · 왼쪽) ~ +1 (바깥 · 오른쪽). 이번 걸음에 부딪힌 연잎 번호 (없으면 −1).</summary>
        public int Step(float dt, float steer)
        {
            for (int i = 0; i < PadCount; i++)
            {
                ref var p = ref _pads[i];
                if (p.Hit)
                {
                    p.Sink += dt;
                    continue;
                }
                p.Bob += dt;
                if (Current == Phase.Race || Current == Phase.Countdown)
                {
                    p.X += p.Drift * dt;
                    if (p.X < PadInner || p.X > PadOuter)
                    {
                        p.X = Math.Max(PadInner, Math.Min(PadOuter, p.X));
                        p.Drift = -p.Drift;
                    }
                }
            }
            switch (Current)
            {
                case Phase.Countdown:
                    CountdownLeft -= dt;
                    if (CountdownLeft <= 0f)
                    {
                        CountdownLeft = 0f;
                        Current = Phase.Race;
                        Speed = Cruise * 0.5f;
                    }
                    return -1;
                case Phase.Race:
                {
                    Time += dt;
                    Speed = Math.Min(Cruise, Speed + Accel * dt);
                    S += Speed * dt;
                    var (inner, outer) = Limits(S);
                    X = Math.Max(inner, Math.Min(outer, X + Math.Max(-1f, Math.Min(1f, steer)) * SteerSpeed * dt));
                    int hit = -1;
                    float reach = BoatRadius + PadRadius;
                    for (int i = 0; i < PadCount; i++)
                    {
                        ref var p = ref _pads[i];
                        if (p.Hit)
                            continue;
                        float ds = S - p.S, dx = X - p.X;
                        if (ds * ds + dx * dx < reach * reach)
                        {
                            p.Hit = true;
                            p.Sink = 0f;
                            Bumps++;
                            Speed = BumpSpeed;
                            hit = i;
                        }
                    }
                    if (S >= FinishS)
                    {
                        Time -= (S - FinishS) / Math.Max(0.1f, Speed);   // 결승선을 넘은 만큼 빼서 고르게
                        Current = Phase.Coast;
                        _coastFrom = X;
                    }
                    return hit;
                }
                case Phase.Coast:
                {
                    // 선착장까지 고르게 서서히 (남은 거리에 맞춘 감속) · 옆 자리는 배 길 가운데로
                    float left = Math.Max(0f, _loop - S);
                    float brake = Math.Max(0.35f, Speed * Speed / Math.Max(0.05f, 2f * left));
                    Speed = Math.Max(0.25f, Speed - brake * dt);
                    S = Math.Min(_loop, S + Speed * dt);
                    X = _coastFrom * Math.Max(0f, (_loop - S) / FinishGap);
                    if (S >= _loop - 0.002f)
                    {
                        S = _loop;
                        X = 0f;
                        Speed = 0f;
                        Current = Phase.Done;
                    }
                    return -1;
                }
                default:
                    return -1;
            }
        }

        private float Range(float a, float b) => a + (float)_random.NextDouble() * (b - a);
    }
}
