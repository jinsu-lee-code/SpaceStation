using System;
using System.Collections.Generic;
using SpaceStation.Core;
using SpaceStation.Data;

namespace SpaceStation.Simulation
{
    /// <summary>
    /// 12-0b (StationSimulation에서 분리): 모듈 상태에서 나오는 파생값 — 활성 모듈 · 생산/소비 배율 수집, 가동률 · 효율,
    /// 실제 수용 인구, 수리 슬롯, 회전 링 증가 배율, 거주자 요구 → 만족도 상한.
    /// </summary>
    internal sealed class StationModuleStats
    {
        private readonly StationSimulation _sim;
        private readonly List<ModuleData> _activeModules = new List<ModuleData>();
        private readonly List<ModuleInstance> _activeInstances = new List<ModuleInstance>(); // 연구 화면 ⑩-4 전력 배분이 번호로 모듈을 찾음 (같은 순서)
        private readonly List<float> _productionMultipliers = new List<float>();
        private readonly List<float> _consumptionMultipliers = new List<float>();
        private readonly List<float> _powerMultipliers = new List<float>();
        private readonly List<ResidentNeed> _activeNeeds = new List<ResidentNeed>();

        public StationModuleStats(StationSimulation sim) => _sim = sim;

        public IReadOnlyList<ModuleData> ActiveModules => _activeModules;
        /// <summary>활성 모듈 (<see cref="ActiveModules"/>와 같은 순서 · 길이) — ⑩-4 전력 배분.</summary>
        public IReadOnlyList<ModuleInstance> ActiveInstances => _activeInstances;
        public IReadOnlyList<float> ProductionMultipliers => _productionMultipliers;
        public IReadOnlyList<float> ConsumptionMultipliers => _consumptionMultipliers;
        /// <summary>CONNECT A10 모듈별 전력 소비 배율 (온기 = 난방 전력 ↓).</summary>
        public IReadOnlyList<float> PowerMultipliers => _powerMultipliers;
        public IReadOnlyList<ResidentNeed> ActiveNeeds => _activeNeeds;

        /// <summary>활성 모듈의 실제 수용 인구 (인접 가감 포함, 비활성 0). 4-9 주민 배분용.</summary>
        public float EffectiveHousing(ModuleInstance module)
        {
            if (module.Data == null || module.Data.HousingCapacity <= 0 || !_sim.IsRunning(module))
                return 0f;
            int housing = _sim.Effects.Housing(module.Data); // 거주 연구 +N
            return housing + Math.Max(-housing, _sim.Adjacency.GetHousingBonus(module));
        }

        public void RefreshNeeds()
        {
            var progression = _sim.Progression;
            _activeNeeds.Clear();
            if (_sim.Chapters != null)
                _sim.Chapters.CollectNeeds(_activeNeeds); // 13-1 장 틀: 지금 장까지 누적
            for (int i = 0; _sim.Chapters == null && i <= progression.GradeIndex; i++)
            {
                foreach (var need in progression.GetGrade(i).NewNeeds)
                {
                    if (need != ResidentNeed.None && !_activeNeeds.Contains(need))
                        _activeNeeds.Add(need);
                }
            }
            _sim.Needs.Evaluate(_sim.Grid, _sim.Resources.Population, _activeNeeds);
            // Phase 10: 주민 특성 보정은 요구·연구를 반영한 상한에 더함 (0~100)
            float mood = _sim.Residents != null ? _sim.Residents.MoodTotal : 0f;
            float policy = _sim.Effects.Policy(PolicyStat.SatisfactionCap) // 12-3c 정책 · 사회 위기
                           + (_sim.SatisfactionCapBonus != null ? _sim.SatisfactionCapBonus() : 0f); // CONNECT_1121 7번 ④ 판이 더하는 상한 (엔드리스 상징 모듈)
            if (_sim.LandmarkEvents != null && _sim.LandmarkEvents.CapBonus > 0f)
                policy += _sim.LandmarkEvents.CapBonus; // 연구 화면 ⑩-8 정거장 행사 동안 상한 + (행사가 없으면 더하지 않음 = 지금 계산 그대로)
            _sim.Population.SatisfactionCap = Math.Max(0f, Math.Min(PopulationSimulation.MaxSatisfaction, _sim.Needs.SatisfactionCap + mood + policy));
            _sim.Population.GrowthIntervalMultiplier = GrowthIntervalMultiplier() * _sim.Effects.Policy(PolicyStat.GrowthInterval) * _sim.GrowthIntervalScale;
        }

