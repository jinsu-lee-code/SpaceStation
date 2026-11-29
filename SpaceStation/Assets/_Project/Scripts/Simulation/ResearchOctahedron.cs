using System;
using System.Collections.Generic;
using SpaceStation.Data;
using UnityEngine;

namespace SpaceStation.Simulation
{
    /// <summary>연구 화면에서 가운데 분야 둘레의 네 자리.</summary>
    public enum ResearchScreenSide
    {
        Up,
        Down,
        Left,
        Right,
    }

    /// <summary>
    /// 연구 화면 한 장의 배치 = 가운데 분야 + 상하좌우에 오는 이웃 네 분야.
    /// <see cref="Via"/> = 극 (건설 · 유지보수)을 어느 가운데 분야에서 들어왔는지 (가운데 넷이면 자기 자신).
    /// </summary>
    public readonly struct ResearchScreenLayout : IEquatable<ResearchScreenLayout>
    {
        public ResearchCategory Center { get; }
        public ResearchCategory Up { get; }
        public ResearchCategory Down { get; }
        public ResearchCategory Left { get; }
        public ResearchCategory Right { get; }
        public ResearchCategory Via { get; }

        public ResearchScreenLayout(ResearchCategory center, ResearchCategory up, ResearchCategory down, ResearchCategory left, ResearchCategory right, ResearchCategory via)
        {
            Center = center;
            Up = up;
            Down = down;
            Left = left;
            Right = right;
            Via = via;
        }

        public ResearchCategory At(ResearchScreenSide side)
        {
            switch (side)
            {
                case ResearchScreenSide.Up: return Up;
                case ResearchScreenSide.Down: return Down;
                case ResearchScreenSide.Left: return Left;
                default: return Right;
            }
        }

        /// <summary>그 분야가 상하좌우 어디에 있는지 (가운데 · 정반대면 false).</summary>
        public bool TryFind(ResearchCategory category, out ResearchScreenSide side)
        {
            foreach (ResearchScreenSide s in Sides)
            {
                if (At(s) == category)
                {
                    side = s;
                    return true;
                }
            }
            side = ResearchScreenSide.Up;
            return false;
        }

        /// <summary>상 · 하 · 좌 · 우 순서.</summary>
        public static readonly ResearchScreenSide[] Sides = { ResearchScreenSide.Up, ResearchScreenSide.Down, ResearchScreenSide.Left, ResearchScreenSide.Right };

        public bool Equals(ResearchScreenLayout other) => Center == other.Center && Up == other.Up && Down == other.Down && Left == other.Left && Right == other.Right;
        public override bool Equals(object obj) => obj is ResearchScreenLayout other && Equals(other);
        public override int GetHashCode() => ((((int)Center * 7 + (int)Up) * 7 + (int)Down) * 7 + (int)Left) * 7 + (int)Right;
        public override string ToString() => $"{Center} (위 {Up} · 아래 {Down} · 왼 {Left} · 오른 {Right})";
    }

    /// <summary>
    /// 연구 분야 정팔면체 (연구 화면 ①, docs/DESIGN_research_screen.md 2-1, 사용자 결정 2026-11-29). 순수 C#.
    /// - 꼭짓점 6 = 분야 6. 축 셋 = 마주 보는 쌍: 위 극 ↔ 아래 극 (건설 ↔ 유지보수) · 가운데 넷의 맞은편 (생산 ↔ 방어 · 에너지 ↔ 거주환경).
    /// - 이웃 = 정반대가 아닌 네 분야, 다리 자리 12 = 이웃 쌍 12.
    /// - 지구본 배치 (Q1): 위 극은 늘 위, 아래 극은 늘 아래, 가운데 넷은 좌우로 한 바퀴 (<see cref="Ring"/> = 오른쪽으로 갈 때 순서).
    ///   극을 볼 때는 들어온 분야(<see cref="ResearchScreenLayout.Via"/>)가 가까운 쪽 (위 극 = 아래, 아래 극 = 위), 좌우는 들어온 분야의 좌우 그대로.
    /// 값은 위 극 · 아래 극 · 가운데 넷 순서에서만 계산한다 (표로 박지 않음).
    /// </summary>
    public sealed class ResearchOctahedron
    {
        /// <summary>결정된 배치: 건설 위 · 유지보수 아래 · 생산 → 거주환경 → 방어 → 에너지 (오른쪽으로).</summary>
        public static ResearchOctahedron Default { get; } = new ResearchOctahedron(ResearchCategory.Construction, ResearchCategory.Maintenance,
            new[] { ResearchCategory.Production, ResearchCategory.Habitation, ResearchCategory.Defense, ResearchCategory.Energy });

        // 가운데 넷의 모형 방향 (링 순서대로 = 세로축 둘레 90°씩): +Z · -X · -Z · +X
        private static readonly Vector3Int[] RingDirections = { new Vector3Int(0, 0, 1), new Vector3Int(-1, 0, 0), new Vector3Int(0, 0, -1), new Vector3Int(1, 0, 0) };

        private readonly ResearchCategory[] _ring;
        private readonly ResearchCategory[] _fields;
        private readonly List<(ResearchCategory A, ResearchCategory B)> _neighborPairs = new List<(ResearchCategory A, ResearchCategory B)>();

