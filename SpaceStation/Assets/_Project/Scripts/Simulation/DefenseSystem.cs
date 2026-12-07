using System;
using System.Collections.Generic;
using SpaceStation.Core;
using SpaceStation.Data;
using UnityEngine;

namespace SpaceStation.Simulation
{
    /// <summary>8-3 손상 통제 효과 (파손 모듈의 확산·파괴 시간 배율, 1 = 효과 없음).</summary>
    public struct DamageControlEffect
    {
        public float SpreadMultiplier;
        public float DestroyMultiplier;
        public static DamageControlEffect None => new DamageControlEffect { SpreadMultiplier = 1f, DestroyMultiplier = 1f };
    }

    /// <summary>
    /// 방어 모듈 (4-8, BALANCE 19번). 둘 다 범위형, 거리는 격자 칸 기준 체비셰프 거리(셀끼리 최소값).
    /// 포탑: 범위 안 모듈로 오는 운석 1발당 격추(완전 제거) 확률 = Σ(확률 × 가동률), 상한 BalanceConfig.
    /// 실드: 범위 안 모듈로 오는 운석 1발을 빗겨낼 확률 = 감소율 × 가동률. 여러 실드는 가장 강한 것 하나만.
    ///   빗겨낸 운석은 일정 확률(BalanceConfig)로 그 실드 범위 밖 외곽 모듈에 맞는다 (StationSimulation.ApplyMeteor).
    /// 가동률은 소유자가 제공 (파손·비활성 0, 전력 효율·내구도 효율 반영).
    /// 운석이 올 때만 계산하므로 캐시하지 않는다.
    /// </summary>
    public sealed class DefenseSystem
    {
        private readonly BalanceConfig _config;
        private readonly Func<ModuleInstance, float> _strength;

        /// <summary>CONNECT_1121 A14-2 인접 효과 조회 (모듈, 효과) → 값 (배율형은 1 + 합, 더하는 효과는 합). null이면 효과 없음.</summary>
        public Func<ModuleInstance, AdjacencyEffect, float> AdjacencyLookup { get; set; }

        private float Adj(ModuleInstance module, AdjacencyEffect effect) => AdjacencyLookup != null ? AdjacencyLookup(module, effect) : 1f;

        public DefenseSystem(BalanceConfig config, Func<ModuleInstance, float> strength)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _strength = strength ?? (_ => 1f);
            Effects = new ResearchEffects(config);
        }

        /// <summary>Phase 6 연구 효과 (반경 +칸, 격추 배율·상한). StationSimulation이 공유 인스턴스로 바꿔 끼운다.</summary>
        public ResearchEffects Effects { get; set; }

        /// <summary>외부 위협 2차 방어 갈래 요격형: 포탑이 덮는 곳의 요격 확률 더하기 (<see cref="RaidFleetSystem"/>가 정함, 0 = 없음).</summary>
        public float InterceptBonus { get; set; }
        /// <summary>외부 위협 2차 방어 갈래 보호막형: 실드 반경 더하기 (칸, 0 = 없음).</summary>
        public int ShieldRadiusBonus { get; set; }

        private int ShieldRange(ModuleData data) => Effects.ShieldRadius(data) + (data != null && data.IsShield ? ShieldRadiusBonus : 0);

        /// <summary>방어 모듈의 현재 가동률 (0~1).</summary>
        public float GetStrength(ModuleInstance defender) => Mathf.Clamp01(_strength(defender));

        /// <summary>이 모듈로 오는 운석 1발을 실드가 빗겨낼 확률 (0 = 보호 없음).</summary>
        public float GetShieldBlockChance(StationGrid grid, ModuleInstance target) => GetShieldBlockChance(grid, target, out _);

        /// <param name="shield">가장 강한(빗겨낼) 실드. 없으면 null.</param>
        public float GetShieldBlockChance(StationGrid grid, ModuleInstance target, out ModuleInstance shield)
        {
            float best = 0f;
            shield = null;
            foreach (var d in grid.Modules)
            {
                var data = d.Data;
                if (data == null || !data.IsShield || !InRange(d.Cells, target.Cells, ShieldRange(data)))
                    continue;
                float chance = data.ShieldReduction * GetStrength(d);
                if (chance > best)
                {
                    best = chance;
                    shield = d;
                }
            }
            return best;
        }

        /// <summary>이 실드의 범위 안인지 (튕김 대상 제외용).</summary>
        public bool IsInShieldRange(ModuleInstance shield, ModuleInstance module)
            => shield?.Data != null && InRange(shield.Cells, module.Cells, ShieldRange(shield.Data));

        /// <summary>이 모듈로 오는 운석 1발의 격추 확률.</summary>
        public float GetInterceptChance(StationGrid grid, ModuleInstance target)
        {
            float sum = 0f;
            foreach (var d in grid.Modules)
            {
                var data = d.Data;
                if (data == null || !data.IsTurret || !InRange(d.Cells, target.Cells, Effects.TurretRadius(data)))
                    continue;
                sum += data.TurretInterceptChance * Effects.TurretInterceptMultiplier * GetStrength(d) * Adj(d, AdjacencyEffect.InterceptChance); // CONNECT A8 요격 ← 감지
            }
            if (sum > 0f)
                sum += InterceptBonus; // 방어 갈래 요격형 (포탑이 덮는 곳만, 상한 그대로)
            return Mathf.Min(sum, Effects.TurretMaxIntercept);
        }

        /// <summary>미리보기 반경 (연구 반영). 방어 모듈이 아니면 0.</summary>
        public int RangeOf(ModuleData data) => Math.Max(Math.Max(Effects.DecoyRadius(data), Effects.ControlRadius(data)), Math.Max(ShieldRange(data), Effects.TurretRadius(data)));

