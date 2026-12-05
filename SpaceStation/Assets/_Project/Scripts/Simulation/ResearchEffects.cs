using System;
using System.Collections.Generic;
using SpaceStation.Data;

namespace SpaceStation.Simulation
{
    /// <summary>
    /// Phase 6 연구 효과의 현재값. 각 시스템은 밸런스 값 대신 여기서 읽는다 (RESEARCH.md 6번 "조회 지점").
    /// 연구가 하나도 없으면 모든 값이 밸런스 에셋과 같아 기존 결과가 그대로다.
    /// 값은 완료한 레벨 표에서 다시 계산된다 (<see cref="Recalculate"/>).
    /// </summary>
    public sealed class ResearchEffects
    {
        private readonly BalanceConfig _config;
        private readonly Dictionary<ResearchStat, float> _values = new Dictionary<ResearchStat, float>();

        /// <summary>값이 바뀐 뒤 (인접·용량 등 캐시를 다시 계산해야 하는 쪽이 구독).</summary>
        public event Action Changed;

        public ResearchEffects(BalanceConfig config)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
        }

        // Phase 10 주민 특성 보정 (StationSimulation이 매 틱 명단에서 갱신, 명단이 없으면 1)
        public float TraitRepairMultiplier { get; set; } = 1f;       // 기술자
        public float TraitDecayMultiplier { get; set; } = 1f;        // 정비공
        public float TraitFoodProductionMultiplier { get; set; } = 1f; // 원예가
        public float TraitResearchSpeedMultiplier { get; set; } = 1f;  // 과학자
        public float TraitSynthesisSpeedMultiplier { get; set; } = 1f; // 손재주 (M-50)
        public float TraitHeatRemovalMultiplier { get; set; } = 1f;    // 방열 (M-120)
        public float TraitCalmMultiplier { get; set; } = 1f;           // 달램 (M-127)
        public float TraitInterceptMultiplier { get; set; } = 1f;      // 요격 눈 (서사판 고양이)

        // 12-3c 국가급 정책 · 사회 위기 일시 효과 (PolicySystem이 바꿀 때 갱신, 없으면 모두 중립 = 기존 결과 그대로)
        private readonly float[] _policy = NeutralPolicy();

        private static float[] NeutralPolicy()
        {
            var a = new float[PolicyStats.Count];
            for (int i = 0; i < a.Length; i++)
                a[i] = PolicyStats.Neutral((PolicyStat)i);
            return a;
        }

        public float Policy(PolicyStat stat) => _policy[(int)stat];

        internal void SetPolicy(float[] values)
        {
            Array.Copy(values, _policy, _policy.Length);
        }

        public float RepairCostRate => Get(ResearchStat.RepairCostRate, _config.RepairCostRate);
        public float RepairDuration => Math.Max(0.1f, Get(ResearchStat.RepairDuration, _config.RepairDuration) * TraitRepairMultiplier / Math.Max(0.01f, Policy(PolicyStat.RepairSpeed)));
        public float DecayMultiplier => Get(ResearchStat.DecayMultiplier, 1f) * TraitDecayMultiplier * Policy(PolicyStat.Decay);
        /// <summary>연구 진행 배율 (과학자 × 정책).</summary>
        public float ResearchSpeedMultiplier => TraitResearchSpeedMultiplier * Policy(PolicyStat.ResearchSpeed) * (1f + DataCenterResearchBonus + AdjacencyResearchBonus);

        /// <summary>CONNECT A8 연구 ← 연산 · 정숙 ← 소음원 · 정숙 ← 녹지: 가동 중인 모듈의 인접 연구 속도 합 (StationModuleStats가 매 틱 갱신).</summary>
        public float AdjacencyResearchBonus { get; set; }
        /// <summary>M-50 합성 진행 배율 (손재주 — 1.2면 합성 시간이 1/1.2).</summary>
        public float SynthesisSpeedMultiplier => Math.Max(0.01f, TraitSynthesisSpeedMultiplier);
        /// <summary>M-120 방열판 효율 배율 (방열 — 1.1이면 방열량 +10%).</summary>
        public float HeatRemovalMultiplier => Math.Max(0f, TraitHeatRemovalMultiplier);

