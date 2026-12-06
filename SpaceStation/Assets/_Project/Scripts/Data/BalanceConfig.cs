using System.Collections.Generic;
using UnityEngine;

namespace SpaceStation.Data
{
    /// <summary>13-3: 요구별 만족도 상한 감소량.</summary>
    [System.Serializable]
    public struct NeedPenalty
    {
        public ResidentNeed Need;
        [Min(0f)] public float Penalty;

        public NeedPenalty(ResidentNeed need, float penalty)
        {
            Need = need;
            Penalty = penalty;
        }
    }

    /// <summary>게임 전역 밸런스 수치 (BALANCE.md 6번). 모듈별 수치는 <see cref="ModuleData"/>에 둔다.</summary>
    [CreateAssetMenu(menuName = "SpaceStation/Balance Config", fileName = "BalanceConfig")]
    public sealed class BalanceConfig : ScriptableObject
    {
        [Header("Population")]
        [SerializeField, Min(0)] private int _startingPopulation;
        [Tooltip("거주자 1명당 초당 소비량")]
        [SerializeField] private List<ResourceAmount> _consumptionPerResident = new List<ResourceAmount>();

        [Header("Resources")]
        [SerializeField] private List<ResourceAmount> _startingResources = new List<ResourceAmount>();
        [Tooltip("창고 없이 기본으로 주어지는 저장 한도 (스톡 자원만)")]
        [SerializeField] private List<ResourceAmount> _baseStorageCapacity = new List<ResourceAmount>();

        [Header("Power")]
        [Tooltip("전력이 아무리 부족해도 소비 모듈이 유지하는 최소 효율")]
        [SerializeField, Range(0f, 1f)] private float _minPowerEfficiency;

        [Header("Satisfaction (BALANCE 8번)")]
        [SerializeField, Range(0f, 100f)] private float _startingSatisfaction;
        [Tooltip("해당 자원이 고갈된 동안 초당 만족도 감소량 (고갈된 자원끼리 합산)")]
        [SerializeField] private List<ResourceAmount> _satisfactionPenaltyPerSecond = new List<ResourceAmount>();
        [Tooltip("고갈된 자원이 하나도 없을 때 초당 만족도 회복량")]
        [SerializeField, Min(0f)] private float _satisfactionRecoveryPerSecond;

        [Header("Population Growth")]
        [Tooltip("이 만족도 이상이고 수용 인구에 여유가 있을 때만 증가")]
        [SerializeField, Range(0f, 100f)] private float _growthMinSatisfaction;
        [Tooltip("만족도가 최소값일 때 +1까지 걸리는 초")]
        [SerializeField, Min(0.1f)] private float _growthIntervalAtMinSatisfaction = 1f;
        [Tooltip("만족도 100일 때 +1까지 걸리는 초")]
        [SerializeField, Min(0.1f)] private float _growthIntervalAtMaxSatisfaction = 1f;

        [Header("Population Loss")]
        [Tooltip("산소 고갈 상태가 이어질 때 -1 간격(초)")]
        [SerializeField, Min(0.1f)] private float _oxygenDepletedLossInterval = 1f;
        [Tooltip("이 만족도 미만이면 이탈 시작")]
        [SerializeField, Range(0f, 100f)] private float _lowSatisfactionThreshold;
        [Tooltip("만족도 미달 시 -1 간격(초)")]
        [SerializeField, Min(0.1f)] private float _lowSatisfactionLossInterval = 1f;
        [Tooltip("수용 인구 초과 시 -1 간격(초)")]
        [SerializeField, Min(0.1f)] private float _overcrowdedLossInterval = 1f;

        [Header("Events (BALANCE 9번)")]
        [Tooltip("게임 시작 후 이 시간(초) 동안은 랜덤 이벤트가 없다")]
        [SerializeField, Min(0f)] private float _eventGracePeriod;
        [Tooltip("이벤트 사이 간격 최소(초)")]
        [SerializeField, Min(1f)] private float _eventIntervalMin = 1f;
        [Tooltip("이벤트 사이 간격 최대(초)")]
        [SerializeField, Min(1f)] private float _eventIntervalMax = 1f;

