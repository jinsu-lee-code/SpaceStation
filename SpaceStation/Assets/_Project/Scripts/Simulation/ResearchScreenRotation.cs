using System;
using SpaceStation.Data;
using UnityEngine;

namespace SpaceStation.Simulation
{
    /// <summary>
    /// 연구 화면 ② 회전 (docs/DESIGN_research_screen.md 1-3): 배치 하나 = 회전값 하나 (Q). 순수 함수.
    /// - Q의 앞 = 가운데 분야 방향의 <b>반대</b>, 위 = 위 이웃 방향의 반대 → 이웃으로 옮기면 Q의 앞이 "누른 쪽" 벡터로 90° 돎
    ///   (오른쪽 이웃 = 카메라가 오른쪽으로 돎 → 우주 배경의 별은 누른 쪽 반대로 흘러감 = 2D 층 미끄러짐과 같은 쪽).
    /// - 배경 카메라 = Q 그대로. 정팔면체 모형 카메라 (③) = <see cref="ModelView"/> (Q를 앞축으로 180° 굴림 = 모형을 바깥에서 바로 선 채 봄,
    ///   위치 = 모형 중심에서 (모형 Q의 앞) 반대로 물러난 자리 → 가운데 분야 꼭짓점이 카메라 쪽, 위 이웃이 화면 위, 오른쪽 이웃이 화면 오른쪽).
    /// - 극 (건설 · 유지보수)에서 들어온 쪽이 아닌 이웃으로 갈 때는 앞이 90° 도는 데 더해 화면이 굴러감 (옆 = 90°, 넘어가기 = 180°, 설계 2-1).
    /// </summary>
    public static class ResearchScreenRotation
    {
        /// <summary>그 배치의 목표 회전 (결정된 정팔면체).</summary>
        public static Quaternion For(ResearchScreenLayout layout) => For(ResearchOctahedron.Default, layout);

        public static Quaternion For(ResearchOctahedron octahedron, ResearchScreenLayout layout)
        {
            Vector3 forward = -(Vector3)octahedron.Direction(layout.Center);
            Vector3 up = -(Vector3)octahedron.Direction(layout.Up);
            return Quaternion.LookRotation(forward, up);
        }

        /// <summary>정팔면체 모형 카메라 회전 (③): Q를 앞축으로 180° 굴림 — 위 이웃 꼭짓점이 화면 위, 오른쪽 이웃이 화면 오른쪽.</summary>
        public static Quaternion ModelView(Quaternion q) => q * Quaternion.Euler(0f, 0f, 180f);

        /// <summary>카메라 기준 그 쪽 방향 (Q 안의 단위 벡터).</summary>
        public static Vector3 SideVector(ResearchScreenSide side)
        {
            switch (side)
            {
                case ResearchScreenSide.Up: return Vector3.up;
                case ResearchScreenSide.Down: return Vector3.down;
                case ResearchScreenSide.Left: return Vector3.left;
                default: return Vector3.right;
            }
        }

        public static ResearchScreenSide Reverse(ResearchScreenSide side)
        {
            switch (side)
            {
                case ResearchScreenSide.Up: return ResearchScreenSide.Down;
                case ResearchScreenSide.Down: return ResearchScreenSide.Up;
                case ResearchScreenSide.Left: return ResearchScreenSide.Right;
                default: return ResearchScreenSide.Left;
            }
        }

        // ---------------- ③-나 정반대 분야로 (설계 1-3: 90° 두 번) ----------------