        /// <summary>12-5 가동 중인 데이터 센터의 연구 속도 증가 합 (0.1 = +10%). StationModuleStats가 매 틱 갱신.</summary>
        public float DataCenterResearchBonus { get; set; }
        public float DurabilityEfficiencyFloor => Get(ResearchStat.DurabilityEfficiencyFloor, 0f);
        /// <summary>
        /// 재건축 순비용 배율 = 레벨 값 (유지보수 연구) + 연구 화면 ⑧ 자재 회수 (<see cref="RebuildCostExtra"/>, -0.1 = 원래 비용의 10%p 덜, 사용자 결정 2026-11-30 "더하기").
        /// 0 아래로 내리지 않음. 자재 회수가 없으면 레벨 값 그대로.
        /// </summary>
        public float RebuildCostMultiplier
        {
            get
            {
                float m = RebuildCostBase;
                float extra = RebuildCostExtra;
                return extra != 0f ? Math.Max(0f, m + extra) : m;
            }
        }
        /// <summary>자재 회수를 더하기 전 재건축 순비용 배율 (레벨 값).</summary>
        public float RebuildCostBase => Get(ResearchStat.RebuildCostMultiplier, 1f);
        public int DefenseRadiusBonus => (int)Math.Round(Get(ResearchStat.DefenseRadiusBonus, 0f));
        public float HitImmunityChance => Get(ResearchStat.HitImmunityChance, 0f);
        public float RicochetChance => Get(ResearchStat.RicochetChance, _config.ShieldRicochetChance);
        /// <summary>포탑 격추 확률 배율 = 연구 × 요격 눈 (상한 <see cref="TurretMaxIntercept"/>은 그대로).</summary>
        public float TurretInterceptMultiplier => Get(ResearchStat.TurretInterceptMultiplier, 1f) * TraitInterceptMultiplier;
        public float TurretMaxIntercept => Get(ResearchStat.TurretMaxIntercept, _config.TurretMaxIntercept);
        /// <summary>운석·태양 폭풍을 몇 초 전에 알리는지 (0 = 경보 없음). 방어 레벨 값만 — 실제 경보 시간은 <see cref="EarlyWarningLead"/>.</summary>
        public float EarlyWarningSeconds => Math.Max(0f, Get(ResearchStat.EarlyWarningSeconds, 0f));
        /// <summary>
        /// 연구 화면 ⑧ 궤도 감시: 지금 경보에 더해지는 초. 예보 (방어 레벨 <see cref="EarlyWarningSeconds"/>)가 있을 때만 — 없으면 0
        /// (사용자 결정 2026-11-30 "예보가 있을 때만 +20초"). 유성우 · 포격 예보 (센서 어레이)에는 더하지 않음.
        /// </summary>
        public float EarlyWarningExtra => EarlyWarningSeconds > 0f ? Math.Max(0f, Get(ResearchStat.EarlyWarningExtra, 0f)) : 0f;
        /// <summary>운석 · 태양 폭풍 경보 시간 (초, 0 = 경보 없음) = 방어 레벨 값 + 궤도 감시 (<see cref="EarlyWarningExtra"/>). 궤도 감시가 없으면 레벨 값 그대로.</summary>
        public float EarlyWarningLead => EarlyWarningSeconds + EarlyWarningExtra;
        /// <summary>경보 중인 운석의 대상 모듈을 미리 정해 보여주는지.</summary>
        public bool MeteorTargetPreview => Get(ResearchStat.MeteorTargetPreview, 0f) > 0.5f;
        public float LifeSupportProductionMultiplier => Get(ResearchStat.LifeSupportProductionMultiplier, 1f);
        public float AdjacencyBonusBoost => Get(ResearchStat.AdjacencyBonusBoost, 0f);
        public float MiningBonus => Get(ResearchStat.MiningBonus, 0f);
        public float MinPowerEfficiency => Get(ResearchStat.MinPowerEfficiency, _config.MinPowerEfficiency);
        public float SolarMultiplier => Get(ResearchStat.SolarMultiplier, 1f);
        public float BatteryMultiplier => Get(ResearchStat.BatteryMultiplier, 1f);
        public float SatisfactionCapBonus => Get(ResearchStat.SatisfactionCapBonus, 0f);
        public int ServiceRadiusBonus => (int)Math.Round(Get(ResearchStat.ServiceRadiusBonus, 0f));
        public int HousingBonus => (int)Math.Round(Get(ResearchStat.HousingBonus, 0f));
        public float BuildCostMultiplier => Get(ResearchStat.BuildCostMultiplier, 1f);
        /// <summary>
        /// 철거 환급률 = 레벨 값 (건설 연구) + 연구 화면 ⑧ 자재 회수 (<see cref="DemolishRefundExtra"/>, 사용자 결정 2026-11-30 "더하기").
        /// 더한 값은 판 설정 상한 (<see cref="BalanceConfig.DemolishRefundCap"/>)까지만, 레벨 값보다 내리지는 않음. 자재 회수가 없으면 레벨 값 그대로.
        /// </summary>
        public float DemolishRefundRate
        {
            get
            {
                float rate = DemolishRefundBase;
                float extra = DemolishRefundExtra;
                return extra > 0f ? Math.Max(rate, Math.Min(_config.DemolishRefundCap, rate + extra)) : rate;
            }
        }
        /// <summary>자재 회수를 더하기 전 철거 환급률 (레벨 값, 안내 글이 늘어난 몫을 보일 때).</summary>
        public float DemolishRefundBase => Get(ResearchStat.DemolishRefundRate, _config.DemolishRefundRate);
        public float StorageBonusAdd => Get(ResearchStat.StorageBonusAdd, 0f);
        /// <summary>자동 정비·재건축·일괄 정비 개방 (자동화 연구).</summary>
        public bool MaintenanceAutomation => Get(ResearchStat.MaintenanceAutomation, 0f) > 0.5f;
        // 12-4 연계 연구 (필요한 상위 모듈이 가동 중일 때만, ResearchExpansionSystem이 넣음)
        /// <summary>주민 산소 · 물 소비 배율 (폐쇄 순환).</summary>
        public float ResidentLifeConsumption => Get(ResearchStat.ResidentLifeConsumption, 1f);
        /// <summary>통신 세기 +N (심우주 청취).</summary>
        public int RelayPowerBonus => (int)Math.Round(Get(ResearchStat.RelayPowerBonus, 0f));
        /// <summary>의료 · 여가 반경 +칸 (공공 복지, 레벨 효과에 더함).</summary>
        public int ServiceRadiusExtra => (int)Math.Round(Get(ResearchStat.ServiceRadiusExtra, 0f));
        /// <summary>M-127 모듈 발열 배율 (냉각 순환).</summary>
        public float HeatOutputMultiplier => Math.Max(0f, Get(ResearchStat.HeatOutputMultiplier, 1f));
        /// <summary>M-127 치안 모듈 반경 +칸 (공동 순찰).</summary>
        public int SecurityRadiusExtra => (int)Math.Round(Get(ResearchStat.SecurityRadiusExtra, 0f));
        /// <summary>M-127 긴장도 가라앉음 분당 +N (긴장도를 쓰는 판만 읽음).</summary>
        public float TensionCalmBonus => Get(ResearchStat.TensionCalmBonus, 0f);