        [Header("Damage / Repair (BALANCE 10번)")]
        [Tooltip("파손 모듈의 생산 배율 (소비는 유지)")]
        [SerializeField, Range(0f, 1f)] private float _damagedProductionMultiplier = 1f;
        [Tooltip("파손 모듈 1개당 초당 산소 누출량 (수리 시작 시 멈춤)")]
        [SerializeField, Min(0f)] private float _damagedOxygenLeakPerSecond;
        [Tooltip("수리에 걸리는 시간(초). 수리 중 생산 0")]
        [SerializeField, Min(0.1f)] private float _repairDuration = 1f;
        [Tooltip("파손 후 수리하지 않으면 파괴되기까지 시간(초)")]
        [SerializeField, Min(0.1f)] private float _destroyAfterSeconds = 1f;
        [Tooltip("운석 피격 가중치 기울기: 가중치 = 기울기 × (노출 면 − 1) + 1. 1이면 노출 면 수에 비례")]
        [SerializeField, Min(0f)] private float _meteorExposureSlope = 3f;
        [Tooltip("코어가 제공하는 기본 동시 수리 슬롯 (코어는 파손되지 않아 항상 유지, 4-6). 정비 베이가 모듈별로 추가")]
        [SerializeField, Min(0)] private int _baseRepairSlots = 1;
        [Tooltip("파손 후 수리(대기 포함) 없이 이 시간이 지나면 이웃 1곳으로 번짐 (1회, 4-7). 0이면 확산 없음")]
        [SerializeField, Min(0f)] private float _spreadAfterSeconds;
        [Tooltip("번진 모듈의 내구도 감소량 (4-7)")]
        [SerializeField, Min(0f)] private float _spreadDurabilityDamage;
        [Tooltip("수리 대기열에 있으면 확산 타이머가 멈춤. 끄면 수리가 실제로 시작돼야 멈춤")]
        [SerializeField] private bool _queuePausesSpread = true;
        [Tooltip("수리 대기 취소 시 돌려받는 비율 (4-7: 대기로 확산을 막고 취소하는 허점 방지)")]
        [SerializeField, Range(0f, 1f)] private float _repairCancelRefundRate = 1f;

        [Header("Field Repair (BALANCE 28번, 11-17 내부 현장 수리)")]
        [Tooltip("현장 수리 비용 = 보통 수리 비용 × 이 비율 (이미 수리 비용을 낸 대기 · 수리 중 모듈은 0)")]
        [SerializeField, Range(0f, 1f)] private float _fieldRepairCostRate = 0.5f;
        [Tooltip("손상 지점 하나를 고치는 데 F를 누르고 있는 시간(초)")]
        [SerializeField, Min(0.1f)] private float _fieldRepairHoldSeconds = 1.5f;
        [Tooltip("손상 지점 수 (작은 모듈)")]
        [SerializeField, Min(1)] private int _fieldRepairPointsSmall = 2;
        [Tooltip("손상 지점 수 (큰 모듈 — 칸 수가 아래 값 이상)")]
        [SerializeField, Min(1)] private int _fieldRepairPointsLarge = 3;
        [Tooltip("큰 모듈로 보는 칸 수")]
        [SerializeField, Min(1)] private int _fieldRepairLargeCells = 3;

        [Header("Supply Crates (BALANCE 29번, 11-17 ② 보급품 줍기)")]
        [Tooltip("보급선 한 번에 내부 화물 터미널 · 창고(없으면 코어)에 놓이는 자원 상자 수 (+ 특별 상자 1개 확정)")]
        [SerializeField, Min(0)] private int _supplyResourceCrates = 2;
        [Tooltip("정거장에 쌓여 있을 수 있는 상자 최대 수 (넘치면 새 상자는 안 생김)")]
        [SerializeField, Min(1)] private int _supplyCrateMax = 6;
        [Tooltip("자원 상자 하나의 양 (× 등급 이벤트 강도)")]
        [SerializeField, Min(0f)] private float _crateResourceAmount = 15f;
        [Tooltip("특별 상자: 연구 포인트 수")]
        [SerializeField, Min(1)] private int _crateResearchPoints = 1;
        [Tooltip("특별 상자: 만족도 즉시 증가량")]
        [SerializeField, Min(0f)] private float _crateSatisfaction = 5f;
        [Tooltip("연구 포인트 1개로 깎는 연구 시작 비용 비율 (한 연구에 1개)")]
        [SerializeField, Range(0f, 1f)] private float _researchPointDiscount = 0.2f;

