using System.Collections.Generic;
using SpaceStation.Core;
using UnityEngine;

namespace SpaceStation.Interior
{
    /// <summary>
    /// 모퉁이 표시 (사용자 결정 2026-12-22): 목표가 벽 · 기둥 · 탱크에 가렸을 때 걸어가는 길에서 지금 보이는 가장 먼 자리 = 돌아가야 할 모퉁이.
    /// 검증 판 3에서 "코어 쪽 문" 표시가 물탱크를 뚫고 보여 탱크 · 파이프 사이를 헤맸음.
    /// </summary>
    public static partial class InteriorSpots
    {
        private const float CornerHeight = 1.1f;   // 표시 높이 (문 표시와 같음)
        private const float CornerNear = 1.5f;     // 이보다 가까운 길은 가려도 지나침 (모퉁이에 붙어 섰을 때 발밑을 가리키지 않게)
        private const float StartSearch = 1f;      // 지금 선 칸을 찾는 반지름 (같은 높이만 — 턱 위아래 칸을 잡지 않게)
        private const float GoalSearch = 2f;       // 목표 둘레에서 설 자리를 찾는 반지름
        private const float HitSlack = 0.3f;       // 목표 범위에서 이만큼 안에 맞으면 목표 자신 (문짝 · 받침)

        private static InteriorWalkField _field;
        private static int _fieldRoom;
        private static readonly List<Vector3> _fieldTargets = new List<Vector3>();
        private static readonly List<Vector3Int> _goals = new List<Vector3Int>();
        private static readonly List<Vector3Int> _path = new List<Vector3Int>();
        private static readonly List<(float Distance, Vector3Int Cell)> _near = new List<(float, Vector3Int)>();

        /// <summary>눈에서 목표 범위가 보이는지 — 가운데와 양옆 중 하나라도. 문짝처럼 목표에 붙은 것은 가린 것으로 안 봄.</summary>
        public static bool Sees(Vector3 eye, Bounds target)
        {
            var side = Vector3.Cross(Vector3.up, target.center - eye);
            side.y = 0f;
            side = side.sqrMagnitude > 1e-4f ? side.normalized * (Mathf.Min(target.extents.x, target.extents.z) * 0.7f) : Vector3.zero;
            return SeesPoint(eye, target.center, target) || SeesPoint(eye, target.center + side, target) || SeesPoint(eye, target.center - side, target);
        }

        private static bool SeesPoint(Vector3 eye, Vector3 point, Bounds target)
        {
            var to = point - eye;
            float dist = to.magnitude;
            if (dist < 0.05f)
                return true;
            int n = Physics.RaycastNonAlloc(eye, to / dist, _sightHits, dist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (!Moving(_sightHits[i].collider) && target.SqrDistance(_sightHits[i].point) > HitSlack * HitSlack)
                    return false;
            }
            return true;
        }

        /// <summary>
        /// 가려진 목표들 중 걸어서 가장 가까운 것 (index)으로 가는 길의 모퉁이. 같은 층에 걸어갈 길이 없으면 false.
        /// 길 지도는 방 · 목표가 바뀔 때만 다시 만든다.
        /// </summary>
        public static bool TryCorner(InteriorBuilder builder, ModuleInstance module, Vector3 eye, Vector3 feet, List<Bounds> targets, out Vector3 corner, out int index)
        {
            corner = default;
            index = -1;
            var r = ReachOf(builder, module);
            if (r == null || r.Levels.Count == 0 || targets.Count == 0)
                return false;
            if (!SameField(r, targets))
                BuildField(r, targets);
            if (!NearestCell(r, LevelAt(r, feet.y), feet, StartSearch, out var start) || !_field.TryPath(start, _path))
                return false;

            var last = _path[0];
            for (int i = 1; i < _path.Count; i++)
            {
                // 0.5m마다 · 마지막 칸은 꼭
                if ((i & 1) != 0 && i != _path.Count - 1)
                    continue;
                var c = _path[i];
                var p = PointOf(r, c, r.Floor[c] + CornerHeight);
                if (new Vector2(p.x - feet.x, p.z - feet.z).magnitude > CornerNear && !Unblocked(eye, p))
                    break;
                last = c;
            }
            corner = PointOf(r, last, r.Floor[last] + CornerHeight);
            var end = PointOf(r, _path[_path.Count - 1], r.Floor[_path[_path.Count - 1]] + CornerHeight);
            float best = float.MaxValue;
            for (int i = 0; i < targets.Count; i++)
            {
                float d = targets[i].SqrDistance(end);
                if (d < best)
                {
                    best = d;
                    index = i;
                }
            }
            return true;
        }

