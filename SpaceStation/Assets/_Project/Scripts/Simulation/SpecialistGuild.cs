using System;
using System.Collections.Generic;
using SpaceStation.Core;
using SpaceStation.Data;
using UnityEngine;

namespace SpaceStation.Simulation
{
    /// <summary>
    /// 연구 화면 ⑪-1 전문가 조합 (docs/DESIGN_research_screen.md 2-3 "전문가 조합 | 거주환경 (Lv.5) | 체험: 직함 승진자 3명 | 직업 효과가 맞닿은 모듈에도 50 %",
    /// 사용자 결정 2026-12-01 = C 일터 둘레 · 일터 = 집에서 가장 가까운 맞는 모듈).
    /// 직함 (선임 · 수석 — <see cref="Resident.Rank"/> 0 이상)이 있는 직업 주민 (기술자 · 원예가 · 정비공 = <see cref="Jobs"/>)마다 직업에 맞는 가동 중 모듈
    /// (<see cref="FitsJob"/> — 원예가 = 식량을 만드는 모듈, 정비공 = 정비 베이 계통 (수리 슬롯을 주는 모듈), 기술자 = 손상 통제실 계통 (손상 통제 범위가 있는 모듈)) 가운데
    /// 그의 집에서 가장 가까운 것이 저절로 일터가 됨 (거리 = 두 모듈 칸 사이 가장 짧은 맨해튼 거리, 같으면 그리드 목록 앞 모듈 — 결정적).
    /// 일터 자신 + 일터와 면이 맞닿은 모듈 (핵심 규칙 4 — 6방향, <see cref="StationGrid.GetNeighborModules(ModuleInstance, List{ModuleInstance})"/>)은 그 직업 효과
    /// (정거장 전체 값 = <see cref="ResidentRoster.Ability"/>, 상한 적용)를 비율 (<see cref="ResearchEffects.SpecialistAdjacentShare"/> — 0.5)만큼 더 받음:
    /// - 원예가: 식량을 만드는 모듈의 생산 × (1 + 비율 × 원예가 효과) (<see cref="FoodScale"/> — StationModuleStats)
    /// - 정비공: 노후 속도 × (1 - 비율 × 정비공 효과) (<see cref="DecayScale"/> — DurabilitySystem)
    /// - 기술자: 수리 시간 × (1 - 비율 × 기술자 효과) (<see cref="RepairScale"/> — DamageSystem, 수리를 시작할 때)
    /// 모듈마다 직업당 한 번 (일터가 여럿 맞닿아도 같음). 집이 없거나 맞는 모듈이 없는 전문가는 몫 없음. 과학자 = 연구 속도가 정거장 전체 값 하나라 몫 없음.
    /// 일터가 될 수 있는 모듈 = 가동 중 (<see cref="Working"/> — 연결 · 파손 아님 · 합성 중 아님, 연계 연구의 "가동"과 같은 판정): 일터가 파손되면 다음 인구 틱에 그다음 가까운 곳으로 옮김.
    /// 비율이 0 (연구 전 · 연구 없는 판)이면 아무것도 세지 않고 모든 배율 = 1 (지금 그대로). 상태는 인구 틱마다 다시 셈 (세이브 없음). 순수 C#.
    /// </summary>
    public sealed class SpecialistGuild
    {
        /// <summary>일터 몫이 있는 직업 (모듈마다 셀 수 있는 효과 — 수리 시간 · 식량 생산 · 노후 속도).</summary>
        public static readonly ResidentTrait[] Jobs = { ResidentTrait.Technician, ResidentTrait.Gardener, ResidentTrait.Mechanic };

        private const int TechnicianBit = 1, GardenerBit = 2, MechanicBit = 4;

        private readonly Dictionary<ModuleInstance, int> _modules = new Dictionary<ModuleInstance, int>();
        private readonly Dictionary<ModuleInstance, int> _workplaces = new Dictionary<ModuleInstance, int>();
        private readonly Dictionary<ModuleInstance, int> _homes = new Dictionary<ModuleInstance, int>();
        private readonly List<ModuleInstance>[] _candidates = { new List<ModuleInstance>(), new List<ModuleInstance>(), new List<ModuleInstance>() };
        private readonly List<ModuleInstance> _neighbors = new List<ModuleInstance>();

        /// <summary>일터가 될 수 있는 모듈인지 (가동 중 — StationSimulation이 넣음, null = 모두).</summary>
        public Func<ModuleInstance, bool> Working { get; set; }

        /// <summary>지금 비율 (0 = 꺼짐).</summary>
        public float Share { get; private set; }
        /// <summary>마지막으로 센 정거장 전체 직업 효과 (기술자 · 원예가 · 정비공, 비율이 0이면 0).</summary>
        public float RepairAbility { get; private set; }
        public float FoodAbility { get; private set; }
        public float DecayAbility { get; private set; }
        /// <summary>일터 수 (전문가가 일하는 모듈, 같은 모듈이 여러 직업이어도 하나).</summary>
        public int Workplaces => _workplaces.Count;
        /// <summary>더 받는 모듈이 하나라도 있는지.</summary>
        public bool Active => Share > 0f && _modules.Count > 0;