        [Header("Resident Requests (BALANCE 30번, 11-17 ③ 주민 요청 — 내부에 있을 때만, 실시간 초)")]
        [Tooltip("들어간 뒤 첫 요청까지 (초)")]
        [SerializeField, Min(0f)] private float _requestFirstDelay = 60f;
        [Tooltip("요청 사이 간격 최소 (초)")]
        [SerializeField, Min(1f)] private float _requestIntervalMin = 120f;
        [Tooltip("요청 사이 간격 최대 (초)")]
        [SerializeField, Min(1f)] private float _requestIntervalMax = 180f;
        [Tooltip("동시에 걸려 있는 요청 최대 수")]
        [SerializeField, Min(1)] private int _requestMaxActive = 2;
        [Tooltip("이 시간(초)이 지나면 요청이 조용히 사라짐 (손해 없음)")]
        [SerializeField, Min(1f)] private float _requestExpireSeconds = 300f;
        [Tooltip("요청을 들어주면 정거장 만족도 증가량")]
        [SerializeField, Min(0f)] private float _requestSatisfaction = 2.5f;
        [Tooltip("요청을 들어주면 연구 포인트 1개를 받을 확률")]
        [SerializeField, Range(0f, 1f)] private float _requestResearchPointChance = 0.15f;
        [Tooltip("요청을 들어준 주민의 기분 보너스 (−1 ~ +1 기분 단위, 겉모습 · 반응)")]
        [SerializeField, Range(0f, 1f)] private float _requestCheer = 0.4f;
        [Tooltip("기분 보너스 유지 시간 (게임 초)")]
        [SerializeField, Min(0f)] private float _requestCheerSeconds = 600f;

        [Header("Interior Incidents (BALANCE 31번, 11-17 ④ 내부 사고 — 내부에 있을 때만, 실시간 초)")]
        [Tooltip("들어간 뒤 첫 사고까지 (초)")]
        [SerializeField, Min(0f)] private float _incidentFirstDelay = 90f;
        [Tooltip("사고 사이 간격 최소 (초, 사고가 끝난 뒤부터)")]
        [SerializeField, Min(1f)] private float _incidentIntervalMin = 180f;
        [Tooltip("사고 사이 간격 최대 (초)")]
        [SerializeField, Min(1f)] private float _incidentIntervalMax = 300f;
        [Tooltip("처리할 수 있는 시간 (초) — 지나거나 밖으로 나가면 놓침")]
        [SerializeField, Min(5f)] private float _incidentWindow = 90f;
        [Tooltip("처리하면 만족도 증가량")]
        [SerializeField, Min(0f)] private float _incidentResolveSatisfaction = 3f;
        [Tooltip("놓친 사고의 손실이 이어지는 시간 (게임 초) — 그 뒤 정비 인력이 처리한 것으로 끝남")]
        [SerializeField, Min(1f)] private float _incidentPenaltySeconds = 120f;
        [Tooltip("배관 누출을 놓치면 새는 물 · 산소 총량")]
        [SerializeField, Min(0f)] private float _incidentLeakLoss = 20f;
        [Tooltip("차단기를 놓치면 그 방 생산 배율")]
        [SerializeField, Range(0f, 1f)] private float _incidentBreakerMultiplier = 0.7f;
        [Tooltip("화재를 놓치면 그 방 내구도 감소 (내구도 5 아래로는 안 내려감 — 파괴로 번지지 않게)")]
        [SerializeField, Min(0f)] private float _incidentFireDurability = 8f;
        [Tooltip("환기 경보를 놓치면 새는 산소 총량")]
        [SerializeField, Min(0f)] private float _incidentFilterOxygenLoss = 12f;
        [Tooltip("화재 · 환기 경보를 놓치면 만족도 감소")]
        [SerializeField, Min(0f)] private float _incidentMissSatisfaction = 3f;

        [Header("Defense (BALANCE 19번)")]
        [Tooltip("한 모듈에 대한 포탑 격추 확률 합산 상한")]
        [SerializeField, Range(0f, 1f)] private float _turretMaxIntercept = 0.6f;
        [Tooltip("실드가 빗겨낸 운석이 그 실드 범위 밖 외곽 모듈에 맞을 확률 (나머지는 우주로)")]
        [SerializeField, Range(0f, 1f)] private float _shieldRicochetChance;