        private static bool SameField(Reach r, List<Bounds> targets)
        {
            if (_field == null || _fieldRoom != r.ParentId || _fieldTargets.Count != targets.Count)
                return false;
            for (int i = 0; i < targets.Count; i++)
            {
                if ((_fieldTargets[i] - targets[i].center).sqrMagnitude > 0.25f)
                    return false;
            }
            return true;
        }

        private static void BuildField(Reach r, List<Bounds> targets)
        {
            _fieldRoom = r.ParentId;
            _fieldTargets.Clear();
            _goals.Clear();
            foreach (var t in targets)
            {
                _fieldTargets.Add(t.center);
                if (GoalCell(r, t, out var goal))
                    _goals.Add(goal);
            }
            _field = new InteriorWalkField(_goals, (a, b) => r.Reached.Contains(a) && r.Reached.Contains(b) && Mathf.Abs(r.Floor[a] - r.Floor[b]) < 0.25f);
        }

        /// <summary>목표 앞에 설 칸 = 둘레에서 목표가 보이는 가장 가까운 칸 (벽 너머 칸을 고르지 않게), 없으면 그냥 가장 가까운 칸.</summary>
        private static bool GoalCell(Reach r, Bounds target, out Vector3Int goal)
        {
            goal = default;
            int level = LevelAt(r, target.center.y - CornerHeight);
            _near.Clear();
            var k = KeyOf(r, target.center, level);
            int span = Mathf.CeilToInt(GoalSearch / ReachStep);
            for (int dx = -span; dx <= span; dx++)
            {
                for (int dz = -span; dz <= span; dz++)
                {
                    int d = dx * dx + dz * dz;
                    var c = new Vector3Int(k.x + dx, level, k.z + dz);
                    if (d <= span * span && r.Reached.Contains(c))
                        _near.Add((d, c));
                }
            }
            if (_near.Count == 0)
                return false;
            _near.Sort((a, b) => a.Distance.CompareTo(b.Distance));
            goal = _near[0].Cell;
            foreach (var (_, c) in _near)
            {
                if (!SeesPoint(PointOf(r, c, r.Floor[c] + PlayerEye), target.center, target))
                    continue;
                goal = c;
                break;
            }
            return true;
        }

        private static int LevelAt(Reach r, float y)
        {
            int level = 0;
            float best = float.MaxValue;
            foreach (var pair in r.Levels)
            {
                float d = Mathf.Abs(pair.Value - y);
                if (d < best)
                {
                    best = d;
                    level = pair.Key;
                }
            }
            return level;
        }

        private static bool NearestCell(Reach r, int level, Vector3 world, float radius, out Vector3Int cell)
        {
            cell = default;
            int best = int.MaxValue;
            var k = KeyOf(r, world, level);
            int span = Mathf.CeilToInt(radius / ReachStep);
            for (int dx = -span; dx <= span; dx++)
            {
                for (int dz = -span; dz <= span; dz++)
                {
                    int d = dx * dx + dz * dz;
                    var c = new Vector3Int(k.x + dx, level, k.z + dz);
                    if (d >= best || !r.Reached.Contains(c) || Mathf.Abs(r.Floor[c] - world.y) > 0.28f)
                        continue;
                    best = d;
                    cell = c;
                }
            }
            return best < int.MaxValue;
        }
    }
}
