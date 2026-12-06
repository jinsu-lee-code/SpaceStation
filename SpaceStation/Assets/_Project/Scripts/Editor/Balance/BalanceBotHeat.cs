using System.Collections.Generic;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Simulation;
using UnityEngine;

namespace SpaceStation.Editor.Balance
{
    /// <summary>
    /// X1 ⑥ 봇 열 관리 (사용자 결정 2026-12-03 — 시드 2 과열 파손: 핵융합로 65 → 144개 · 방열판 1개).
    /// 사람처럼: 과열된 모듈이 보이면 그 옆 빈 칸에 방열판 (해금 · 금속 여유가 있을 때, 결정마다 하나) ·
    /// 발열 모듈은 새로 과열을 만드는 자리를 피함 · 동작 중인 방열판의 마지막 열린 면은 막지 않음.
    /// 방열판 규칙 (HeatSystem): 가동 중 + 우주로 노출된 면이 있음 → 면이 맞닿은 모듈마다 열을 뺌. 게임 수치 · 코드는 그대로.
    /// 끄면 (<see cref="ManageHeat"/> = false) 예전 봇과 같은 결과.
    /// </summary>
    public sealed partial class BalanceBot
    {
        /// <summary>X1 ⑥ 열 관리 스위치 (기본 켬 — 끄면 이전 봇: 방열판을 짓지 않고 열을 보지 않음).</summary>
        public static bool ManageHeat = true;

        /// <summary>
        /// X1 ⑥ 이어진 곳에만 짓기 (기본 켬 — 끄면 이전 봇): 새 모듈 자리를 코어와 이어진 (가동 중인) 모듈 옆에서만 찾음.
        /// 까닭 (2026-12-04 시드 2 추적): 30 ~ 35분 핵융합로 71개가 코어와 끊긴 조각에 붙어 꺼진 채였고, 봇 전력 계산은 꺼진 모듈을 세지 않아
        /// 밤 부족이 그대로 → 1초마다 하나씩 더 지음. 36 ~ 39분 그 조각이 다시 이어지자 핵융합로 약 83개가 한꺼번에 켜져 과열 모듈 11 → 151.
        /// </summary>
        public static bool PlaceConnectedOnly = true;

        private const float RadiatorMetalReserve = 40f; // 짓고도 수리할 금속은 남김 (장갑 격벽과 같은 몫)
        private const float HeatAvoidPenalty = 60f;     // 발열 모듈이 새로 과열을 만드는 칸마다 (맞닿는 면 6개쯤 값 — 다른 자리가 있으면 그쪽)
        private const float RadiatorCoverPenalty = 200f; // 동작 중인 방열판의 마지막 열린 면을 막는 자리

        private ModuleData _radiator;
        private bool _radiatorSearched;
        public int RadiatorsBuilt { get; private set; }

        private readonly Dictionary<Vector3Int, float> _coolSpots = new Dictionary<Vector3Int, float>();
        private readonly HashSet<ModuleInstance> _coolTouched = new HashSet<ModuleInstance>();

        // 진단 기록 (X1 ⑥ 열 추적 — 값 · 순서에 영향 없음)
        private float _modelSolar, _modelOther, _modelDemand;
        // NightDeficit = BalanceBot.cs (서사판 캠페인 봇이 public으로 엶 — 합본: 한 곳만)
        internal float SpareDayPower => _spareDayPower;
        internal float ModelSolar => _modelSolar;
        internal float ModelOther => _modelOther;
        internal float ModelDemand => _modelDemand;
        internal ModuleData FusionData => _fusion;
        internal ModuleData RadiatorData => Radiator;
        internal string PlanRecipe => _plan != null && _plan.Recipe != null ? _plan.Recipe.name : "";

        /// <summary>방열판 역할 = 열을 빼고 내지 않는 모듈 중 가장 이른 해금.</summary>
        private ModuleData Radiator
        {
            get
            {
                if (!_radiatorSearched)
                {
                    _radiatorSearched = true;
                    foreach (var m in _buildable)
                    {
                        if (m != null && m.HeatRemoval > 0f && m.HeatOutput <= 0f && (_radiator == null || UnlockOrder(m) < UnlockOrder(_radiator)))
                            _radiator = m;
                    }
                }
                return _radiator;
            }
        }

        private bool HeatOn => ManageHeat && _sim.Heat != null && _sim.Heat.Active;