        /// <summary>
        /// 8-4 회전 링: 가동 중인(활성·정상) 모듈 중 가장 강한 인구 증가 간격 배율 (중첩 없음).
        /// 배율 = 1 − (1 − 값) × 가동률. 없으면 1.
        /// </summary>
        public float GrowthIntervalMultiplier()
        {
            float best = 1f;
            foreach (var m in _sim.Grid.Modules)
            {
                var data = m.Data;
                if (data == null || data.GrowthIntervalMultiplier >= 1f)
                    continue;
                float s = Strength(m);
                if (s <= 0f)
                    continue;
                float value = 1f - (1f - data.GrowthIntervalMultiplier) * s;
                if (value < best)
                    best = value;
            }
            return best;
        }

        /// <summary>
        /// 방어·서비스 모듈 가동률 (4-8, 4-9): 비활성·파손이면 0, 아니면 전력 효율(전력을 쓰는 경우) × 내구도 효율.
        /// </summary>
        public float Strength(ModuleInstance defender)
        {
            if (defender.Data == null || !_sim.IsRunning(defender) || _sim.Damage.IsDamaged(defender) || _sim.IsHalted(defender) || _sim.IsPowerShed(defender)
                || _sim.IsEventResting(defender))
                return 0f; // 12-3: 합성 중 재료도 가동 정지 · 연구 화면 ⑩-4 전력 배분으로 꺼짐 · ⑩-8 정거장 행사로 쉼
            float power = 1f;
            foreach (var c in defender.Data.Consumption)
            {
                if (c.Type == ResourceType.Power && c.Amount > 0f)
                    power = _sim.Resources.PowerEfficiency;
            }
            return power * _sim.Durability.GetEfficiency(defender) * _sim.StrengthScaleOf(defender); // CONNECT_1121 7번 ③ 판이 정하는 가동률 (엔드리스 공급 사슬)
        }

        /// <summary>
        /// 7-1: 모듈 자체 효율 (선택 테두리·패널 색). 비활성 0.
        /// 방어·서비스 모듈은 가동률(파손 시 0), 나머지는 자원 틱과 같은 최종 생산 배율
        /// = 전력 효율(전력을 쓰는 경우) × 파손 × 내구도 × 인접 × 생산 연구.
        /// 낮/밤·태양 폭풍처럼 정거장 전체에 걸리는 배율은 모듈 탓이 아니므로 제외한다.
        /// </summary>
        public float Efficiency(ModuleInstance module)
        {
            if (module == null || module.Data == null || !_sim.IsRunning(module))
                return 0f;
            if (module.Data.IsDefense || module.Data.IsService)
                return Strength(module);
            if (_sim.IsHalted(module) || _sim.IsPowerShed(module) || _sim.IsEventResting(module)) // ⑩-4 전력 배분으로 꺼짐 · ⑩-8 정거장 행사로 쉼 = 0
                return 0f;
            float power = 1f;
            foreach (var c in module.Data.Consumption)
            {
                if (c.Type == ResourceType.Power && c.Amount > 0f)
                    power = _sim.Resources.PowerEfficiency;
            }
            return power * _sim.Damage.GetProductionMultiplier(module) * _sim.Durability.GetEfficiency(module) * _sim.Incidents.ProductionMultiplier(module)
                   * _sim.Adjacency.GetProductionMultiplier(module) * _sim.Effects.ProductionMultiplier(module.Data) * _sim.HeatMultiplier(module)
                   * _sim.ProductionScaleOf(module) // CONNECT_1121 M3 판이 정하는 배율 (엔드리스 광맥)
                   * _sim.Specialists.FoodScale(module); // 연구 화면 ⑪-1 전문가 조합 (원예가 일터 둘레 식량 모듈, 없으면 1)
        }