        /// <summary>
        /// 8-5 장갑 격벽 끌어오기: 운석 대상 목록에서, 가동 중인(활성·정상) 미끼 반경 안의 모듈을 노린 운석을 확률로 가장 가까운 미끼로 돌린다.
        /// 미끼 하나는 한 이벤트에 1발까지 (맞으면 파손돼 다음부터 대상에서 빠짐). 이미 대상인 미끼는 쓰지 않는다.
        /// order = 운석을 살피는 차례 (운석 번호 — 연구 화면 ⑩-7 요격 교범 "거주 쪽 먼저"), null = 목록 순서 (지금 그대로).
        /// </summary>
        public void RedirectToDecoys(StationGrid grid, List<ModuleInstance> targets, Func<float> random01, IReadOnlyList<int> order = null)
        {
            _decoys.Clear();
            foreach (var m in grid.Modules)
            {
                if (m.Data != null && m.Data.IsDecoy && GetStrength(m) > 0f && !targets.Contains(m))
                    _decoys.Add(m);
            }
            if (_decoys.Count == 0)
                return;
            for (int k = 0; k < targets.Count; k++)
            {
                int i = order != null && k < order.Count ? order[k] : k;
                var target = targets[i];
                if (target.Data != null && target.Data.IsDecoy)
                    continue;
                ModuleInstance best = null;
                int bestDist = int.MaxValue;
                foreach (var d in _decoys)
                {
                    int dist = Distance(d.Cells, target.Cells);
                    if (dist <= Effects.DecoyRadius(d.Data) && dist < bestDist)
                    {
                        best = d;
                        bestDist = dist;
                    }
                }
                if (best == null || random01() >= best.Data.DecoyChance)
                    continue;
                targets[i] = best;
                _decoys.Remove(best);
                if (_decoys.Count == 0)
                    return;
            }
        }

        private readonly List<ModuleInstance> _decoys = new List<ModuleInstance>();

        /// <summary>두 셀 집합 사이의 최소 체비셰프 거리.</summary>
        public static int Distance(IReadOnlyList<Vector3Int> a, IReadOnlyList<Vector3Int> b)
        {
            int best = int.MaxValue;
            for (int i = 0; i < a.Count; i++)
                for (int j = 0; j < b.Count; j++)
                {
                    var d = a[i] - b[j];
                    best = Math.Min(best, Math.Max(Math.Abs(d.x), Math.Max(Math.Abs(d.y), Math.Abs(d.z))));
                }
            return best;
        }

        /// <summary>
        /// 8-3 손상 통제: 이 모듈이 파손됐을 때 적용될 (확산 시간 배율, 파괴 시간 배율). 범위 안 통제실 중 가장 강한 것 하나,
        /// 배율 = 1 + (배율 − 1) × 가동률. 통제실이 없으면 (1, 1).
        /// </summary>
        public DamageControlEffect GetDamageControl(StationGrid grid, ModuleInstance target)
        {
            var best = DamageControlEffect.None;
            foreach (var d in grid.Modules)
            {
                var data = d.Data;
                if (data == null || !data.IsDamageControl || !InRange(d.Cells, target.Cells, Effects.ControlRadius(data)))
                    continue;
                float s = GetStrength(d);
                if (s <= 0f)
                    continue;
                float spread = 1f + (data.ControlSpreadMultiplier * Adj(d, AdjacencyEffect.SpreadTime) - 1f) * s; // CONNECT A8 통제 ← 정비
                float destroy = 1f + (data.ControlDestroyMultiplier - 1f) * s;
                if (spread > best.SpreadMultiplier) best.SpreadMultiplier = spread;
                if (destroy > best.DestroyMultiplier) best.DestroyMultiplier = destroy;
            }
            return best;
        }

        /// <summary>연구 반경을 반영한 CountCovered (배치 미리보기·선택 패널).</summary>
        public int CountCoveredWithResearch(StationGrid grid, ModuleData data, IReadOnlyList<Vector3Int> cells)
            => CountCovered(grid, data, cells, null, Effects.DefenseRadiusBonus);

        /// <summary>
        /// 이 자리에 방어 모듈을 두면 범위 안에 들어올 기존 모듈 수 (배치 미리보기·봇용). 방어 모듈이 아니면 0.
        /// </summary>
        public static int CountCovered(StationGrid grid, ModuleData data, IReadOnlyList<Vector3Int> cells, List<ModuleInstance> results = null, int radiusBonus = 0)
        {
            results?.Clear();
            if (data == null || !data.IsDefense)
                return 0;
            int radius = Math.Max(Math.Max(data.DecoyRadius, data.ControlRadius), Math.Max(data.ShieldRadius, data.TurretRadius)) + radiusBonus;
            int count = 0;
            foreach (var m in grid.Modules)
            {
                if (!InRange(cells, m.Cells, radius))
                    continue;
                count++;
                results?.Add(m);
            }
            return count;
        }

        /// <summary>두 셀 집합 사이의 최소 체비셰프 거리가 radius 이하인지.</summary>
        public static bool InRange(IReadOnlyList<Vector3Int> a, IReadOnlyList<Vector3Int> b, int radius)
        {
            for (int i = 0; i < a.Count; i++)
            {
                for (int j = 0; j < b.Count; j++)
                {
                    var d = a[i] - b[j];
                    if (Math.Max(Math.Abs(d.x), Math.Max(Math.Abs(d.y), Math.Abs(d.z))) <= radius)
                        return true;
                }
            }
            return false;
        }
    }
}