        /// <summary>
        /// 다시 셈 (인구 틱마다 · 시뮬레이션 처음). share &lt;= 0이면 비우기만 함 (명단 · 그리드를 읽지 않음).
        /// </summary>
        public void Refresh(StationGrid grid, ResidentRoster roster, float share)
        {
            _modules.Clear();
            _workplaces.Clear();
            _homes.Clear();
            Share = share > 0f ? share : 0f;
            RepairAbility = FoodAbility = DecayAbility = 0f;
            if (Share <= 0f || grid == null || roster == null)
                return;
            RepairAbility = roster.Ability(ResidentTrait.Technician);
            FoodAbility = roster.Ability(ResidentTrait.Gardener);
            DecayAbility = roster.Ability(ResidentTrait.Mechanic);
            // 전문가 집마다 직업 (같은 집 · 같은 직업 = 같은 일터 — 집에서 가장 가까운 곳이라)
            var residents = roster.Residents;
            for (int i = 0; i < residents.Count; i++)
            {
                var r = residents[i];
                if (r == null || r.Rank < 0 || r.Home == null)
                    continue;
                int bits = BitsOf(r);
                if (bits == 0)
                    continue;
                _homes[r.Home] = (_homes.TryGetValue(r.Home, out int b) ? b : 0) | bits;
            }
            if (_homes.Count == 0)
                return;
            // 직업마다 일터 후보 (가동 중 · 맞는 모듈, 그리드 목록 차례)
            for (int j = 0; j < Jobs.Length; j++)
                _candidates[j].Clear();
            var modules = grid.Modules;
            for (int i = 0; i < modules.Count; i++)
            {
                var m = modules[i];
                if (m == null || m.Data == null || (Working != null && !Working(m)))
                    continue;
                for (int j = 0; j < Jobs.Length; j++)
                    if (FitsJob(m.Data, Jobs[j]))
                        _candidates[j].Add(m);
            }
            foreach (var pair in _homes)
            {
                for (int j = 0; j < Jobs.Length; j++)
                {
                    int bit = BitOf(Jobs[j]);
                    if ((pair.Value & bit) == 0)
                        continue;
                    var work = Nearest(pair.Key, _candidates[j]);
                    if (work == null)
                        continue; // 맞는 모듈이 없음 = 몫 없음
                    _workplaces[work] = (_workplaces.TryGetValue(work, out int w) ? w : 0) | bit;
                }
            }
            // 일터 자신 + 면이 맞닿은 모듈
            foreach (var pair in _workplaces)
            {
                Mark(pair.Key, pair.Value);
                grid.GetNeighborModules(pair.Key, _neighbors);
                for (int i = 0; i < _neighbors.Count; i++)
                    Mark(_neighbors[i], pair.Value);
            }
        }

        private void Mark(ModuleInstance module, int bits) => _modules[module] = (_modules.TryGetValue(module, out int b) ? b : 0) | bits;

        /// <summary>집에서 가장 가까운 후보 (두 모듈 칸 사이 가장 짧은 맨해튼 거리, 같으면 목록 앞 — 결정적). 없으면 null.</summary>
        private static ModuleInstance Nearest(ModuleInstance home, List<ModuleInstance> candidates)
        {
            ModuleInstance best = null;
            int bestDistance = int.MaxValue;
            for (int i = 0; i < candidates.Count; i++)
            {
                int d = Distance(home, candidates[i]);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = candidates[i];
                }
            }
            return best;
        }

        /// <summary>두 모듈 칸 사이 가장 짧은 맨해튼 거리 (같은 모듈 = 0).</summary>
        public static int Distance(ModuleInstance a, ModuleInstance b)
        {
            if (a == null || b == null)
                return int.MaxValue;
            if (a == b)
                return 0;
            int best = int.MaxValue;
            var ca = a.Cells;
            var cb = b.Cells;
            for (int i = 0; i < ca.Count; i++)
                for (int k = 0; k < cb.Count; k++)
                {
                    Vector3Int d = ca[i] - cb[k];
                    int n = Math.Abs(d.x) + Math.Abs(d.y) + Math.Abs(d.z);
                    if (n < best)
                        best = n;
                }
            return best;
        }

