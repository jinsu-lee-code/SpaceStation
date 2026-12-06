using System;
using System.Collections.Generic;
using SpaceStation.Core;
using SpaceStation.Data;

namespace SpaceStation.Simulation
{
    /// <summary>
    /// 8-5 화물 터미널 (BALANCE 23번). 터미널마다 따로 화물선 타이머가 돌고(가동률만큼 느려짐, 파손·비활성이면 멈춤),
    /// 다 차면 가장 부족한 저장 자원(저장 한도 대비 재고 비율이 가장 낮은 것)을 그 한도 × 비율만큼 가져온다.
    /// 타이머는 세이브하지 않는다 (불러오면 처음부터).
    /// 연구 화면 ⑪-1 항로 개설: 간격 배율 (<see cref="IntervalMultiplier"/>) — 금속 차례는 양도 같은 배율 (시간당 금속 그대로). 연구가 없으면 지금 그대로.
    /// </summary>
    public sealed class CargoSystem
    {
        private readonly Dictionary<ModuleInstance, float> _progress = new Dictionary<ModuleInstance, float>();
        private readonly List<ModuleInstance> _terminals = new List<ModuleInstance>();

        /// <summary>CONNECT_1121 A14-2 인접 효과 조회 (모듈, 효과) → 값 (배율형은 1 + 합, 더하는 효과는 합). null이면 효과 없음.</summary>
        public Func<ModuleInstance, AdjacencyEffect, float> AdjacencyLookup { get; set; }

        private float Adj(ModuleInstance module, AdjacencyEffect effect) => AdjacencyLookup != null ? AdjacencyLookup(module, effect) : 1f;

        /// <summary>
        /// 연구 화면 ⑪-1 항로 개설 (설계 2-3 "화물 · 보급 간격 -20 % (화물선 금속 상한 안에서, R11)"): 화물선 간격 배율 (0.1 ~ 1, null = 1 = 지금 그대로).
        /// 금속을 가져오는 차례는 양도 같은 배율 → 시간당 금속은 그대로 (R11 "화물선이 가져오는 금속은 양에 상한" — 항로가 금속 수입을 늘리지 않음), 다른 자원은 더 자주 옴.
        /// </summary>
        public Func<float> IntervalMultiplier { get; set; }

        /// <summary>지금 화물선 간격 배율 (1 = 그대로, 항로 개설 = 0.8).</summary>
        public float IntervalScale
        {
            get
            {
                float k = IntervalMultiplier != null ? IntervalMultiplier() : 1f;
                return k >= 1f ? 1f : Math.Max(0.1f, k);
            }
        }

        /// <summary>그 터미널의 지금 화물선 간격 (초, 가동률 100 % 기준 — 정보 창 · 방 안 안내판).</summary>
        public float IntervalOf(ModuleInstance terminal)
            => terminal != null && terminal.Data != null ? terminal.Data.CargoInterval * IntervalScale : 0f;

        /// <summary>(터미널, 자원, 실제로 들어온 양 — 한도 초과분 제외).</summary>
        public event Action<ModuleInstance, ResourceType, float> Delivered;

        /// <summary>다음 화물선까지 진행도 0~1.</summary>
        public float GetProgress(ModuleInstance terminal) => _progress.TryGetValue(terminal, out var p) ? p : 0f;

        public void Forget(ModuleInstance module) => _progress.Remove(module);

        public void Tick(StationGrid grid, ResourceSimulation resources, Func<ModuleInstance, float> strength, float dt)
        {
            _terminals.Clear();
            foreach (var m in grid.Modules)
            {
                if (m.Data != null && m.Data.IsCargoTerminal)
                    _terminals.Add(m);
            }
            float k = _terminals.Count > 0 ? IntervalScale : 1f; // ⑪-1 항로 개설 (1 = 지금 그대로 — 아래 식이 옛 식과 같은 값)
            foreach (var m in _terminals)
            {
                float s = strength != null ? strength(m) : 1f;
                if (s <= 0f)
                    continue;
                float p = GetProgress(m) + dt * s / (k < 1f ? m.Data.CargoInterval * k : m.Data.CargoInterval);
                if (p >= 1f - 1e-4f)
                {
                    p = Math.Max(0f, p - 1f);
                    var type = PickNeediest(resources);
                    float amount = resources.GetCapacity(type) * m.Data.CargoFraction * Adj(m, AdjacencyEffect.CargoAmount); // CONNECT A8 하역 ← 보관
                    if (k < 1f && type == ResourceType.Metal)
                        amount *= k; // ⑪-1 R11: 항로 개설이 금속 수입을 늘리지 않음 (더 자주 · 그만큼 적게)
                    float added = resources.AddStock(type, amount);
                    Delivered?.Invoke(m, type, added);
                }
                _progress[m] = p;
            }
        }

        /// <summary>저장 한도 대비 재고 비율이 가장 낮은 저장 자원 (같으면 enum 순서 앞쪽).</summary>
        public static ResourceType PickNeediest(ResourceSimulation resources)
        {
            var best = ResourceType.Metal;
            float bestRatio = float.MaxValue;
            foreach (ResourceType t in Enum.GetValues(typeof(ResourceType)))
            {
                if (!ResourceSimulation.IsStock(t))
                    continue;
                float cap = resources.GetCapacity(t);
                if (cap <= 0f)
                    continue;
                float ratio = resources.GetStock(t) / cap;
                if (ratio < bestRatio)
                {
                    bestRatio = ratio;
                    best = t;
                }
            }
            return best;
        }
    }
}