        // 연구 화면 ⑧ 연계 연구 첫 묶음 (2026-11-30, docs/DESIGN_research_screen.md 2-3 · 2-7 "연계 (더하기 전용)") — 레벨이 정하지 않는 새 값이라 Get이 가리지 않음.
        // 읽는 곳: 탐광 = OreVeinSystem.RespawnDelay (타이쿤) · 비상 연결 = StationSimulation.IsRunning · 자재 회수 = 위 DemolishRefundRate · RebuildCostMultiplier ·
        //   궤도 감시 = 위 EarlyWarningLead (StationSimulation 이벤트 단계) · 상담 창구 = ResidentRoster.ComplaintOf (주민 명단). 켜지지 않으면 모두 지금 값 그대로.
        /// <summary>광맥을 다 캔 뒤 새 신호까지 (초, 탐광). baseDelay = 판 설정값, 연계는 줄이기만 함 (늘리지 않음).</summary>
        public float VeinRespawnDelay(float baseDelay) => Math.Max(0f, Math.Min(baseDelay, Get(ResearchStat.VeinRespawnDelay, baseDelay)));
        /// <summary>가지가 끊겨도 끊긴 쪽 모듈이 가동을 이어 가는 시간 (초, 비상 연결). 0 = 끊기면 바로 멈춤 (지금 그대로).</summary>
        public float DisconnectGrace => Math.Max(0f, Get(ResearchStat.DisconnectGrace, 0f));
        /// <summary>철거 환급률에 더하는 몫 (0.1 = +10%p, 자재 회수). 상한은 <see cref="DemolishRefundRate"/>가 판 설정에서.</summary>
        public float DemolishRefundExtra => Math.Max(0f, Get(ResearchStat.DemolishRefundExtra, 0f));
        /// <summary>재건축 순비용 배율에 더하는 몫 (-0.1 = 10%p 덜, 자재 회수). 0이면 없음.</summary>
        public float RebuildCostExtra => Get(ResearchStat.RebuildCostExtra, 0f);
        /// <summary>주민 명단에 불만 원인 아이콘을 보이는지 (상담 창구).</summary>
        public bool ResidentComplaintCause => Get(ResearchStat.ResidentComplaintCause, 0f) > 0.5f;
        /// <summary>방 상태 화면에 다음 사고 종류 + 남은 시간을 보이는지 (사고 대응 훈련 — ⑩-2 2026-11-30 읽는 곳 = InteriorStatusScreens · InteriorIncidentRules.ForecastOn, 보이기만).</summary>
        public bool IncidentForecast => Get(ResearchStat.IncidentForecast, 0f) > 0.5f;
        /// <summary>
        /// 바깥에서 원격 현장 수리를 쓸 수 있는지 (현장 교범 — ⑩-6 2026-11-30, 해 봄형 연계라 익히면 늘 켜짐). 읽는 곳 = RemoteRepairSystem (모듈 정보 창 단추 · 연계 카드).
        /// 꺼짐 = 1인칭 현장 수리만 (지금 그대로).
        /// </summary>
        public bool RemoteFieldRepair => Get(ResearchStat.RemoteFieldRepair, 0f) > 0.5f;