        /// <summary>
        /// 정반대 분야로 가는 두 칸 (첫 칸 · 둘째 칸 = 누를 쪽). 끝 배치 = Step(Step(from, 첫 칸), 둘째 칸), 가운데 분야 = from의 정반대.
        /// - <see cref="ResearchOppositeRoute.ViaUp"/> (설계 1-3 "위 이웃을 거쳐"): 첫 칸 = 위. 가운데 넷 = 위 · 위 (끝 = Layout(정반대) 그대로),
        ///   극 = 위 · 아래 (끝 = 정반대 극, 들어온 분야 = 거쳐 간 분야). 두 칸 가운데 한 칸이 극 → 넘어가기라 180° 굴림이 섞임 (가운데 넷 = 둘째 칸, 극 = 첫 칸).
        /// - <see cref="ResearchOppositeRoute.NoRoll"/> (굴림 없는 길): 가운데 넷 = 왼 · 왼, 위 극 = 아래 · 아래, 아래 극 = 위 · 위 (극은 들어온 분야를 거쳐).
        /// </summary>
        public static void OppositeRoute(ResearchOctahedron octahedron, ResearchScreenLayout from, ResearchOppositeRoute route,
            out ResearchScreenSide first, out ResearchScreenSide second)
        {
            octahedron ??= ResearchOctahedron.Default;
            if (route == ResearchOppositeRoute.NoRoll)
                first = !octahedron.IsPole(from.Center) ? ResearchScreenSide.Left
                    : from.Center == octahedron.Top ? ResearchScreenSide.Down : ResearchScreenSide.Up;
            else
                first = ResearchScreenSide.Up;
            var mid = octahedron.Step(from, first);
            if (!mid.TryFind(octahedron.Opposite(from.Center), out second)) // 이웃의 이웃 = 정반대가 늘 있음 (정팔면체)
                throw new InvalidOperationException($"{from} → {first}: 정반대가 이웃에 없음");
        }

        // ---------------- 마지막 본 분야 (PlayerPrefs research.view, 설계 2-8 — 세이브 아님) ----------------

        public const string ViewKey = "research.view";

        /// <summary>저장 글 = "가운데" 또는 극이면 "가운데:들어온 분야" (열거형 이름).</summary>
        public static string ViewText(ResearchScreenLayout layout)
            => layout.Center == layout.Via ? layout.Center.ToString() : $"{layout.Center}:{layout.Via}";

        /// <summary>저장 글 → 배치 (비었거나 정팔면체에 없는 분야면 가운데 넷의 첫 분야 = 생산).</summary>
        public static ResearchScreenLayout ParseView(string text, ResearchOctahedron octahedron)
        {
            octahedron ??= ResearchOctahedron.Default;
            var first = octahedron.Ring[0];
            if (string.IsNullOrEmpty(text))
                return octahedron.Layout(first);
            var parts = text.Split(':');
            if (!Enum.TryParse(parts[0], out ResearchCategory center) || !Enum.IsDefined(typeof(ResearchCategory), center) || !octahedron.Contains(center))
                return octahedron.Layout(first);
            var via = first;
            if (parts.Length > 1 && Enum.TryParse(parts[1], out ResearchCategory v) && octahedron.Contains(v) && !octahedron.IsPole(v))
                via = v;
            return octahedron.Layout(center, via);
        }
    }

    /// <summary>정반대 분야로 가는 길 (<see cref="ResearchScreenRotation.OppositeRoute"/>).</summary>
    public enum ResearchOppositeRoute
    {
        /// <summary>위 이웃을 거쳐 (설계 1-3) — 두 칸 가운데 한 칸에 180° 굴림이 섞임.</summary>
        ViaUp,
        /// <summary>굴림 없는 길 (가운데 넷 = 왼쪽 두 번, 극 = 들어온 분야를 거쳐).</summary>
        NoRoll,
    }

