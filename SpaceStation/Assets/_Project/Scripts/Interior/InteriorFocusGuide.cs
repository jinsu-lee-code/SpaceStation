using System.Collections.Generic;
using SpaceStation.Core;
using UnityEngine;

namespace SpaceStation.Interior
{
    /// <summary>
    /// 위치 표시가 가리킬 자리 고르기 (사용자 결정 2026-12-22 "모퉁이 표시"): 목표가 보이면 목표, 가렸으면 돌아가야 할 모퉁이.
    /// 0.2초마다 다시 보고, 같은 답이 두 번 이어질 때만 바꿈 (가장자리에서 깜빡이지 않게). 모퉁이는 부드럽게 옮겨 감.
    /// </summary>
    public sealed class InteriorFocusGuide
    {
        private const float Interval = 0.2f, Follow = 8f;
        private static readonly Vector3 CornerSize = new Vector3(0.5f, 0.5f, 0.5f);

        private ModuleInstance _room;
        private int _count;
        private float _next;
        private int _index, _pendingIndex;
        private bool _corner, _pendingCorner;
        private Vector3 _goal, _shown;

        /// <summary>표시를 숨길 때 — 다음에 켜지면 바로 새로 고름.</summary>
        public void Reset() => _room = null;

        /// <summary>targets = 후보 (같은 방으로 가는 문이 여럿이면 여럿). 답 = 가리킬 범위 · 모퉁이인지.</summary>
        public Bounds Resolve(InteriorBuilder builder, ModuleInstance room, Vector3 eye, Vector3 feet, List<Bounds> targets, out bool corner)
        {
            bool fresh = _room != room || _count != targets.Count;
            if (fresh || Time.unscaledTime >= _next)
            {
                _next = Time.unscaledTime + Interval;
                _room = room;
                _count = targets.Count;
                Look(builder, room, eye, feet, targets, out int index, out bool hidden, out var point);
                if (fresh || (index == _pendingIndex && hidden == _pendingCorner))
                {
                    if (fresh || !_corner)
                        _shown = point;
                    _index = index;
                    _corner = hidden;
                }
                if (hidden)
                    _goal = point;
                _pendingIndex = index;
                _pendingCorner = hidden;
            }
            corner = _corner;
            if (!corner)
                return targets[_index];
            _shown = Vector3.Lerp(_shown, _goal, 1f - Mathf.Exp(-Follow * Time.unscaledDeltaTime));
            return new Bounds(_shown, CornerSize);
        }

        private static void Look(InteriorBuilder builder, ModuleInstance room, Vector3 eye, Vector3 feet, List<Bounds> targets, out int index, out bool hidden, out Vector3 point)
        {
            index = 0;
            hidden = false;
            point = targets[0].center;
            float best = float.MaxValue, bestAny = float.MaxValue;
            bool seen = false;
            for (int i = 0; i < targets.Count; i++)
            {
                float d = (targets[i].center - feet).sqrMagnitude;
                if (d < best && InteriorSpots.Sees(eye, targets[i]))
                {
                    best = d;
                    index = i;
                    seen = true;
                }
                else if (!seen && d < bestAny)
                {
                    bestAny = d;
                    index = i;   // 보이는 것도 길도 없을 때 = 가장 가까운 것 (전과 같음)
                }
            }
            if (!seen && InteriorSpots.TryCorner(builder, room, eye, feet, targets, out var corner, out int walk))
            {
                index = walk;
                hidden = true;
                point = corner;
            }
        }
    }
}