        // 연구 화면 ⑨ 자동화 줄 (2026-11-30, 설계 2-5) — 자동화 줄 연계 연구만 정하는 새 값 (모듈 가동형이라 그 모듈이 가동 중일 때만 들어옴).
        // 읽는 곳 = AutomationSystem (규칙 칸 · 자동 수리). 켜지지 않으면 모두 0 = 지금 그대로 (정비 규칙 하나 · 자동 수리 없음).
        /// <summary>정비 규칙 칸에 더하는 수 (정비 규칙 확장 = +2 → 1 → 3).</summary>
        public int AutomationRuleSlots => Math.Max(0, (int)Math.Round(Get(ResearchStat.AutomationRuleSlots, 0f)));
        /// <summary>파손을 수리 대기열에 저절로 등록하는지 (자동 수리).</summary>
        public bool AutoRepair => Get(ResearchStat.AutoRepair, 0f) > 0.5f;
        /// <summary>연구 대기열 칸 수 (학습 경로 — ⑩-1 2026-11-30 읽는 곳 = AutomationSystem.ResearchQueue, AI 중추 가동 중일 때만 들어옴).</summary>
        public int ResearchQueueSlots => Math.Max(0, (int)Math.Round(Get(ResearchStat.ResearchQueueSlots, 0f)));
        /// <summary>
        /// 수리 순서 규칙을 쓰는지 (수리 순서 — ⑩-3 2026-11-30, 해 봄형 연계라 익히면 늘 켜짐). 읽는 곳 = AutomationSystem (수리 대기열 다음 차례 · 자동 수리 순서).
        /// 꺼짐 = 대기열은 들어온 순서 · 자동 수리는 파괴까지 남은 시간 순 (지금 그대로).
        /// </summary>
        public bool RepairPriorityRules => Get(ResearchStat.RepairPriorityRules, 0f) > 0.5f;
        /// <summary>
        /// 이민선 예보에 승객 수 · 특성까지 + 도착 전 알림 카드 (정시 운행 — ⑩-5 2026-11-30, 해 봄형 연계라 익히면 늘 켜짐). 읽는 곳 = ImmigrationForecast · ImmigrationSystem (알림).
        /// 꺼짐 = 무료 몫 (판 데이터 등급부터 남은 시간만) 또는 없음 (지금 그대로).
        /// </summary>
        public bool ImmigrationForecast => Get(ResearchStat.ImmigrationForecast, 0f) > 0.5f;
        /// <summary>
        /// 방어 목표 규칙을 쓰는지 (요격 교범 — ⑩-7 2026-11-30, 해 봄형 연계라 익히면 늘 켜짐). 읽는 곳 = DefensePriority (습격 반격 대상 · 튕김 · 장갑 격벽 끌어오기 차례) · DefensePrioritySystem.
        /// 꺼짐 = 반격은 살아 있는 첫 함선 · 기함은 파츠 무작위, 튕김 · 끌어오기는 지금 그대로.
        /// </summary>
        public bool DefensePriorityRules => Get(ResearchStat.DefensePriorityRules, 0f) > 0.5f;
        /// <summary>
        /// 명소 모듈에서 정거장 행사를 열 수 있는지 (명소 등록 — ⑩-8 2026-11-30, 해 봄형 연계라 익히면 늘 켜짐). 읽는 곳 = LandmarkEventSystem (정보 창 단추 · 연계 카드).
        /// 꺼짐 = 행사 없음 (지금 그대로).
        /// </summary>
        public bool StationEvents => Get(ResearchStat.StationEvents, 0f) > 0.5f;
        /// <summary>
        /// 타 본 탈것 모듈 종류마다 이민선 승객 +N (명소 등록 — ⑩-8 2026-11-30, 해 봄형 연계라 익히면 늘 켜짐). 읽는 곳 = LandmarkEventSystem.RidePassengers (ImmigrationSystem.PassengersFor).
        /// 0 = 지금 그대로.
        /// </summary>
        public float ImmigrantPerRide => Math.Max(0f, Get(ResearchStat.ImmigrantPerRide, 0f));
        /// <summary>
        /// 화물 터미널 화물선 간격 배율 (항로 개설 — ⑪-1 2026-12-01, 모듈 가동형이라 통신 중계소가 그 수만큼 가동 중일 때만 들어옴). 읽는 곳 = CargoSystem (간격 · 금속 차례의 양).
        /// 줄이기만 함 (0.1 ~ 1). 1 = 지금 그대로.
        /// </summary>
        public float CargoIntervalMultiplier => Math.Max(0.1f, Math.Min(1f, Get(ResearchStat.CargoIntervalMultiplier, 1f)));
        /// <summary>
        /// 전문가 조합 (⑪-1 2026-12-01, 체험형 연계라 익히면 늘 켜짐): 직함이 있는 직업 주민의 일터 (집에서 가장 가까운 맞는 모듈) 자신과 면이 맞닿은 모듈이 그 직업 효과를 이 비율만큼 더 받음 (0.5 = 50 %). 읽는 곳 = SpecialistGuild.
        /// 0 = 지금 그대로.
        /// </summary>
        public float SpecialistAdjacentShare => Math.Max(0f, Get(ResearchStat.SpecialistAdjacentShare, 0f));