    /// <summary>
    /// 연구 화면 ② 이웃 옮기기 (설계 1-3): 0.55초 · smoothstep · unscaled 시간 (일시정지 중에도 — 부르는 쪽이 넘김).
    /// 앞은 대원을 따라 90° (Slerp), 극에서 옆 · 넘어가기로 갈 때의 굴림은 같은 시간에 앞축으로 함께 → 앞이 휘어 돌지 않음.
    /// 돌고 있는 동안 누른 쪽은 하나만 쌓아 두고 (더 누르면 버림) 지금 회전이 끝나면 이어서.
    /// ③-나: 정반대 분야 (<see cref="PressOpposite"/> · <see cref="PressToward"/>) = 90° 두 번 (한 칸 <see cref="OppositeStepSeconds"/>초, 둘째 칸은 쌓아 둔 자리에).
    /// 순수 C# (시험: ResearchScreenTests · ResearchOctaTests). <see cref="Rotation"/>을 배경 카메라 · 정팔면체 (③) · 2D 층 (③)이 같이 씀.
    /// </summary>
    public sealed class ResearchScreenTurn
    {
        public const float Seconds = 0.55f;
        /// <summary>정반대 분야로 갈 때 한 칸 시간 (90° 두 번 = 0.45초 × 2, 설계 1-3).</summary>
        public const float OppositeStepSeconds = 0.45f;
        /// <summary>
        /// 정반대 분야로 가는 길 = <see cref="ResearchOppositeRoute.NoRoll"/> (2026-11-30 결정: 설계 1-3의 "위 이웃을 거쳐"는 두 칸 중 한 칸에 화면이 180° 뒤집히며 굴러
        /// 방향을 잃기 쉬움 → 옆으로 90° 두 번, 굴림 없이). 설계안으로 돌리려면 <see cref="ResearchOppositeRoute.ViaUp"/>.
        /// </summary>
        public const ResearchOppositeRoute OppositeRoute = ResearchOppositeRoute.NoRoll;

        private readonly ResearchOctahedron _octahedron;
        private Quaternion _from, _mid, _to;
        private float _roll;
        private float _t = 1f;
        private float _seconds = Seconds;
        private ResearchScreenSide? _queued;
        private float _queuedSeconds = Seconds;

        /// <summary>도착할 배치 (돌고 있지 않으면 지금 배치).</summary>
        public ResearchScreenLayout Layout { get; private set; }

        /// <summary>돌기 전 배치 (돌고 있지 않으면 <see cref="Layout"/>과 같음).</summary>
        public ResearchScreenLayout Previous { get; private set; }

        /// <summary>마지막으로 옮긴 쪽 (③ 층 미끄러짐 방향).</summary>
        public ResearchScreenSide LastSide { get; private set; }

        /// <summary>지금 회전 Q.</summary>
        public Quaternion Rotation { get; private set; }

        public bool Turning => _t < 1f;

        /// <summary>이번 회전의 진행 (0 ~ 1, smoothstep 전), 돌고 있지 않으면 1.</summary>
        public float Progress => _t;

        /// <summary>smoothstep을 지난 진행 (0 ~ 1).</summary>
        public float Eased => Smooth(_t);

        public ResearchScreenSide? Queued => _queued;

        /// <summary>이번 칸 시간 (초): 이웃 = <see cref="Seconds"/>, 정반대로 가는 두 칸 = <see cref="OppositeStepSeconds"/>.</summary>
        public float StepSeconds => _seconds;

        public ResearchOctahedron Octahedron => _octahedron;

        /// <summary>한 칸 돌기 시작 (전 배치 · 새 배치 · 누른 쪽).</summary>
        public event Action<ResearchScreenLayout, ResearchScreenLayout, ResearchScreenSide> Started;

        public ResearchScreenTurn(ResearchOctahedron octahedron, ResearchScreenLayout start)
        {
            _octahedron = octahedron ?? ResearchOctahedron.Default;
            Reset(start);
        }

        /// <summary>바로 그 배치로 (움직임 없음, 쌓인 입력 버림).</summary>
        public void Reset(ResearchScreenLayout layout)
        {
            Layout = layout;
            Previous = layout;
            _to = _from = _mid = ResearchScreenRotation.For(_octahedron, layout);
            _roll = 0f;
            _t = 1f;
            _seconds = Seconds;
            _queued = null;
            Rotation = _to;
        }

        /// <summary>그 쪽 이웃으로. 반환 = 받았는지 (바로 시작 또는 하나 쌓음, 이미 쌓여 있으면 false).</summary>
        public bool Press(ResearchScreenSide side)
        {
            if (Turning)
            {
                if (_queued.HasValue)
                    return false;
                _queued = side;
                _queuedSeconds = Seconds;
                return true;
            }
            Begin(side, Seconds);
            return true;
        }