        public void RefreshCapacities()
        {
            CollectActiveModules();
            _sim.Resources.RefreshCapacities(_activeModules);
        }

        /// <summary>12-5 가동 중인 센서 어레이의 예보 시간 증가 합 (상한 적용).</summary>
        public float SensorWarningBonus { get; private set; }
        /// <summary>12-5 가동 중인 여객 도킹 포트 수.</summary>
        public int ImmigrationPorts { get; private set; }

        /// <summary>CONNECT A8 유입 ← 주거: 가동 중인 여객 포트마다 인접 승객 + (그리드 순서 — 이민선이 차례로 들름).</summary>
        public IReadOnlyList<float> PortPassengerBonus => _portBonus;
        private readonly List<float> _portBonus = new List<float>();
        /// <summary>CONNECT A8 검역 ← 유입: 가동 중인 검역 모듈 가운데 가장 센 역병 유입 배율 (없으면 1).</summary>
        public float PlagueChanceScale { get; private set; } = 1f;
        /// <summary>CONNECT A8 행정 ← 중심: 가동 중인 행정 모듈 가운데 가장 센 정책 대기 배율 (없으면 1).</summary>
        public float PolicyDelayScale { get; private set; } = 1f;
        /// <summary>CONNECT A8 통신 ← 감지: 가동 중인 통신 모듈 가운데 가장 센 해독 속도 배율 (없으면 1).</summary>
        public float DecodeSpeedScale { get; private set; } = 1f;