        // 연구 화면 ① 통합 연구 (다리) 층: 다리만 정하는 새 값을 따로 읽는다 (Get과 달리 레벨 · 연계 값에 가려지지 않음).
        // ⑥ 읽는 곳: 원거리 채굴 = OreVeinSystem (타이쿤) · 열 회수 = HeatSystem.WarmMax · 피해 통제 = DamageSystem.Damage · StationEventEffects.HandleSpreadDue.
        // ⑦ 읽는 곳: 부하 분산 = HeatSystem.GridRange · 대피 훈련 = EvacuationSystem (+ PopulationSimulation.OvercrowdingAllowance) · 구역 계획 = NeedsSystem (ServiceRelay) ·
        //   외곽 설계 = GrowthThreatSystem.Refresh (타이쿤). 전력 배분 자동 (PowerPriorityAuto) = PowerPrioritySystem (⑩-4 — 차례대로 끄기를 고른 판에서 미리 끔).
        // 그 값을 준 다리의 효과 규칙 (BridgeResearchData.RequiredRule)이 닫혀 있으면 읽는 그 순간 지금 값 (GetBridge). 다리가 없으면 모두 지금 값 그대로.
        /// <summary>채굴 도킹이 광맥에 닿는 거리 +칸 (원거리 채굴, 0 = 면으로 맞닿아야 함).</summary>
        public int OreVeinReach => Math.Max(0, (int)Math.Round(GetBridge(ResearchStat.OreVeinReach, 0f)));
        /// <summary>온기 구간 위 끝 (열 회수). baseMax = 판 설정값, 다리는 올리기만 함.</summary>
        public float WarmRangeMax(float baseMax) => Math.Max(baseMax, GetBridge(ResearchStat.WarmRangeMax, baseMax));
        /// <summary>배전 범위 +칸 (부하 분산).</summary>
        public int GridRangeBonus => Math.Max(0, (int)Math.Round(GetBridge(ResearchStat.GridRangeBonus, 0f)));
        /// <summary>전력 부족 예측 때 끄는 차례대로 미리 끄는지 (부하 분산 1차). 읽는 곳 = PowerPrioritySystem (⑩-4 — 차례대로 끄기를 고른 판만, 등급 전이라도 카드가 열림).</summary>
        public bool PowerPriorityAuto => GetBridge(ResearchStat.PowerPriorityAuto, 0f) > 0.5f;
        /// <summary>파손 확산까지 (초, 피해 통제). 밸런스 값이 0(확산 없음)이면 그대로 0, 다리는 늘리기만 함.</summary>
        public float SpreadAfterSeconds => _config.SpreadAfterSeconds <= 0f ? 0f : Math.Max(_config.SpreadAfterSeconds, GetBridge(ResearchStat.SpreadDelaySeconds, 0f));
        /// <summary>번진 모듈 내구도 피해 (피해 통제 2차). 다리는 줄이기만 함.</summary>
        public float SpreadDurabilityDamage => Math.Max(0f, Math.Min(_config.SpreadDurabilityDamage, GetBridge(ResearchStat.SpreadDamage, _config.SpreadDurabilityDamage)));
        /// <summary>예보 중 피격 예상 집 주민을 미리 옮기는 비율 0 ~ 1 (대피 훈련).</summary>
        public float EvacuationShare => Math.Max(0f, Math.Min(1f, GetBridge(ResearchStat.EvacuationShare, 0f)));
        /// <summary>의료 · 휴게 반경이 타고 가는 연결 허브 수 (구역 계획).</summary>
        public int ServiceHubRelay => Math.Max(0, (int)Math.Round(GetBridge(ResearchStat.ServiceHubRelay, 0f)));
        /// <summary>구조 프레임 · 장갑 격벽 노출 면의 위협 규모 무게 배율 (외곽 설계, 1 = 그대로, 줄이기만 함).</summary>
        public float FrameExposureScale => Math.Max(0f, Math.Min(1f, GetBridge(ResearchStat.FrameExposureScale, 1f)));