        /// <summary>
        /// 정반대 분야로 (모형 뒤 꼭짓점): 90° 두 번 (<see cref="OppositeStepSeconds"/>초씩, 길 = <see cref="OppositeRoute"/>) — 첫 칸은 바로, 둘째 칸은 쌓아 둔 자리에.
        /// 돌고 있으면 받지 않음 (쌓을 자리가 하나뿐 = 두 칸이 들어가지 않음). 반환 = 받았는지.
        /// </summary>
        public bool PressOpposite() => PressOpposite(OppositeRoute);

        public bool PressOpposite(ResearchOppositeRoute route)
        {
            if (Turning)
                return false;
            ResearchScreenRotation.OppositeRoute(_octahedron, Layout, route, out var first, out var second);
            Begin(first, OppositeStepSeconds);
            _queued = second;
            _queuedSeconds = OppositeStepSeconds;
            return true;
        }

        /// <summary>
        /// 그 분야 쪽으로 (모형 꼭짓점 누름): 도착할 배치 기준 이웃 = 한 칸 (<see cref="Press"/>), 정반대 = 두 칸 (<see cref="PressOpposite()"/>),
        /// 지금 분야 · 정팔면체에 없는 분야 = 아무것도 안 함. 반환 = 받았는지.
        /// </summary>
        public bool PressToward(ResearchCategory target)
        {
            if (!_octahedron.Contains(target) || target == Layout.Center)
                return false;
            if (Layout.TryFind(target, out var side))
                return Press(side);
            return PressOpposite();
        }

        /// <summary>시간을 넘김 (초, unscaled).</summary>
        public void Tick(float seconds)
        {
            if (!Turning)
                return;
            _t = Mathf.Clamp01(_t + Mathf.Max(0f, seconds) / _seconds);
            Apply();
            if (_t >= 1f && _queued.HasValue)
            {
                var next = _queued.Value;
                _queued = null;
                Begin(next, _queuedSeconds);
            }
        }

        /// <summary>돌던 것을 바로 끝냄 (쌓인 입력은 버림 — 화면을 닫을 때).</summary>
        public void Finish()
        {
            _queued = null;
            if (!Turning)
                return;
            _t = 1f;
            Apply();
        }

        private void Begin(ResearchScreenSide side, float seconds)
        {
            var from = Layout;
            var to = _octahedron.Step(from, side);
            Previous = from;
            Layout = to;
            LastSide = side;
            _seconds = Mathf.Max(0.01f, seconds);
            _from = Rotation;
            _to = ResearchScreenRotation.For(_octahedron, to);
            // 앞을 대원 따라 돌리는 몫 + 남은 굴림 (앞축) — 극에서 옆 · 넘어가기로 갈 때만 0이 아님
            var turn = Quaternion.FromToRotation(_from * Vector3.forward, _to * Vector3.forward);
            _mid = turn * _from;
            _roll = RollAngle(Quaternion.Inverse(_mid) * _to);
            _t = 0f;
            Apply();
            Started?.Invoke(from, to, side);
        }

        private void Apply()
        {
            if (_t >= 1f)
            {
                Rotation = _to;
                return;
            }
            float e = Smooth(_t);
            Rotation = Quaternion.Slerp(_from, _mid, e) * Quaternion.AngleAxis(_roll * e, Vector3.forward);
        }

        /// <summary>앞축 (z) 둘레 굴림 각 (-180 ~ 180, 정확히 180이면 +180).</summary>
        private static float RollAngle(Quaternion residual)
        {
            residual.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle < 0.01f || float.IsNaN(axis.x) || float.IsInfinity(axis.x))
                return 0f;
            float a = Vector3.Dot(axis, Vector3.forward) < 0f ? -angle : angle;
            if (a > 180f)
                a -= 360f;
            else if (a <= -180f)
                a += 360f;
            return a;
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);
    }
}