        [Header("Resident Needs (BALANCE 20번)")]
        [Tooltip("요구 하나가 전부 미충족일 때 만족도 상한 감소량 (미충족 비율에 비례)")]
        [SerializeField, Min(0f)] private float _needSatisfactionCapPenalty;
        [Tooltip("13-3: 요구별 감소량 (목록에 없는 요구는 위 값)")]
        [SerializeField] private List<NeedPenalty> _needPenalties = new List<NeedPenalty>();
        [Tooltip("만족도가 상한보다 높을 때 초당 감소량")]
        [SerializeField, Min(0f)] private float _satisfactionAboveCapDecayPerSecond = 1f;

        [Header("Failure (BALANCE 21번, 0이면 해당 조건 없음)")]
        [Tooltip("산소 고갈이 이 시간(초) 지속되면 게임 오버")]
        [SerializeField, Min(0f)] private float _oxygenFailSeconds;
        [Tooltip("만족도 0이 이 시간(초) 지속되면 게임 오버")]
        [SerializeField, Min(0f)] private float _satisfactionFailSeconds;
        [Tooltip("코어에 맞닿은 모듈이 모두 파손(수리 중 제외)된 채 이 시간(초) 지속되면 게임 오버")]
        [SerializeField, Min(0f)] private float _coreCollapseSeconds;
        [Tooltip("코어 붕괴 판정에 필요한 최소 코어 이웃 수 (초반 1개 연결 상태 보호)")]
        [SerializeField, Min(1)] private int _coreCollapseMinNeighbors = 2;

        [Header("Day / Night (BALANCE 14번)")]
        [Tooltip("낮+밤 한 주기(초). 0이면 주기 없음(항상 낮)")]
        [SerializeField, Min(0f)] private float _dayNightPeriod;
        [Tooltip("주기 중 낮 길이(초). 나머지가 밤")]
        [SerializeField, Min(0f)] private float _dayLength;
        [Tooltip("해질녘·새벽 전환 시간(초). 이 동안 출력이 서서히 변함. 0이면 계단식")]
        [SerializeField, Min(0f)] private float _dayNightTransition;
        [Tooltip("밤의 태양광 출력 배율")]
        [SerializeField, Range(0f, 1f)] private float _nightSolarMultiplier;

        [Header("Durability / Maintenance (BALANCE 15번)")]
        [Tooltip("내구도 초당 감소량 (최대 100)")]
        [SerializeField, Min(0f)] private float _durabilityDecayPerSecond;
        [Tooltip("이 내구도 이상이면 효율 100%, 아래로는 0까지 선형으로 0%")]
        [SerializeField, Range(0f, 100f)] private float _durabilityEfficiencyThreshold = 50f;
        [Tooltip("정비 비용 = 건설비 × 이 비율 × (최대 − 현재)/100")]
        [SerializeField, Min(0f)] private float _maintenanceCostRate;
        [Tooltip("정비할 때마다 최대 내구도 감소량")]
        [SerializeField, Min(0f)] private float _maintenanceMaxLoss;
        [Tooltip("최대 내구도 하한")]
        [SerializeField, Range(0f, 100f)] private float _maxDurabilityFloor;
        [Tooltip("운석 피격 시 내구도 감소량 (파손과 별개)")]
        [SerializeField, Min(0f)] private float _meteorDurabilityDamage;

        [Header("Cost")]
        [Tooltip("철거 환급 비율 (건설 비용 대비)")]
        [SerializeField, Range(0f, 1f)] private float _demolishRefundRate;
        [Tooltip("연구 화면 ⑧ 자재 회수처럼 환급률에 더하는 몫의 상한 (사용자 결정 2026-11-30 최대 90%). 레벨 값이 이보다 높으면 레벨 값 그대로")]
        [SerializeField, Range(0f, 1f)] private float _demolishRefundCap = 0.9f;
        [Tooltip("수리 비용 비율 (건설 비용 대비, 3-3)")]
        [SerializeField, Range(0f, 1f)] private float _repairCostRate;
        [Tooltip("12-3b 모듈 이동 비용 비율 (건설 비용 대비, 건설 연구 할인 반영). 즉시 이동")]
        [SerializeField, Range(0f, 1f)] private float _moveCostRate = 0.2f;