        // ---------------- 모듈별 값 (UI·연출도 이걸 쓴다) ----------------

        public int ShieldRadius(ModuleData data) => data != null && data.ShieldRadius > 0 ? data.ShieldRadius + DefenseRadiusBonus : 0;
        public int TurretRadius(ModuleData data) => data != null && data.TurretRadius > 0 ? data.TurretRadius + DefenseRadiusBonus : 0;
        public int DecoyRadius(ModuleData data) => data != null && data.DecoyRadius > 0 ? data.DecoyRadius + DefenseRadiusBonus : 0;
        public int ControlRadius(ModuleData data) => data != null && data.ControlRadius > 0 ? data.ControlRadius + DefenseRadiusBonus : 0;
        public int ServiceRadius(ModuleData data) => data != null && data.IsService ? data.ServiceRadius + ServiceRadiusBonus + ServiceRadiusExtra + (data.Serves(ResidentNeed.Security) ? SecurityRadiusExtra : 0) : 0;
        public int Housing(ModuleData data) => data != null && data.HousingCapacity > 0 ? data.HousingCapacity + HousingBonus : 0;
        public float BatteryCapacity(ModuleData data) => data != null ? data.BatteryCapacity * BatteryMultiplier : 0f;
        public float StorageBonus(ModuleData data) => data != null && data.StorageBonus > 0f ? data.StorageBonus + StorageBonusAdd : 0f;

        /// <summary>건설 비용 (연구 할인 반영).</summary>
        public List<ResourceAmount> BuildCost(ModuleData data)
        {
            var cost = new List<ResourceAmount>();
            if (data == null)
                return cost;
            float m = BuildCostMultiplier;
            foreach (var a in data.BuildCost)
                cost.Add(new ResourceAmount(a.Type, a.Amount * m));
            return cost;
        }

