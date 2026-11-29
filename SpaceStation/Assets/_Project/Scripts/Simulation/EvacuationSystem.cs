using System;
using System.Collections.Generic;
using SpaceStation.Core;
using UnityEngine;

namespace SpaceStation.Simulation
{
    /// <summary>
    /// 연구 화면 ⑦ 대피 훈련 (다리: 방어 × 거주환경, docs/DESIGN_research_screen.md 2-2 · 사용자 결정 Q5 · Q6 "가안 그대로 넣고 봇으로 조정", 2026-11-30).
    /// 값 = <see cref="ResearchEffects.EvacuationShare"/> (1차 0.5 · 2차 1.0, 다리 에셋 BR_EvacuationDrill). 0이면 아무것도 안 함 (예전 결과 그대로).
    ///
    /// 지금 코드와 대조한 결과 (⑦ 착수 때):
    /// - 운석 대상은 방어 Lv.2 (<see cref="ResearchEffects.MeteorTargetPreview"/>) + 조기 경보 중일 때만 미리 정해짐 (<see cref="StationSimulation.PlannedMeteorTargets"/>).
    ///   예보를 연구하지 않았으면 대상이 없어 대피도 없음 (다리 조건 방어 Lv.3이면 Lv.2는 늘 끝나 있음). 유성우 (방향 예보)는 미리 정한 대상이 없어 대상 밖.
    /// - 집이 파손돼도 주민은 그대로 삶 (수용 · 만족도 변화 없음). 파괴되면 그 집 주민은 명단이 빈자리로 저절로 옮기고,
    ///   빈자리가 모자라면 정거장 전체 수용 초과 → 5초마다 1명씩 떠남 (<see cref="PopulationSimulation"/> 수용 초과 이탈). 집마다 따로 잃는 셈은 없음.
    ///   → "빈 집으로 미리 옮김"만으로는 결과가 같음 (파괴 뒤 저절로 옮기는 것과 같은 빈자리를 씀).
    /// 그래서 이렇게 넣음 (설계와 다른 점 — 사용자 확인 필요):
    /// - 예보 중 맞을 집 (가동 중인 거주 모듈, 코어 제외)의 주민 × 비율 (반올림)을 "대피함"으로 적어 둠 (빈 집이 모자라도 — 정거장 안 임시 거처).
    /// - 운석이 비켜 가면 (예보가 끝났는데 파손 아님) 돌아옴. 파손되면 수리 · 파괴될 때까지 대피한 채.
    /// - 그 집이 파괴되면 대피한 수만큼 (그때 넘치는 인원까지) 수용 초과 이탈에서 빠짐 (<see cref="PopulationSimulation.OvercrowdingAllowance"/>).
    ///   임시 거처는 수용이 다시 늘거나 인구가 줄어 넘침이 줄면 그만큼 줄어듦 (시간 제한 없음, 증가 조건에는 안 셈).
    /// - 만족도 손실은 지금 코드에 없어 막을 것이 없음.
    /// 공통 (main) — 운석 예정 대상 · 수용 초과 · 다리 효과 층 모두 공통 바닥.
    /// </summary>
    public sealed class EvacuationSystem : StationSystem
    {
        public const string SystemKey = "evacuation-drill";

        private readonly Func<ModuleInstance, float> _housing;
        // 대피한 집 → 대피한 주민 수 (예보 중 · 맞아서 파손된 동안)
        private readonly Dictionary<ModuleInstance, int> _evacuated = new Dictionary<ModuleInstance, int>();
        // 이번 틱에 철거 · 파괴로 사라진 대피 집 (파괴 알림이 철거 알림 뒤에 옴)
        private readonly Dictionary<ModuleInstance, int> _justRemoved = new Dictionary<ModuleInstance, int>();
        private readonly List<ModuleInstance> _keys = new List<ModuleInstance>();
        private bool _announced;

        /// <param name="housing">모듈의 실제 수용 인구 (비활성 0) — 명단이 없을 때 집 주민 수를 어림.</param>
        public EvacuationSystem(Func<ModuleInstance, float> housing)
        {
            _housing = housing ?? (m => m.Data != null ? m.Data.HousingCapacity : 0);
        }

        public override string Key => SystemKey;

        /// <summary>지금 대피해 있는 주민 수 (예보 중 맞을 집 · 맞아서 파손된 집).</summary>
        public int EvacuatedNow
        {
            get
            {
                int n = 0;
                foreach (var kv in _evacuated)
                    n += kv.Value;
                return n;
            }
        }

        /// <summary>지금 임시 거처에 있는 주민 수 (대피했다가 집이 파괴됨 — 수용 초과 이탈에서 빠짐).</summary>
        public int Sheltered { get; private set; }
        /// <summary>지금까지 대피한 주민 수 합 (측정용).</summary>
        public int EvacuatedTotal { get; private set; }
        /// <summary>지금까지 집이 파괴됐는데 대피해 있어 떠나지 않은 주민 수 합 (그때 넘친 인원까지 — 측정용 "막은 이탈").</summary>
        public int ShelteredTotal { get; private set; }

        /// <summary>그 집에서 대피한 주민 수 (대피 안 함 = 0).</summary>
        public int EvacuatedFrom(ModuleInstance home) => home != null && _evacuated.TryGetValue(home, out int n) ? n : 0;

        protected override void OnAttached()
        {
            Sim.Damage.Destroyed += HandleDestroyed;
            Sim.Durability.WornOut += HandleDestroyed;
        }

