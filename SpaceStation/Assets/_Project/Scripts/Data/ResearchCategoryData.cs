using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpaceStation.Data
{
    /// <summary>연구 카테고리 (RESEARCH.md 3번).</summary>
    public enum ResearchCategory
    {
        Maintenance,
        Defense,
        Production,
        Energy,
        Habitation,
        Construction,
        Automation,
    }

    /// <summary>
    /// 연구가 바꾸는 값. 레벨 표의 값은 "그 레벨에서의 최종값"이다 (예: 수리 비용 비율 0.2 = 20%).
    /// 같은 값을 여러 레벨이 정하면 완료한 가장 높은 레벨의 값을 쓴다. 정하지 않으면 기본값(밸런스 에셋).
    /// </summary>
    public enum ResearchStat
    {
        // 유지보수
        RepairCostRate,          // 기본 BalanceConfig.repairCostRate
        RepairDuration,          // 기본 repairDuration (초)
        DecayMultiplier,         // 노후 속도 배율, 기본 1
        DurabilityEfficiencyFloor, // 노후 효율 최저값, 기본 0
        RebuildCostMultiplier,   // 재건축 순비용 배율, 기본 1
        // 방어
        DefenseRadiusBonus,      // 실드·포탑 반경 +칸, 기본 0
        HitImmunityChance,       // 운석 명중 시 파손 면역 확률, 기본 0
        RicochetChance,          // 실드 튕김 명중 확률, 기본 shieldRicochetChance
        TurretInterceptMultiplier, // 포탑 격추 확률 배율, 기본 1
        TurretMaxIntercept,      // 격추 합산 상한, 기본 turretMaxIntercept
        // 생산
        LifeSupportProductionMultiplier, // 산소·물·식량 생산 배율, 기본 1
        AdjacencyBonusBoost,     // 좋은 인접 효과 +%p (0.1 = +10%p), 기본 0
        MiningBonus,             // 채굴 도킹 금속 생산 +N, 기본 0
        // 에너지
        MinPowerEfficiency,      // 전력 최소 효율, 기본 minPowerEfficiency
        SolarMultiplier,         // 태양광 발전 배율, 기본 1
        BatteryMultiplier,       // 배터리 저장량 배율, 기본 1
        // 거주
        SatisfactionCapBonus,    // 만족도 상한 +N, 기본 0
        ServiceRadiusBonus,      // 의료·휴게 반경 +칸, 기본 0
        HousingBonus,            // 거주 모듈 수용 인원 +N, 기본 0
        // 건설·경제
        BuildCostMultiplier,     // 건설 비용 배율, 기본 1
        DemolishRefundRate,      // 철거 환급률, 기본 demolishRefundRate
        StorageBonusAdd,         // 창고 저장 한도 증가량 +N, 기본 0
        // 자동화
        MaintenanceAutomation,   // 1이면 자동 정비·재건축·일괄 정비 개방, 기본 0
        // 방어 (조기 경보) — 에셋에 정수로 저장되므로 새 값은 항상 끝에 추가
        EarlyWarningSeconds,     // 운석·태양 폭풍 조기 경보 (초 전), 기본 0 = 없음
        MeteorTargetPreview,     // 1이면 경보 중 운석 대상 모듈 미리 표시, 기본 0
        // 12-4 연계 연구 (상위 모듈이 가동 중일 때만)
        ResidentLifeConsumption, // 주민 산소 · 물 소비 배율, 기본 1
        RelayPowerBonus,         // 통신 세기 +N, 기본 0
        ServiceRadiusExtra,      // 의료 · 여가 반경 +칸 (레벨 효과에 더함), 기본 0
        // M-127 연계 연구 (main에 있는 값 — 정수 번호를 main과 맞추려고 이름만 둠, 이 판은 아직 읽지 않음)
        HeatOutputMultiplier,    // 모듈 발열 배율, 기본 1
        SecurityRadiusExtra,     // 치안 모듈 반경 +칸, 기본 0
        TensionCalmBonus,        // 긴장도 가라앉음 분당 +N (긴장도를 쓰는 판만 읽음), 기본 0
        // 연구 화면 ① 통합 연구 (다리, BridgeResearchData) — 다리만 정하는 새 값. ResearchEffects의 다리 층에서 따로 읽어 레벨 · 연계 값에 가려지지 않음
        OreVeinReach,            // 채굴 도킹이 광맥에 닿는 거리 +칸, 기본 0 (= 면으로 맞닿아야 함)
        WarmRangeMax,            // 온기 구간 위 끝 (열), 기본 = 판 설정값 (그보다 낮추지 않음)
        GridRangeBonus,          // 배전 범위 +칸, 기본 0
        SpreadDelaySeconds,      // 파손 확산까지 (초), 기본 BalanceConfig.spreadAfterSeconds (그보다 줄이지 않음)
        SpreadDamage,            // 번진 모듈 내구도 피해, 기본 spreadDurabilityDamage (그보다 늘리지 않음)
        EvacuationShare,         // 예보 중 피격 예상 집 주민을 미리 옮기는 비율 0 ~ 1, 기본 0
        ServiceHubRelay,         // 의료 · 휴게 반경이 타고 가는 연결 허브 수, 기본 0
        FrameExposureScale,      // 구조 프레임 · 장갑 격벽 노출 면의 위협 규모 무게 배율, 기본 1
        PowerPriorityAuto,       // 1이면 전력 부족 예측 때 끄는 순서를 저절로 (부하 분산 1차), 기본 0
        // 연구 화면 ⑧ 연계 연구 첫 묶음 (중형 열, 사용자 결정 2026-11-29 Q10 · 2026-11-30) — 레벨이 정하는 값을 가리지 않게 연계만 정하는 새 값 (2-7 "연계 (더하기 전용)").
        // 읽는 곳 = ResearchEffects의 ⑧ 묶음 (2026-11-30 효과 단계 — 탐광 · 비상 연결 · 자재 회수 · 궤도 감시 · 상담 창구), 새 기능 = 원격 현장 수리 ⑩-6 · 다음 사고 예고 ⑩-2 (방 상태 화면)
        VeinRespawnDelay,        // 광맥을 다 캔 뒤 새 신호까지 (초, 탐광), 기본 = 판 설정 OreVeinConfig.RespawnDelay (그보다 늘리지 않음)
        DisconnectGrace,         // 가지가 끊겨도 끊긴 쪽이 가동을 이어 가는 시간 (초, 비상 연결), 기본 0
        DemolishRefundExtra,     // 철거 환급률에 더함 (0.1 = +10%p, 비율 상한은 읽는 쪽 데이터, 자재 회수), 기본 0
        RebuildCostExtra,        // 재건축 순비용 배율에 더함 (-0.1 = 원래 비용의 10%p 덜, 0 아래로 내리지 않음, 자재 회수), 기본 0
        EarlyWarningExtra,       // 운석 · 태양 폭풍 조기 경보에 더하는 초 (궤도 감시), 기본 0
        RemoteFieldRepair,       // 1이면 바깥에서 원격 현장 수리 (현장 교범 — 새 기능 ⑩-6, 읽는 곳 = RemoteRepairSystem · 모듈 정보 창 단추), 기본 0
        IncidentForecast,        // 1이면 방 상태 화면에 다음 사고 종류 + 남은 시간 (사고 대응 훈련 — 새 기능 ⑩-2, 읽는 곳 = InteriorStatusScreens), 기본 0
        ResidentComplaintCause,  // 1이면 주민 명단에 불만 원인 아이콘 (상담 창구 — 표시), 기본 0
        // 연구 화면 ⑨ 자동화 줄 (2026-11-30, docs/DESIGN_research_screen.md 2-5) — 자동화 줄 연계 연구만 정하는 값. 읽는 곳 = AutomationSystem (학습 경로는 새 기능 ⑩까지 값만)
        AutomationRuleSlots,     // 정비 규칙 칸 +N (정비 규칙 확장 = +2 → 칸 1 → 3, 모듈 분류마다 다른 기준), 기본 0
        AutoRepair,              // 1이면 파손을 수리 대기열에 저절로 등록 (자동 수리, 자원 보호선 지킴), 기본 0
        ResearchQueueSlots,      // 연구 대기열 칸 수 (학습 경로 — 새 기능 ⑩, 준비 중), 기본 0
        // 연구 화면 ⑩-3 수리 자동 우선순위 (2026-11-30, 설계 2-6 · 2-7) — 읽는 곳 = AutomationSystem (RepairOrder · 수리 대기열 다음 차례 · 자동 수리 순서)
        RepairPriorityRules,     // 1이면 수리 순서 규칙 (확산 임박 · 코어 가까움 · 거주 먼저 중 고름 — 수리 순서), 기본 0 (대기열 = 들어온 순서 · 자동 수리 = 파괴까지 남은 시간 순)
        // 연구 화면 ⑩-5 이민선 예보 (2026-11-30, 설계 2-6 · 2-7) — 읽는 곳 = ImmigrationForecast (자원 창 인구 줄 · 마우스 설명) · ImmigrationSystem (도착 전 알림)
        ImmigrationForecast,     // 1이면 이민선 예보에 승객 수 · 특성까지 + 도착 전 알림 카드 (정시 운행), 기본 0 (무료 몫 = 남은 시간만 — 등급 = 판 데이터)
        // 연구 화면 ⑩-7 방어 목표 우선순위 (2026-11-30, 설계 2-6 · 2-7) — 읽는 곳 = DefensePriority (습격 반격 대상 · 튕김 · 장갑 격벽 끌어오기 차례) · DefensePrioritySystem (고른 규칙)
        DefensePriorityRules,    // 1이면 방어 목표 규칙 (큰 것 먼저 · 거주 쪽 먼저 · 기함 파츠 먼저 중 고름 — 요격 교범), 기본 0 (반격 = 첫 함선 · 기함 파츠 무작위, 튕김 · 끌어오기 = 지금 그대로)
        // 연구 화면 ⑩-8 정거장 행사 (2026-11-30, 설계 2-6 · 2-7 · CONNECT R14) — 읽는 곳 = LandmarkEventSystem (명소 모듈 정보 창 [정거장 행사] 단추 · 연계 카드)
        StationEvents,           // 1이면 명소 모듈 (판 데이터 목록)에서 정거장 행사를 열 수 있음 (정거장 행사 연계 — 문화 센터 계통 가동형), 기본 0 (행사 없음 = 지금 그대로)
        ImmigrantPerRide,        // 타 본 탈것 모듈 종류마다 이민선 승객 +N (명소 등록 — 그 모듈이 가동 중일 때, 최대 = 판 데이터), 기본 0 (읽는 곳 = LandmarkEventSystem.RidePassengers · ImmigrationSystem.PassengersFor)
        // 연구 화면 ⑪-1 남은 연계 연구 (2026-12-01, 설계 2-3 · 2-7) — 읽는 곳 = CargoSystem (항로 개설) · SpecialistGuild (전문가 조합)
        CargoIntervalMultiplier, // 화물 터미널 화물선 간격 배율 (항로 개설 = 0.8 — 금속을 가져오는 차례는 양도 같은 배율이라 시간당 금속 그대로, R11), 기본 1 (줄이기만 함)
        SpecialistAdjacentShare, // 직함이 있는 직업 주민 (기술자 · 원예가 · 정비공)의 일터 (집에서 가장 가까운 맞는 모듈) 자신과 면이 맞닿은 모듈이 그 직업 효과 (정거장 전체 값)를 이 비율만큼 더 받음 (전문가 조합 = 0.5), 기본 0
    }

    [Serializable]
    public struct ResearchModifier
    {
        public ResearchStat Stat;
        public float Value;
    }

    [Serializable]
    public sealed class ResearchLevel
    {
        [Tooltip("연구 시작 시 1회 차감 (환급 없음)")]
        public List<ResourceAmount> StartCost = new List<ResourceAmount>();
        [Tooltip("연구 중 전력 수요 추가")]
        [Min(0f)] public float PowerDemand = 5f;
        [Tooltip("전력 100% 기준 소요 시간(초)")]
        [Min(1f)] public float Duration = 60f;
        [TextArea(1, 3)] public string Description;
        public List<ResearchModifier> Modifiers = new List<ResearchModifier>();
    }

    /// <summary>연구 카테고리 하나 (레벨 1~4). RESEARCH.md 2·3번 표.</summary>
    [CreateAssetMenu(menuName = "SpaceStation/Research Category", fileName = "RC_New")]
    public sealed class ResearchCategoryData : ScriptableObject
    {
        [SerializeField] private ResearchCategory _category;
        [SerializeField] private string _displayName = "연구";
        [Tooltip("HUD 아이콘 이름 (HUD_Icons 스프라이트)")]
        [SerializeField] private string _icon = "event";
        [Tooltip("레벨 1부터 순서대로")]
        [SerializeField] private List<ResearchLevel> _levels = new List<ResearchLevel>();
        [Tooltip("이 카테고리의 모든 레벨에 필요한 최소 정거장 등급 (레벨 상한 표와 큰 쪽을 쓴다)")]
        [SerializeField, Min(0)] private int _minGrade;

        public ResearchCategory Category => _category;
        public string DisplayName => _displayName;
        public string Icon => _icon;
        public int MinGrade => _minGrade;
        public IReadOnlyList<ResearchLevel> Levels => _levels;
        public int MaxLevel => _levels.Count;

        /// <summary>레벨(1부터)의 정의. 없으면 null.</summary>
        public ResearchLevel GetLevel(int level) => level >= 1 && level <= _levels.Count ? _levels[level - 1] : null;

#if UNITY_EDITOR
        public void EditorSet(ResearchCategory category, string displayName, string icon, List<ResearchLevel> levels, int minGrade = 0)
        {
            _category = category;
            _displayName = displayName;
            _icon = icon;
            _levels = levels;
            _minGrade = minGrade;
        }
#endif
    }
}