        /// <summary>
        /// 모듈 생산 배율: 산소·물·식량을 만드는 모듈은 생산 연구 배율, 채굴(금속 생산) 모듈은 +N을 배율로 환산.
        /// </summary>
        public float ProductionMultiplier(ModuleData data)
        {
            if (data == null)
                return 1f;
            float metal = 0f;
            bool lifeSupport = false;
            bool food = false;
            foreach (var p in data.Production)
            {
                if (p.Type == ResourceType.Oxygen || p.Type == ResourceType.Water || p.Type == ResourceType.Food)
                    lifeSupport = true;
                else if (p.Type == ResourceType.Metal)
                    metal += p.Amount;
                food |= p.Type == ResourceType.Food && p.Amount > 0f;
            }
            float m = lifeSupport ? LifeSupportProductionMultiplier : 1f;
            if (food)
                m *= TraitFoodProductionMultiplier; // Phase 10 원예가
            if (metal > 0f && MiningBonus > 0f)
                m *= (metal + MiningBonus) / metal;
            m *= Policy(PolicyStat.Production); // 12-3c 정책 · 파업
            if (metal > 0f)
                m *= Policy(PolicyStat.MetalProduction);
            return m;
        }

        // ---------------- 계산 ----------------

        public float Get(ResearchStat stat, float fallback)
            => _values.TryGetValue(stat, out var v) ? v : _linked.TryGetValue(stat, out var l) ? l : _board.TryGetValue(stat, out var b) ? b : fallback;

        private readonly Dictionary<ResearchStat, float> _linked = new Dictionary<ResearchStat, float>();

        // ---------------- 판이 여는 편의 (SPLIT 3-1 U1, 2026-12-05 서사판 D-21 '코어가 배운다') ----------------

        private readonly Dictionary<ResearchStat, float> _board = new Dictionary<ResearchStat, float>();
        private readonly HashSet<ConvenienceFeature> _boardFeatures = new HashSet<ConvenienceFeature>();

        /// <summary>
        /// 판이 연구 · 등급 없이 여는 편의로 통째로 바꿈 (서사판 = 지금 장까지 누적, 엔드리스 = 부르지 않음 → 지금 그대로).
        /// features = 등급으로 열리던 무료 몫 (<see cref="BoardOpened"/>), effects = 연구로 켜지던 효과 — 레벨 · 연계 층에 값이 없을 때 읽힘
        /// (다리 효과 <see cref="GetBridge"/>도 다리 값이 없거나 규칙이 닫혔을 때). 세이브 없음: 여는 쪽이 불러온 뒤 다시 부름. 모듈 가동 조건 없음 (판이 연 것 = 늘 켜짐, 자동 수리 <c>AutoRepairGranted</c>와 같음).
        /// </summary>
        public void SetBoardUnlocks(IEnumerable<ConvenienceFeature> features, IEnumerable<ResearchModifier> effects)
        {
            _boardFeatures.Clear();
            _board.Clear();
            if (features != null)
                foreach (var f in features)
                    _boardFeatures.Add(f);
            if (effects != null)
                foreach (var m in effects)
                    _board[m.Stat] = _board.TryGetValue(m.Stat, out var old) ? Math.Max(old, m.Value) : m.Value; // 여러 장이 같은 효과를 주면 큰 값
            Changed?.Invoke();
        }

        /// <summary>판이 그 무료 몫을 열었는지 (<see cref="SetBoardUnlocks"/>, 등급 판정 앞에서 봄).</summary>
        public bool BoardOpened(ConvenienceFeature feature) => _boardFeatures.Contains(feature);

        /// <summary>판이 연 효과 값 (없으면 fallback) — 시험 · 화면용.</summary>
        public float BoardValue(ResearchStat stat, float fallback) => _board.TryGetValue(stat, out var v) ? v : fallback;

        /// <summary>12-4 지금 켜진 연계 연구 효과로 바꿈 (레벨 표와 다른 값 — 같은 값이 겹치면 레벨 쪽).</summary>
        public void SetLinked(IEnumerable<ResearchModifier> modifiers)
        {
            _linked.Clear();
            if (modifiers != null)
                foreach (var m in modifiers)
                    _linked[m.Stat] = m.Value;
            Changed?.Invoke();
        }

        private readonly Dictionary<ResearchStat, float> _bridges = new Dictionary<ResearchStat, float>();
        private readonly Dictionary<ResearchStat, StationRule> _bridgeRules = new Dictionary<ResearchStat, StationRule>();