        /// <summary>위 극 (화면에서 늘 위).</summary>
        public ResearchCategory Top { get; }
        /// <summary>아래 극 (화면에서 늘 아래).</summary>
        public ResearchCategory Bottom { get; }
        /// <summary>가운데 넷 (오른쪽으로 갈 때 순서). 맞은편 = 두 칸 건너.</summary>
        public IReadOnlyList<ResearchCategory> Ring => _ring;
        /// <summary>분야 6 (위 극 · 아래 극 · 가운데 넷).</summary>
        public IReadOnlyList<ResearchCategory> Fields => _fields;
        /// <summary>이웃 쌍 12 = 다리 자리 (분야 순서대로, 한 쌍에 한 번).</summary>
        public IReadOnlyList<(ResearchCategory A, ResearchCategory B)> NeighborPairs => _neighborPairs;

        public ResearchOctahedron(ResearchCategory top, ResearchCategory bottom, IReadOnlyList<ResearchCategory> ring)
        {
            if (ring == null || ring.Count != 4)
                throw new ArgumentException("가운데 분야는 넷", nameof(ring));
            Top = top;
            Bottom = bottom;
            _ring = new ResearchCategory[4];
            for (int i = 0; i < 4; i++)
                _ring[i] = ring[i];
            _fields = new[] { top, bottom, _ring[0], _ring[1], _ring[2], _ring[3] };
            for (int i = 0; i < _fields.Length; i++)
                for (int j = i + 1; j < _fields.Length; j++)
                    if (_fields[i] == _fields[j])
                        throw new ArgumentException($"분야가 겹침: {_fields[i]}");
            for (int i = 0; i < _fields.Length; i++)
                for (int j = i + 1; j < _fields.Length; j++)
                    if (Opposite(_fields[i]) != _fields[j])
                        _neighborPairs.Add((_fields[i], _fields[j]));
        }

        public bool Contains(ResearchCategory category) => Array.IndexOf(_fields, category) >= 0;

        /// <summary>극 (위 · 아래)인지.</summary>
        public bool IsPole(ResearchCategory category) => category == Top || category == Bottom;

        /// <summary>정반대 분야 (모형에서 마주 보는 꼭짓점).</summary>
        public ResearchCategory Opposite(ResearchCategory category)
        {
            if (category == Top)
                return Bottom;
            if (category == Bottom)
                return Top;
            return _ring[(RingIndex(category) + 2) % 4];
        }

        public bool AreOpposite(ResearchCategory a, ResearchCategory b) => Contains(a) && Contains(b) && Opposite(a) == b;

        /// <summary>이웃 (같은 분야 · 정반대가 아닌 두 분야) = 다리를 놓을 수 있는 쌍.</summary>
        public bool AreNeighbors(ResearchCategory a, ResearchCategory b) => a != b && Contains(a) && Contains(b) && Opposite(a) != b;

        /// <summary>이웃 넷. 극 = 가운데 넷 순서, 가운데 = 위 · 아래 · 왼 · 오른.</summary>
        public ResearchCategory[] Neighbors(ResearchCategory category)
        {
            if (IsPole(category))
                return new[] { _ring[0], _ring[1], _ring[2], _ring[3] };
            int i = RingIndex(category);
            return new[] { Top, Bottom, LeftOf(i), RightOf(i) };
        }

        /// <summary>모형에서의 방향 (위 극 +Y · 아래 극 -Y · 가운데 넷 +Z → -X → -Z → +X). 정반대 = 반대 방향.</summary>
        public Vector3Int Direction(ResearchCategory category)
        {
            if (category == Top)
                return Vector3Int.up;
            if (category == Bottom)
                return Vector3Int.down;
            return RingDirections[RingIndex(category)];
        }

        /// <summary>가운데 분야의 화면 배치 (극은 가운데 넷의 첫 분야에서 들어온 것으로 = 화면을 처음 열 때).</summary>
        public ResearchScreenLayout Layout(ResearchCategory center) => Layout(center, _ring[0]);

        /// <summary>
        /// 가운데 분야의 화면 배치. via = 극을 어느 가운데 분야에서 들어왔는지 (가운데 넷이면 무시, 가운데 넷이 아니면 첫 분야로).
        /// </summary>
        public ResearchScreenLayout Layout(ResearchCategory center, ResearchCategory via)
        {
            if (!Contains(center))
                throw new ArgumentException($"정팔면체에 없는 분야: {center}", nameof(center));
            if (!IsPole(center))
            {
                int i = RingIndex(center);
                return new ResearchScreenLayout(center, Top, Bottom, LeftOf(i), RightOf(i), center);
            }
            int v = Array.IndexOf(_ring, via);
            if (v < 0)
                v = 0;
            var from = _ring[v];
            var across = _ring[(v + 2) % 4];
            return center == Top
                ? new ResearchScreenLayout(center, across, from, LeftOf(v), RightOf(v), from)  // 위 극: 들어온 분야가 아래
                : new ResearchScreenLayout(center, from, across, LeftOf(v), RightOf(v), from); // 아래 극: 들어온 분야가 위
        }

        /// <summary>그 쪽 이웃으로 옮긴 다음 배치 (극으로 가면 지금 가운데 분야가 들어온 분야가 됨).</summary>
        public ResearchScreenLayout Step(ResearchScreenLayout from, ResearchScreenSide side)
        {
            var next = from.At(side);
            var via = IsPole(next) ? (IsPole(from.Center) ? from.Via : from.Center) : next;
            return Layout(next, via);
        }

        private int RingIndex(ResearchCategory category)
        {
            int i = Array.IndexOf(_ring, category);
            if (i < 0)
                throw new ArgumentException($"정팔면체에 없는 분야: {category}", nameof(category));
            return i;
        }

        private ResearchCategory LeftOf(int ringIndex) => _ring[(ringIndex + 3) % 4];
        private ResearchCategory RightOf(int ringIndex) => _ring[(ringIndex + 1) % 4];
    }
}