        [Header("Meteor Shower (BALANCE 34번, 12-3c 도시급 핵심 규칙)")]
        [Tooltip("유성우가 시작되는 등급 번호 (0 = 등급 없음(시작), 4 = 도시급 — 13-0 7단계)")]
        [SerializeField, Min(0)] private int _showerMinGrade = 4;
        [Tooltip("유성우 사이 간격 최소 · 최대 (게임 초). 첫 유성우도 등급 도달 뒤 이 간격")]
        [SerializeField, Min(1f)] private float _showerIntervalMin = 420f;
        [SerializeField, Min(1f)] private float _showerIntervalMax = 600f;
        [Tooltip("방향 예보 시간 (초)")]
        [SerializeField, Min(0f)] private float _showerWarningSeconds = 60f;
        [Tooltip("파 수")]
        [SerializeField, Min(1)] private int _showerWaves = 3;
        [Tooltip("파 사이 간격 (초)")]
        [SerializeField, Min(0f)] private float _showerWaveInterval = 4f;
        [Tooltip("한 파의 운석 수 = 등급 운석 수(최소~최대 무작위) × 이 배율 ÷ 파 수 (올림)")]
        [SerializeField, Min(0f)] private float _showerHitsMultiplier = 3f;

        [Header("Heat (BALANCE 36번, 12-3c 대륙급 핵심 규칙)")]
        [Tooltip("열 관리가 시작되는 등급 번호 (6 = 대륙급)")]
        [SerializeField, Min(0)] private int _heatMinGrade = 6;
        [Tooltip("모듈 열 한도 — 넘으면 과열")]
        [SerializeField, Min(0.1f)] private float _heatLimit = 8f;
        [Tooltip("거리 1칸 · 2칸에서 받는 열 비율 (자기 칸 = 1, 그 너머 = 0)")]
        [SerializeField, Range(0f, 1f)] private float _heatFalloff1 = 0.5f;
        [SerializeField, Range(0f, 1f)] private float _heatFalloff2 = 0.25f;
        [Tooltip("과열 효율 감소 최대 (한도 × 위험 배율에서 이 값)")]
        [SerializeField, Range(0f, 1f)] private float _heatMaxPenalty = 0.5f;
        [Tooltip("한도의 이 배율 이상 = 위험 (효율 감소 최대 + 파손 시계)")]
        [SerializeField, Min(1.01f)] private float _heatDangerRatio = 1.5f;
        [Tooltip("위험 상태가 이 시간(초) 이어지면 파손")]
        [SerializeField, Min(1f)] private float _heatDamageSeconds = 60f;

        [Header("Radiation (M-120, BALANCE 칸 단위 방사선) — 규칙 StationRule.Radiation이 열려야 동작")]
        [Tooltip("바깥에 노출된 집의 우주 방사선")]
        [SerializeField, Min(0f)] private float _radiationSpace = 3f;
        [Tooltip("한 겹 · 두 겹 안쪽 비율 (세 겹 이상 0)")]
        [SerializeField, Range(0f, 1f)] private float _radiationLayer1 = 0.5f;
        [SerializeField, Range(0f, 1f)] private float _radiationLayer2 = 0.25f;
        [Tooltip("방출 모듈에서 2칸 떨어진 집이 받는 비율 (1칸 = 100%, 그 너머 = 0)")]
        [SerializeField, Range(0f, 1f)] private float _radiationFalloff2 = 0.5f;
        [Tooltip("보통 주민이 편한 집 방사선 한도")]
        [SerializeField, Min(0.1f)] private float _radiationComfort = 4f;
        [Tooltip("보통 주민이 편한 집 열 한도 (모듈 과열 한도와 별개)")]
        [SerializeField, Min(0.1f)] private float _homeHeatComfort = 4f;

        [Header("New basic modules (BALANCE 39번, 12-5)")]
        [Tooltip("센서 어레이 예보 시간 증가 상한 (초, 여러 개의 합)")]
        [SerializeField, Min(0f)] private float _sensorWarningCap = 60f;
        [Tooltip("이민선 간격 (초) — 가동 중인 여객 도킹 포트 수로 나눔")]
        [SerializeField, Min(10f)] private float _immigrationInterval = 180f;
        [Tooltip("이민선 한 번에 오는 최대 주민 수 (빈 수용 인원까지)")]
        [SerializeField, Min(1)] private int _immigrationSize = 4;
        [Tooltip("만족도가 이 값 이상일 때만 이민선이 주민을 내려 줌")]
        [SerializeField, Range(0f, 100f)] private float _immigrationMinSatisfaction = 60f;

