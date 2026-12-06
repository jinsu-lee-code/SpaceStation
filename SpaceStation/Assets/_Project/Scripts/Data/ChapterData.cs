using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpaceStation.Data
{
    /// <summary>13-1: 장 준비 목표의 종류 (판정은 <see cref="SpaceStation.Simulation.ChapterSystem"/>).</summary>
    public enum ChapterGoalKind
    {
        /// <summary>정거장 등급 도달 (실시간 판정, 한 번 도달하면 완료).</summary>
        ReachGrade,
        /// <summary>코어에 연결된 해당 모듈 N개.</summary>
        BuildModule,
        /// <summary>인구 N명.</summary>
        Population,
        /// <summary>자원 재고 N 이상.</summary>
        Stock,
        /// <summary>다른 시스템이 올리는 표시 (예: 첫 탐사, 이민선 받기 — <see cref="SpaceStation.Simulation.ChapterSystem.SetFlag"/>).</summary>
        Flag,
        /// <summary>이 장에서 N초 버팀.</summary>
        SurviveSeconds,
        /// <summary>14-1c: 합성을 N번 마침 (판 전체에서 센 수).</summary>
        Synthesize,
        /// <summary>14-1c: 서로 다른 진화 모듈 N종이 가동 중 (코어에 연결).</summary>
        EvolvedKinds,
    }

    /// <summary>13-1: 장 준비 목표 하나. 한 번 채우면 완료로 남는다 (인구가 줄어도 다시 열리지 않음).</summary>
    [Serializable]
    public sealed class ChapterGoal
    {
        [SerializeField] private ChapterGoalKind _kind;
        [Tooltip("목표 문구 (비면 종류에 맞춰 자동)")]
        [SerializeField] private string _text;
        [Tooltip("선택 목표 (필수가 아님, 채우면 보상)")]
        [SerializeField] private bool _optional;
        [Tooltip("ReachGrade: 등급 인덱스")]
        [SerializeField, Min(0)] private int _grade;
        [Tooltip("BuildModule: 모듈")]
        [SerializeField] private ModuleData _module;
        [Tooltip("BuildModule · Population · Synthesize · EvolvedKinds: 개수 / 인원 / 횟수 / 종류 수")]
        [SerializeField, Min(0)] private int _count = 1;
        [Tooltip("Stock: 자원")]
        [SerializeField] private ResourceType _resource;
        [Tooltip("Stock: 양 · SurviveSeconds: 초")]
        [SerializeField, Min(0f)] private float _amount;
        [Tooltip("Flag: 표시 이름")]
        [SerializeField] private string _flag;

        [Header("선택 목표 보상")]
        [SerializeField] private List<ResourceAmount> _rewardResources = new List<ResourceAmount>();
        [SerializeField, Min(0)] private int _rewardResearchPoints;
        [SerializeField, Min(0)] private int _rewardFreeRepairs;
        [Tooltip("기록 조각 (14-3 보완: 쓸 연구가 남은 때 다시 잇는 보상)")]
        [SerializeField, Min(0)] private int _rewardFragments;

        public ChapterGoalKind Kind => _kind;
        public string Text => _text;
        public bool Optional => _optional;
        public int Grade => _grade;
        public ModuleData Module => _module;
        public int Count => _count;
        public ResourceType Resource => _resource;
        public float Amount => _amount;
        public string Flag => _flag;
        public IReadOnlyList<ResourceAmount> RewardResources => _rewardResources;
        public int RewardResearchPoints => _rewardResearchPoints;
        public int RewardFreeRepairs => _rewardFreeRepairs;
        public int RewardFragments => _rewardFragments;
        public bool HasReward => _rewardResources.Count > 0 || _rewardResearchPoints > 0 || _rewardFreeRepairs > 0 || _rewardFragments > 0;
    }

    // 13-1 장마다 켜는 규칙 = main 공통 `StationRule` (Data/StationRule.cs, 같은 이름 · 같은 값 — MERGE_NOTES M-1).
    // 2026-10-15 main 합침 때 서사판 정의를 지움. 2 · 3단계 합성은 SynthesisStage2 · SynthesisStage3을 따로 켜야 함.

    /// <summary>13-1: 절정 사건의 종류. 결과 판정은 절정마다 전용 기준 (사용자 결정 2026-10-15).</summary>
    public enum ChapterClimaxKind
    {
        /// <summary>절정 없음 (예고 뒤 바로 '깔끔히 버팀').</summary>
        None,
        /// <summary>그레이박스: 운석 연타 — 파 수 × 파당 피해 개수. 판정 = 파손 · 파괴 개수.</summary>
        MeteorBarrage,
        /// <summary>13-4 1장 '첫 긴 밤': 평소보다 긴 밤 + 운석 몇 개. 판정 = 생명 유지 자원 바닥 시간 · 파괴 개수.</summary>
        LongNight,
        /// <summary>13-5c 2장 '큰 유성우': 방향을 바꿔 가며 특별 유성우 (방향마다 위 파 수 × 파당 개수). 판정 = 막아 낸 비율 · 파괴 개수.</summary>
        DirectionalShower,
        /// <summary>13-6c 3장 '대이주': 섞인 종족 이민선 여러 척이 짧은 간격으로 연달아. 판정 = 받은 인원 비율 · 떠난 주민 · 생명 유지 바닥 시간.</summary>
        GreatMigration,
        /// <summary>14-1d 4장 '파편 띠': 띠가 정거장을 감싸는 동안 새 칸에 짓지 못하고 이민선은 연달아 옴. 판정 = 대이주와 같음.</summary>
        DebrisBand,
        /// <summary>14-2d 5장 '항성 폭풍': 바깥 칸 방사선 몇 배 + 발열 증가 · 방열판 효율 감소, 힘든 주민이 떠남. 판정 = 떠난 주민 · 과열 파손 · 생명 유지 바닥 시간.</summary>
        StellarStorm,
        /// <summary>14-4 6장 '물음의 시간': 종족 대표 청원이 잇달아 옴, 긴장도가 높으면 주민이 떠남. 판정 = 떠난 주민 · 끝 긴장도 · 생명 유지 바닥 시간.</summary>
        Inquiry,
        /// <summary>
        /// 14-5b 7장 '대함대': 평판이 가장 낮은 세력이 기함 단계로 바로 옴 (공통 <see cref="SpaceStation.Simulation.RaidFleetSystem"/>). 기함이 끝나고 정리 시간 뒤 판정 =
        /// 깔끔 = 기함을 꺾고 떠난 주민 '깔끔 떠난 주민' 이하 / 잃음 = 주민 0명 (엔딩 '홀로 남은 AI') / 그 밖 = 피해 (정리 시간 · 떠난 주민 값은 위 칸을 씀).
        /// </summary>
        Armada,
    }

    /// <summary>13-1: 절정 설정 (종류마다 쓰는 값이 다름).</summary>
    [Serializable]
    public sealed class ChapterClimaxSettings
    {
        [SerializeField] private ChapterClimaxKind _kind;
        [SerializeField] private string _title = "위기"; // 화면 용어 = '위기' (사용자 결정 2026-10-25, 코드 · 지난 문서는 '절정')
        [TextArea(2, 4)]
        [SerializeField] private string _description;
        [Tooltip("필수 목표를 채운 뒤 위기까지 남은 시간 (초, [바로 맞이하기]로 당길 수 있음)")]
        [SerializeField, Min(0f)] private float _warningSeconds = 180f;

        [Header("운석 연타 (MeteorBarrage)")]
        [SerializeField, Min(1)] private int _waves = 3;
        [SerializeField, Min(1f)] private float _waveInterval = 20f;
        [SerializeField, Min(1)] private int _hitsPerWave = 2;
        [Tooltip("마지막 파 뒤 결과를 내기까지 (파괴 타이머가 도는 시간)")]
        [SerializeField, Min(0f)] private float _settleSeconds = 30f;
        [Tooltip("깔끔히 버팀: 파손 개수 이하 + 파괴 0")]
        [SerializeField, Min(0)] private int _cleanMaxDamaged = 1;
        [Tooltip("피해를 입고 버팀: 파괴 개수 이하 (넘으면 일부를 잃음)")]
        [SerializeField, Min(0)] private int _hurtMaxDestroyed = 0;

        [Header("긴 밤 (LongNight, 13-4) — 운석은 위 '파 수 × 파당 개수'를 밤 동안 고르게")]
        [Tooltip("덮는 밤 길이 (초, 평소 밤보다 길게)")]
        [SerializeField, Min(10f)] private float _nightSeconds = 180f;
        [Tooltip("깔끔히 버팀: 산소 · 물 · 식량 중 하나라도 바닥이었던 시간 이하 (초) + 파괴 0")]
        [SerializeField, Min(0f)] private float _cleanMaxShortageSeconds = 0f;
        [Tooltip("피해를 입고 버팀: 바닥 시간 이하 (초) + 파괴 개수 이하 (넘으면 일부를 잃음)")]
        [SerializeField, Min(0f)] private float _hurtMaxShortageSeconds = 60f;

        [Header("큰 유성우 (DirectionalShower, 13-5c) — 방향마다 위 '파 수 × 파당 개수', 정리 시간 = 남은 파손을 기다리는 최대 시간")]
        [Tooltip("몇 방향에서 차례로 (같은 방향 연속 없음)")]
        [SerializeField, Min(1)] private int _showerDirections = 2;
        [Tooltip("첫 방향 예보 (초)")]
        [SerializeField, Min(1f)] private float _showerFirstWarning = 120f;
        [Tooltip("다음 방향 예보 (초, 앞 방향이 끝나자마자)")]
        [SerializeField, Min(1f)] private float _showerNextWarning = 40f;
        [Tooltip("깔끔히 버팀: 파괴 0 + 막아 낸 비율 이상 (포탑 격추 · 실드가 빗겨내 빗나감 · 파손 면역)")]
        [SerializeField, Range(0f, 1f)] private float _cleanMinBlocked = 0.5f;

        [Header("대이주 (GreatMigration, 13-6c) — 바닥 시간 문턱은 위 '긴 밤' 값, 정리 시간 = 마지막 배에 답한 뒤 지켜보는 시간")]
        [SerializeField, Min(1)] private int _migrationShips = 3;
        [Tooltip("위기가 시작되고 첫 배가 닿기까지 (초)")]
        [SerializeField, Min(1f)] private float _migrationFirstLead = 20f;
        [Tooltip("앞 배에 답한 뒤 다음 배가 닿기까지 (초)")]
        [SerializeField, Min(1f)] private float _migrationInterval = 45f;
        [SerializeField, Min(1)] private int _migrationSizeMin = 5;
        [SerializeField, Min(1)] private int _migrationSizeMax = 7;
        [Tooltip("넉넉히 맞이함: 받은 인원 비율 이상 + 떠난 주민 이하 + 바닥 시간 이하")]
        [SerializeField, Range(0f, 1f)] private float _cleanMinAccepted = 0.6f;
        [SerializeField, Min(0)] private int _cleanMaxDeparted;
        [Tooltip("빠듯하게 맞이함: 받은 인원 비율 이상 + 떠난 주민 이하 + 바닥 시간 이하 (못 미치면 마지막 등급)")]
        [SerializeField, Range(0f, 1f)] private float _hurtMinAccepted = 0.3f;
        [SerializeField, Min(0)] private int _hurtMaxDeparted = 3;

        [Header("파편 띠 (DebrisBand, 14-1d) — 배 · 판정은 위 대이주 값 (첫 배 = 위기 시작 뒤, 간격 = 앞 배에 답한 뒤)")]
        [Tooltip("띠가 정거장을 감싸는 시간 (초) — 그동안 위기가 시작될 때 비어 있던 칸에는 짓기 · 옮기기 불가 (철거한 자리 다시 짓기 · 합성은 됨). 띠가 지나가고 배에 다 답하면 판정")]
        [SerializeField, Min(1f)] private float _bandSeconds = 360f;

        [Header("항성 폭풍 (StellarStorm, 14-2d) — 판정: 떠난 주민 · 바닥 시간은 위 값, 파손은 위 '깔끔 파손 개수'와 아래")]
        [Tooltip("폭풍 길이 (초)")]
        [SerializeField, Min(1f)] private float _stormSeconds = 360f;
        [Tooltip("우주 방사선 배율")]
        [SerializeField, Min(1f)] private float _stormSpaceMultiplier = 3f;
        [Tooltip("발열 배율")]
        [SerializeField, Min(1f)] private float _stormHeatOutput = 1.5f;
        [Tooltip("방열판 효율 배율")]
        [SerializeField, Range(0f, 1f)] private float _stormHeatRemoval = 0.5f;
        [Tooltip("힘든 주민이 있으면 이 간격(초)마다 떠남")]
        [SerializeField, Min(1f)] private float _stormLeaveInterval = 30f;
        [Tooltip("한 번에 떠나는 수 = 1 + 힘든 주민 ÷ 이 값")]
        [SerializeField, Min(1)] private int _stormLeavePer = 50;
        [Tooltip("피해를 입고 버팀: 과열 파손 개수 이하")]
        [SerializeField, Min(0)] private int _hurtMaxDamaged = 3;

        [Header("물음의 시간 (Inquiry, 14-4) — 판정: 떠난 주민 · 바닥 시간은 위 값, 긴장도는 아래")]
        [Tooltip("위기 길이 (초) — 끝나고 청원에 다 답하면 판정")]
        [SerializeField, Min(1f)] private float _inquirySeconds = 360f;
        [SerializeField, Min(1)] private int _inquiryPetitions = 4;
        [Tooltip("위기가 시작되고 첫 청원까지 (초)")]
        [SerializeField, Min(1f)] private float _inquiryFirstLead = 30f;
        [Tooltip("앞 청원에 답한 뒤 다음 청원까지 (초, '감시 강화'가 늘림)")]
        [SerializeField, Min(1f)] private float _inquiryInterval = 90f;
        [Tooltip("긴장도가 높으면 이 간격(초)마다 떠남")]
        [SerializeField, Min(1f)] private float _inquiryLeaveInterval = 30f;
        [Tooltip("한 번에 떠나는 수: '팽팽함' · '곧 터질 듯'")]
        [SerializeField, Min(0)] private int _inquiryLeaveTense = 1;
        [SerializeField, Min(0)] private int _inquiryLeaveCritical = 3;
        [Tooltip("깔끔 · 빠듯: 끝 긴장도가 이 값 아래")]
        [SerializeField, Min(0f)] private float _cleanMaxTension = 50f;
        [SerializeField, Min(0f)] private float _hurtMaxTension = 75f;

        [Header("결과 이름 (비면 깔끔히 버팀 · 피해를 입고 버팀 · 일부를 잃음)")]
        [SerializeField] private string _cleanLabel;
        [SerializeField] private string _hurtLabel;
        [SerializeField] private string _lostLabel;

        public ChapterClimaxKind Kind => _kind;
        public string Title => _title;
        public string Description => _description;
        public float WarningSeconds => _warningSeconds;
        public int Waves => _waves;
        public float WaveInterval => _waveInterval;
        public int HitsPerWave => _hitsPerWave;
        public float SettleSeconds => _settleSeconds;
        public int CleanMaxDamaged => _cleanMaxDamaged;
        public int HurtMaxDestroyed => _hurtMaxDestroyed;
        public float NightSeconds => _nightSeconds;
        public float CleanMaxShortageSeconds => _cleanMaxShortageSeconds;
        public float HurtMaxShortageSeconds => _hurtMaxShortageSeconds;
        public int ShowerDirections => _showerDirections;
        public float ShowerFirstWarning => _showerFirstWarning;
        public float ShowerNextWarning => _showerNextWarning;
        public float CleanMinBlocked => _cleanMinBlocked;
        public int MigrationShips => Mathf.Max(1, _migrationShips);
        public float MigrationFirstLead => Mathf.Max(1f, _migrationFirstLead);
        public float MigrationInterval => Mathf.Max(1f, _migrationInterval);
        public int MigrationSizeMin => Mathf.Max(1, _migrationSizeMin);
        public int MigrationSizeMax => Mathf.Max(MigrationSizeMin, _migrationSizeMax);
        public float CleanMinAccepted => _cleanMinAccepted;
        public int CleanMaxDeparted => _cleanMaxDeparted;
        public float HurtMinAccepted => _hurtMinAccepted;
        public int HurtMaxDeparted => _hurtMaxDeparted;
        public float BandSeconds => Mathf.Max(1f, _bandSeconds);
        public float StormSeconds => Mathf.Max(1f, _stormSeconds);
        public float StormSpaceMultiplier => _stormSpaceMultiplier;
        public float StormHeatOutput => _stormHeatOutput;
        public float StormHeatRemoval => _stormHeatRemoval;
        public float StormLeaveInterval => Mathf.Max(1f, _stormLeaveInterval);
        public int StormLeavePer => Mathf.Max(1, _stormLeavePer);
        public int HurtMaxDamaged => _hurtMaxDamaged;
        public float InquirySeconds => Mathf.Max(1f, _inquirySeconds);
        public int InquiryPetitions => Mathf.Max(1, _inquiryPetitions);
        public float InquiryFirstLead => Mathf.Max(1f, _inquiryFirstLead);
        public float InquiryInterval => Mathf.Max(1f, _inquiryInterval);
        public float InquiryLeaveInterval => Mathf.Max(1f, _inquiryLeaveInterval);
        public int InquiryLeaveTense => _inquiryLeaveTense;
        public int InquiryLeaveCritical => _inquiryLeaveCritical;
        public float CleanMaxTension => _cleanMaxTension;
        public float HurtMaxTension => _hurtMaxTension;
        public string CleanLabel => _cleanLabel;
        public string HurtLabel => _hurtLabel;
        public string LostLabel => _lostLabel;
    }

    /// <summary>13-1: 장 전환에서 고르는 방주의 방향 하나 (효과 · 코어 성격 축은 13-2).</summary>
    [Serializable]
    public sealed class ChapterChoice
    {
        [SerializeField] private string _id;
        [SerializeField] private string _title;
        [TextArea(2, 4)]
        [SerializeField] private string _description;
        [Tooltip("13-2: 이 방향을 고르면 코어 성격 축이 움직이는 양 (축 · 쪽 · 3단계 크기, 여러 개 가능)")]
        [SerializeField] private List<AxisShift> _shifts = new List<AxisShift>();

        public string Id => _id;
        public string Title => _title;
        public string Description => _description;
        public IReadOnlyList<AxisShift> Shifts => _shifts;
    }

    /// <summary>
    /// 13-1 장 하나 (REDESIGN P3-2: 준비 → 절정 → 전환). 장 틀이 있으면 해금 · 새 요구 · 이벤트 규모 · 규칙은 등급 대신 장이 정한다
    /// (사용자 결정 2026-10-15, D-2). 해금 · 요구는 지금 장까지 누적.
    /// </summary>
    [CreateAssetMenu(menuName = "SpaceStation/Chapter", fileName = "CH_New")]
    public sealed class ChapterData : ScriptableObject
    {
        [SerializeField] private string _displayName = "1장";
        [Tooltip("장 부제 (이야기 이름, 이야기 설계 때)")]
        [SerializeField] private string _subtitle;

        [Header("장 직전 컷신 (13-4, 검은 화면 + 자막)")]
        [Tooltip("말하는 쪽 (자막 위 작은 글씨, 예: 방주 시스템 음성)")]
        [SerializeField] private string _introSpeaker;
        [Tooltip("한 줄씩 나오는 자막. \"코어:\"로 시작하는 줄은 코어의 말 (코어 색 · 코어 기록에 남음)")]
        [SerializeField, TextArea(1, 3)] private List<string> _introLines = new List<string>();
        [Tooltip("이 장의 내부 안내 (들어가면 시작 · 끝까지 하면 표시 'interior', 비면 없음)")]
        [SerializeField] private TutorialData _interiorGuide;
        [Tooltip("14-1c 장이 시작되면 띄우는 짧은 안내 (조작을 막지 않는 안내 · 건너뛸 수 있음 · 끝나거나 건너뛰면 다시 안 뜸, 비면 없음)")]
        [SerializeField] private TutorialData _guide;

        [Header("해금 · 요구 (이 장에서 새로)")]
        [SerializeField] private List<ModuleData> _unlocks = new List<ModuleData>();
        [SerializeField] private List<ResidentNeed> _newNeeds = new List<ResidentNeed>();
        [Tooltip("이 장에서 켜는 규칙 (지난 장 규칙도 누적)")]
        [SerializeField] private StationRule _rules;
        [Tooltip("14-1c: 이 장이 연구 없이 여는 합성 레시피 (지난 장 것도 누적 — 합성하려면 그 단계 규칙도 열려야 함)")]
        [SerializeField] private List<RecipeData> _recipes = new List<RecipeData>();

        [Header("이벤트 규모 (BALANCE 13번과 같은 뜻)")]
        [SerializeField, Min(1)] private int _meteorHitsMin = 1;
        [SerializeField, Min(1)] private int _meteorHitsMax = 1;
        [SerializeField, Min(0.05f)] private float _eventIntervalMultiplier = 1f;
        [SerializeField, Min(0.05f)] private float _eventIntensityMultiplier = 1f;

        [Header("등급 목표를 채우는 순간 (사용자 결정 2026-10-15)")]
        [Tooltip("이 장의 등급 도달 목표를 채우는 순간 생기는 요구 (등급이 오르는 때와 같은 시점, 한 번 생기면 유지)")]
        [SerializeField] private List<ResidentNeed> _gradeUpNeeds = new List<ResidentNeed>();
        [Tooltip("등급 목표를 채우는 순간 이벤트 규모를 아래 값으로 올림 (끄면 장 시작 값 그대로)")]
        [SerializeField] private bool _gradeUpScale;
        [SerializeField, Min(1)] private int _gradeUpMeteorHitsMin = 1;
        [SerializeField, Min(1)] private int _gradeUpMeteorHitsMax = 1;
        [SerializeField, Min(0.05f)] private float _gradeUpEventIntervalMultiplier = 1f;
        [SerializeField, Min(0.05f)] private float _gradeUpEventIntensityMultiplier = 1f;

        [Header("이민선 (13-3, 사용자 결정 2026-10-18 D-9)")]
        [Tooltip("이 장에서 이민선 시계가 도는지 (1장 꺼짐 · 2장부터)")]
        [SerializeField] private bool _ships;
        [SerializeField, Min(10f)] private float _shipInterval = 240f;
        [SerializeField, Min(1)] private int _shipSizeMin = 4;
        [SerializeField, Min(1)] private int _shipSizeMax = 6;
        [Tooltip("도착 몇 초 전에 종족 · 규모를 알리는지")]
        [SerializeField, Min(0f)] private float _shipForecast = 60f;
        [Tooltip("이 장에서 처음 오는 종족 (이 장의 첫 배가 이 종족만 태움, 그 뒤 배는 만난 종족이 섞임)")]
        [SerializeField] private SpeciesData _newSpecies;
        [Tooltip("자연 인구 증가 간격 배율 (이민선이 주된 공급원인 장은 크게)")]
        [SerializeField, Min(0.1f)] private float _growthIntervalScale = 1f;

        [Header("탐사 (13-5a, 사용자 결정 2026-10-18 D-6)")]
        [Tooltip("이 장에서 잡히는 신호의 종류 (비면 신호 없음 · 순서는 섞임). 센서 어레이가 가동 중일 때 생김")]
        [SerializeField] private List<SiteKind> _signals = new List<SiteKind>();
        [Tooltip("정거장 끝에서 지점까지 거리 (칸)")]
        [SerializeField, Min(3)] private int _signalDistanceMin = 6;
        [SerializeField, Min(3)] private int _signalDistanceMax = 10;

        [Header("13-5b 기록 복원")]
        [Tooltip("이 장 위기를 깔끔히 넘기면 받는 기록 조각")]
        [SerializeField, Min(0)] private int _cleanFragments;

        [Header("13-5c 유성우 (규칙 MeteorShower가 열린 장)")]
        [Tooltip("장이 시작되고 첫 유성우까지 (초, 0이면 공통 간격대로)")]
        [SerializeField, Min(0f)] private float _firstShowerDelay;
        [Tooltip("첫 유성우의 파 수 (연습 삼아 작게, 0이면 보통)")]
        [SerializeField, Min(0)] private int _firstShowerWaves = 1;

        [Header("13-6a 정책 (규칙 Policies가 열린 장, 사용자 결정 2026-10-18)")]
        [Tooltip("이 장의 정책 슬롯 수 (0이면 지난 장 설정 그대로)")]
        [SerializeField, Min(0)] private int _policySlots;
        [Tooltip("이 장의 등급 목표를 채우는 순간 더하는 슬롯 (다음 장에도 유지)")]
        [SerializeField, Min(0)] private int _gradeUpPolicySlots;
        [Tooltip("이 장에서 새로 고를 수 있는 정책 (지난 장 것도 누적)")]
        [SerializeField] private List<PolicyData> _policies = new List<PolicyData>();
        [Tooltip("새 정책이 효과를 내기까지 (초)")]
        [SerializeField, Min(0f)] private float _policyApplyDelay = 30f;
        [Tooltip("한 슬롯을 바꾼 뒤 다시 바꿀 수 있기까지 (초)")]
        [SerializeField, Min(0f)] private float _policySwapCooldown = 180f;

        [Header("13-7a 꺼져 가는 지구 (사용자 결정 2026-10-19: 장 안에서 서서히 + 장 전환 때 크게)")]
        [Tooltip("이 장이 시작될 때 켜져 있는 지구 불빛 비율 (앞 장 끝 값에서 여기로 크게 꺼짐)")]
        [SerializeField, Range(0f, 1f)] private float _earthLightsStart = 1f;
        [Tooltip("이 장 안에서 서서히 내려가 닿는 값")]
        [SerializeField, Range(0f, 1f)] private float _earthLightsEnd = 1f;
        [Tooltip("시작 값 → 끝 값까지 걸리는 장 시간 (초)")]
        [SerializeField, Min(1f)] private float _earthDimSeconds = 1800f;
        [Tooltip("마지막 장일 때: 장 전환 연출에서 한 번 더 꺼져 닿는 값 (음수 = 끝 값 그대로)")]
        [SerializeField] private float _earthLightsFinal = -1f;
        [Tooltip("13-8: 장 안에서 불빛이 줄어드는 동안 코어가 알아차리는 횟수 (줄어드는 시간을 이만큼 나눈 지점마다 혼잣말 + 지구 깜빡임, 0 = 없음)")]
        [SerializeField, Min(0)] private int _earthDimNotices = 3;

        [Header("13-7b 장 전환 연출 (사용자 결정 2026-10-19: 방주에 남은 옛 녹음의 조각)")]
        [Tooltip("이 장을 마치고 전환 연출에서 재생되는 인간의 옛 녹음 한 줄 (비면 없음)")]
        [SerializeField, TextArea(1, 3)] private string _transmission;

        [Header("D-21 코어가 배운다 (사용자 결정 2026-12-05: 앞 장 위기에서 배운 편의를 이 장 시작에 엶 · 지난 장 것도 누적 · 연구 · 등급 없이)")]
        [Tooltip("등급으로 열리던 무료 몫 (파손 목록 · 전력 끄는 차례 · 노림 표시 등)")]
        [SerializeField] private List<ConvenienceFeature> _learnFeatures = new List<ConvenienceFeature>();
        [Tooltip("연구로 켜지던 효과 (수리 순서 규칙 · 원격 현장 수리 · 연구 대기열 칸 등 — 값의 뜻은 연구 효과와 같음)")]
        [SerializeField] private List<ResearchModifier> _learnEffects = new List<ResearchModifier>();
        [Tooltip("알림 카드 '코어가 배운 것: ○○' (비면 알리지 않음)")]
        [SerializeField] private string _learnName;
        [Tooltip("알림 카드 뒤에 붙는 쓰는 곳 (합니다체)")]
        [SerializeField] private string _learnHint;

        [Header("준비 목표 · 위기 · 전환")]
        [SerializeField] private List<ChapterGoal> _goals = new List<ChapterGoal>();
        [SerializeField] private ChapterClimaxSettings _climax = new ChapterClimaxSettings();
        [Tooltip("장 전환에서 고르는 방주의 방향 (비면 고르지 않고 넘어감)")]
        [SerializeField] private List<ChapterChoice> _choices = new List<ChapterChoice>();

        public string DisplayName => _displayName;
        public string Subtitle => _subtitle;
        public string IntroSpeaker => _introSpeaker;
        public IReadOnlyList<string> IntroLines => _introLines;
        public TutorialData InteriorGuide => _interiorGuide;
        public TutorialData Guide => _guide;
        public IReadOnlyList<ModuleData> Unlocks => _unlocks;
        public IReadOnlyList<ResidentNeed> NewNeeds => _newNeeds;
        public StationRule Rules => _rules;
        public IReadOnlyList<RecipeData> Recipes => _recipes;
        public int MeteorHitsMin => Mathf.Max(1, _meteorHitsMin);
        public int MeteorHitsMax => Mathf.Max(MeteorHitsMin, _meteorHitsMax);
        public float EventIntervalMultiplier => _eventIntervalMultiplier > 0f ? _eventIntervalMultiplier : 1f;
        public float EventIntensityMultiplier => _eventIntensityMultiplier > 0f ? _eventIntensityMultiplier : 1f;
        public IReadOnlyList<ResidentNeed> GradeUpNeeds => _gradeUpNeeds;
        public bool HasGradeUpScale => _gradeUpScale;
        public int GradeUpMeteorHitsMin => Mathf.Max(1, _gradeUpMeteorHitsMin);
        public int GradeUpMeteorHitsMax => Mathf.Max(GradeUpMeteorHitsMin, _gradeUpMeteorHitsMax);
        public float GradeUpEventIntervalMultiplier => _gradeUpEventIntervalMultiplier > 0f ? _gradeUpEventIntervalMultiplier : 1f;
        public float GradeUpEventIntensityMultiplier => _gradeUpEventIntensityMultiplier > 0f ? _gradeUpEventIntensityMultiplier : 1f;
        public bool Ships => _ships;
        public float ShipInterval => Mathf.Max(10f, _shipInterval);
        public int ShipSizeMin => Mathf.Max(1, _shipSizeMin);
        public int ShipSizeMax => Mathf.Max(ShipSizeMin, _shipSizeMax);
        public float ShipForecast => Mathf.Max(0f, _shipForecast);
        public SpeciesData NewSpecies => _newSpecies;
        public float GrowthIntervalScale => _growthIntervalScale > 0f ? _growthIntervalScale : 1f;
        public IReadOnlyList<SiteKind> Signals => _signals;
        public int SignalDistanceMin => Mathf.Max(3, _signalDistanceMin);
        public int SignalDistanceMax => Mathf.Max(SignalDistanceMin, _signalDistanceMax);
        public int CleanFragments => _cleanFragments;
        public float FirstShowerDelay => _firstShowerDelay;
        public int FirstShowerWaves => _firstShowerWaves;
        public int PolicySlots => _policySlots;
        public int GradeUpPolicySlots => _gradeUpPolicySlots;
        public IReadOnlyList<PolicyData> Policies => _policies;
        public float PolicyApplyDelay => _policyApplyDelay;
        public float PolicySwapCooldown => _policySwapCooldown;
        public float EarthLightsStart => _earthLightsStart;
        public float EarthLightsEnd => _earthLightsEnd;
        public float EarthDimSeconds => Mathf.Max(1f, _earthDimSeconds);
        public float EarthLightsFinal => _earthLightsFinal >= 0f ? Mathf.Clamp01(_earthLightsFinal) : _earthLightsEnd;
        public int EarthDimNotices => _earthDimNotices;
        public string Transmission => _transmission;
        public IReadOnlyList<ConvenienceFeature> LearnFeatures => _learnFeatures;
        public IReadOnlyList<ResearchModifier> LearnEffects => _learnEffects;
        public string LearnName => _learnName;
        public string LearnHint => _learnHint;
        /// <summary>D-21 이 장이 여는 편의가 있는지.</summary>
        public bool Learns => _learnFeatures.Count > 0 || _learnEffects.Count > 0;

        /// <summary>D-21 편집기 · 시험: 이 장이 여는 편의를 정함.</summary>
        public void EditorSetLearning(IEnumerable<ConvenienceFeature> features, IEnumerable<ResearchModifier> effects, string name, string hint)
        {
            _learnFeatures = features != null ? new List<ConvenienceFeature>(features) : new List<ConvenienceFeature>();
            _learnEffects = effects != null ? new List<ResearchModifier>(effects) : new List<ResearchModifier>();
            _learnName = name;
            _learnHint = hint;
        }

        public IReadOnlyList<ChapterGoal> Goals => _goals;
        public ChapterClimaxSettings Climax => _climax;
        public IReadOnlyList<ChapterChoice> Choices => _choices;
    }
}