        public override void Tick(float dt)
        {
            _justRemoved.Clear();
            var planned = Sim.PlannedMeteorTargets;
            float share = Sim.Effects.EvacuationShare;
            // 예보 중: 맞을 집의 주민 일부가 미리 대피 (이미 대피한 집은 그때 수 그대로)
            if (share > 0f && planned.Count > 0)
            {
                int homes = 0, people = 0;
                foreach (var m in planned)
                {
                    if (m == null || m == Sim.Core || _evacuated.ContainsKey(m))
                        continue;
                    int occupants = Occupants(m);
                    int n = Math.Min(occupants, (int)Math.Floor(share * occupants + 0.5f));
                    if (n <= 0)
                        continue;
                    _evacuated[m] = n;
                    EvacuatedTotal += n;
                    homes++;
                    people += n;
                }
                if (people > 0)
                {
                    Sim.Report(_announced
                        ? $"대피 훈련: 맞을 집이 바뀌어 {homes}곳에서 주민 {people}명이 더 대피했어요"
                        : $"대피 훈련: 운석 예보 · 맞을 집 {homes}곳에서 주민 {people}명이 미리 대피했어요 (집이 부서져도 떠나지 않아요)", true);
                    _announced = true;
                }
            }
            if (planned.Count == 0)
                _announced = false;
            // 예보가 끝났는데 맞지 않은 집 (또는 수리된 집) = 돌아옴
            if (_evacuated.Count > 0)
            {
                _keys.Clear();
                _keys.AddRange(_evacuated.Keys);
                foreach (var m in _keys)
                {
                    if (!Contains(planned, m) && !Sim.Damage.IsDamaged(m))
                        _evacuated.Remove(m);
                }
            }
            // 임시 거처: 넘치는 인원이 줄면 (새 집 · 인구 감소) 그만큼 줄어듦
            if (Sheltered > 0)
                Sheltered = Math.Min(Sheltered, Math.Max(0, Sim.Resources.Population - Sim.Resources.HousingCapacity));
            if (Sheltered > 0 || Sim.Population.OvercrowdingAllowance != 0)
                Sim.Population.OvercrowdingAllowance = Sheltered;
        }

        public override void OnModuleRemoved(ModuleInstance module)
        {
            if (module != null && _evacuated.TryGetValue(module, out int n))
            {
                _evacuated.Remove(module);
                _justRemoved[module] = n; // 파괴면 곧 HandleDestroyed가 임시 거처로, 철거면 다음 틱에 지움 (그냥 돌아옴)
            }
        }

        /// <summary>대피한 집이 파괴됨 (방치 · 내구도 0) — 시뮬레이션이 먼저 지우고 수용을 다시 센 뒤에 옴.</summary>
        private void HandleDestroyed(ModuleInstance module)
        {
            if (module == null || !_justRemoved.TryGetValue(module, out int n))
                return;
            _justRemoved.Remove(module);
            int excess = Math.Max(0, Sim.Resources.Population - Sim.Resources.HousingCapacity);
            int before = Sheltered;
            Sheltered = Math.Min(Sheltered + n, excess);
            int added = Math.Max(0, Sheltered - before);
            ShelteredTotal += added;
            Sim.Population.OvercrowdingAllowance = Sheltered;
            if (added > 0)
                Sim.Report($"대피 훈련: {(module.Data != null ? module.Data.DisplayName : "집")} 파괴 · 미리 대피한 주민 {added}명은 떠나지 않아요 (새 집이 생길 때까지 임시 거처)", true);
        }

        /// <summary>그 집 주민 수: 명단이 있으면 명단, 없으면 수용 비율로 어림.</summary>
        private int Occupants(ModuleInstance home)
        {
            if (Sim.Residents != null)
                return Sim.Residents.GetOccupantCount(home);
            float h = _housing(home);
            int capacity = Sim.Resources.HousingCapacity;
            if (h <= 0f || capacity <= 0)
                return 0;
            return (int)Math.Floor(Math.Min(h, Sim.Resources.Population * h / capacity) + 1e-4f);
        }

        private static bool Contains(IReadOnlyList<ModuleInstance> list, ModuleInstance m)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] == m)
                    return true;
            return false;
        }

        // ---------------- 세이브 ----------------

        [Serializable]
        private sealed class State
        {
            public List<int> Homes = new List<int>();
            public List<int> Counts = new List<int>();
            public int Sheltered;
            public int EvacuatedTotal;
            public int ShelteredTotal;
        }

        public override string Capture(Func<ModuleInstance, int> indexOf)
        {
            if (_evacuated.Count == 0 && Sheltered == 0 && EvacuatedTotal == 0)
                return null; // 다리 없음 = 세이브도 예전 그대로
            var s = new State { Sheltered = Sheltered, EvacuatedTotal = EvacuatedTotal, ShelteredTotal = ShelteredTotal };
            foreach (var kv in _evacuated)
            {
                int i = indexOf(kv.Key);
                if (i == -1)
                    continue;
                s.Homes.Add(i);
                s.Counts.Add(kv.Value);
            }
            return JsonUtility.ToJson(s);
        }

        public override void Restore(string state, Func<int, ModuleInstance> moduleAt)
        {
            _evacuated.Clear();
            _justRemoved.Clear();
            if (string.IsNullOrEmpty(state))
                return;
            var s = JsonUtility.FromJson<State>(state);
            if (s == null)
                return;
            for (int i = 0; i < s.Homes.Count && i < s.Counts.Count; i++)
            {
                var m = moduleAt(s.Homes[i]);
                if (m != null && s.Counts[i] > 0)
                    _evacuated[m] = s.Counts[i];
            }
            Sheltered = Math.Max(0, s.Sheltered);
            EvacuatedTotal = Math.Max(0, s.EvacuatedTotal);
            ShelteredTotal = Math.Max(0, s.ShelteredTotal);
            _announced = _evacuated.Count > 0;
            Sim.Population.OvercrowdingAllowance = Sheltered;
        }
    }
}