        /// <summary>
        /// 그 모듈이 그 직업의 일터가 될 수 있는지 (사용자 결정 2026-12-01): 원예가 = 식량을 만드는 모듈 (<see cref="ProducesFood"/>),
        /// 정비공 = 정비 베이 계통 = 수리 슬롯을 주는 모듈 (<see cref="ModuleData.RepairSlots"/> &gt; 0 — 정비 베이 · 정비 공창 · 비상 대응 센터 · 자재 재생 플랜트 · 조선소 · 자동화 센터 · 드론 정비창 · 수리 사령부 · AI 중추),
        /// 기술자 = 손상 통제실 계통 = 손상 통제 범위가 있는 모듈 (<see cref="ModuleData.ControlRadius"/> &gt; 0 — 손상 통제실 · 비상 대응 센터 · 수리 사령부).
        /// 계통 = 그 기능을 물려받은 모듈 (포탑 계통 = <see cref="ModuleData.IsTurret"/>와 같은 방식 — 레시피 표가 없는 판에서도 같음).
        /// </summary>
        public static bool FitsJob(ModuleData data, ResidentTrait job)
        {
            if (data == null)
                return false;
            switch (job)
            {
                case ResidentTrait.Gardener: return ProducesFood(data);
                case ResidentTrait.Mechanic: return data.RepairSlots > 0;
                case ResidentTrait.Technician: return data.ControlRadius > 0;
                default: return false;
            }
        }

        private static int BitsOf(Resident r)
        {
            int bits = 0;
            if (r.Has(ResidentTrait.Technician))
                bits |= TechnicianBit;
            if (r.Has(ResidentTrait.Gardener))
                bits |= GardenerBit;
            if (r.Has(ResidentTrait.Mechanic))
                bits |= MechanicBit;
            return bits;
        }

        private static int BitOf(ResidentTrait job)
        {
            switch (job)
            {
                case ResidentTrait.Technician: return TechnicianBit;
                case ResidentTrait.Gardener: return GardenerBit;
                case ResidentTrait.Mechanic: return MechanicBit;
                default: return 0;
            }
        }

        /// <summary>그 모듈이 그 직업 몫을 받는지 (일터 자신 또는 일터와 맞닿음, 비율이 0이면 늘 false).</summary>
        public bool Touches(ModuleInstance module, ResidentTrait job)
        {
            int bit = BitOf(job);
            return bit != 0 && module != null && _modules.Count > 0 && _modules.TryGetValue(module, out int bits) && (bits & bit) != 0;
        }

        /// <summary>그 모듈이 그 직업 전문가의 일터인지.</summary>
        public bool IsWorkplace(ModuleInstance module, ResidentTrait job)
        {
            int bit = BitOf(job);
            return bit != 0 && module != null && _workplaces.Count > 0 && _workplaces.TryGetValue(module, out int bits) && (bits & bit) != 0;
        }

        /// <summary>그 모듈이 어느 직업이든 전문가의 일터인지.</summary>
        public bool IsWorkplace(ModuleInstance module) => module != null && _workplaces.Count > 0 && _workplaces.ContainsKey(module);

        /// <summary>그 모듈이 식량을 만드는지 (원예가 일터 · 몫이 붙는 모듈 — ResearchEffects.ProductionMultiplier의 원예가와 같은 판정).</summary>
        public static bool ProducesFood(ModuleData data)
        {
            if (data == null || data.Production == null)
                return false;
            foreach (var p in data.Production)
                if (p.Type == ResourceType.Food && p.Amount > 0f)
                    return true;
            return false;
        }

        /// <summary>원예가 몫: 식량을 만드는 모듈의 생산 배율 (아니면 1).</summary>
        public float FoodScale(ModuleInstance module)
            => Touches(module, ResidentTrait.Gardener) && ProducesFood(module.Data) ? 1f + Share * FoodAbility : 1f;

        /// <summary>정비공 몫: 노후 속도 배율 (아니면 1, 0 아래로 내리지 않음).</summary>
        public float DecayScale(ModuleInstance module)
            => Touches(module, ResidentTrait.Mechanic) ? Math.Max(0f, 1f - Share * DecayAbility) : 1f;

        /// <summary>기술자 몫: 수리 시간 배율 (아니면 1, 0.1 아래로 내리지 않음).</summary>
        public float RepairScale(ModuleInstance module)
            => Touches(module, ResidentTrait.Technician) ? Math.Max(0.1f, 1f - Share * RepairAbility) : 1f;

        /// <summary>그 직업 몫을 실제로 받는 모듈 수 (원예가 = 식량을 만드는 모듈 · 정비공 · 기술자 = 철거할 수 있는 모듈 (노후 · 파손이 있는 모듈 — 코어 뺌), 카드 글).</summary>
        public int CountModules(ResidentTrait job)
        {
            int bit = BitOf(job);
            if (bit == 0 || _modules.Count == 0)
                return 0;
            int n = 0;
            foreach (var pair in _modules)
            {
                if ((pair.Value & bit) == 0 || pair.Key.Data == null)
                    continue;
                if (job == ResidentTrait.Gardener ? ProducesFood(pair.Key.Data) : pair.Key.Data.Removable)
                    n++;
            }
            return n;
        }

        /// <summary>그 직업의 정거장 전체 효과 (마지막으로 센 값).</summary>
        public float AbilityOf(ResidentTrait job)
        {
            switch (job)
            {
                case ResidentTrait.Technician: return RepairAbility;
                case ResidentTrait.Gardener: return FoodAbility;
                case ResidentTrait.Mechanic: return DecayAbility;
                default: return 0f;
            }
        }
    }
}