        /// <summary>과열된 모듈을 식힐 방열판 하나 (지었으면 true — 이번 결정은 끝).</summary>
        private bool CoolStep()
        {
            if (!HeatOn)
                return false;
            var heat = _sim.Heat;
            var rad = Radiator;
            if (rad == null || _sim.CheckBuildable(rad) != PlacementResult.Valid || !_sim.CanAfford(rad)
                || _sim.Resources.GetStock(ResourceType.Metal) < Cost(rad) + RadiatorMetalReserve)
                return false;
            // 과열된 모듈 옆 빈 칸 → 그 칸에 놓으면 맞닿는 과열 모듈들의 넘친 열 (방열판 한 개가 뺄 수 있는 만큼까지, 위험 = 두 배)
            float removal = rad.HeatRemoval * heat.RemovalScale * _sim.Effects.HeatRemovalMultiplier;
            _coolSpots.Clear();
            var grid = _sim.Grid;
            foreach (var kv in heat.HeatMap)
            {
                var m = kv.Key;
                if (!heat.IsOverheated(m))
                    continue;
                foreach (var cell in m.Cells)
                {
                    foreach (var dir in GridDirections.Faces)
                    {
                        var c = cell + dir;
                        if (!grid.IsOccupied(c))
                            _coolSpots[c] = 0f;
                    }
                }
            }
            if (_coolSpots.Count == 0)
                return false;
            Vector3Int best = default;
            float bestScore = 0f;
            bool found = false;
            foreach (var c in new List<Vector3Int>(_coolSpots.Keys))
            {
                // 놓은 뒤에도 우주로 열린 면이 있어야 동작
                bool open = false;
                _coolTouched.Clear();
                foreach (var dir in GridDirections.Faces)
                {
                    if (grid.TryGetModule(c + dir, out var n))
                        _coolTouched.Add(n);
                    else
                        open = true;
                }
                if (!open)
                    continue;
                float score = 0f;
                foreach (var n in _coolTouched)
                {
                    float excess = heat.HeatOf(n) - heat.LimitOf(n);
                    if (excess > 1e-4f)
                        score += Mathf.Min(excess, removal) * (heat.IsDanger(n) ? 2f : 1f);
                }
                if (score <= 1e-4f || score <= bestScore)
                    continue;
                if (PlacementRules.Evaluate(grid, rad, c, 0) != PlacementResult.Valid || CoversRadiator(new[] { c }))
                    continue;
                best = c;
                bestScore = score;
                found = true;
            }
            if (!found)
                return false;
            if (Holding && !HoldMakeRoomFor(rad)) // 제자리 봇: 칸 수 상한 안에서만
                return false;
            if (!_sim.TryPlace(rad, best, 0, out _))
                return false;
            ModulesBuilt++;
            RadiatorsBuilt++;
            return true;
        }

        /// <summary>
        /// 자리 점수 (열 관리 켬 · 열 규칙이 열린 뒤만, 아니면 0): 발열 모듈은 자기 칸 · 이웃이 새로 과열되는 만큼 감점,
        /// 모든 모듈은 동작 중인 방열판의 마지막 열린 면을 막으면 감점.
        /// </summary>
        private float HeatAvoidScore(ModuleData data, Vector3Int origin, int rotation)
        {
            if (!HeatOn)
                return 0f;
            var cells = StationGrid.ResolveCells(data.CellOffsets, origin, rotation);
            float score = 0f;
            if (CoversRadiator(cells))
                score -= RadiatorCoverPenalty;
            if (data.HeatOutput > 0f && !IgnoreAdjacency) // 막 짓는 봇 (관계 안 봄)은 몰아 짓기도 안 봄 — 식히기만
            {
                var heat = _sim.Heat;
                heat.PreviewSource(data, cells, null, out _, out _, out int over);
                bool selfOver = heat.PreviewHeatAt(cells) + data.HeatOutput > heat.LimitOf(data) + 1e-4f;
                score -= (over + (selfOver ? 1 : 0)) * HeatAvoidPenalty;
            }
            return score;
        }

        /// <summary>이 칸들을 채우면 맞닿은 방열판 (열을 빼는 모듈)의 열린 면이 하나도 안 남는지.</summary>
        private bool CoversRadiator(IReadOnlyList<Vector3Int> cells)
        {
            var grid = _sim.Grid;
            foreach (var c in cells)
            {
                foreach (var dir in GridDirections.Faces)
                {
                    if (!grid.TryGetModule(c + dir, out var r) || r.Data == null || r.Data.HeatRemoval <= 0f)
                        continue;
                    bool open = false;
                    foreach (var rc in r.Cells)
                    {
                        foreach (var d2 in GridDirections.Faces)
                        {
                            var n = rc + d2;
                            if (grid.IsOccupied(n))
                                continue;
                            bool filled = false;
                            foreach (var cc in cells)
                                filled |= cc == n;
                            if (!filled)
                            {
                                open = true;
                                break;
                            }
                        }
                        if (open)
                            break;
                    }
                    if (!open)
                        return true;
                }
            }
            return false;
        }
    }
}