        public float SensorWarningCap => _sensorWarningCap;
        public float ImmigrationInterval => _immigrationInterval;
        public int ImmigrationSize => _immigrationSize;
        public float ImmigrationMinSatisfaction => _immigrationMinSatisfaction;

        public int StartingPopulation => _startingPopulation;
        public IReadOnlyList<ResourceAmount> ConsumptionPerResident => _consumptionPerResident;
        public IReadOnlyList<ResourceAmount> StartingResources => _startingResources;
        public IReadOnlyList<ResourceAmount> BaseStorageCapacity => _baseStorageCapacity;
        public float MinPowerEfficiency => _minPowerEfficiency;
        public float StartingSatisfaction => _startingSatisfaction;
        public IReadOnlyList<ResourceAmount> SatisfactionPenaltyPerSecond => _satisfactionPenaltyPerSecond;
        public float SatisfactionRecoveryPerSecond => _satisfactionRecoveryPerSecond;
        public float GrowthMinSatisfaction => _growthMinSatisfaction;
        public float GrowthIntervalAtMinSatisfaction => _growthIntervalAtMinSatisfaction;
        public float GrowthIntervalAtMaxSatisfaction => _growthIntervalAtMaxSatisfaction;
        public float OxygenDepletedLossInterval => _oxygenDepletedLossInterval;
        public float LowSatisfactionThreshold => _lowSatisfactionThreshold;
        public float LowSatisfactionLossInterval => _lowSatisfactionLossInterval;
        public float OvercrowdedLossInterval => _overcrowdedLossInterval;
        public float EventGracePeriod => _eventGracePeriod;
        public float EventIntervalMin => _eventIntervalMin;
        public float EventIntervalMax => _eventIntervalMax;
        public float DamagedProductionMultiplier => _damagedProductionMultiplier;
        public float DamagedOxygenLeakPerSecond => _damagedOxygenLeakPerSecond;
        public float RepairDuration => _repairDuration;
        public float DestroyAfterSeconds => _destroyAfterSeconds;
        public float MeteorExposureSlope => _meteorExposureSlope;
        public int BaseRepairSlots => _baseRepairSlots;
        public float SpreadAfterSeconds => _spreadAfterSeconds;
        public float SpreadDurabilityDamage => _spreadDurabilityDamage;
        public bool QueuePausesSpread => _queuePausesSpread;
        public float RepairCancelRefundRate => _repairCancelRefundRate;
        public int SupplyResourceCrates => _supplyResourceCrates;
        public int SupplyCrateMax => _supplyCrateMax;
        public float CrateResourceAmount => _crateResourceAmount;
        public int CrateResearchPoints => _crateResearchPoints;
        public float CrateSatisfaction => _crateSatisfaction;
        public float ResearchPointDiscount => _researchPointDiscount;
        public float RequestFirstDelay => _requestFirstDelay;
        public float RequestIntervalMin => _requestIntervalMin;
        public float RequestIntervalMax => Mathf.Max(_requestIntervalMin, _requestIntervalMax);
        public int RequestMaxActive => _requestMaxActive;
        public float RequestExpireSeconds => _requestExpireSeconds;
        public float RequestSatisfaction => _requestSatisfaction;
        public float RequestResearchPointChance => _requestResearchPointChance;
        public float RequestCheer => _requestCheer;
        public float RequestCheerSeconds => _requestCheerSeconds;
        public float IncidentFirstDelay => _incidentFirstDelay;
        public float IncidentIntervalMin => _incidentIntervalMin;
        public float IncidentIntervalMax => Mathf.Max(_incidentIntervalMin, _incidentIntervalMax);
        public float IncidentWindow => _incidentWindow;
        public float IncidentResolveSatisfaction => _incidentResolveSatisfaction;
        public float IncidentPenaltySeconds => _incidentPenaltySeconds;
        public float IncidentLeakLoss => _incidentLeakLoss;
        public float IncidentBreakerMultiplier => _incidentBreakerMultiplier;
        public float IncidentFireDurability => _incidentFireDurability;
        public float IncidentFilterOxygenLoss => _incidentFilterOxygenLoss;
        public float IncidentMissSatisfaction => _incidentMissSatisfaction;
        public float FieldRepairCostRate => _fieldRepairCostRate;
        public float FieldRepairHoldSeconds => _fieldRepairHoldSeconds;
        /// <summary>모듈 칸 수에 따른 손상 지점 수 (11-17).</summary>
        public int FieldRepairPoints(int cells) => Mathf.Max(1, cells >= _fieldRepairLargeCells ? _fieldRepairPointsLarge : _fieldRepairPointsSmall);
        public float TurretMaxIntercept => _turretMaxIntercept;
        public float ShieldRicochetChance => _shieldRicochetChance;
        public float NeedSatisfactionCapPenalty => _needSatisfactionCapPenalty;