        /// <summary>
        /// ⑥ 다리 효과가 걸리는 규칙이 지금 열렸는지 (StationSimulation이 넣음 = <see cref="StationSimulation.EffectRuleOpen"/>, null = 늘 열림).
        /// 읽을 때마다 물으므로 규칙이 열리는 순간 효과가 켜짐 (따로 다시 넣지 않음).
        /// </summary>
        public Func<StationRule, bool> BridgeRuleOpen { get; set; }

        /// <summary>통합 연구(다리) 층의 값 (없으면 fallback). 레벨 · 연계 층과 섞지 않는다. 그 값을 준 다리의 효과 규칙이 닫혀 있으면 fallback.</summary>
        public float GetBridge(ResearchStat stat, float fallback)
        {
            if (!_bridges.TryGetValue(stat, out var v))
                return _board.TryGetValue(stat, out var b) ? b : fallback; // D-21 판이 연 효과 (다리를 숨긴 판 — 서사판)
            if (BridgeRuleOpen != null && _bridgeRules.TryGetValue(stat, out var rule) && rule != StationRule.None && !BridgeRuleOpen(rule))
                return _board.TryGetValue(stat, out var b2) ? b2 : fallback; // ⑥ 규칙 닫힘 = 효과 없음 (연구는 마친 채로 남음)
            return v;
        }

        /// <summary>그 값을 준 다리의 효과 규칙 (없으면 None) — 카드 · 시험용.</summary>
        public StationRule BridgeRule(ResearchStat stat) => _bridgeRules.TryGetValue(stat, out var rule) ? rule : StationRule.None;

        /// <summary>
        /// 연구 화면 ① 지금 마친 통합 연구 단계의 효과로 바꿈 (규칙 없음 — 늘 켜짐).
        /// 순서대로 넣으므로 같은 값은 뒤(높은 단계)가 덮어씀 — 레벨 표와 같은 "그 단계에서의 최종값".
        /// </summary>
        public void SetBridges(IEnumerable<ResearchModifier> modifiers)
        {
            _bridges.Clear();
            _bridgeRules.Clear();
            if (modifiers != null)
                foreach (var m in modifiers)
                    _bridges[m.Stat] = m.Value;
            Changed?.Invoke();
        }

        /// <summary>
        /// ⑥ 위와 같고, 값마다 그 다리의 효과 규칙 (rules[i] = modifiers[i]의 규칙, ResearchExpansionSystem이 넣음).
        /// 규칙이 닫혀 있는 동안 그 값은 <see cref="GetBridge"/>에서 fallback (= 지금 값).
        /// </summary>
        public void SetBridges(IReadOnlyList<ResearchModifier> modifiers, IReadOnlyList<StationRule> rules)
        {
            _bridges.Clear();
            _bridgeRules.Clear();
            if (modifiers != null)
            {
                for (int i = 0; i < modifiers.Count; i++)
                {
                    var m = modifiers[i];
                    _bridges[m.Stat] = m.Value;
                    _bridgeRules[m.Stat] = rules != null && i < rules.Count ? rules[i] : StationRule.None;
                }
            }
            Changed?.Invoke();
        }

        /// <summary>
        /// 카테고리별 완료 레벨로 다시 계산. 같은 값은 각 카테고리에서 완료한 가장 높은 레벨의 값.
        /// modifiersOf (M-19 판 고리): 완료한 단계의 실제 효과 — (카테고리, 레벨, 레벨 표 값) → 쓸 값. null이면 레벨 표 그대로.
        /// </summary>
        public void Recalculate(IReadOnlyList<ResearchCategoryData> categories, Func<ResearchCategoryData, int> levelOf,
            Func<ResearchCategoryData, int, IReadOnlyList<ResearchModifier>, IReadOnlyList<ResearchModifier>> modifiersOf = null)
        {
            _values.Clear();
            if (categories != null)
            {
                foreach (var category in categories)
                {
                    if (category == null)
                        continue;
                    int level = levelOf(category);
                    for (int l = 1; l <= level; l++)
                    {
                        var def = category.GetLevel(l);
                        if (def == null)
                            continue;
                        var modifiers = modifiersOf != null ? modifiersOf(category, l, def.Modifiers) : def.Modifiers;
                        if (modifiers == null)
                            continue;
                        foreach (var m in modifiers)
                            _values[m.Stat] = m.Value; // 높은 레벨이 덮어씀
                    }
                }
            }
            Changed?.Invoke();
        }
    }
}