        public void CollectActiveModules()
        {
            _activeModules.Clear();
            _activeInstances.Clear();
            _productionMultipliers.Clear();
            _consumptionMultipliers.Clear();
            _powerMultipliers.Clear();
            int extraHousing = 0;
            int labSlots = 0;
            float sensor = 0f, dataCenter = 0f;
            int ports = 0;
            // CONNECT A14-2 정거장 전체로 모으는 인접 효과
            var adjacency = _sim.Adjacency;
            float extraBattery = 0f, adjacencyResearch = 0f, plague = 1f, policy = 1f, decode = 1f;
            _portBonus.Clear();
            foreach (var module in _sim.Grid.Modules)
            {
                if (module.Data == null || !_sim.IsRunning(module))
                    continue;
                _activeModules.Add(module.Data);
                _activeInstances.Add(module);
                bool halted = _sim.IsHalted(module); // 12-3 합성 중: 수리 중처럼 생산 0 (소비 · 수용 · 저장은 유지)
                bool resting = _sim.IsEventResting(module); // 연구 화면 ⑩-8 정거장 행사로 쉼: 합성 중과 같이 생산 0 (소비 · 수용 · 저장은 유지)
                bool off = halted || resting || _sim.IsPowerShed(module); // ⑩-4 전력 배분으로 꺼짐 (지난 틱 판단 — 생산 · 소비는 자원 틱이 이번 판단으로 뺌): 연구소 · 센서 · 포트 등도 멈춤
                // 파손 배율 × 내구도 효율 × 인접 효과 × 생산 연구 (BALANCE 1번: 곱셈)
                _productionMultipliers.Add(halted || resting ? 0f : _sim.Damage.GetProductionMultiplier(module) * _sim.Durability.GetEfficiency(module) * _sim.Incidents.ProductionMultiplier(module)
                                           * _sim.Adjacency.GetProductionMultiplier(module) * _sim.Effects.ProductionMultiplier(module.Data)
                                           * _sim.HeatMultiplier(module) // 12-3c 과열
                                           * _sim.ProductionScaleOf(module) // CONNECT_1121 M3 판이 정하는 배율 (엔드리스 광맥)
                                           * _sim.Specialists.FoodScale(module)); // 연구 화면 ⑪-1 전문가 조합 (원예가 일터 둘레 식량 모듈, 없으면 1)
                if (module.Data.ResearchSlots > 0 && !_sim.Damage.IsDamaged(module) && !off)
                    labSlots += module.Data.ResearchSlots; // 연결되고 파손되지 않은 연구소만
                if (!_sim.Damage.IsDamaged(module) && !off)
                {
                    sensor += module.Data.WarningBonus;            // 12-5 센서 어레이
                    dataCenter += module.Data.ResearchSpeedBonus * _sim.StrengthScaleOf(module);  // 12-5 데이터 센터 (7번 ③ 공급 사슬 가동률)
                    if (module.Data.ImmigrationPort)
                    {
                        ports++;                                    // 12-5 여객 도킹 포트
                        _portBonus.Add(adjacency.Addend(module, AdjacencyEffect.Passengers));
                    }
                    adjacencyResearch += adjacency.Addend(module, AdjacencyEffect.ResearchSpeed);
                    if (module.Data.Serves(ResidentNeed.Quarantine))
                        plague = Math.Min(plague, adjacency.Multiplier(module, AdjacencyEffect.PlagueChance));
                    if (module.Data.Serves(ResidentNeed.Administration))
                        policy = Math.Min(policy, adjacency.Multiplier(module, AdjacencyEffect.PolicyDelay));
                    if (module.Data.RelayPower > 0)
                        decode = Math.Max(decode, adjacency.Multiplier(module, AdjacencyEffect.DecodeSpeed));
                }
                if (module.Data.BatteryRate > 0f)
                    extraBattery += module.Data.BatteryRate * (adjacency.Multiplier(module, AdjacencyEffect.ChargeRate) - 1f);
                _consumptionMultipliers.Add(_sim.Adjacency.GetConsumptionMultiplier(module));
                _powerMultipliers.Add(_sim.Heat != null ? _sim.Heat.PowerDemandMultiplier(module) : 1f); // CONNECT A10 온기
                // 인접 수용 인구 가감 (모듈 자체 수용 인구 아래로는 내려가지 않음)
                extraHousing += Math.Max(-module.Data.HousingCapacity, _sim.Adjacency.GetHousingBonus(module));
            }
            _sim.Resources.ExtraHousing = extraHousing;
            _sim.Resources.ExtraBatteryRate = extraBattery;
            _sim.Effects.AdjacencyResearchBonus = adjacencyResearch;
            PlagueChanceScale = plague;
            PolicyDelayScale = policy;
            DecodeSpeedScale = decode;
            _sim.Research.LabSlots = labSlots;
            SensorWarningBonus = Math.Min(sensor, _sim.Balance.SensorWarningCap);
            _sim.Effects.DataCenterResearchBonus = dataCenter;
            ImmigrationPorts = ports;
            RefreshRepairCapacity(); // 연결·파손 상태 반영 (4-6)
        }

        /// <summary>동시 수리 슬롯 = 기본(코어) + 활성이고 파손되지 않은 정비 베이의 슬롯 합 (BALANCE 17번).</summary>
        public int CountRepairSlots()
        {
            int slots = _sim.Balance.BaseRepairSlots;
            foreach (var module in _sim.Grid.Modules)
            {
                if (module.Data == null || module.Data.RepairSlots <= 0)
                    continue;
                if (_sim.IsRunning(module) && !_sim.Damage.IsDamaged(module) && !_sim.IsHalted(module) && !_sim.IsPowerShed(module)
                    && !_sim.IsEventResting(module)) // ⑩-4 꺼진 정비 베이 · ⑩-8 정거장 행사로 쉬는 드론 정비창 = 슬롯 없음
                    slots += (int)Math.Floor(module.Data.RepairSlots * _sim.StrengthScaleOf(module) + 1e-4f); // 7번 ③ 공급 사슬 가동률 (판이 안 정하면 1)
            }
            return slots;
        }

        public void RefreshRepairCapacity() => _sim.Damage.RepairCapacity = CountRepairSlots();
    }
}
