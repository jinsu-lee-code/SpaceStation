using System;
using System.Collections.Generic;
using SpaceStation.Core;
using SpaceStation.Data;

namespace SpaceStation.Simulation
{
    /// <summary>
    /// 연구 화면 ⑪-1 전문가 조합 (docs/DESIGN_research_screen.md 2-3 "전문가 조합 | 거주환경 (Lv.5) | 체험: 직함 승진자 3명 | 직업 효과가 맞닿은 모듈에도 50 %", 2026-12-01).
    /// 직함 (선임 · 수석 — <see cref="Resident.Rank"/> 0 이상)이 있는 직업 주민 (기술자 · 원예가 · 정비공 = <see cref="Jobs"/>)의 집과 면이 맞닿은 모듈
    /// (핵심 규칙 4 — 6방향, <see cref="StationGrid.GetNeighborModules(ModuleInstance, List{ModuleInstance})"/>, 집 자신은 뺌)은 그 직업 효과
    /// (정거장 전체 값 = <see cref="ResidentRoster.Ability"/>, 상한 적용)를 비율 (<see cref="ResearchEffects.SpecialistAdjacentShare"/> — 0.5)만큼 더 받음:
    /// - 원예가: 식량을 만드는 모듈의 생산 × (1 + 비율 × 원예가 효과) (<see cref="FoodScale"/> — StationModuleStats)
    /// - 정비공: 노후 속도 × (1 - 비율 × 정비공 효과) (<see cref="DecayScale"/> — DurabilitySystem)
    /// - 기술자: 수리 시간 × (1 - 비율 × 기술자 효과) (<see cref="RepairScale"/> — DamageSystem, 수리를 시작할 때)
    /// 모듈마다 직업당 한 번 (전문가가 여럿 이웃해도 같음). 과학자 = 연구 속도가 정거장 전체 값 하나라 맞닿은 모듈 몫이 없음.
    /// 비율이 0 (연구 전 · 연구 없는 판)이면 아무것도 세지 않고 모든 배율 = 1 (지금 그대로). 상태는 인구 틱마다 다시 셈 (세이브 없음). 순수 C#.
    /// </summary>
    public sealed class SpecialistGuild
    {
        /// <summary>맞닿은 모듈 몫이 있는 직업 (모듈마다 셀 수 있는 효과 — 수리 시간 · 식량 생산 · 노후 속도).</summary>
        public static readonly ResidentTrait[] Jobs = { ResidentTrait.Technician, ResidentTrait.Gardener, ResidentTrait.Mechanic };

        private const int TechnicianBit = 1, GardenerBit = 2, MechanicBit = 4;

        private readonly Dictionary<ModuleInstance, int> _modules = new Dictionary<ModuleInstance, int>();
        private readonly Dictionary<ModuleInstance, int> _homes = new Dictionary<ModuleInstance, int>();
        private readonly List<ModuleInstance> _neighbors = new List<ModuleInstance>();

        /// <summary>지금 비율 (0 = 꺼짐).</summary>
        public float Share { get; private set; }
        /// <summary>마지막으로 센 정거장 전체 직업 효과 (기술자 · 원예가 · 정비공, 비율이 0이면 0).</summary>
        public float RepairAbility { get; private set; }
        public float FoodAbility { get; private set; }
        public float DecayAbility { get; private set; }
        /// <summary>직함이 있는 직업 주민이 사는 집 수.</summary>
        public int ExpertHomes => _homes.Count;
        /// <summary>더 받는 모듈이 하나라도 있는지.</summary>
        public bool Active => Share > 0f && _modules.Count > 0;

        /// <summary>
        /// 다시 셈 (인구 틱마다 · 시뮬레이션 처음). share &lt;= 0이면 비우기만 함 (명단을 읽지 않음).
        /// </summary>
        public void Refresh(StationGrid grid, ResidentRoster roster, float share)
        {
            _modules.Clear();
            _homes.Clear();
            Share = share > 0f ? share : 0f;
            RepairAbility = FoodAbility = DecayAbility = 0f;
            if (Share <= 0f || grid == null || roster == null)
                return;
            RepairAbility = roster.Ability(ResidentTrait.Technician);
            FoodAbility = roster.Ability(ResidentTrait.Gardener);
            DecayAbility = roster.Ability(ResidentTrait.Mechanic);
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
            foreach (var pair in _homes)
            {
                grid.GetNeighborModules(pair.Key, _neighbors);
                for (int i = 0; i < _neighbors.Count; i++)
                {
                    var n = _neighbors[i];
                    _modules[n] = (_modules.TryGetValue(n, out int b) ? b : 0) | pair.Value;
                }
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

        /// <summary>그 모듈이 그 직업 전문가의 집과 맞닿았는지 (비율이 0이면 늘 false).</summary>
        public bool Touches(ModuleInstance module, ResidentTrait job)
        {
            int bit = BitOf(job);
            return bit != 0 && module != null && _modules.Count > 0 && _modules.TryGetValue(module, out int bits) && (bits & bit) != 0;
        }

        /// <summary>그 모듈이 식량을 만드는지 (원예가 몫이 붙는 모듈 — ResearchEffects.ProductionMultiplier의 원예가와 같은 판정).</summary>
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

        /// <summary>그 직업 몫을 실제로 받는 모듈 수 (원예가 = 식량을 만드는 모듈만 — 카드 글).</summary>
        public int CountModules(ResidentTrait job)
        {
            int bit = BitOf(job);
            if (bit == 0 || _modules.Count == 0)
                return 0;
            int n = 0;
            foreach (var pair in _modules)
                if ((pair.Value & bit) != 0 && (job != ResidentTrait.Gardener || ProducesFood(pair.Key.Data)))
                    n++;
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