        /// <summary>13-3: 이 요구가 전부 미충족일 때 만족도 상한 감소량 (요구별 값이 없으면 공통 값).</summary>
        public float NeedPenaltyFor(ResidentNeed need)
        {
            foreach (var p in _needPenalties)
                if (p.Need == need)
                    return Mathf.Max(0f, p.Penalty);
            return _needSatisfactionCapPenalty;
        }
        public float SatisfactionAboveCapDecayPerSecond => _satisfactionAboveCapDecayPerSecond;
        public float OxygenFailSeconds => _oxygenFailSeconds;
        public float SatisfactionFailSeconds => _satisfactionFailSeconds;
        public float CoreCollapseSeconds => _coreCollapseSeconds;
        public int CoreCollapseMinNeighbors => Mathf.Max(1, _coreCollapseMinNeighbors);
        public float DayNightPeriod => _dayNightPeriod;
        public float DayLength => _dayLength;
        public float DayNightTransition => _dayNightTransition;
        public float NightSolarMultiplier => _nightSolarMultiplier;
        public float DurabilityDecayPerSecond => _durabilityDecayPerSecond;
        public float DurabilityEfficiencyThreshold => _durabilityEfficiencyThreshold;
        public float MaintenanceCostRate => _maintenanceCostRate;
        public float MaintenanceMaxLoss => _maintenanceMaxLoss;
        public float MaxDurabilityFloor => _maxDurabilityFloor;
        public float MeteorDurabilityDamage => _meteorDurabilityDamage;
        public float DemolishRefundRate => _demolishRefundRate;
        /// <summary>연구 화면 ⑧ 더하기 환급 (자재 회수)의 상한.</summary>
        public float DemolishRefundCap => _demolishRefundCap;
        public float RepairCostRate => _repairCostRate;
        public float MoveCostRate => _moveCostRate;
        public int ShowerMinGrade => _showerMinGrade;
        public float ShowerIntervalMin => _showerIntervalMin;
        public float ShowerIntervalMax => Mathf.Max(_showerIntervalMin, _showerIntervalMax);
        public float ShowerWarningSeconds => _showerWarningSeconds;
        public int ShowerWaves => Mathf.Max(1, _showerWaves);
        public float ShowerWaveInterval => _showerWaveInterval;
        public float ShowerHitsMultiplier => _showerHitsMultiplier;
        public int HeatMinGrade => _heatMinGrade;
        public float HeatLimit => _heatLimit;
        public float HeatFalloff1 => _heatFalloff1;
        public float HeatFalloff2 => _heatFalloff2;
        public float HeatMaxPenalty => _heatMaxPenalty;
        public float HeatDangerRatio => _heatDangerRatio;
        public float HeatDamageSeconds => _heatDamageSeconds;
        public float RadiationSpace => _radiationSpace;
        public float RadiationLayer1 => _radiationLayer1;
        public float RadiationLayer2 => _radiationLayer2;
        public float RadiationFalloff2 => _radiationFalloff2;
        public float RadiationComfort => _radiationComfort;
        public float HomeHeatComfort => _homeHeatComfort;

        /// <summary>난이도 덮어쓰기 — <see cref="DifficultyPreset.ApplyTo(BalanceConfig)"/>가 만든 복사본에만 호출.</summary>
        internal void ApplyDifficulty(DifficultyPreset preset)
        {
            if (preset.DurabilityDecayPerSecond >= 0f) _durabilityDecayPerSecond = preset.DurabilityDecayPerSecond;
            if (preset.OxygenFailSeconds >= 0f) _oxygenFailSeconds = preset.OxygenFailSeconds;
            if (preset.SatisfactionFailSeconds >= 0f) _satisfactionFailSeconds = preset.SatisfactionFailSeconds;
            if (preset.CoreCollapseSeconds >= 0f) _coreCollapseSeconds = preset.CoreCollapseSeconds;
        }
    }
}
