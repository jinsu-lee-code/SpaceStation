using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Simulation;
using UnityEditor;
using UnityEngine;

namespace SpaceStation.Editor.Balance
{
    /// <summary>
    /// 13-8 준비 ① 캠페인 봇에 쓸 서사판 데이터 — 게임 씬 <see cref="SimulationHost"/>와 같은 구성 (종류마다 에셋 하나라 종류로 찾음).
    /// 장 = 노멀 적용본 (캠페인 = 단일 난이도 노멀, D-12), 연구 = 기록 4갈래 + 정비 자동화 (씬 연구 목록과 같음, 13-5b).
    /// </summary>
    public sealed class CampaignBotAssets
    {
        public ChapterConfig Chapters;
        public CoreConfig Core;
        public ArkShipConfig Ark;
        public ExplorationConfig Exploration;
        public RecordConfig Records;
        public SocietyConfig Society;
        public PolicyConfig Policies;
        /// <summary>14-5e 7장 방문 세력 + 함대 습격 (게임 씬과 같은 `ContactConfig` — `_fleet` = 캠페인 함대, 세부 전투 켬). 규칙이 7장에서 열기 전엔 아무것도 안 함.</summary>
        public ContactConfig Contact;
        public readonly List<ResearchCategoryData> Research = new List<ResearchCategoryData>();
        /// <summary>절정 대비에 짓는 모듈 (이민선 앞 빈 집 · 유성우 예보 방향 방어).</summary>
        public ModuleData Housing, Shield, Turret;
        /// <summary>14-1e 파편 띠 예고 동안 여유를 쌓는 차례 (한 바퀴씩 — 띠 동안엔 새 칸에 못 지음).</summary>
        public readonly List<ModuleData> BandReserve = new List<ModuleData>();
        /// <summary>14-2e 5장: 필수 목표 방열판 · 항성 폭풍 앞 집의 얇은 면을 덮는 장갑 격벽.</summary>
        public ModuleData Radiator, Armor;
        /// <summary>12-05 사람처럼 정비 자동화: 연구가 열리면 짓는 첫 연구소.</summary>
        public ModuleData Lab;
        /// <summary>12-05 사람처럼 전력 막대: 실제 전력이 모자라면 더 짓는 태양광 (밤 부족이 크면 핵융합로).</summary>
        public ModuleData Solar, Fusion;
        /// <summary>12-05 사람처럼 생명 유지 먼저: 보호선 대기 중 줄어드는 자원의 생산 모듈.</summary>
        public ModuleData Oxygen, Water, Farm;
        /// <summary>12-05 사람처럼 차폐실 위주: 5장 폭풍 대비.</summary>
        public ModuleData Shelter;
        /// <summary>12-06 사람처럼 치안: 치안이 모자라면 더 합성하는 보안청 레시피.</summary>
        public RecipeData SecurityBureau;

        private static readonly string[] ResearchFiles =
        {
            "Records/RC_RecordSurvival", "Records/RC_RecordStructure", "Records/RC_RecordDefense", "Records/RC_RecordLife", "RC_Automation",
        };

        public static CampaignBotAssets Load()
        {
            var a = new CampaignBotAssets
            {
                Chapters = Find<ChapterConfig>(c => c.Count > 0),
                Core = Find<CoreConfig>(),
                Ark = Find<ArkShipConfig>(),
                Exploration = Find<ExplorationConfig>(),
                Records = Find<RecordConfig>(),
                Society = Find<SocietyConfig>(),
                Policies = Find<PolicyConfig>(),
                Contact = AssetDatabase.LoadAssetAtPath<ContactConfig>("Assets/_Project/Data/Contact/ContactConfig.asset"),
            };
            var normal = AssetDatabase.LoadAssetAtPath<DifficultyPreset>("Assets/_Project/Data/Difficulty/DIFF_Normal.asset");
            if (a.Chapters != null && normal != null)
                a.Chapters = normal.ApplyTo(a.Chapters);
            foreach (string file in ResearchFiles)
            {
                var c = AssetDatabase.LoadAssetAtPath<ResearchCategoryData>($"Assets/_Project/Data/Research/{file}.asset");
                if (c != null)
                    a.Research.Add(c);
            }
            a.Housing = AssetDatabase.LoadAssetAtPath<ModuleData>("Assets/_Project/Data/Modules/MD_Habitat.asset");
            a.Shield = AssetDatabase.LoadAssetAtPath<ModuleData>("Assets/_Project/Data/Modules/MD_Shield.asset");
            a.Turret = AssetDatabase.LoadAssetAtPath<ModuleData>("Assets/_Project/Data/Modules/MD_Turret.asset");
            a.Radiator = AssetDatabase.LoadAssetAtPath<ModuleData>("Assets/_Project/Data/Modules/MD_Radiator.asset");
            a.Armor = AssetDatabase.LoadAssetAtPath<ModuleData>("Assets/_Project/Data/Modules/MD_ArmorBulkhead.asset");
            a.Lab = AssetDatabase.LoadAssetAtPath<ModuleData>("Assets/_Project/Data/Modules/MD_ResearchLab.asset");
            a.Solar = AssetDatabase.LoadAssetAtPath<ModuleData>("Assets/_Project/Data/Modules/MD_Solar.asset");
            a.Fusion = AssetDatabase.LoadAssetAtPath<ModuleData>("Assets/_Project/Data/Modules/MD_FusionReactor.asset");
            a.Oxygen = AssetDatabase.LoadAssetAtPath<ModuleData>("Assets/_Project/Data/Modules/MD_Oxygen.asset");
            a.Water = AssetDatabase.LoadAssetAtPath<ModuleData>("Assets/_Project/Data/Modules/MD_WaterRecycler.asset");
            a.Farm = AssetDatabase.LoadAssetAtPath<ModuleData>("Assets/_Project/Data/Modules/MD_Farm.asset");
            a.Shelter = AssetDatabase.LoadAssetAtPath<ModuleData>("Assets/_Project/Data/Modules/MD_RadiationShelter.asset");
            a.SecurityBureau = AssetDatabase.LoadAssetAtPath<RecipeData>("Assets/_Project/Data/Recipes/RC_SecurityBureau.asset");
            foreach (string file in new[] { "MD_Battery", "MD_Oxygen", "MD_WaterRecycler", "MD_Storage", "MD_Farm", "MD_Solar" })
            {
                var m = AssetDatabase.LoadAssetAtPath<ModuleData>($"Assets/_Project/Data/Modules/{file}.asset");
                if (m != null)
                    a.BandReserve.Add(m);
            }
            return a;
        }

        private static T Find<T>(Func<T, bool> ok = null) where T : UnityEngine.Object
        {
            foreach (string guid in AssetDatabase.FindAssets("t:" + typeof(T).Name))
            {
                var asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null && (ok == null || ok(asset)))
                    return asset;
            }
            return null;
        }
    }

    /// <summary>캠페인 봇 한 판의 장 기록 (시각 = 판 시작부터, 다시 시작으로 되돌아간 시간 포함).</summary>
    public sealed class CampaignChapterRun
    {
        public float Start = float.NaN;
        /// <summary>필수 목표를 다 채워 절정 예고가 시작된 때 (처음).</summary>
        public float Warning = float.NaN;
        public float Climax = float.NaN;
        /// <summary>절정이 끝난 때 (마지막 — 다시 시작했으면 성공한 시도).</summary>
        public float End = float.NaN;
        public bool HasOutcome;
        public ChapterOutcome Outcome;
        /// <summary>절정 결과 사유 한 줄 (결과 화면과 같음 — 막은 비율 · 받은 비율 등).</summary>
        public string Summary = "";
        /// <summary>14-2e 위기 시작 때 상태 한 줄 (항성 폭풍 — 과열 · 위험 · 힘든 주민 등, 판별 사유 뒤에 붙임).</summary>
        public string Note = "";
        public int Population = -1;
        /// <summary>14-3 장 끝 긴장도 (-1 = 끝나지 않음).</summary>
        public int Tension = -1;
        /// <summary>이 장에서 게임 오버가 난 횟수 · 그중 체크포인트로 다시 시작한 횟수.</summary>
        public int Falls, Retries;
        /// <summary>2026-12-05 무너진 까닭 (게임 오버 사유 · 그때 장 단계) — 5장 게임 오버가 떠남 때문인지 가리려고.</summary>
        public readonly List<string> FallReasons = new List<string>();
        /// <summary>2026-12-05 폭풍 장 준비 중 진단 줄 (산소 · 과열 · 전력 · 금속, 90초마다).</summary>
        public readonly List<string> Diag = new List<string>();
        /// <summary>절정 중 운석: 전체 · 격추 · 빗겨냄 · 면역 · 장갑 격벽이 대신 맞음 (판정은 둘 다 막음 — 사용자 결정 2026-10-25).</summary>
        public int ClimaxMeteors, ClimaxBlocked, ClimaxArmorHits;
        /// <summary>절정 예고 중에 평소 유성우가 떨어졌는지 (그 파손이 절정 동안 파괴로 넘어가면 절정 판정의 파괴로 셈).</summary>
        public bool ShowerInWarning;
    }

    /// <summary>캠페인 봇 한 판 결과 (<see cref="BalanceRunResult.Extra"/>).</summary>
    public sealed class CampaignBotStats
    {
        public CampaignChapterRun[] Chapters = new CampaignChapterRun[0];
        public bool Finished;
        public float FinishedAt = float.NaN;
        public bool GameOver;
        public int Accepted, Partial, Refused, Offered, Boarded;
        public float ProbeAt = float.NaN, PolicyAt = float.NaN;
        public string Choices = "";
        /// <summary>절정 대비로 지은 수: 이민선 앞 거주 · 유성우 예보 방향 실드 · 포탑.</summary>
        public int PrepHousing, PrepDefense;
        /// <summary>14-1e 파편 띠 예고 동안 쌓은 여유 (발전 · 생명 유지 · 저장).</summary>
        public int PrepBand;
        /// <summary>14-2e 항성 폭풍 예고 동안 집 바깥 면에 덮은 장갑 격벽 · 지은 방열판.</summary>
        public int PrepStorm, PrepRadiators;
        /// <summary>12-05 사람처럼 차폐실 위주: 폭풍 앞에 지은 차폐실.</summary>
        public int PrepShelters;
        /// <summary>기록 연구 단계 (<see cref="CampaignBotAssets.Research"/> 순서 — 공통 요약의 연구 줄은 분야 번호가 겹쳐 서사판에서 틀림).</summary>
        public int[] ResearchLevels = new int[0];
        /// <summary>14-1e 합성: 마친 수 · 그중 있던 모듈을 그대로 합친 수 · 처음 시작한 때 · 끝날 때 진화 모듈 종류.</summary>
        public int Syntheses, InPlace, EvolvedKinds;
        public float FirstSynthesisAt = float.NaN;
        /// <summary>12-05 사람처럼 정비 자동화: 첫 연구소를 지은 때 · 정비 자동화가 열린 때 (판 시작부터 초).</summary>
        public float FirstLab = float.NaN, AutomationAt = float.NaN;
        /// <summary>12-05 사람처럼 전력 막대: 실제 전력이 모자라 더 지은 태양광 수.</summary>
        public int PowerBarSolar, PowerBarFusion;
        /// <summary>12-05 사람처럼 생명 유지 먼저: 보호선 대기 중 지은 산소 · 물 · 식량 생산 모듈 수.</summary>
        public int LifeFirstBuilds;
        /// <summary>12-06 사람처럼 치안: 판 끝에 있는 보안청 수 (6장 목표 몫 포함).</summary>
        public int SecurityBureaus;
        /// <summary>12-06 사람처럼 집 식히기: 환경 불만이 오를 때 힘든 집에 붙인 방열판 · 차폐실.</summary>
        public int CoolRadiators, CoolShelters;
        /// <summary>12-06 사람처럼 옮겨서 식히기: 5장 폭풍 앞 · 동안 묻힌 위험 모듈 (또는 맞닿은 발열원)을 옮긴 수.</summary>
        public int HeatMoves;
        /// <summary>14-5e 7장 외부 접촉: 방문 대응 (실제로 처리된 것 — 해독 전 교역이 막히면 경계) · 시작한 습격 단계 · 침입 드론 · 포수석 명중.</summary>
        public int Trades, Negotiates, Guards, Scouts, Fleets, Flagships, DronesCleared, DronesMissed, GunnerHits;
        /// <summary>고른 비장의 카드 이름 (빈 값 = 안 고름) · 썼는지 · 7장 선택 목표 ('우호' · 함대 막아 냄).</summary>
        public string Trump = "";
        public bool TrumpUsed, Friendly, FleetHeld;
    }

    /// <summary>
    /// 13-8 준비 ① 서사판 캠페인 봇 (사용자 결정 2026-10-25, S5-3): 공통 봇(건설 · 수리 · 정비 · 연구) 위에 게임과 같은 서사판 시스템을 붙이고
    /// 봇이 직접 해야 하는 것만 처리한다 (main M-46 고리).
    /// - 필수 목표만: 2장 센서 어레이를 짓고 탐사선으로 신호 밝히기 · 3장 정책 하나 시행 (등급 도달은 공통 봇, 코어 기동은 튜토리얼이 없어 저절로)
    /// - 이민선 답 = 봇 성향 (성장 쪽 모두 받기 · 가운데 빈 집만큼 · 안전 쪽은 위기 때 거부)
    /// - 장 끝 방향 · 3장 정책 = 시드마다 무작위 (같은 시드 = 같은 선택)
    /// - 실패 안전망 흉내: 장 시작 · 절정 예고 때 상태를 잡아 두고, 게임 오버면 절정 직전부터 → (두 번째 뒤에는) 장 처음부터, 장마다 3번까지
    /// - 절정 대비 (사용자 결정 2026-10-25, 첫 측정 뒤 · <see cref="Prepare"/>): 이민선 예보 · 대이주 예고 때 빈 집을 미리 (성향: 성장 쪽 전부 · 가운데 3/4 · 안전 쪽 절반),
    ///   유성우 예보 중 오는 방향 앞면을 가장 많이 덮는 자리에 실드 · 포탑 (예보 한 번에 평소 1 · 절정 2, 안전 쪽 +1)
    /// - 금속 관리 (같은 결정, main M-47 고리): 내구도 효율이 하는 일에 걸리지 않는 모듈(거주 · 배터리 · 창고 · 센서 …, 장갑 격벽은 빼고)은 늦게 정비 ·
    ///   재건축 (<see cref="IdleMaintainAt"/> · <see cref="IdleRebuildBelow"/>, 공통 봇은 모두 55 · 55 → 첫 측정에서 정비 · 재건축이 금속 수입을 거의 다 씀)
    /// - 14-1e 4장: 합성은 공통 봇이 함 (재료를 새 자리에 지어 합침, main M-116 합성 규칙부터 · 칸 제한을 봄). 파편 띠 예고 · 띠 동안 빈 집이 모자라면
    ///   새 칸을 못 쓰므로 있던 거주 모듈을 그 자리에서 합쳐 수용을 늘림 (<see cref="GrowHousingInPlace"/>).
    /// </summary>
    public sealed class CampaignBotExtension : IBalanceExtension
    {
        /// <summary>장마다 다시 시작 상한 (넘으면 그 판 게임 오버).</summary>
        public const int RetryLimit = 3;
        private const float Accept = 0.33f;
        /// <summary>절정 대비 · 금속 관리를 하는지 (비교 측정용, 기본 켬 — 끄면 첫 측정과 같은 봇).</summary>
        public static bool Prepare = true;
        /// <summary>14-1e 측정: 이 장 번호(1부터)를 마치면 판을 끝냄 (0 = 캠페인 끝까지 — 아직 그레이박스인 뒤 장을 돌지 않으려고).</summary>
        public static int StopAfterChapter;
        /// <summary>있던 모듈을 합칠 자리 찾기 간격 (게임 초, 찾는 값이 커서 결정마다 하지 않음).</summary>
        private const float InPlaceInterval = 30f;
        /// <summary>늦게 정비해도 되는 모듈(<see cref="Idle"/>): 이 내구도 아래면 정비 (운석 한 발 -20에도 0이 안 되게) · 정비 뒤 최대가 이 아래면 재건축.</summary>
        public const float IdleMaintainAt = 30f, IdleRebuildBelow = 45f;
        private const float PrepDefenseScore = 100f; // 덮는 앞면 모듈 하나당 (조밀 · 인접 점수보다 크게)
        /// <summary>
        /// 14-5e 포수석 흉내 (사람 플레이): 기함 단계 동안 이만큼 앉아 있음 (드론을 끄는 동안은 빼고) · 쏜 탄이 맞을 확률.
        /// 0이면 포탑 반격 · 비장의 카드만 (비교 측정용). 가안 = 30% · 60%.
        /// </summary>
        public static float GunnerShare = 0.3f, GunnerHit = 0.6f;
        /// <summary>14-5e 침입 드론 끄기 흉내: 붙은 모듈에 닿기까지 · 드론 하나마다 (게임 초 — 길게 누르기 1.5초 + 겨누고 옮기기).</summary>
        public const float DroneReach = 10f, DronePer = 3f;

        private readonly CampaignBotAssets _a;
        private readonly CampaignBotStats _stats = new CampaignBotStats();
        private readonly List<ExploreSite> _sites = new List<ExploreSite>();
        private StationSimulation _sim;
        private ChapterSystem _chapters;
        private ArkShipSystem _ark;
        private SocialEventSystem _social;
        private ExplorationSystem _explore;
        private BalanceBotPersona _persona;
        private System.Random _choiceRng;
        private int _attempt;
        private float _now;
        private StationState _chapterCp, _climaxCp;
        private int _chapterCpIndex = -1, _climaxCpIndex = -1;
        private bool _wantChapterCp, _wantClimaxCp;
        private BalanceBot _policyBot;
        private bool _defendWarning;
        private int _defendBuilt;
        private readonly List<ModuleInstance> _facing = new List<ModuleInstance>();
        private readonly List<ModuleInstance> _covered = new List<ModuleInstance>();
        private float _nextInPlace;
        private int _bandReserveAt;
        // 14-5e 7장 외부 접촉 · 함대
        private int _seed;
        private System.Random _fightRng;
        private float _lastDecide = float.NaN;
        private float _gunClock, _droneClock;
        private int _dronesOff;
        private ModuleInstance _droneTarget;
        private RaidStage _raidSeen;

        public CampaignBotExtension(CampaignBotAssets assets) => _a = assets ?? throw new ArgumentNullException(nameof(assets));

        public bool Finished => _chapters != null
            && (_chapters.Phase == ChapterPhase.Finished || (StopAfterChapter > 0 && _chapters.Index >= StopAfterChapter));

        public void Configure(StationSimulationSettings settings, int seed)
        {
            settings.Chapters = _a.Chapters;
            settings.Policies = _a.Policies;
            settings.Contact = _a.Contact; // 14-5e 7장 (규칙이 열기 전엔 난수도 쓰지 않음 → 1 ~ 6장 결과 그대로)
        }

        /// <summary>게임 씬 <see cref="SimulationHost"/>와 같은 순서로 서사판 시스템을 붙임 (다시 시작이면 새 시뮬레이션에 또 — 상태는 그 뒤 복원).</summary>
        public void Attach(StationSimulation sim, int seed)
        {
            _sim = sim;
            if (_persona == null)
            {
                _persona = BalanceBot.Persona ? BalanceBotPersona.FromSeed(seed) : BalanceBotPersona.Neutral;
                _choiceRng = new System.Random(seed * 7349 + 101);
                _seed = seed;
                int count = _a.Chapters != null ? _a.Chapters.Count : 0;
                _stats.Chapters = new CampaignChapterRun[count];
                for (int i = 0; i < count; i++)
                    _stats.Chapters[i] = new CampaignChapterRun();
                if (count > 0)
                    _stats.Chapters[0].Start = 0f;
                _wantChapterCp = true; // 새 캠페인 = 1장 처음
            }
            var arkRng = new System.Random(seed * 613 + 5 + _attempt * 7);
            var exploreRng = new System.Random(seed * 389 + 11 + _attempt * 13);
            if (_a.Core != null)
                sim.AddSystem(new CorePersonalitySystem(_a.Core), TickStepNames.Progression);
            _ark = _a.Ark != null && sim.Chapters != null ? sim.AddSystem(new ArkShipSystem(_a.Ark, () => (float)arkRng.NextDouble()), TickStepNames.Population) : null;
            _explore = _a.Exploration != null && sim.Chapters != null ? sim.AddSystem(new ExplorationSystem(_a.Exploration, () => (float)exploreRng.NextDouble()), TickStepNames.Population) : null;
            if (_explore != null)
                sim.AddSystem(new ChapterExploration(), _explore.Key); // CONNECT M8: 장 신호 · 표시 · 기록
            if (sim.Chapters != null)
                sim.AddSystem(new ChapterShowerSystem(), TickStepNames.Events);
            if (_a.Records != null && sim.Chapters != null)
                sim.AddSystem(new RecordArchiveSystem(_a.Records), TickStepNames.Research);
            if (sim.Policies != null && sim.Chapters != null)
                sim.AddSystem(new ChapterPolicySystem(_a.Society), TickStepNames.Population);
            if (_a.Society != null && sim.Chapters != null)
                sim.AddSystem(new TensionSystem(_a.Society), TickStepNames.Population);
            if (_a.Society != null && sim.Chapters != null)
                sim.AddSystem(new HomeComfortSystem(_a.Society), TickStepNames.Population);
            _social = _a.Society != null && _a.Society.Events != null && sim.Chapters != null
                ? sim.AddSystem(new SocialEventSystem(_a.Society, _a.Society.Events), TickStepNames.Population) : null;
            if (sim.Contact != null && sim.Chapters != null)
                sim.AddSystem(new ChapterRaid(), TickStepNames.Events); // 14-5 7장 목표 표시 · 위기 대함대
            _chapters = sim.Chapters;
            if (_chapters != null)
            {
                _chapters.ChapterStarted += HandleChapterStarted;
                _chapters.WarningStarted += HandleWarning;
                _chapters.ClimaxStarted += HandleClimax;
                _chapters.ClimaxEnded += HandleClimaxEnded;
            }
            sim.MeteorResolved += HandleMeteor;
            sim.Damage.Damaged += HandleHeatDamage;
            sim.Population.PopulationChanged += HandleBandPopulation;
            _defendWarning = false;
            _stormNoted = false;
            _stormBlocked.Clear();
            _moveBlocked.Clear();
            _fightRng = new System.Random(seed * 2741 + 17 + _attempt * 31);
            _lastDecide = float.NaN;
            _gunClock = _droneClock = 0f;
            _dronesOff = 0;
            _droneTarget = null;
            _raidSeen = RaidStage.None;
            _attempt++;
            _nextDiagAt = 0f;
            _lastDiagMetal = -1f;
            _powerShortFor = 0f;
            _nextPowerBuild = 0f;
            System.Array.Clear(_lifeShortFor, 0, _lifeShortFor.Length);
            _nextLifeBuild = 0f;
            _securityShortFor = 0f;
            _environmentShortFor = 0f;
        }

        private float _nextDiagAt;
        private float _lastDiagMetal = -1f, _lastDiagBuilt, _lastDiagUpkeep, _lastDiagRepair;
        private int _lastDiagRebuilds, _lastDiagAutoMaintain, _lastDiagAutoRebuild;
        private BalanceBot _bot;

        /// <summary>2026-12-05 4장부터 준비 · 예고 중 2분마다 한 줄 (산소 · 과열 · 전력 · 금속 흐름) — 5장 산소 바닥 · 7장 시드 4 무너짐 까닭 찾기.</summary>
        private void DiagnoseStormPrep()
        {
            var c = Current;
            // 12-05 금속 흐름: 4장 (파편 띠)부터 — 시드 1은 5장 시작에 금속 10, 4장부터 바닥 / 7장: 시드 4가 준비 중 산소 바닥 4번
            if (c == null || _chapters.Current == null || _chapters.Index < 3 || _chapters.Phase == ChapterPhase.Climax
                || _chapters.Phase == ChapterPhase.Transition || _now < _nextDiagAt || c.Diag.Count >= 40)
                return;
            _nextDiagAt = _now + 120f;
            c.Diag.Add(DiagLine());
        }

        /// <summary>진단 한 줄 (2분마다 · 무너진 순간). 금속 흐름은 지난 줄과의 차이.</summary>
        private string DiagLine()
        {
            var heat = _sim.Heat;
            bool heatOn = heat != null && heat.Active;
            if (heatOn)
                heat.Recalculate();
            int over = 0, oxy = 0, oxyOver = 0, fusion = 0, fusionOver = 0, armor = 0, battery = 0, total = 0, damaged = 0, tracked = 0, weak = 0;
            float durSum = 0f, maxSum = 0f;
            foreach (var m in _sim.Grid.Modules)
            {
                if (m.Data == null)
                    continue;
                total++;
                if (_sim.Durability.TryGetInfo(m, out var info))
                {
                    tracked++;
                    durSum += info.Current;
                    maxSum += info.Max;
                    if (_sim.Durability.EfficiencyFor(info.Current) < 1f)
                        weak++; // 내구도가 낮아 생산이 줄어든 모듈
                }
                if (m.Data == _a.Armor)
                    armor++;
                if (m.Data.name.Contains("Battery"))
                    battery++;
                if (_sim.Damage.IsDamaged(m))
                    damaged++;
                bool o = heatOn && heat.IsOverheated(m);
                if (o)
                    over++;
                if (m.Data.name.Contains("Oxygen"))
                {
                    oxy++;
                    if (o) oxyOver++;
                }
                if (m.Data.name.Contains("Fusion"))
                {
                    fusion++;
                    if (o) fusionOver++;
                }
            }
            var res = _sim.Resources;
            float metal = res.GetStock(ResourceType.Metal);
            float built = _bot != null ? _bot.ModulesBuilt : 0f;
            float upkeep = _bot != null ? _bot.MetalSpentOnUpkeep : 0f, repair = _bot != null ? _bot.MetalSpentOnRepairs : 0f;
            int rebuilds = _bot != null ? _bot.Rebuilds : 0;
            int autoMaintain = _sim.Automation.AutoMaintainCount, autoRebuild = _sim.Automation.AutoRebuildCount;
            string flow = _lastDiagMetal >= 0f
                ? $" (2분 전 {_lastDiagMetal:0} · 그새 지은 모듈 {built - _lastDiagBuilt:0} · 봇 손 정비 금속 {upkeep - _lastDiagUpkeep:0} (재건축 {rebuilds - _lastDiagRebuilds}번) · 자동 정비 {autoMaintain - _lastDiagAutoMaintain}번 · 자동 재건축 {autoRebuild - _lastDiagAutoRebuild}번 · 수리 금속 {repair - _lastDiagRepair:0})"
                : "";
            _lastDiagAutoMaintain = autoMaintain;
            _lastDiagAutoRebuild = autoRebuild;
            _lastDiagMetal = metal;
            _lastDiagBuilt = built;
            _lastDiagUpkeep = upkeep;
            _lastDiagRepair = repair;
            _lastDiagRebuilds = rebuilds;
            string dur = tracked > 0 ? $" · 내구도 평균 {durSum / tracked:0}/{maxSum / tracked:0} · 효율 떨어진 모듈 {weak}" : "";
            string storm = res.PowerSupplyMultiplier < 0.999f ? $" · 태양 폭풍 발전 ×{res.PowerSupplyMultiplier:0.00}" : "";
            var tension = _sim.GetSystem<TensionSystem>();
            string tensionText = tension != null && _chapters.Index >= 5 ? $" · 긴장도 {tension.Value:0} (분당 {tension.NetPerMinute:+0.0;-0.0} · 오름 {tension.RisingCauses()})" : "";
            float security = SecurityRatio();
            if (security >= 0f)
                tensionText += $" · 치안 {security:0.00} (보안청 {(_a.SecurityBureau != null ? CountModules(_a.SecurityBureau.Result) : 0)})";
            tensionText += StressText();
            return $"{_chapters.ChapterSeconds / 60f:0.0}분 시도 {_attempt} · 등급 {_sim.Progression.GradeIndex} · 전력 효율 {res.PowerEfficiency:0.00}{storm}{tensionText} · 밤 부족 {(_bot != null ? _bot.NightDeficit : 0f):0}{dur} · 금속 {metal:0}/{res.GetCapacity(ResourceType.Metal):0}{flow} · 금속 생산 {res.GetProduction(ResourceType.Metal):0.0} · 소비 {res.GetConsumption(ResourceType.Metal):0.0}/초 · 봇 할 일 {(_bot != null ? _bot.LastNeed : "-")} · 자동 정비 {(!_sim.Effects.MaintenanceAutomation ? "없음" : _sim.Automation.WaitingForReserve ? "보호선 대기" : "켬")} · 모듈 {total} (장갑 {armor} · 배터리 {battery} · 핵융합로 {fusion} · 파손 {damaged}) · 산소 {res.GetStock(ResourceType.Oxygen):0} (생산 {res.GetProduction(ResourceType.Oxygen):0.0} · 소비 {res.GetConsumption(ResourceType.Oxygen):0.0}) · 과열 {over} (산소기 {oxyOver} · 핵융합 {fusionOver}) · 전력 {res.PowerSupply:0}/{res.PowerDemand:0} · 인구 {res.Population}/{res.HousingCapacity}";
        }

        public void Decide(BalanceBot bot, float elapsed)
        {
            _now = elapsed;
            _bot = bot;
            float dt = float.IsNaN(_lastDecide) ? 0f : Mathf.Clamp(elapsed - _lastDecide, 0f, 5f);
            _lastDecide = elapsed;
            if (_chapters == null)
                return;
            // 체크포인트는 그 사건이 난 틱 다음 결정 때 (다른 시스템이 같은 순간을 다 처리한 뒤 — 게임은 다음 프레임에 저장)
            if (_wantChapterCp)
            {
                _chapterCp = StationStateSerializer.Capture(_sim);
                _chapterCpIndex = _chapters.Index;
                _wantChapterCp = false;
            }
            if (_wantClimaxCp)
            {
                _climaxCp = StationStateSerializer.Capture(_sim);
                _climaxCpIndex = _chapters.Index;
                _wantClimaxCp = false;
            }
            if (_sim.Session.IsGameOver)
                return;
            DiagnoseStormPrep();
            if (float.IsNaN(_stats.FirstSynthesisAt) && _sim.Synthesis != null && _sim.Synthesis.Jobs.Count > 0)
                _stats.FirstSynthesisAt = elapsed;
            if (float.IsNaN(_stats.AutomationAt) && _sim.Effects.MaintenanceAutomation)
                _stats.AutomationAt = elapsed;
            if (_chapters.Phase == ChapterPhase.Transition)
            {
                Choose();
                return;
            }
            if (_chapters.Phase == ChapterPhase.Finished)
            {
                if (float.IsNaN(_stats.FinishedAt))
                    _stats.FinishedAt = elapsed;
                return;
            }
            var shower = _sim.MeteorShower;
            if (_chapters.Phase == ChapterPhase.Warning && shower != null && shower.Phase == MeteorShowerSystem.ShowerPhase.Falling && !shower.IsRaid && Current != null)
                Current.ShowerInWarning = true;
            AnswerShip();
            AnswerSocial();
            Explore(bot);
            EnactPolicy();
            // 14-5e 7장: 방문 대응 · 비장의 카드 · 침입 드론 · 포수석 (사람이 하는 일 — 위기 대비와 상관없이)
            AnswerContact();
            PickTrump();
            UseTrump();
            ClearDrones(dt);
            Gunner(dt);
            CountRaids();
            NoteBandShortage();
            if (!Prepare)
                return;
            UsePolicy(bot);
            BuildFirstLab(bot);
            WatchPowerBar(bot, dt);
            WatchLifeSupport(bot, dt);
            WatchSecurity(dt);
            WatchEnvironment(dt);
            CoolHomes();
            PrepareHousing(bot);
            PrepareBand(bot);
            GrowHousingInPlace();
            BuildRadiatorGoal(bot);
            NoteStorm();
            PrepareRadiators();
            MoveOutOfHeat();
            PrepareStorm();
            DefendShower(bot);
        }

        /// <summary>폭풍이 시작된 뒤 첫 결정 때 상태를 기록 (측정 사유 줄).</summary>
        private void NoteStorm()
        {
            var chapter = _chapters.Current;
            var run = Current;
            if (run == null || chapter == null || chapter.Climax.Kind != ChapterClimaxKind.StellarStorm || _chapters.Phase != ChapterPhase.Climax)
                return;
            if (_stormNoted)
            {
                NoteStormHomes(run);
                return;
            }
            _stormNoted = true;
            _stormNotedAt = _now;
            _stormHomesNoted = false;
            var heat = _sim.Heat;
            heat.Recalculate();
            int over = 0, danger = 0, buried = 0, radiators = 0;
            foreach (var kv in heat.HeatMap)
            {
                if (heat.IsOverheated(kv.Key))
                    over++;
                if (!heat.IsDanger(kv.Key) || kv.Key == _sim.Core)
                    continue;
                danger++;
                if (!HasFreeFace(kv.Key))
                    buried++;
            }
            foreach (var m in _sim.Grid.Modules)
                if (m.Data == _a.Radiator)
                    radiators++;
            int stressed = _sim.Residents != null ? _sim.Residents.StressedCount : 0;
            run.Note = $" · 폭풍 시작: 과열 {over} · 위험 {danger} (빈 면 없음 {buried}) · 힘든 {stressed} · 인구 {_sim.Resources.Population} · 방열판 {radiators} · 대피 정원 {_sim.Radiation.ShelterCapacity} · 금속 {_sim.Resources.GetStock(ResourceType.Metal):0}";
        }

        /// <summary>폭풍 1분째 집 상태 — 힘든 주민이 열 때문인지 방사선 때문인지 (측정 사유 줄).</summary>
        private void NoteStormHomes(CampaignChapterRun run)
        {
            if (_stormHomesNoted || _now - _stormNotedAt < 60f || _sim.Residents == null)
                return;
            _stormHomesNoted = true;
            var roster = _sim.Residents;
            float heatLimit = _sim.Balance.HomeHeatComfort, radiationLimit = _sim.Radiation.Comfort;
            int all = 0, hot = 0, radiated = 0, both = 0;
            foreach (var home in roster.Homes)
            {
                int capacity = roster.GetCapacity(home);
                bool h = _sim.Heat.HeatOf(home) > heatLimit, r = _sim.Radiation.LevelOf(home) > radiationLimit;
                all += capacity;
                if (h && r)
                    both += capacity;
                else if (h)
                    hot += capacity;
                else if (r)
                    radiated += capacity;
            }
            int stressed = 0, stressedPenguin = 0;
            foreach (var resident in roster.Residents)
            {
                if (roster.StressAt(resident, resident.Home) <= 0f)
                    continue;
                stressed++;
                if (resident.Kind == "penguin")
                    stressedPenguin++;
            }
            run.Note += $" · 1분째: 힘든 {stressed} (펭귄 {stressedPenguin}) · 수용 {all} 중 뜨거움 {hot} · 방사선 {radiated} · 둘 다 {both}";
        }

        private bool HasFreeFace(ModuleInstance module)
        {
            foreach (var c in module.Cells)
                foreach (var d in GridDirections.Faces)
                    if (!_sim.Grid.IsOccupied(c + d))
                        return true;
            return false;
        }

        /// <summary>14-2e 5장 필수 목표 '방열판 하나 짓기' (봇은 평소 방열판을 짓지 않음).</summary>
        private void BuildRadiatorGoal(BalanceBot bot)
        {
            var chapter = _chapters.Current;
            if (chapter == null || chapter.Climax.Kind != ChapterClimaxKind.StellarStorm || _a.Radiator == null || _chapters.Phase != ChapterPhase.Preparation)
                return;
            foreach (var m in _sim.Grid.Modules)
                if (m.Data == _a.Radiator)
                    return;
            bot.TryBuild(_a.Radiator);
        }

        /// <summary>
        /// 14-2e 항성 폭풍 준비 · 예고: 폭풍 때 안전한 집(두 겹 이상 안쪽)의 수용이 인구 + 여유보다 적으면, 안전에 가장 가까운 집의 얇은 면에 장갑 격벽 (결정마다 하나).
        /// 사람이 장 카드를 보고 집 바깥을 미리 덮는 일 — 준비 동안은 금속이 넉넉할 때만, 예고부터는 되는 만큼. 힘든 주민은 안전한 빈집으로 저절로 옮겨 감 (main M-120). 핵융합로 바로 옆 집은 덮어도 소용없어 건너뜀.
        /// </summary>
        private void PrepareStorm()
        {
            var chapter = _chapters.Current;
            var roster = _sim.Residents;
            bool warning = _chapters.Phase == ChapterPhase.Warning;
            if (chapter == null || chapter.Climax.Kind != ChapterClimaxKind.StellarStorm || (!warning && _chapters.Phase != ChapterPhase.Preparation) || roster == null)
                return;
            if (PrepareShelters(chapter, warning))
                return; // 12-05 사람처럼 차폐실 위주 (장갑은 차폐실을 못 지을 때만)
            if (_a.Armor == null || !_sim.CanAfford(_a.Armor))
                return;
            if (!warning && _sim.Resources.GetStock(ResourceType.Metal) < _sim.Resources.GetCapacity(ResourceType.Metal) * StormEarlyMetalRatio)
                return;
            var radiation = _sim.Radiation;
            float comfort = radiation.Comfort;
            float scale = chapter.Climax.StormSpaceMultiplier / Mathf.Max(1f, radiation.SpaceMultiplier);
            int safe = 0, bestKey = -1;
            ModuleInstance best = null;
            float heatLimit = _sim.Balance.HomeHeatComfort;
            foreach (var home in roster.Homes)
            {
                if (_sim.Heat.HeatOf(home) * chapter.Climax.StormHeatOutput > heatLimit)
                    continue; // 폭풍 때 뜨거운 집은 덮어도 힘듦 (방열판 몫)
                int layers = radiation.LayersOf(home);
                if (radiation.SpaceLevel(layers) * scale <= comfort)
                {
                    safe += roster.GetCapacity(home);
                    continue;
                }
                if (radiation.LevelOf(home) > comfort || _stormBlocked.Contains(home))
                    continue;
                int key = layers * 1000 + roster.GetCapacity(home);
                if (key > bestKey)
                {
                    bestKey = key;
                    best = home;
                }
            }
            if (best == null || safe >= _sim.Resources.Population + StormHousingMargin)
                return;
            if (ShieldThinFace(best))
                _stats.PrepStorm++;
            else
                _stormBlocked.Add(best);
        }

        /// <summary>
        /// 12-05 사람처럼 차폐실 위주 (끄면 예전 장갑 덮기): 폭풍 때 힘들 집 (폭풍 배율로 본 방사선 − 맞닿은 차폐 &gt; 한도, 또는 폭풍 열 &gt; 한도)에 사는 주민이
        /// 안전한 집의 빈자리 + 차폐실 대피 정원 (12명, 폭풍 때 힘든 주민을 세지 않음 — 열 · 방사선 모두) + 여유보다 많으면, 그런 집에 가장 많이 맞닿는 자리에 차폐실 (결정마다 하나, 맞닿은 집 방사선 -3).
        /// 넉넉하면 장갑을 짓지 않음. 차폐실을 지을 수 없으면 (잠김 · 자리 없음) false → 예전 장갑.
        /// 측정 근거: 직접 플레이는 차폐실 위주 — 동쪽 집 8채 (72명) = 장갑 지붕 약 70개 · 금속 1660 · 배치 560초 / 차폐실 6기 · 금속 1254 · 48초,
        /// 15기 (대피 180)로 힘든 주민 155 → 29 (BALANCE 서사판 6). 봇은 금속이 늘수록 폭풍 앞 장갑 65.6 → 96.4개 · 5장 깔끔 0.
        /// </summary>
        public static bool HumanShelter = true;
        private readonly Dictionary<ModuleInstance, int> _occupants = new Dictionary<ModuleInstance, int>();
        private readonly HashSet<ModuleInstance> _riskHomes = new HashSet<ModuleInstance>();
        private readonly HashSet<ModuleInstance> _seen = new HashSet<ModuleInstance>();

        /// <returns>차폐실 쪽이 맡음 (장갑 건너뜀).</returns>
        private bool PrepareShelters(ChapterData chapter, bool warning)
        {
            if (!HumanShelter || _a.Shelter == null || _bot == null || _sim.CheckBuildable(_a.Shelter) != PlacementResult.Valid)
                return false;
            var roster = _sim.Residents;
            var radiation = _sim.Radiation;
            float comfort = radiation.Comfort;
            float scale = chapter.Climax.StormSpaceMultiplier / Mathf.Max(1f, radiation.SpaceMultiplier);
            float heatLimit = _sim.Balance.HomeHeatComfort;
            _occupants.Clear();
            foreach (var r in roster.Residents)
                if (r.Home != null)
                    _occupants[r.Home] = (_occupants.TryGetValue(r.Home, out int n) ? n : 0) + 1;
            _riskHomes.Clear();
            int atRisk = 0, spareSafe = 0;
            foreach (var home in roster.Homes)
            {
                int occupied = _occupants.TryGetValue(home, out int o) ? o : 0;
                bool hot = _sim.Heat.HeatOf(home) * chapter.Climax.StormHeatOutput > heatLimit;
                bool radiated = radiation.SpaceLevel(radiation.LayersOf(home)) * scale - ShieldAround(home) > comfort;
                if (hot || radiated)
                {
                    atRisk += occupied;
                    _riskHomes.Add(home);
                }
                else
                    spareSafe += Mathf.Max(0, roster.GetCapacity(home) - occupied);
            }
            int shelter = 0;
            foreach (var m in _sim.Grid.Modules)
                if (m.Data != null)
                    shelter += m.Data.ShelterCapacity; // 짓는 중인 것도 셈 (또 짓지 않게)
            if (atRisk + StormHousingMargin <= spareSafe + shelter)
                return true;
            // 준비 동안은 금속이 넉넉하고 자동 정비가 보호선 대기가 아닐 때만 (다른 건설과 같은 멈춤 — 1차 측정 시드 3이 5장 시작에 차폐실 15기로 금속을 비워 산소 바닥 1번)
            if (!_sim.CanAfford(_a.Shelter)
                || (!warning && (_sim.Resources.GetStock(ResourceType.Metal) < _sim.Resources.GetCapacity(ResourceType.Metal) * StormEarlyMetalRatio
                                 || (AutomationOn && _sim.Automation.WaitingForReserve))))
                return true; // 모음
            if (_bot.TryBuild(_a.Shelter, ShelterScore))
                _stats.PrepShelters++;
            return true;
        }

        /// <summary>맞닿은 가동 중 모듈의 방사선 차폐 합 (차폐실 · 차폐벽 3, 장갑 1 …).</summary>
        private float ShieldAround(ModuleInstance home)
        {
            _seen.Clear();
            float sum = 0f;
            foreach (var c in home.Cells)
                foreach (var d in GridDirections.Faces)
                    if (_sim.Grid.TryGetModule(c + d, out var m) && m != home && m.Data != null && m.Data.RadiationRemoval > 0f
                        && _sim.Connectivity.IsActive(m) && _seen.Add(m))
                        sum += m.Data.RadiationRemoval;
            return sum;
        }

        /// <summary>차폐실 자리 점수: 맞닿는 힘들 집의 주민 수 (집마다 한 번).</summary>
        private float ShelterScore(IReadOnlyList<Vector3Int> cells)
        {
            _seen.Clear();
            int residents = 0;
            foreach (var c in cells)
                foreach (var d in GridDirections.Faces)
                    if (_sim.Grid.TryGetModule(c + d, out var m) && _riskHomes.Contains(m) && _seen.Add(m))
                        residents += _occupants.TryGetValue(m, out int n) ? n : 0;
            return residents * 30f;
        }

        /// <summary>
        /// 14-2e 항성 폭풍 예고 3분 · 폭풍 동안: 폭풍 때 위험 수준이 되는 모듈과, 편한 집이 모자라면 한도를 조금 넘는 뜨거운 집에 방열판 — 그런 모듈을 가장 많이 맞닿는 빈 칸 (바깥 면이 남는 곳, 결정마다 하나).
        /// 사람이 J 지도를 보고 짓는 일 (예고 때는 폭풍 배율로 다시 계산해 봄).
        /// </summary>
        private void PrepareRadiators()
        {
            var chapter = _chapters.Current;
            bool warning = _chapters.Phase == ChapterPhase.Warning;
            if (chapter == null || chapter.Climax.Kind != ChapterClimaxKind.StellarStorm || (!warning && _chapters.Phase != ChapterPhase.Climax) || _a.Radiator == null
                || !_sim.CanAfford(_a.Radiator))
                return;
            var heat = _sim.Heat;
            var grid = _sim.Grid;
            if (warning)
            {
                heat.OutputScale = chapter.Climax.StormHeatOutput;
                heat.RemovalScale = chapter.Climax.StormHeatRemoval;
            }
            heat.Recalculate();
            var roster = _sim.Residents;
            var radiation = _sim.Radiation;
            float heatLimit = _sim.Balance.HomeHeatComfort;
            float spaceScale = chapter.Climax.StormSpaceMultiplier / Mathf.Max(1f, radiation.SpaceMultiplier);
            int cool = 0;
            if (roster != null)
                foreach (var home in roster.Homes)
                    if (heat.HeatOf(home) <= heatLimit && radiation.SpaceLevel(radiation.LayersOf(home)) * spaceScale <= radiation.Comfort)
                        cool += roster.GetCapacity(home);
            bool coolHomes = roster != null && cool < _sim.Resources.Population + StormHousingMargin;
            _radiatorSpots.Clear();
            foreach (var kv in heat.HeatMap)
            {
                bool danger = heat.IsDanger(kv.Key) && kv.Key != _sim.Core;
                bool hotHome = coolHomes && roster.GetCapacity(kv.Key) > 0 && kv.Value > heatLimit && kv.Value - heatLimit <= StormRadiatorReach;
                if (!danger && !hotHome)
                    continue;
                foreach (var c in kv.Key.Cells)
                    foreach (var d in GridDirections.Faces)
                    {
                        var p = c + d;
                        if (grid.IsOccupied(p))
                            continue;
                        _radiatorSpots.TryGetValue(p, out int n);
                        _radiatorSpots[p] = n + 1;
                    }
            }
            if (warning)
            {
                heat.OutputScale = 1f;
                heat.RemovalScale = 1f;
                heat.Recalculate();
            }
            Vector3Int best = default;
            int bestCount = 0;
            foreach (var kv in _radiatorSpots)
            {
                if (kv.Value <= bestCount)
                    continue;
                bool open = false;
                foreach (var d in GridDirections.Faces)
                    open |= !grid.IsOccupied(kv.Key + d);
                if (open && _sim.EvaluatePlacement(_a.Radiator, kv.Key, 0) == PlacementResult.Valid)
                {
                    best = kv.Key;
                    bestCount = kv.Value;
                }
            }
            if (bestCount > 0 && _sim.TryPlace(_a.Radiator, best, 0, out _))
                _stats.PrepRadiators++;
        }

        /// <summary>
        /// 12-06 사람처럼 옮겨서 식히기 (끄면 예전 봇): 5장 폭풍 예고 · 폭풍 동안 폭풍 배율로 위험선 (− 여유 <see cref="HeatMoveMargin"/>)에 닿는 모듈 중
        /// 빈 면이 없어 방열판을 붙일 수 없는 것 — J 지도에서 '위험'을 보고 과열 알림 ('발열 모듈과 떨어뜨리거나 방열판을 붙이세요')대로 하는 사람 흉내:
        /// 그 모듈을 (못 옮기면 맞닿은 발열원을 열이 큰 것부터) 발열원에서 2칸 넘게 떨어진 자리로 옮김 (이동 비용 = 건설비 20%, 결정마다 하나 · 옛 자리에 가장 가까운 곳).
        /// 발열원은 옮긴 뒤 바깥 면이 남는 자리 (방열판을 붙일 수 있게) · 방출 센 모듈은 집과 1칸 넘게 떨어진 자리. 다른 모듈이 끊기면 되돌림. 자리가 없으면 그 장에서는 그 모듈을 다시 보지 않음.
        /// 측정 근거 (`20261206_045651`): 5장 피해 2판 모두 과열 파손 1개 — 시드 4 핵융합로 (폭풍 288초째 열 12.2 / 위험 12, 빈 면 0, 2칸 안 핵융합로 8 · 제련소 3) ·
        /// 시드 5 회전 링 (폭풍 시작부터 15.1 / 12, 빈 면 0, 핵융합로 12). 공통 봇이 핵융합로를 몰아 지어 묻힌 자리 — 방열판은 맞닿은 모듈만 식혀 손쓸 수 없었음.
        /// </summary>
        public static bool HumanHeatMove = true;
        private const float HeatMoveMargin = 1f;
        private readonly HashSet<ModuleInstance> _moveBlocked = new HashSet<ModuleInstance>();
        private readonly List<ModuleInstance> _moveCandidates = new List<ModuleInstance>();
        private readonly HashSet<Vector3Int> _hotCells = new HashSet<Vector3Int>();
        private readonly HashSet<Vector3Int> _freeCells = new HashSet<Vector3Int>();
        private readonly HashSet<(Vector3Int, int)> _moveTried = new HashSet<(Vector3Int, int)>();
        private readonly List<Vector3Int> _moveCells = new List<Vector3Int>();

        private void MoveOutOfHeat()
        {
            var chapter = _chapters.Current;
            bool warning = _chapters.Phase == ChapterPhase.Warning;
            var heat = _sim.Heat;
            if (!HumanHeatMove || chapter == null || chapter.Climax.Kind != ChapterClimaxKind.StellarStorm || (!warning && _chapters.Phase != ChapterPhase.Climax) || !heat.Active)
                return;
            if (warning)
            {
                heat.OutputScale = chapter.Climax.StormHeatOutput;
                heat.RemovalScale = chapter.Climax.StormHeatRemoval;
            }
            heat.Recalculate();
            ModuleInstance worst = null;
            float worstOver = float.MinValue;
            foreach (var kv in heat.HeatMap)
            {
                var m = kv.Key;
                if (m == _sim.Core || m.Data == null || _moveBlocked.Contains(m))
                    continue;
                float over = kv.Value - (heat.DangerOf(m) - HeatMoveMargin);
                if (over < 0f || over <= worstOver || HasRadiatorSpot(m))
                    continue;
                worst = m;
                worstOver = over;
            }
            if (warning)
            {
                heat.OutputScale = 1f;
                heat.RemovalScale = 1f;
                heat.Recalculate();
            }
            if (worst == null)
                return;
            _moveCandidates.Clear();
            foreach (var s in _sim.Grid.Modules)
                if (s != worst && s.Data != null && s.Data.HeatOutput > 0f && _sim.IsRunning(s) && CellDistance(s, worst) <= 1)
                    _moveCandidates.Add(s);
            _moveCandidates.Sort((a, b) => b.Data.HeatOutput.CompareTo(a.Data.HeatOutput));
            _moveCandidates.Insert(0, worst);
            foreach (var c in _moveCandidates)
                if (!_moveBlocked.Contains(c) && _sim.CheckMovable(c) == MoveBlock.None && TryMoveCool(c))
                {
                    _stats.HeatMoves++;
                    return;
                }
            _moveBlocked.Add(worst);
        }

        /// <summary>맞닿은 빈 칸 중 방열판이 동작할 자리 (놓은 뒤에도 바깥 면이 남음)가 있는지.</summary>
        private bool HasRadiatorSpot(ModuleInstance m)
        {
            if (_a.Radiator == null)
                return false;
            var grid = _sim.Grid;
            foreach (var cell in m.Cells)
                foreach (var d in GridDirections.Faces)
                {
                    var p = cell + d;
                    if (grid.IsOccupied(p))
                        continue;
                    bool open = false;
                    foreach (var e in GridDirections.Faces)
                        open |= !grid.IsOccupied(p + e);
                    if (open && _sim.EvaluatePlacement(_a.Radiator, p, 0) == PlacementResult.Valid)
                        return true;
                }
            return false;
        }

        private static int CellDistance(ModuleInstance a, ModuleInstance b)
        {
            int best = int.MaxValue;
            foreach (var p in a.Cells)
                foreach (var q in b.Cells)
                    best = Mathf.Min(best, Mathf.Max(Mathf.Abs(p.x - q.x), Mathf.Max(Mathf.Abs(p.y - q.y), Mathf.Abs(p.z - q.z))));
            return best;
        }

        /// <summary>발열원 (자신 빼고)에서 2칸 넘게 떨어진, 옛 자리에 가장 가까운 자리로 옮김. 끊기는 모듈이 생기면 되돌리고 false.</summary>
        private bool TryMoveCool(ModuleInstance c)
        {
            var grid = _sim.Grid;
            _hotCells.Clear();
            _freeCells.Clear();
            foreach (var m in grid.Modules)
            {
                if (m == c || m.Data == null)
                    continue;
                foreach (var cell in m.Cells)
                {
                    foreach (var d in GridDirections.Faces)
                        if (!grid.TryGetModule(cell + d, out var o) || o == c)
                            _freeCells.Add(cell + d);
                    if (m.Data.HeatOutput > 0f && _sim.IsRunning(m))
                        for (int dx = -2; dx <= 2; dx++)
                        for (int dy = -2; dy <= 2; dy++)
                        for (int dz = -2; dz <= 2; dz++)
                            _hotCells.Add(new Vector3Int(cell.x + dx, cell.y + dy, cell.z + dz));
                }
            }
            bool source = c.Data.HeatOutput > 0f;
            bool emits = c.Data.RadiationOutput > _sim.Balance.RadiationComfort;
            var offsets = c.Data.CellOffsets;
            var from = c.Origin;
            float bestScore = float.MaxValue;
            Vector3Int bestOrigin = default;
            int bestRotation = 0;
            _moveTried.Clear();
            foreach (var f in _freeCells)
                for (int rotation = 0; rotation < 4; rotation++)
                    foreach (var o in offsets)
                    {
                        var origin = f - GridDirections.Rotate(o, rotation);
                        if (!_moveTried.Add((origin, rotation)))
                            continue;
                        float score = (origin - from).sqrMagnitude;
                        if (score >= bestScore)
                            continue;
                        _moveCells.Clear();
                        bool ok = true;
                        foreach (var o2 in offsets)
                        {
                            var p = origin + GridDirections.Rotate(o2, rotation);
                            if (_hotCells.Contains(p) || (grid.TryGetModule(p, out var occ) && occ != c))
                            {
                                ok = false;
                                break;
                            }
                            _moveCells.Add(p);
                        }
                        if (!ok || (source && !HasFreeFace(_moveCells, c)) || (emits && NearHome(_moveCells, c))
                            || _sim.EvaluateMove(c, origin, rotation) != PlacementResult.Valid)
                            continue;
                        bestScore = score;
                        bestOrigin = origin;
                        bestRotation = rotation;
                    }
            if (bestScore == float.MaxValue)
                return false;
            var oldOrigin = c.Origin;
            int oldRotation = c.Rotation;
            int active = _sim.Connectivity.ActiveCount;
            if (!_sim.TryMove(c, bestOrigin, bestRotation))
                return false;
            if (_sim.Connectivity.ActiveCount < active)
            {
                _sim.TryMove(c, oldOrigin, oldRotation); // 끊기는 자리 — 되돌림 (다시 이동 비용)
                _moveBlocked.Add(c);
                return false;
            }
            _sim.Heat.Recalculate();
            return true;
        }

        /// <summary>그 칸들 (옮길 모듈 c의 새 자리)에 바깥 면이 남는지 — c의 옛 칸은 빈 칸으로 봄.</summary>
        private bool HasFreeFace(List<Vector3Int> cells, ModuleInstance c)
        {
            foreach (var cell in cells)
                foreach (var d in GridDirections.Faces)
                {
                    var p = cell + d;
                    if (!cells.Contains(p) && (!_sim.Grid.TryGetModule(p, out var o) || o == c))
                        return true;
                }
            return false;
        }

        /// <summary>그 칸들에서 1칸 안 (대각 포함)에 집이 있는지 (방출 센 모듈을 옮길 때 — 바로 옆 집은 방사선 5).</summary>
        private bool NearHome(List<Vector3Int> cells, ModuleInstance c)
        {
            foreach (var cell in cells)
                for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                for (int dz = -1; dz <= 1; dz++)
                    if (_sim.Grid.TryGetModule(new Vector3Int(cell.x + dx, cell.y + dy, cell.z + dz), out var m) && m != c && m.Data != null && m.Data.HousingCapacity > 0)
                        return true;
            return false;
        }

        private readonly Dictionary<Vector3Int, int> _radiatorSpots = new Dictionary<Vector3Int, int>();
        private bool _stormNoted, _stormHomesNoted;
        private float _stormNotedAt;

        private const float StormEarlyMetalRatio = 0.5f;
        private const float StormRadiatorReach = 4f; // 폭풍 때 방열판 둘로 내릴 수 있는 만큼까지만 뜨거운 집을 챙김
        private const int StormHousingMargin = 20;
        private const int StormSafeLayers = 2;
        private const int StormRayCells = 16;
        private readonly HashSet<ModuleInstance> _stormBlocked = new HashSet<ModuleInstance>();

        /// <summary>집 칸에서 두께가 모자란 방향의 첫 빈 칸에 장갑 격벽.</summary>
        private bool ShieldThinFace(ModuleInstance home)
        {
            var grid = _sim.Grid;
            foreach (var cell in home.Cells)
                foreach (var dir in GridDirections.Faces)
                {
                    int thickness = 0;
                    Vector3Int? free = null;
                    var p = cell + dir;
                    for (int i = 0; i < StormRayCells; i++, p += dir)
                    {
                        if (grid.TryGetModule(p, out var other))
                        {
                            if (other != home)
                                thickness += other.Data != null ? other.Data.RadiationLayers : 1;
                        }
                        else if (free == null)
                            free = p;
                    }
                    if (thickness >= StormSafeLayers || free == null)
                        continue;
                    if (_sim.EvaluatePlacement(_a.Armor, free.Value, 0) == PlacementResult.Valid && _sim.TryPlace(_a.Armor, free.Value, 0, out _))
                        return true;
                }
            return false;
        }

        /// <summary>
        /// 14-1e 파편 띠 예고 3분 동안 여유를 쌓음: 평소 봇은 모자란 만큼만 그때그때 짓는데 띠 6분 동안은 새 칸이 막혀, 밤 전력 · 생명 유지가 모자라면 바로 무너졌음
        /// (11-01 측정). 사람이 예고를 보고 미리 짓는 일 — 배터리 · 산소 · 물 · 창고 · 농장 · 태양광을 차례로, 결정마다 하나 (금속이 되는 만큼).
        /// 12-06 사람처럼 띠 동안 늘 인구 몫 (<see cref="HumanBandGrowth"/>): 차례 끝에 거주 한 차례 — 빈 집이 배 몫 + 띠 동안 자연 증가 몫보다 적으면 거주 하나 (아니면 건너뜀).
        /// </summary>
        private void PrepareBand(BalanceBot bot)
        {
            var chapter = _chapters.Current;
            if (chapter == null || chapter.Climax.Kind != ChapterClimaxKind.DebrisBand || _chapters.Phase != ChapterPhase.Warning || _a.BandReserve.Count == 0)
                return;
            bool housingTurn = HumanBandGrowth && _a.Housing != null && _ark != null;
            int slot = _bandReserveAt % (_a.BandReserve.Count + (housingTurn ? 1 : 0));
            if (slot == _a.BandReserve.Count)
            {
                if (_ark.FreeHousing < HousingTarget() + BandGrowthMargin(chapter))
                {
                    if (bot.TryBuild(_a.Housing))
                    {
                        _bandReserveAt++;
                        _stats.PrepHousing++;
                    }
                    return;
                }
                _bandReserveAt++;
                slot = 0;
            }
            var next = _a.BandReserve[slot];
            if (bot.TryBuild(next))
            {
                _bandReserveAt++;
                _stats.PrepBand++;
            }
        }

        /// <summary>
        /// 14-1e 파편 띠 예고 · 띠 동안 오는 배를 받을 빈 집이 모자라면: 있던 재료 모듈이 규격을 빈틈없이 채운 자리를 찾아 수용이 느는 레시피를 합침
        /// (사람이 할 '같은 칸에서 더 많이 받기'). 새 재료를 짓는 합성은 띠 동안 막혀 공통 봇이 멈추므로 따로 둠.
        /// </summary>
        private void GrowHousingInPlace()
        {
            var syn = _sim.Synthesis;
            var chapter = _chapters.Current;
            if (syn == null || _ark == null || chapter == null || chapter.Climax.Kind != ChapterClimaxKind.DebrisBand
                || (_chapters.Phase != ChapterPhase.Warning && _chapters.Phase != ChapterPhase.Climax) || _now < _nextInPlace)
                return;
            _nextInPlace = _now + InPlaceInterval;
            if (_ark.FreeHousing >= chapter.Climax.MigrationSizeMax)
                return;
            foreach (var recipe in chapter.Recipes)
            {
                if (recipe == null || recipe.Result == null || recipe.Result.HousingCapacity <= 0 || !syn.IsUnlocked(recipe)
                    || !_sim.Resources.CanAfford(syn.GetCost(recipe)))
                    continue;
                if (TryInPlace(recipe))
                {
                    _stats.InPlace++;
                    return;
                }
            }
        }

        /// <summary>첫 재료 모듈마다 규격의 칸 × 회전을 맞춰 봄 (재료가 규격 안에 있어야 하므로 이 자리면 충분).</summary>
        private bool TryInPlace(RecipeData recipe)
        {
            var syn = _sim.Synthesis;
            var first = recipe.Ingredients.Count > 0 ? recipe.Ingredients[0].Module : null;
            if (first == null)
                return false;
            foreach (var m in _sim.Grid.Modules)
            {
                if (m.Data != first || syn.IsHalted(m))
                    continue;
                for (int rotation = 0; rotation < 4; rotation++)
                    foreach (var offset in StationGrid.ResolveCells(recipe.Result.CellOffsets, Vector3Int.zero, rotation))
                    {
                        var origin = m.Origin - offset;
                        if (syn.Evaluate(recipe, origin, rotation) == SynthesisResult.Valid
                            && syn.TryStart(recipe, origin, rotation, out _) == SynthesisResult.Valid)
                            return true;
                    }
            }
            return false;
        }

        /// <summary>금속 관리: 이 봇(다시 시작이면 새 봇)에 정비 기준 고리를 한 번 꽂음.</summary>
        private void UsePolicy(BalanceBot bot)
        {
            if (_policyBot == bot)
                return;
            _policyBot = bot;
            bot.MaintainAtFor = m => AutomationOn ? UrgentManualAt : Idle(m.Data) ? IdleMaintainAt : BalanceBot.DefaultMaintainAt;
            bot.RebuildBelowFor = m => AutomationOn ? 0f : Idle(m.Data) ? IdleRebuildBelow : BalanceBot.DefaultRebuildBelowMax;
            bot.SynthesisWanted = WantsSynthesis;
            if (HumanSecurity)
                bot.SynthesisCap = SynthesisCap;
            if (HumanArmor)
            {
                bot.ShowerBlocksFor = ShowerBlocks;
                bot.DecoyArmor = false;
            }
            if (HumanAutomation)
            {
                bot.ResearchFirst = AutomationFirst;
                bot.HoldForUpkeep = () => AutomationOn && _sim.Automation.WaitingForReserve;
            }
        }

        /// <summary>
        /// 12-05 사람처럼 생명 유지 먼저 (끄면 예전 봇): 보호선 대기로 건설을 멈춘 동안, 산소 · 물 · 식량 중 하나가 순수지 0 아래로 <see cref="LifeShortSeconds"/>초 넘게 이어지고
        /// 재고가 저장 한도의 절반 아래면 그 생산 모듈만 하나씩 지음 (전력이 모자란 동안은 빼고 — 그땐 전력 막대 쪽). 줄어드는 물탱크를 본 사람 흉내.
        /// 측정 근거 (`20261205_233930`): 시드 2 3장 준비 중 물 339 → 0 · 산소 바닥 148초 = 잃음 — 금속 70 ~ 170은 있었는데 보호선 대기로 물 재활용기를 안 지음.
        /// 1차 (멈춤을 통째로 풂, `20261205_234858`): 캠페인 끝 5/5 → 3/5 · 4장 무너짐 7 (폭동 4) — 보호선 대기를 풀면 자동 정비가 굶음 (`20261205_215343`과 같은 꼴).
        /// </summary>
        public static bool HumanLifeFirst = true;
        private const float LifeShortSeconds = 20f;
        private const float LifeBuildInterval = 5f;
        private readonly float[] _lifeShortFor = new float[3];
        private float _nextLifeBuild;
        private static readonly ResourceType[] LifeTypes = { ResourceType.Oxygen, ResourceType.Water, ResourceType.Food };

        private void WatchLifeSupport(BalanceBot bot, float dt)
        {
            var r = _sim.Resources;
            bool holding = HumanLifeFirst && AutomationOn && _sim.Automation.WaitingForReserve && r.PowerEfficiency >= 0.999f;
            for (int i = 0; i < LifeTypes.Length; i++)
            {
                var type = LifeTypes[i];
                bool falling = holding && r.GetNetRate(type) < 0f && r.GetStock(type) < r.GetCapacity(type) * 0.5f;
                _lifeShortFor[i] = falling ? _lifeShortFor[i] + dt : 0f;
                if (_lifeShortFor[i] < LifeShortSeconds || _now < _nextLifeBuild)
                    continue;
                var data = i == 0 ? _a.Oxygen : i == 1 ? _a.Water : _a.Farm;
                if (data == null)
                    continue;
                _nextLifeBuild = _now + LifeBuildInterval;
                if (bot.TryBuild(data))
                    _stats.LifeFirstBuilds++;
                return;
            }
        }

        /// <summary>
        /// 12-06 사람처럼 치안 (끄면 예전 봇): 긴장도 '치안 불안'이 <see cref="SecurityShortSeconds"/>초 넘게 오르면 보안청을 하나 더 합성 (한 번에 하나씩 — 진행 중 합성 포함).
        /// '새 요구 치안' 알림 · 장 카드 '가장 큰 원인: 치안 불안 · 보안청 · 치안 본부 짓기'를 본 사람 흉내.
        /// 측정 근거 (`20261206_005212` 시드 1): 공통 봇은 레시피마다 진화 모듈 1개 · 캠페인 봇은 필수 목표 레시피만 → 6장 목표 보안청 1채뿐.
        /// 6장 등급이 오른 뒤 (인구 400) 치안이 모자라 7장에 쌓인 양 치안 불안 123 · 환경 불만 46 · 정책 반발 32 (가라앉음 분당 2.2) → 7장 34분에 100, 5판 모두 장 끝 100.
        /// </summary>
        public static bool HumanSecurity = true;
        private const float SecurityShortSeconds = 20f;
        private float _securityShortFor;

        private bool SecurityShort => HumanSecurity && _securityShortFor >= SecurityShortSeconds;

        private void WatchSecurity(float dt)
        {
            var tension = _sim.GetSystem<TensionSystem>();
            bool rising = HumanSecurity && tension != null && tension.RatePerMinute(TensionSystem.Source.Security) > 0.01f;
            _securityShortFor = rising ? _securityShortFor + dt : 0f;
        }

        /// <summary>
        /// 12-06 사람처럼 집 식히기 (끄면 예전 봇 — 5장 폭풍 대비 말고는 집의 열 · 방사선을 돌보지 않음): 긴장도 '환경 불만'이
        /// <see cref="EnvironmentShortSeconds"/>초 넘게 오르면 (장 카드 '힘든 주민 N명' · '집의 열 · 방사선 낮추기'를 본 사람 흉내, J 지도로 힘든 집을 찾음)
        /// 열로 힘든 주민이 많으면 힘든 집의 빈 면에 방열판 (바깥 면이 남는 칸), 방사선으로 힘든 주민이 많으면 차폐실 — 결정마다 하나,
        /// 맞닿는 힘든 집의 힘든 주민이 가장 많은 자리. 금속이 넉넉하고 자동 정비가 보호선 대기가 아닐 때만 (폭풍 대비와 같은 멈춤).
        /// 5장 폭풍 예고 · 폭풍 동안은 폭풍 대비 (<see cref="PrepareRadiators"/> · <see cref="PrepareShelters"/>)가 맡음.
        /// 측정 근거 (`20261206_041430` 시드 1): 7장 힘든 주민 50 ~ 60% (열 약 250 · 핵융합로 옆 방사선 약 120 · 바깥 0 · 펭귄 9) ·
        /// 힘든 집 18채 · 편한 빈자리 0 (자동 이사로 못 풂) · 핵융합로 45기 → 7장 환경 불만 91.
        /// </summary>
        public static bool HumanCooling = true;
        private const float EnvironmentShortSeconds = 20f;
        private float _environmentShortFor;
        private readonly Dictionary<ModuleInstance, int> _hotResidents = new Dictionary<ModuleInstance, int>();
        private readonly Dictionary<ModuleInstance, int> _radiatedResidents = new Dictionary<ModuleInstance, int>();
        private readonly Dictionary<Vector3Int, int> _coolSpots = new Dictionary<Vector3Int, int>();
        private readonly HashSet<Vector3Int> _homeFaces = new HashSet<Vector3Int>();
        private readonly List<Vector3Int> _shelterCells = new List<Vector3Int>();

        private void WatchEnvironment(float dt)
        {
            var tension = _sim.GetSystem<TensionSystem>();
            bool rising = HumanCooling && tension != null && tension.RatePerMinute(TensionSystem.Source.Environment) > 0.01f;
            _environmentShortFor = rising ? _environmentShortFor + dt : 0f;
        }

        private void CoolHomes()
        {
            if (!HumanCooling || _environmentShortFor < EnvironmentShortSeconds || _bot == null || _sim.Residents == null)
                return;
            var chapter = _chapters.Current;
            if (chapter != null && chapter.Climax.Kind == ChapterClimaxKind.StellarStorm
                && (_chapters.Phase == ChapterPhase.Warning || _chapters.Phase == ChapterPhase.Climax))
                return;
            if (_sim.Resources.GetStock(ResourceType.Metal) < _sim.Resources.GetCapacity(ResourceType.Metal) * StormEarlyMetalRatio
                || (AutomationOn && _sim.Automation.WaitingForReserve))
                return;
            CountStressedHomes(out int hot, out int radiated);
            if (hot == 0 && radiated == 0)
                return;
            bool built = hot >= radiated ? PlaceCoolingRadiator() || PlaceCoolingShelter() : PlaceCoolingShelter() || PlaceCoolingRadiator();
            if (!built)
                _environmentShortFor = 0f; // 붙일 자리가 없음 — 20초 뒤 다시 봄
        }

        /// <summary>집마다 열 · 방사선으로 힘든 주민 수 (종족 견딤 반영, 둘 다면 양쪽에 셈).</summary>
        private void CountStressedHomes(out int hot, out int radiated)
        {
            hot = radiated = 0;
            _hotResidents.Clear();
            _radiatedResidents.Clear();
            var roster = _sim.Residents;
            var ships = _sim.GetSystem<ArkShipSystem>();
            float heatComfort = _sim.Balance.HomeHeatComfort, radiationComfort = _sim.Balance.RadiationComfort;
            foreach (var r in roster.Residents)
            {
                var home = r.Home;
                if (home == null || roster.StressAt(r, home) <= 0f)
                    continue;
                var species = ships?.Find(r.Kind);
                if (_sim.Heat.HeatOf(home) > heatComfort * (1f + (species != null ? species.HeatTolerance : 0f)))
                {
                    hot++;
                    _hotResidents[home] = (_hotResidents.TryGetValue(home, out int n) ? n : 0) + 1;
                }
                if (_sim.Radiation.LevelOf(home) > radiationComfort * (1f + (species != null ? species.RadiationTolerance : 0f)))
                {
                    radiated++;
                    _radiatedResidents[home] = (_radiatedResidents.TryGetValue(home, out int n) ? n : 0) + 1;
                }
            }
        }

        /// <summary>뜨거운 집에 맞닿는 빈 칸 중 힘든 주민이 가장 많은 곳에 방열판 (놓은 뒤에도 바깥 면이 남아야 동작).</summary>
        private bool PlaceCoolingRadiator()
        {
            if (_a.Radiator == null || _hotResidents.Count == 0 || !_sim.CanAfford(_a.Radiator))
                return false;
            var grid = _sim.Grid;
            _coolSpots.Clear();
            foreach (var kv in _hotResidents)
            {
                _homeFaces.Clear();
                foreach (var c in kv.Key.Cells)
                    foreach (var d in GridDirections.Faces)
                        if (!grid.IsOccupied(c + d))
                            _homeFaces.Add(c + d);
                foreach (var p in _homeFaces)
                    _coolSpots[p] = (_coolSpots.TryGetValue(p, out int n) ? n : 0) + kv.Value;
            }
            Vector3Int best = default;
            int bestCount = 0;
            foreach (var kv in _coolSpots)
            {
                if (kv.Value <= bestCount)
                    continue;
                bool open = false;
                foreach (var d in GridDirections.Faces)
                    open |= !grid.IsOccupied(kv.Key + d);
                if (open && _sim.EvaluatePlacement(_a.Radiator, kv.Key, 0) == PlacementResult.Valid)
                {
                    best = kv.Key;
                    bestCount = kv.Value;
                }
            }
            if (bestCount <= 0 || !_sim.TryPlace(_a.Radiator, best, 0, out _))
                return false;
            _stats.CoolRadiators++;
            _sim.Heat.Recalculate();
            return true;
        }

        /// <summary>방사선으로 힘든 집에 맞닿는 자리 중 힘든 주민이 가장 많은 곳에 차폐실 (맞닿은 집마다 방사선 -3).</summary>
        private bool PlaceCoolingShelter()
        {
            if (_a.Shelter == null || _radiatedResidents.Count == 0 || !_sim.CanAfford(_a.Shelter) || _sim.CheckBuildable(_a.Shelter) != PlacementResult.Valid)
                return false;
            var grid = _sim.Grid;
            _homeFaces.Clear();
            foreach (var home in _radiatedResidents.Keys)
                foreach (var c in home.Cells)
                    foreach (var d in GridDirections.Faces)
                        if (!grid.IsOccupied(c + d))
                            _homeFaces.Add(c + d);
            Vector3Int bestOrigin = default;
            int bestRotation = 0, bestCount = 0;
            foreach (var origin in _homeFaces)
                for (int rotation = 0; rotation < 4; rotation++)
                {
                    if (_sim.EvaluatePlacement(_a.Shelter, origin, rotation) != PlacementResult.Valid)
                        continue;
                    _shelterCells.Clear();
                    foreach (var o in _a.Shelter.CellOffsets)
                        _shelterCells.Add(origin + GridDirections.Rotate(o, rotation));
                    _seen.Clear();
                    int count = 0;
                    foreach (var c in _shelterCells)
                        foreach (var d in GridDirections.Faces)
                            if (grid.TryGetModule(c + d, out var m) && _radiatedResidents.TryGetValue(m, out int n) && _seen.Add(m))
                                count += n;
                    if (count > bestCount)
                    {
                        bestCount = count;
                        bestOrigin = origin;
                        bestRotation = rotation;
                    }
                }
            if (bestCount <= 0 || !_sim.TryPlace(_a.Shelter, bestOrigin, bestRotation, out _))
                return false;
            _stats.CoolShelters++;
            _sim.Radiation.Recalculate();
            return true;
        }

        private int SynthesisCap(RecipeData recipe)
        {
            if (recipe != null && recipe == _a.SecurityBureau && SecurityShort)
                return CountModules(recipe.Result) + 1;
            return 1;
        }

        private int CountModules(ModuleData data)
        {
            int n = 0;
            if (data != null)
                foreach (var m in _sim.Grid.Modules)
                    if (m.Data == data)
                        n++;
            return n;
        }

        /// <summary>
        /// 12-06 7장 환경 불만 까닭 (측정 줄): 힘든 주민을 열 · 방사선 (바깥 = 두께 모자람 · 방출 = 핵융합로 옆) · 펭귄으로 나눔 (겹칠 수 있음),
        /// 힘든 집 수 · 보통 주민에게 편한 빈자리 · 핵융합로 수. 집 환경 규칙 전이면 "".
        /// </summary>
        private string StressText()
        {
            var roster = _sim.Residents;
            var comfort = _sim.GetSystem<HomeComfortSystem>();
            if (roster == null || comfort == null || !comfort.Active)
                return "";
            var ships = _sim.GetSystem<ArkShipSystem>();
            var radiation = _sim.Radiation;
            var heat = _sim.Heat;
            float heatComfort = _sim.Balance.HomeHeatComfort, radiationComfort = _sim.Balance.RadiationComfort;
            int stressed = 0, hot = 0, outer = 0, emitted = 0, penguin = 0;
            _seen.Clear();
            foreach (var r in roster.Residents)
            {
                var home = r.Home;
                if (home == null || roster.StressAt(r, home) <= 0f)
                    continue;
                stressed++;
                _seen.Add(home);
                if (r.Kind == "penguin")
                    penguin++;
                var species = ships?.Find(r.Kind);
                float heatLimit = heatComfort * (1f + (species != null ? species.HeatTolerance : 0f));
                float radiationLimit = radiationComfort * (1f + (species != null ? species.RadiationTolerance : 0f));
                if (heat.HeatOf(home) > heatLimit)
                    hot++;
                if (radiation.LevelOf(home) > radiationLimit)
                {
                    if (radiation.SpaceLevel(radiation.LayersOf(home)) > radiationLimit)
                        outer++;
                    else
                        emitted++;
                }
            }
            int spare = 0, fusion = 0;
            foreach (var home in roster.Homes)
                if (heat.HeatOf(home) <= heatComfort && radiation.LevelOf(home) <= radiationComfort)
                    spare += roster.GetFreeSlots(home);
            foreach (var m in _sim.Grid.Modules)
                if (m.Data != null && m.Data.RadiationOutput > radiationComfort)
                    fusion++;
            return $" · 힘든 {stressed}/{roster.Residents.Count} (열 {hot} · 방사선 바깥 {outer} · 방출 {emitted} · 펭귄 {penguin} · 집 {_seen.Count}) · 편한 빈자리 {spare} · 방출 센 모듈 {fusion}";
        }

        /// <summary>지금 치안 충족 비율 (치안 요구가 아직 없으면 -1).</summary>
        private float SecurityRatio()
        {
            foreach (var s in _sim.Needs.Statuses)
                if (s.Need == ResidentNeed.Security)
                    return s.Ratio;
            return -1f;
        }

        /// <summary>
        /// 12-05 사람처럼 정비 자동화 (사용자 결정 — 끄면 예전 봇): 연구가 열리면 연구소를 하나 짓고 (기록 복원 알림 "연구소를 지으면"), 정비 자동화(1단계 · 산소 40 · 물 40 · 금속 60)를 가장 먼저 연구.
        /// 끝나면 손 정비 · 재건축은 게임의 자동 정비(기본값 그대로: 기준 55% · 보호선 40% · 자동 재건축 · 캠페인 자동 수리)에 맡기고, 곧 부서질 모듈 (내구도 &lt; <see cref="UrgentManualAt"/>)만 직접 정비.
        /// 자동 정비가 보호선 때문에 기다리는 동안은 새 건설을 멈추고 모음 (예전 봇의 '정비비를 못 냈으면 저축'과 같은 순서 — 알림을 본 사람 흉내).
        /// 1차 측정 (멈추지 않음, `20261205_215343`): 늘 보호선 대기 → 채굴 도킹이 낡아 금속 생산 8.0 → 3.1 → 4장 무너짐 9.
        /// 측정 근거: 봇은 연구 순서에 정비 자동화가 없어 캠페인 내내 손 정비 — 시드 1은 148분에 정비 3,417번 · 재건축 1,028번 · 유지비 금속 51,454 (금속이 늘 바닥).
        /// </summary>
        public static bool HumanAutomation = true;
        /// <summary>자동 정비를 쓰는 동안 봇이 직접 정비하는 내구도 (운석 한 발 -20에도 0이 안 되게 — 경보를 보고 손대는 사람 흉내).</summary>
        public const float UrgentManualAt = 20f;
        private static readonly ResearchCategory[] AutomationFirst = { ResearchCategory.Automation };

        private bool AutomationOn => HumanAutomation && _sim != null && _sim.Effects.MaintenanceAutomation;

        /// <summary>정비 자동화를 아직 못 열었고 연구소가 하나도 없으면, 연구가 열리는 대로 연구소 하나 (연구는 공통 봇이 <see cref="AutomationFirst"/>로 먼저 시작).</summary>
        private void BuildFirstLab(BalanceBot bot)
        {
            if (!HumanAutomation || _a.Lab == null || _sim.Effects.MaintenanceAutomation)
                return;
            var category = _sim.Research.Find(ResearchCategory.Automation);
            if (category == null || _sim.CanStartResearch(category) != ResearchStartResult.NoFreeLab)
                return;
            foreach (var m in _sim.Grid.Modules)
                if (m.Data != null && m.Data.ResearchSlots > 0)
                    return;
            if (bot.TryBuild(_a.Lab))
                _stats.FirstLab = float.IsNaN(_stats.FirstLab) ? _now : _stats.FirstLab;
        }

        /// <summary>
        /// 12-05 사람처럼 전력 막대 보기 (끄면 예전 봇): 공통 봇의 전력 계산은 '정상 상태' (과열 · 낡음 효율 · 끊김을 빼고 이름표 출력)라 괜찮다고 보는데
        /// 정비 자동화가 열린 뒤, 실제 전력 효율이 1 아래로 <see cref="PowerShortSeconds"/>초 넘게 이어지면 (태양 폭풍 동안은 빼고), 보호선 대기 중이어도 태양광을 하나씩 더 지음 — 전력 부족 경고를 본 사람 흉내.
        /// 태양광 = 금속 20에 전력 10 (핵융합로 250에 40) · 정비비가 짓는 값에 비례해 전력당 유지비도 가장 쌈 · 열을 내지 않음.
        /// 측정 근거 (`20261205_232315`): 시드 4는 6장 동안 효율 0.76 ~ 0.83이 이어졌는데 봇 계산은 밤 부족 0 ~ 19 → 금속 생산 21 → 13 ~ 18,
        /// 금속이 자동 정비 보호선 (740)에 붙어 건설 멈춤 → 7장 시작 효율 0.84 · 낡아 효율 떨어진 모듈 210 → 태양 폭풍 (발전 ×0.6) 때마다 산소 바닥 4번 = 게임 오버.
        /// 끝까지 간 네 판은 7장 시작에 효율 1.00 · 금속 한도 가까이.
        /// </summary>
        public static bool HumanPowerBar = true;
        private const float PowerShortSeconds = 20f;
        private const float PowerBuildInterval = 3f;
        private float _powerShortFor, _nextPowerBuild;

        private void WatchPowerBar(BalanceBot bot, float dt)
        {
            var r = _sim.Resources;
            // 정비 자동화가 열린 뒤만 (보호선 대기 멈춤과 짝 — 그 전엔 공통 봇이 스스로 발전을 지음 · 1차 측정에서 켜 두니 2장 잃음 1판)
            if (!HumanPowerBar || !AutomationOn || _a.Solar == null || r.PowerSupplyMultiplier < 0.999f || r.PowerEfficiency >= 0.999f)
            {
                _powerShortFor = 0f;
                return;
            }
            _powerShortFor += dt;
            if (_powerShortFor < PowerShortSeconds || _now < _nextPowerBuild)
                return;
            _nextPowerBuild = _now + PowerBuildInterval;
            // 밤에 모자라고 봇 계산으로도 밤 부족이 크면 핵융합로 (태양광은 밤에 안 도움 — 시드 3 5장: 밤 부족 130 · 효율 0.5 ~ 0.65로 산소 바닥)
            if (r.SolarMultiplier < 0.999f && _a.Fusion != null && bot.NightDeficit >= _persona.FusionNightDeficit && bot.TryBuild(_a.Fusion))
            {
                _stats.PowerBarFusion++;
                return;
            }
            if (bot.TryBuild(_a.Solar))
                _stats.PowerBarSolar++;
        }

        /// <summary>
        /// 12-05 사람처럼 장갑 줄이기 (사용자 결정 '봇부터 고침' — 게임 값 대신, 끄면 예전 봇): 평소 유성우는 가장 비싼 앞면 모듈 <see cref="CasualShowerBlocks"/>개만 막고,
        /// 밤 전력이 모자라 핵융합로 몫을 모으는 중이면 막지 않음 · 막아도 거주 하나 값은 남김. 장 위기 유성우 · 포격(카드 "앞면을 가리세요")은 예전처럼 다 막음.
        /// 외곽 미끼 장갑 격벽 (모듈 20개당 1개)은 짓지 않음. 측정 근거: 시드 1 4장 46분 동안 장갑 24 → 48 (유성우 예보마다 정확히 6개) ·
        /// 장갑은 효율 모듈처럼 55에서 정비 · 재건축해 54개면 초당 금속 약 1.6 (수입 9 ~ 10의 15%)을 씀.
        /// </summary>
        public static bool HumanArmor = true;
        public const int CasualShowerBlocks = 2;

        private int ShowerBlocks(MeteorShowerSystem shower)
        {
            if (shower.IsRaid)
                return BalanceBot.DefaultShowerBlocks;
            if (_policyBot != null && _policyBot.NightDeficit >= _persona.FusionNightDeficit)
                return 0; // 밤 전력부터 (핵융합로 몫)
            float spare = MetalCost(_a.Armor) + (_a.Housing != null ? MetalCost(_a.Housing) * _persona.SafetySpareScale : 0f);
            return _sim.Resources.GetStock(ResourceType.Metal) >= spare ? CasualShowerBlocks : 0;
        }

        private static float MetalCost(ModuleData data)
        {
            float metal = 0f;
            if (data != null)
                foreach (var c in data.BuildCost)
                    metal += c.Type == ResourceType.Metal ? c.Amount : 0f;
            return metal;
        }

        /// <summary>
        /// 14-1e 새 합성 계획 = 필수 목표 몫만 (첫 진화 모듈이 생길 때까지, main M-117). 레시피마다 합성하면 계획 시작 기준 금속(저장 한도의 60%)이
        /// 핵융합로 저축액보다 낮아 저축을 먹고, 발전이 모자라 무너졌음 (11-01 첫 4장 측정). 레시피는 기본 재료 수가 적은 것부터가 아니라 목록 순 — 어느 쪽이든 목표는 채움.
        /// </summary>
        private bool WantsSynthesis(RecipeData recipe)
        {
            var syn = _sim.Synthesis;
            if (syn == null)
                return false;
            if (recipe == _a.SecurityBureau && SecurityShort)
                return true; // 12-06 사람처럼 치안: 치안이 모자라면 보안청을 더
            // 14-4 필수 목표가 진화 모듈이면 그 레시피만 (6장 보안청 — 위 '첫 진화 모듈만' 규칙과 별개)
            var chapter = _chapters.Current;
            if (chapter != null)
                foreach (var g in chapter.Goals)
                    if (!g.Optional && g.Kind == ChapterGoalKind.BuildModule && g.Module != null && syn.IsRecipeResult(g.Module))
                        return recipe.Result == g.Module;
            if (_sim.Session.Syntheses > 0 || syn.Jobs.Count > 0)
                return false;
            foreach (var m in _sim.Grid.Modules)
                if (m.Data != null && syn.IsRecipeResult(m.Data))
                    return false;
            return true;
        }

        /// <summary>늦게 정비해도 되는 모듈: 효율과 무관하고 장갑 격벽(운석을 대신 맞음 — 낮은 내구도로 두면 연달아 맞아 부서짐)이 아님.</summary>
        private static bool Idle(ModuleData data) => data != null && !BalanceBot.WearMatters(data) && !data.IsDecoy;

        /// <summary>
        /// 예보된 이민선(대이주 배 포함) 인원 · 대이주 예고 중이면 오는 배 전체 인원만큼 빈 집을 미리 (성향에 따라 그 일부, 결정마다 거주 1개).
        /// 거부할 배도 짓는다 — 답은 도착 때 정해지고, 안전 쪽은 위기일 때만 거부하므로.
        /// </summary>
        private void PrepareHousing(BalanceBot bot)
        {
            if (_ark == null || _a.Housing == null)
                return;
            int target = HousingTarget();
            if (target <= 0 || _ark.FreeHousing >= target)
                return;
            if (bot.TryBuild(_a.Housing))
                _stats.PrepHousing++;
        }

        /// <summary>미리 비워 둘 집 수 = 오는 배 인원 (대이주 · 파편 띠 예고 중이면 배 전체 평균) × 성향 몫. 0 = 기다릴 배 없음.</summary>
        private int HousingTarget()
        {
            int expected = _ark.NextShip != null ? _ark.NextShip.Size : 0;
            var chapter = _chapters.Current;
            if (chapter != null && (chapter.Climax.Kind == ChapterClimaxKind.GreatMigration || chapter.Climax.Kind == ChapterClimaxKind.DebrisBand)
                && _chapters.Phase == ChapterPhase.Warning)
            {
                var c = chapter.Climax;
                expected = Math.Max(expected, c.MigrationShips * (c.MigrationSizeMin + c.MigrationSizeMax) / 2);
            }
            if (expected <= 0)
                return 0;
            float share = _persona.Growth >= Accept ? 1f : _persona.Growth <= -Accept ? 0.5f : 0.75f;
            return Mathf.CeilToInt(expected * share);
        }

        /// <summary>
        /// 12-06 사람처럼 띠 동안 늘 인구 몫 (끄면 예전 봇 — 배 인원만큼만): 파편 띠 예고 동안 빈 집 목표에, 마지막 배가 올 때까지 (첫 배 + 간격 × (척 − 1))
        /// 자연 증가로 채워질 몫 (지금 만족도의 증가 간격으로 셈)을 더함. 띠 동안은 새 칸에 지을 수 없어 빈 집이 줄기만 함 — 빈 집 수가 주는 것을 본 사람 흉내.
        /// 이 몫은 띠 대비 차례 (<see cref="PrepareBand"/>) 안에서 지음 — 배 몫 집처럼 먼저 지으면 생명 유지 여유가 밀림.
        /// 측정 근거 (`20261206_053759` 시드 3 ~ 5): 띠 시작 빈 집 21 ~ 28 (배 4척 약 24명 몫) → 띠 동안 자연 증가 7 ~ 10 → 뒤의 배가 왔을 때 빈 집 0 —
        /// 모두 받기 시드 3은 과밀로 5명 떠남 · 빈 집만큼 시드 5는 받은 인원 44%, 둘 다 4장 피해.
        /// 1차 (배 몫과 함께 먼저 지음, `20261206_055216`): 받은 인원 88 ~ 100% · 떠난 주민 0인데 시드 3이 띠 시작 금속 64 → 띠 55초째 밤 전력 효율 0.56으로 물 바닥 9초 = 피해.
        /// </summary>
        public static bool HumanBandGrowth = true;

        private int BandGrowthMargin(ChapterData chapter)
        {
            if (!HumanBandGrowth || chapter == null || chapter.Climax.Kind != ChapterClimaxKind.DebrisBand || _chapters.Phase != ChapterPhase.Warning)
                return 0;
            float interval = _sim.Population.GetGrowthInterval(_sim.Population.Satisfaction);
            if (float.IsInfinity(interval) || interval <= 0f)
                return 0;
            var c = chapter.Climax;
            float lastShip = c.MigrationFirstLead + Mathf.Max(0, c.MigrationShips - 1) * c.MigrationInterval;
            return Mathf.CeilToInt(lastShip / interval);
        }

        /// <summary>유성우 예보 중: 오는 방향 앞면 모듈을 아직 그 종류로 보호받지 않는 만큼 가장 많이 덮는 자리에 실드 또는 포탑 (2개 이상 덮을 때만).</summary>
        private void DefendShower(BalanceBot bot)
        {
            var shower = _sim.MeteorShower;
            if (shower == null || shower.Phase != MeteorShowerSystem.ShowerPhase.Warning)
            {
                _defendWarning = false;
                return;
            }
            if (!_defendWarning)
            {
                _defendWarning = true;
                _defendBuilt = 0;
            }
            int cap = (shower.IsRaid ? 2 : 1) + (_persona.Growth <= -Accept ? 1 : 0);
            if (_defendBuilt >= cap)
                return;
            _facing.Clear();
            foreach (var m in shower.FacingModules)
                _facing.Add(m);
            ModuleData pick = null;
            int bestOpen = 1;
            foreach (var data in new[] { _a.Shield, _a.Turret })
            {
                if (data == null || !_sim.CanAfford(data) || _sim.CheckBuildable(data) != PlacementResult.Valid)
                    continue;
                int open = 0;
                foreach (var m in _facing)
                    if (!Protected(data, m))
                        open++;
                if (open > bestOpen)
                {
                    bestOpen = open;
                    pick = data;
                }
            }
            if (pick == null)
                return;
            if (bot.TryBuild(pick, cells => FacingCovered(pick, cells) * PrepDefenseScore))
            {
                _defendBuilt++;
                _stats.PrepDefense++;
            }
        }

        private bool Protected(ModuleData data, ModuleInstance m) => data.IsShield
            ? _sim.Defense.GetShieldBlockChance(_sim.Grid, m) > 0.001f
            : _sim.Defense.GetInterceptChance(_sim.Grid, m) >= _sim.Effects.TurretMaxIntercept - 1e-3f;

        /// <summary>이 칸에 지으면 새로 덮는 앞면 모듈 수.</summary>
        private int FacingCovered(ModuleData data, IReadOnlyList<Vector3Int> cells)
        {
            DefenseSystem.CountCovered(_sim.Grid, data, cells, _covered, _sim.Effects.DefenseRadiusBonus);
            int n = 0;
            foreach (var m in _covered)
                if (_facing.Contains(m) && !Protected(data, m))
                    n++;
            return n;
        }

        /// <summary>절정 중 운석 집계 (격추 · 빗겨냄 · 면역 / 장갑 격벽이 대신 맞음 — 판정의 '막음'은 둘의 합).</summary>
        /// <summary>
        /// 12-06 5장 과열 파손 까닭 (측정 사유 줄): 폭풍 중 위험 수준에서 파손된 모듈 — 이름 · 열 / 위험선 · 폭풍 몇 초째 · 빈 면 · 방열판을 놓을 수 있는 면 ·
        /// 맞닿은 방열판 (동작) · 2칸 안 발열원 · 금속.
        /// </summary>
        private void HandleHeatDamage(DamageInfo info)
        {
            var chapter = _chapters?.Current;
            var c = Current;
            if (info == null || info.Module == null || c == null || chapter == null || chapter.Climax.Kind != ChapterClimaxKind.StellarStorm
                || _chapters.Phase != ChapterPhase.Climax || !_sim.Heat.IsDanger(info.Module))
                return;
            var m = info.Module;
            var grid = _sim.Grid;
            int free = 0, spots = 0, radiators = 0, working = 0;
            _homeFaces.Clear();
            _seen.Clear();
            foreach (var cell in m.Cells)
                foreach (var d in GridDirections.Faces)
                {
                    var p = cell + d;
                    if (grid.TryGetModule(p, out var n))
                    {
                        if (n != m && n.Data != null && n.Data.HeatRemoval > 0f && _seen.Add(n))
                        {
                            radiators++;
                            if (_sim.Heat.RadiatorWorking(n))
                                working++;
                        }
                        continue;
                    }
                    if (!_homeFaces.Add(p))
                        continue;
                    free++;
                    bool open = false;
                    foreach (var e in GridDirections.Faces)
                        open |= !grid.IsOccupied(p + e);
                    if (open && _a.Radiator != null && _sim.EvaluatePlacement(_a.Radiator, p, 0) == PlacementResult.Valid)
                        spots++;
                }
            _seen.Clear();
            var sources = new Dictionary<string, int>();
            foreach (var s in grid.Modules)
            {
                if (s.Data == null || s.Data.HeatOutput <= 0f || !_sim.IsRunning(s))
                    continue;
                int dist = int.MaxValue;
                foreach (var a in s.Cells)
                    foreach (var b in m.Cells)
                        dist = Mathf.Min(dist, Mathf.Max(Mathf.Abs(a.x - b.x), Mathf.Max(Mathf.Abs(a.y - b.y), Mathf.Abs(a.z - b.z))));
                if (dist > 2)
                    continue;
                string key = s == m ? "자신" : s.Data.DisplayName;
                sources[key] = (sources.TryGetValue(key, out int k) ? k : 0) + 1;
            }
            var parts = new List<string>();
            foreach (var kv in sources)
                parts.Add($"{kv.Key} {kv.Value}");
            c.Note += $" · 과열 파손 ({_now - _stormNotedAt:0}초째): {m.Data.DisplayName} 열 {_sim.Heat.HeatOf(m):0.0}/위험 {_sim.Heat.DangerOf(m):0.0} · 빈 면 {free} (방열판 놓을 곳 {spots}) · 맞닿은 방열판 {radiators} (동작 {working})"
                      + $" · 2칸 안 발열 {string.Join(" · ", parts)} · 금속 {_sim.Resources.GetStock(ResourceType.Metal):0}";
        }

        private void HandleMeteor(MeteorFlight flight)
        {
            if (_chapters == null || _chapters.Phase != ChapterPhase.Climax || flight == null)
                return;
            var c = Current;
            if (c == null)
                return;
            c.ClimaxMeteors++;
            if (flight.Hit == null || flight.Immune)
                c.ClimaxBlocked++;
            else if (flight.Hit.Data != null && flight.Hit.Data.IsDecoy)
                c.ClimaxArmorHits++;
        }

        /// <summary>장 끝 방향: 시드마다 무작위 (1~3장 방향은 코어 성향만 바꿈).</summary>
        private void Choose()
        {
            var choices = _chapters.Current.Choices;
            int pick = choices.Count > 0 ? _choiceRng.Next(choices.Count) : -1;
            if (_chapters.Choose(pick))
                _stats.Choices += (pick >= 0 ? choices[pick].Id : "-") + " ";
        }

        /// <summary>이민선 답 = 봇 성향: 성장 쪽 모두 받기 · 가운데 빈 집만큼 · 안전 쪽은 위기 때 거부 (그 밖엔 빈 집만큼).</summary>
        private void AnswerShip()
        {
            var ship = _ark?.Pending;
            if (ship == null)
                return;
            var answer = _persona.Growth >= Accept && !BlockedOvercrowd(ship) ? ShipAnswer.Accept
                : _persona.Growth <= -Accept && Crisis() ? ShipAnswer.Refuse
                : ShipAnswer.Partial;
            int boarding = _ark.Boarding(answer);
            int free = _ark.FreeHousing;
            if (!_ark.Answer(answer))
                return;
            if (ship.Convoy && BandClimax && Current != null)
                Current.Note += $" · 배 {ship.Size}명 (빈 집 {free}) {(answer == ShipAnswer.Accept ? "모두" : answer == ShipAnswer.Refuse ? "거부" : "빈 집만큼")} {boarding}";
            _stats.Offered += ship.Size;
            _stats.Boarded += boarding;
            if (answer == ShipAnswer.Accept)
                _stats.Accepted++;
            else if (answer == ShipAnswer.Refuse)
                _stats.Refused++;
            else
                _stats.Partial++;
        }

        /// <summary>14-4 사건 · 청원 답 = 낼 수 있으면 맨 앞(대가를 치르는 답), 못 내면 고를 수 있는 다음 답.</summary>
        private void AnswerSocial()
        {
            var pending = _social?.Pending;
            if (pending == null)
                return;
            int count = _social.Answers(pending).Count;
            for (int i = 0; i < count; i++)
                if (_social.CanAnswer(i, out _))
                {
                    _social.Answer(i);
                    return;
                }
        }

        /// <summary>
        /// 12-06 사람처럼 과밀 경고 보기 (끄면 예전 봇): 도착 창의 주황 경고 '모두 받으면 집이 N개 모자라 과밀 · 주민이 하나둘 떠날 수 있습니다'가 뜨고
        /// 새 칸에 지을 수 없는 동안 (파편 띠) — 받고 나서 집을 지을 수도 없으니 성장 성향이어도 빈 집만큼.
        /// 측정 근거 (`20261206_061248` 시드 3): 띠 4번째 배가 빈 집 0일 때 모두 받기 7명 → 과밀로 7명 떠남 = 4장 피해 (받은 인원은 100%).
        /// </summary>
        public static bool HumanOvercrowdWarning = true;

        private bool BlockedOvercrowd(ArkShip ship) => HumanOvercrowdWarning && _sim.BuildZone != null && ship.Size > _ark.FreeHousing;

        private bool Crisis()
        {
            var r = _sim.Resources;
            return _sim.Population.Satisfaction < _a.Ark.CrisisSatisfaction
                   || r.IsDepleted(ResourceType.Oxygen) || r.IsDepleted(ResourceType.Water) || r.IsDepleted(ResourceType.Food);
        }

        /// <summary>2장 필수 '탐사선으로 신호 밝히기': 센서 어레이가 없으면 짓고, 신호가 뜨면 첫 지점으로 탐사선.</summary>
        private void Explore(BalanceBot bot)
        {
            if (_explore == null || !_explore.HasSignals || _chapters.HasFlag(ExplorationSystem.ProbeFlag) || _explore.ProbeUsedThisRound)
                return;
            if (!_explore.SensorActive)
            {
                if (!HasModule(_a.Exploration.Sensor))
                    bot.TryBuild(_a.Exploration.Sensor);
                return;
            }
            _explore.CurrentSites(_sites);
            foreach (var site in _sites)
            {
                if (_explore.ProbeBlocked(site) != null)
                    continue;
                if (_explore.LaunchProbe(site) && float.IsNaN(_stats.ProbeAt))
                    _stats.ProbeAt = _now;
                break;
            }
        }

        private bool HasModule(ModuleData data)
        {
            if (data == null)
                return true;
            foreach (var m in _sim.Grid.Modules)
                if (m.Data == data)
                    return true;
            return false;
        }

        /// <summary>3장 필수 '정책 하나 시행': 칸이 열리면 고를 수 있는 정책 중 시드마다 무작위 하나 (바꾸지 않음).</summary>
        private void EnactPolicy()
        {
            var policies = _sim.Policies;
            if (policies == null || policies.SlotCount <= 0)
                return;
            foreach (var slot in policies.Slots)
                if (slot.Active != null || slot.HasPending)
                    return;
            var options = new List<PolicyData>();
            foreach (var p in policies.Policies)
                if (policies.Offers(p) && policies.CheckAssign(0, p) == PolicySystem.AssignResult.Ok)
                    options.Add(p);
            if (options.Count == 0)
                return;
            if (policies.Assign(0, options[_choiceRng.Next(options.Count)]) == PolicySystem.AssignResult.Ok && float.IsNaN(_stats.PolicyAt))
                _stats.PolicyAt = _now;
        }

        // ---------------- 14-5e 7장 외부 접촉 · 함대 ----------------

        /// <summary>
        /// 방문 대응 = 봇 성향: 성장 쪽은 금속이 협상 비용 두 배 이상이면 협상 (평판 크게) · 그 밖엔 교역 (무법 = 통행료) · 금속이 모자라면 경계.
        /// 해독 전이면 교역으로 고름 (실제 세력이 받을 수 없으면 경계로 처리됨 — 게임과 같음).
        /// </summary>
        private void AnswerContact()
        {
            var contact = _sim.Contact;
            if (contact == null || contact.Phase != ContactSystem.ContactPhase.Waiting)
                return;
            var pick = ContactChoice.Trade;
            if (_persona.Growth >= Accept && contact.Decoded && contact.BlockReason(ContactChoice.Negotiate) == null
                && _sim.Resources.GetStock(ResourceType.Metal) >= contact.CostOf(ContactChoice.Negotiate) * 2f)
                pick = ContactChoice.Negotiate;
            if (contact.BlockReason(pick) != null)
                pick = ContactChoice.Guard;
            if (!contact.Choose(pick))
                return;
            var done = contact.LastChoice(contact.Faction); // 해독 전 교역이 막혀 경계로 처리됐을 수 있음
            if (done == ContactChoice.Trade)
                _stats.Trades++;
            else if (done == ContactChoice.Negotiate)
                _stats.Negotiates++;
            else
                _stats.Guards++;
        }

        /// <summary>비장의 카드 = 봇 성향: 안전 쪽 방주 방패 · 성장 쪽 궤도 포격 · 가운데는 시드 홀짝.</summary>
        private void PickTrump()
        {
            var raid = _sim.RaidFleet;
            if (raid == null || !raid.TrumpChoicePending)
                return;
            var card = _persona.Growth <= -Accept ? TrumpCard.ArkShield
                : _persona.Growth >= Accept ? TrumpCard.OrbitalStrike
                : (_seed & 1) == 0 ? TrumpCard.ArkShield : TrumpCard.OrbitalStrike;
            if (raid.ChooseTrump(card))
                _stats.Trump = RaidFleetSystem.TrumpName(card);
        }

        /// <summary>비장의 카드는 기함에게: 방주 방패 = 기함 포격 예보 중 · 궤도 포격 = 기함이 나타나면 바로 (발사대 = 함대 반대쪽).</summary>
        private void UseTrump()
        {
            var raid = _sim.RaidFleet;
            if (raid == null || raid.Stage != RaidStage.Flagship || !raid.CanUseTrump(out _))
                return;
            bool ok;
            if (raid.Trump == TrumpCard.ArkShield)
            {
                var shower = _sim.MeteorShower;
                if (shower == null || !shower.IsRaid || shower.Phase != MeteorShowerSystem.ShowerPhase.Warning)
                    return;
                ok = raid.UseArkShield();
            }
            else
            {
                var launcher = Launcher(raid);
                ok = launcher != null && raid.UseOrbitalStrike(launcher);
            }
            if (ok)
                _stats.TrumpUsed = true;
        }

        /// <summary>궤도 포격 발사대: 쓸 수 있는 모듈 중 함대 반대쪽 (코어에서 함대 방향으로 가장 뒤).</summary>
        private ModuleInstance Launcher(RaidFleetSystem raid)
        {
            Vector3 dir = raid.Direction;
            Vector3 core = _sim.Core != null ? (Vector3)_sim.Core.Origin : Vector3.zero;
            ModuleInstance best = null;
            float bestScore = float.MaxValue;
            foreach (var m in _sim.Grid.Modules)
            {
                if (!raid.CanLaunchFrom(m))
                    continue;
                float score = Vector3.Dot((Vector3)m.Origin - core, dir);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = m;
                }
            }
            return best;
        }

        /// <summary>침입 드론 끄기 흉내 (내부에 들어가 길게 누름): 붙은 뒤 <see cref="DroneReach"/>초에 첫 드론, 그 뒤 <see cref="DronePer"/>초마다 하나.</summary>
        private void ClearDrones(float dt)
        {
            var contact = _sim.Contact;
            if (contact == null)
                return;
            if (!contact.Boarding)
            {
                if (_droneTarget != null)
                    _stats.DronesMissed++; // 시간이 다 되어 끝남 (다 끈 경우는 아래에서 바로 정리)
                _droneTarget = null;
                return;
            }
            if (_droneTarget != contact.BoardingTarget)
            {
                _droneTarget = contact.BoardingTarget;
                _droneClock = 0f;
                _dronesOff = 0;
            }
            _droneClock += dt;
            while (contact.Boarding && _droneClock >= DroneReach + DronePer * _dronesOff)
            {
                contact.DisableDrone();
                _dronesOff++;
            }
            if (!contact.Boarding)
            {
                _stats.DronesCleared++;
                _droneTarget = null;
            }
        }

        /// <summary>
        /// 포수석 흉내: 기함 단계 동안 (드론을 끄는 중이 아니고 가동 중인 포탑 계통 모듈이 있으면) <see cref="GunnerShare"/>만큼 앉아 쏨 —
        /// 재장전마다 <see cref="GunnerHit"/> 확률로 맞힘. 겨냥 = 방패 발생기 → 함교 (방패가 꺼지면 함교 피해가 그대로).
        /// </summary>
        private void Gunner(float dt)
        {
            var raid = _sim.RaidFleet;
            if (raid == null || raid.Stage != RaidStage.Flagship || GunnerShare <= 0f || (_sim.Contact != null && _sim.Contact.Boarding) || !HasTurret())
                return;
            var cfg = raid.Config;
            float cooldown = Math.Max(0.1f, cfg.GunnerCooldown);
            _gunClock += dt * GunnerShare;
            while (_gunClock >= cooldown && raid.Stage == RaidStage.Flagship)
            {
                _gunClock -= cooldown;
                if (_fightRng.NextDouble() >= GunnerHit)
                    continue;
                _stats.GunnerHits++;
                raid.DamagePart(raid.PartAlive(RaidPartKind.ShieldGen) ? RaidPartKind.ShieldGen : RaidPartKind.Bridge, cfg.GunnerDamage);
            }
        }

        private bool HasTurret()
        {
            foreach (var m in _sim.Grid.Modules)
                if (m.Data != null && m.Data.IsTurret && _sim.Connectivity.IsActive(m) && !_sim.Damage.IsDamaged(m))
                    return true;
            return false;
        }

        /// <summary>새로 시작한 습격 단계를 셈 (정찰 · 함대 · 기함).</summary>
        private void CountRaids()
        {
            var stage = _sim.RaidFleet != null ? _sim.RaidFleet.Stage : RaidStage.None;
            if (stage != RaidStage.None && _raidSeen == RaidStage.None)
            {
                if (stage == RaidStage.Scout)
                    _stats.Scouts++;
                else if (stage == RaidStage.Fleet)
                    _stats.Fleets++;
                else
                    _stats.Flagships++;
            }
            _raidSeen = stage;
        }

        // ---------------- 장 사건 (그 틱 안에서 불림 → 시각은 다음 결정 시각 근사) ----------------

        private CampaignChapterRun Current => _chapters.Index < _stats.Chapters.Length ? _stats.Chapters[_chapters.Index] : null;

        private void HandleChapterStarted(int index)
        {
            _wantChapterCp = true;
            if (index < _stats.Chapters.Length && float.IsNaN(_stats.Chapters[index].Start))
                _stats.Chapters[index].Start = _now + 1f;
        }

        private void HandleWarning()
        {
            _wantClimaxCp = true;
            var c = Current;
            if (c != null && float.IsNaN(c.Warning))
                c.Warning = _now + 1f;
        }

        private void HandleClimax()
        {
            var c = Current;
            if (c != null && float.IsNaN(c.Climax))
                c.Climax = _now + 1f;
            if (c != null && BandClimax)
            {
                _bandGrowth = 0;
                _bandLoss.Clear();
                _bandShortNoted = 0;
                _bandStartedAt = _now;
                c.Note += $" · 띠 시작: 빈 집 {(_ark != null ? _ark.FreeHousing : 0)} · 인구 {_sim.Resources.Population}/{_sim.Resources.HousingCapacity} · 금속 {_sim.Resources.GetStock(ResourceType.Metal):0}";
            }
        }

        /// <summary>12-06 4장 피해 까닭 (측정 사유 줄): 파편 띠 위기 동안 인구가 자연 증가로 는 수 · 까닭별로 준 수.</summary>
        private int _bandGrowth;
        private readonly Dictionary<PopulationChangeReason, int> _bandLoss = new Dictionary<PopulationChangeReason, int>();

        private int _bandShortNoted;
        private float _bandStartedAt;

        /// <summary>띠 동안 생명 유지 자원이 처음 바닥난 때 (자원마다 한 번): 몇 초째 · 생산 / 소비 · 금속 · 전력 효율 · 파손 · 인구.</summary>
        private void NoteBandShortage()
        {
            var c = Current;
            if (c == null || !BandClimax)
                return;
            var r = _sim.Resources;
            for (int i = 0; i < LifeTypes.Length; i++)
            {
                var t = LifeTypes[i];
                if ((_bandShortNoted & (1 << i)) != 0 || !r.IsDepleted(t))
                    continue;
                _bandShortNoted |= 1 << i;
                int damaged = 0;
                foreach (var m in _sim.Grid.Modules)
                    if (_sim.Damage.IsDamaged(m))
                        damaged++;
                c.Note += $" · {t} 바닥 ({_now - _bandStartedAt:0}초째, 생산 {r.GetProduction(t):0.0} · 소비 {r.GetConsumption(t):0.0} · 금속 {r.GetStock(ResourceType.Metal):0} · 전력 효율 {r.PowerEfficiency:0.00} · 파손 {damaged} · 인구 {r.Population})";
            }
        }

        private bool BandClimax => _chapters?.Current != null && _chapters.Current.Climax.Kind == ChapterClimaxKind.DebrisBand && _chapters.Phase == ChapterPhase.Climax;

        private void HandleBandPopulation(int delta, PopulationChangeReason reason)
        {
            if (!BandClimax)
                return;
            if (delta > 0 && reason == PopulationChangeReason.Growth)
                _bandGrowth += delta;
            else if (delta < 0)
                _bandLoss[reason] = (_bandLoss.TryGetValue(reason, out int n) ? n : 0) - delta;
        }

        private void HandleClimaxEnded(ChapterRecord record)
        {
            var c = record != null && record.Chapter < _stats.Chapters.Length ? _stats.Chapters[record.Chapter] : null;
            if (c == null)
                return;
            c.End = _now + 1f;
            c.HasOutcome = true;
            c.Outcome = record.Outcome;
            c.Summary = record.Summary ?? "";
            c.Population = _sim.Resources.Population;
            var tension = _sim.GetSystem<TensionSystem>();
            c.Tension = tension != null ? Mathf.RoundToInt(tension.Value) : -1;
            if (_chapters.Current != null && _chapters.Current.Climax.Kind == ChapterClimaxKind.StellarStorm && HumanHeatMove)
                c.Note += $" · 옮겨서 식힘 {_stats.HeatMoves}번";
            if (_chapters.Current != null && _chapters.Current.Climax.Kind == ChapterClimaxKind.DebrisBand)
            {
                var loss = new List<string>();
                foreach (var kv in _bandLoss)
                    loss.Add($"{kv.Key} {kv.Value}");
                c.Note += $" · 띠 동안 자연 증가 {_bandGrowth} · 줄어듦 {(loss.Count > 0 ? string.Join(" · ", loss) : "없음")} · 끝 인구 {_sim.Resources.Population}/{_sim.Resources.HousingCapacity}";
            }
            if (_chapters.Current != null && _chapters.Current.Climax.Kind == ChapterClimaxKind.Armada) // 14-5e 판별 사유 뒤에
                c.Note = $" · 카드 {(_stats.Trump.Length > 0 ? _stats.Trump : "-")}{(_stats.TrumpUsed ? " 씀" : "")} · 포수 명중 {_stats.GunnerHits} · 드론 끔 {_stats.DronesCleared} / 놓침 {_stats.DronesMissed}";
            if (tension != null && _chapters.Index >= 5) // 12-06 7장 끝 긴장도 100 까닭: 이 장에 원인별로 쌓인 양
            {
                var parts = new List<string>();
                foreach (TensionSystem.Source s in System.Enum.GetValues(typeof(TensionSystem.Source)))
                    if (tension.ChapterTotal(s) >= 0.5f)
                        parts.Add($"{TensionSystem.SourceName(s)} {tension.ChapterTotal(s):0}");
                c.Note += $" · 긴장도 쌓임: {(parts.Count > 0 ? string.Join(" · ", parts) : "없음")} (가라앉음 분당 {tension.CalmPerMinute:0.0})";
                float security = SecurityRatio();
                if (security >= 0f)
                    c.Note += $" · 치안 {security:0.00} · 보안청 {(_a.SecurityBureau != null ? CountModules(_a.SecurityBureau.Result) : 0)}";
                c.Note += StressText();
            }
        }

        /// <summary>게임 오버: 이 장 절정 예고 체크포인트 → (두 번 무너진 뒤엔) 이 장 처음 체크포인트, 장마다 <see cref="RetryLimit"/>번까지.</summary>
        public StationState RetryState()
        {
            var c = Current;
            if (c == null)
                return null;
            c.Falls++;
            c.FallReasons.Add($"{FailureMonitor.Describe(_sim.Session.Reason)} ({(_chapters.Phase == ChapterPhase.Climax ? "위기 중" : _chapters.Phase == ChapterPhase.Warning ? "예고 중" : "준비 중")})");
            if (c.Diag.Count < 60)
                c.Diag.Add("무너진 순간 " + DiagLine()); // 12-05 7장 시드 4: 무엇이 바닥났을 때 무너졌는지
            if (c.Retries >= RetryLimit)
                return null;
            int index = _chapters.Index;
            StationState state = null;
            if (_climaxCp != null && _climaxCpIndex == index && c.Retries < RetryLimit - 1)
                state = _climaxCp;
            else if (_chapterCp != null && _chapterCpIndex == index)
                state = _chapterCp;
            if (state != null)
                c.Retries++;
            return state;
        }

        public void Finish(BalanceRunResult result)
        {
            _stats.Finished = Finished;
            _stats.GameOver = result.GameOver;
            if (_stats.Finished && float.IsNaN(_stats.FinishedAt))
                _stats.FinishedAt = result.EndSeconds;
            _stats.ResearchLevels = new int[_a.Research.Count];
            for (int i = 0; i < _a.Research.Count; i++)
                _stats.ResearchLevels[i] = _sim != null ? _sim.Research.GetLevel(_a.Research[i]) : 0;
            if (_chapters != null)
            {
                _stats.Friendly = _chapters.HasFlag(ChapterSystem.ScopedFlag(ChapterRaid.FriendlyFlag, 7));
                _stats.FleetHeld = _chapters.HasFlag(ChapterSystem.ScopedFlag(ChapterRaid.FleetHeldFlag, 7));
            }
            if (_sim != null)
            {
                _stats.Syntheses = _sim.Session.Syntheses;
                var kinds = new List<ModuleData>();
                if (_sim.Synthesis != null)
                    foreach (var m in _sim.Grid.Modules)
                        if (m.Data != null && !kinds.Contains(m.Data) && _sim.Synthesis.IsRecipeResult(m.Data))
                            kinds.Add(m.Data);
                _stats.EvolvedKinds = kinds.Count;
                _stats.SecurityBureaus = _a.SecurityBureau != null ? CountModules(_a.SecurityBureau.Result) : 0;
            }
            result.Extra = _stats;
        }
    }

    /// <summary>13-8 준비 ① 캠페인 봇 측정 (노멀 · 판마다 캠페인 끝 또는 상한까지) → BalanceReports 폴더에 공통 보고서 + campaign.txt · campaign.csv.</summary>
    public static class CampaignBotRunner
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        [MenuItem("SpaceStation/Balance/Campaign Bot (노멀 20판)")]
        private static void RunMenu()
        {
            var (folder, summary) = Run();
            Debug.Log(summary);
            EditorUtility.RevealInFinder(Path.Combine(folder, "campaign.txt"));
        }

        /// <param name="stopAfterChapter">이 장 번호(1부터)를 마치면 판을 끝냄 (0 = 캠페인 끝까지, 14-1e)</param>
        public static (string folder, string summary) Run(int runs = 20, int baseSeed = 1, float capMinutes = 150f, int stopAfterChapter = 0)
        {
            var assets = CampaignBotAssets.Load();
            if (assets.Chapters == null)
                throw new InvalidOperationException("장 데이터(ChapterConfig) 없음 — SpaceStation/Chapters/Setup Greybox 먼저");
            CampaignBotExtension.StopAfterChapter = stopAfterChapter;
            var s = BalanceSimulatorWindow.DefaultSettings(capMinutes, runs, baseSeed);
            s.ResearchCategories = assets.Research;
            s.SampleInterval = 30f;
            s.Extension = () => new CampaignBotExtension(assets);
            var report = BalanceRunner.Run(s);
            CampaignBotExtension.StopAfterChapter = 0;
            string folder = BalanceReportWriter.NewFolder();
            BalanceReportWriter.Write(folder, s, report, $"캠페인 봇 (노멀) · 상한 {capMinutes:0}분 × {runs}판");
            string text = Summary(report, assets, runs, capMinutes);
            var utf8 = new UTF8Encoding(true);
            File.WriteAllText(Path.Combine(folder, "campaign.txt"), text, utf8);
            File.WriteAllText(Path.Combine(folder, "campaign.csv"), Csv(report, assets), utf8);
            return (folder, text);
        }

        private static List<CampaignBotStats> Stats(BalanceReport report)
        {
            var list = new List<CampaignBotStats>();
            foreach (var r in report.Results)
                if (r.Extra is CampaignBotStats stats)
                    list.Add(stats);
            return list;
        }

        private static string Summary(BalanceReport report, CampaignBotAssets assets, int runs, float capMinutes)
        {
            var all = Stats(report);
            var sb = new StringBuilder();
            sb.AppendLine($"캠페인 봇 (노멀) · {runs}판 · 상한 {capMinutes:0}분 · 13-8 준비 ① (필수 목표만 · 이민선 = 봇 성향 · 방향 · 정책 = 시드 무작위 · 안전망 흉내 장마다 {CampaignBotExtension.RetryLimit}번"
                          + (CampaignBotExtension.Prepare ? " · 위기 대비 + 금속 관리 켬)" : " · 위기 대비 끔 = 첫 측정 봇)"));
            int finished = all.FindAll(x => x.Finished).Count;
            int gameOver = all.FindAll(x => x.GameOver).Count;
            var totals = new List<float>();
            foreach (var x in all)
                if (x.Finished)
                    totals.Add(x.FinishedAt);
            sb.AppendLine($"캠페인 끝 {finished}/{all.Count} · 안전망을 다 쓰고 게임 오버 {gameOver} · 상한에 걸림 {all.Count - finished - gameOver} · 끝까지 간 판 총 시간 {Spread(totals)}");
            sb.AppendLine("장별 (분, 평균 · 최소 ~ 최대) — 목표: 1장 약 15분 · 2 · 3장 약 25~35분");
            int count = assets.Chapters.Count;
            for (int i = 0; i < count; i++)
            {
                var prep = new List<float>();
                var climax = new List<float>();
                var whole = new List<float>();
                int clean = 0, hurt = 0, lost = 0, falls = 0, retries = 0, reached = 0;
                int meteors = 0, blocked = 0, armorHits = 0, showerInWarning = 0;
                var pop = new List<float>();
                var tensions = new List<float>();
                var fallReasons = new SortedDictionary<string, int>();
                foreach (var x in all)
                {
                    if (i >= x.Chapters.Length)
                        continue;
                    var c = x.Chapters[i];
                    foreach (var why in c.FallReasons)
                        fallReasons[why] = fallReasons.TryGetValue(why, out int n) ? n + 1 : 1;
                    if (!float.IsNaN(c.Start))
                        reached++;
                    if (!float.IsNaN(c.Start) && !float.IsNaN(c.Warning))
                        prep.Add(c.Warning - c.Start);
                    if (!float.IsNaN(c.Climax) && !float.IsNaN(c.End))
                        climax.Add(c.End - c.Climax);
                    if (!float.IsNaN(c.Start) && !float.IsNaN(c.End))
                        whole.Add(c.End - c.Start);
                    if (c.HasOutcome)
                    {
                        if (c.Outcome == ChapterOutcome.Clean)
                            clean++;
                        else if (c.Outcome == ChapterOutcome.Hurt)
                            hurt++;
                        else
                            lost++;
                        pop.Add(c.Population);
                        if (c.Tension >= 0)
                            tensions.Add(c.Tension);
                    }
                    falls += c.Falls;
                    retries += c.Retries;
                    meteors += c.ClimaxMeteors;
                    blocked += c.ClimaxBlocked;
                    armorHits += c.ClimaxArmorHits;
                    if (c.ShowerInWarning)
                        showerInWarning++;
                }
                var data = assets.Chapters.Chapters[i];
                sb.AppendLine($"{data.DisplayName} {data.Subtitle}: 시작 {reached}판 · 준비(시작 → 예고) {Spread(prep)} · 위기 {Spread(climax)} · 장 전체 {Spread(whole)}");
                sb.AppendLine($"    결과 깔끔 {clean} · 피해 {hurt} · 잃음 {lost} · 무너짐 {falls}번 (다시 시작 {retries}번) · 장 끝 인구 {Spread(pop, minutes: false)} · 장 끝 긴장도 {Spread(tensions, minutes: false)}");
                if (fallReasons.Count > 0)
                {
                    var parts = new List<string>();
                    foreach (var kv in fallReasons)
                        parts.Add($"{kv.Key} {kv.Value}번");
                    sb.AppendLine("    무너진 까닭: " + string.Join(" · ", parts));
                }
                if (meteors > 0)
                    sb.AppendLine($"    위기 중 운석 {meteors}개 · 막음 {blocked + armorHits} ({(blocked + armorHits) * 100f / meteors:0}%) = 실드 · 포탑 · 면역 {blocked} + 장갑 격벽이 대신 맞음 {armorHits}"
                                  + (showerInWarning > 0 ? $" · 위기 예고 중 평소 유성우 {showerInWarning}판" : ""));
            }
            int accepted = 0, partial = 0, refused = 0, offered = 0, boarded = 0, prepHousing = 0, prepDefense = 0, prepBand = 0, prepStorm = 0, prepRadiators = 0, prepShelters = 0;
            var probe = new List<float>();
            var policy = new List<float>();
            foreach (var x in all)
            {
                prepHousing += x.PrepHousing;
                prepDefense += x.PrepDefense;
                prepBand += x.PrepBand;
                prepStorm += x.PrepStorm;
                prepShelters += x.PrepShelters;
                prepRadiators += x.PrepRadiators;
                accepted += x.Accepted;
                partial += x.Partial;
                refused += x.Refused;
                offered += x.Offered;
                boarded += x.Boarded;
                if (!float.IsNaN(x.ProbeAt))
                    probe.Add(x.ProbeAt);
                if (!float.IsNaN(x.PolicyAt))
                    policy.Add(x.PolicyAt);
            }
            sb.AppendLine($"이민선 답: 모두 받기 {accepted} · 빈 집만큼 {partial} · 거부 {refused} · 받은 인원 {boarded}/{offered} ({(offered > 0 ? boarded * 100f / offered : 0f):0}%)");
            sb.AppendLine($"탐사선 출발 (판 시작부터) {Spread(probe)} · {probe.Count}판 / 정책 시행 {Spread(policy)} · {policy.Count}판");
            var firstSynthesis = new List<float>();
            int syntheses = 0, inPlace = 0, evolvedKinds = 0;
            foreach (var x in all)
            {
                syntheses += x.Syntheses;
                inPlace += x.InPlace;
                evolvedKinds += x.EvolvedKinds;
                if (!float.IsNaN(x.FirstSynthesisAt))
                    firstSynthesis.Add(x.FirstSynthesisAt);
            }
            var firstLab = new List<float>();
            var automation = new List<float>();
            var powerBar = new List<float>();
            var powerBarFusion = new List<float>();
            var lifeFirst = new List<float>();
            var bureaus = new List<float>();
            var coolRadiators = new List<float>();
            var coolShelters = new List<float>();
            var heatMoves = new List<float>();
            foreach (var x in all)
            {
                bureaus.Add(x.SecurityBureaus);
                heatMoves.Add(x.HeatMoves);
                coolRadiators.Add(x.CoolRadiators);
                coolShelters.Add(x.CoolShelters);
                powerBar.Add(x.PowerBarSolar);
                powerBarFusion.Add(x.PowerBarFusion);
                lifeFirst.Add(x.LifeFirstBuilds);
                if (!float.IsNaN(x.FirstLab))
                    firstLab.Add(x.FirstLab);
                if (!float.IsNaN(x.AutomationAt))
                    automation.Add(x.AutomationAt);
            }
            sb.AppendLine($"정비 자동화 (12-05 사람처럼, 판 시작부터 분): 봇이 지은 첫 연구소 {Spread(firstLab)} · {firstLab.Count}판 / 정비 자동화 열림 {Spread(automation)} · {automation.Count}판");
            if (CampaignBotExtension.HumanPowerBar)
                sb.AppendLine($"전력 막대 (12-05 사람처럼): 실제 전력이 모자라 더 지은 태양광 (판마다) {Spread(powerBar, minutes: false)} · 밤 부족이 커서 핵융합로 {Spread(powerBarFusion, minutes: false)}");
            if (CampaignBotExtension.HumanLifeFirst)
                sb.AppendLine($"생명 유지 먼저 (12-05 사람처럼): 보호선 대기 중 지은 산소 · 물 · 식량 생산 모듈 (판마다) {Spread(lifeFirst, minutes: false)}");
            sb.AppendLine($"치안 (12-06 사람처럼{(CampaignBotExtension.HumanSecurity ? "" : " · 꺼짐")}): 판 끝 보안청 (6장 목표 몫 포함, 판마다) {Spread(bureaus, minutes: false)}");
            sb.AppendLine($"집 식히기 (12-06 사람처럼{(CampaignBotExtension.HumanCooling ? "" : " · 꺼짐")}): 환경 불만이 오를 때 힘든 집에 붙인 방열판 (판마다) {Spread(coolRadiators, minutes: false)} · 차폐실 {Spread(coolShelters, minutes: false)}");
            sb.AppendLine($"옮겨서 식히기 (12-06 사람처럼{(CampaignBotExtension.HumanHeatMove ? "" : " · 꺼짐")}): 5장 폭풍 앞 · 동안 묻힌 위험 모듈 · 맞닿은 발열원을 옮긴 수 (판마다) {Spread(heatMoves, minutes: false)}");
            if (all.Count > 0)
                sb.AppendLine($"합성 (판 평균): 마침 {syntheses / (float)all.Count:0.0} · 있던 모듈을 그대로 합침 {inPlace / (float)all.Count:0.0} · 끝날 때 진화 모듈 {evolvedKinds / (float)all.Count:0.0}종 · 첫 합성 (판 시작부터) {Spread(firstSynthesis)} · {firstSynthesis.Count}판");
            int trades = 0, negotiates = 0, guards = 0, scouts = 0, fleets = 0, flagships = 0, cleared = 0, missed = 0, hits = 0, friendly = 0, held = 0, shield = 0, strike = 0, used = 0;
            foreach (var x in all)
            {
                trades += x.Trades;
                negotiates += x.Negotiates;
                guards += x.Guards;
                scouts += x.Scouts;
                fleets += x.Fleets;
                flagships += x.Flagships;
                cleared += x.DronesCleared;
                missed += x.DronesMissed;
                hits += x.GunnerHits;
                friendly += x.Friendly ? 1 : 0;
                held += x.FleetHeld ? 1 : 0;
                shield += x.Trump == RaidFleetSystem.TrumpName(TrumpCard.ArkShield) ? 1 : 0;
                strike += x.Trump == RaidFleetSystem.TrumpName(TrumpCard.OrbitalStrike) ? 1 : 0;
                used += x.TrumpUsed ? 1 : 0;
            }
            if (trades + negotiates + guards + shield + strike > 0) // 14-5e 7장
                sb.AppendLine($"7장 외부 접촉 (합): 방문 응대 교역 {trades} · 협상 {negotiates} · 경계 {guards} · 습격 시작 정찰 {scouts} · 함대 {fleets} · 기함 {flagships}"
                              + $" · 침입 드론 끔 {cleared} / 놓침 {missed} · 포수 명중 {hits} (앉은 몫 {CampaignBotExtension.GunnerShare * 100f:0}% · 명중 {CampaignBotExtension.GunnerHit * 100f:0}%)"
                              + $" · 비장의 카드 방패 {shield}판 / 포격 {strike}판 (쓴 판 {used}) · 선택 목표 '우호' {friendly}판 · '함대 막아 냄' {held}판");
            if (CampaignBotExtension.Prepare && all.Count > 0)
                sb.AppendLine($"위기 대비로 지음 (판 평균): 이민선 앞 거주 {prepHousing / (float)all.Count:0.0} · 유성우 방향 실드 · 포탑 {prepDefense / (float)all.Count:0.0} · 파편 띠 앞 여유 {prepBand / (float)all.Count:0.0} · 항성 폭풍 앞 장갑 {prepStorm / (float)all.Count:0.0} · 차폐실 {prepShelters / (float)all.Count:0.0} · 방열판 {prepRadiators / (float)all.Count:0.0}");
            sb.Append("기록 연구 최종 단계 평균 (공통 요약의 연구 줄 대신):");
            for (int i = 0; i < assets.Research.Count; i++)
            {
                var levels = new List<float>();
                foreach (var x in all)
                    if (i < x.ResearchLevels.Length)
                        levels.Add(x.ResearchLevels[i]);
                float avg = 0f;
                foreach (float v in levels)
                    avg += v;
                avg = levels.Count > 0 ? avg / levels.Count : 0f;
                sb.Append(i == 0 ? " " : " · ").Append(assets.Research[i].DisplayName).Append(' ').Append(avg.ToString("0.0", Inv));
            }
            sb.AppendLine();
            sb.AppendLine("위기 결과 사유 (판별):");
            foreach (var r in report.Results)
            {
                if (!(r.Extra is CampaignBotStats x))
                    continue;
                for (int i = 0; i < x.Chapters.Length; i++)
                    if (x.Chapters[i].HasOutcome)
                        sb.AppendLine($"    시드 {r.Seed} {i + 1}장 {x.Chapters[i].Outcome}: {x.Chapters[i].Summary}{x.Chapters[i].Note}");
            }
            bool diagHeader = false; // 2026-12-05 폭풍 장 준비 중 진단 (산소 바닥 까닭 찾기)
            foreach (var r in report.Results)
            {
                if (!(r.Extra is CampaignBotStats x))
                    continue;
                for (int i = 0; i < x.Chapters.Length; i++)
                    foreach (var d in x.Chapters[i].Diag)
                    {
                        if (!diagHeader)
                            sb.AppendLine("4장부터 준비 중 진단 (2분마다 · 무너진 순간: 금속 흐름 · 산소 · 전력):");
                        diagHeader = true;
                        sb.AppendLine($"    시드 {r.Seed} {i + 1}장 {d}");
                    }
            }
            return sb.ToString();
        }

        private static string Spread(List<float> values, bool minutes = true)
        {
            if (values.Count == 0)
                return "-";
            float sum = 0f, min = float.MaxValue, max = float.MinValue;
            foreach (float v in values)
            {
                sum += v;
                min = Math.Min(min, v);
                max = Math.Max(max, v);
            }
            float k = minutes ? 1f / 60f : 1f;
            string f = minutes ? "0.0" : "0";
            return $"{(sum / values.Count * k).ToString(f, Inv)} ({(min * k).ToString(f, Inv)} ~ {(max * k).ToString(f, Inv)})";
        }

        private static string Csv(BalanceReport report, CampaignBotAssets assets)
        {
            var sb = new StringBuilder("seed,finished,game_over,finished_at_s,retries,ships_accept,ships_partial,ships_refuse,offered,boarded,probe_at_s,policy_at_s,choices,prep_housing,prep_defense,contact_trade,contact_negotiate,contact_guard,raid_scout,raid_fleet,raid_flagship,trump,trump_used,drones_cleared,drones_missed,gunner_hits");
            int count = assets.Chapters.Count;
            for (int i = 1; i <= count; i++)
                sb.Append($",ch{i}_start_s,ch{i}_warning_s,ch{i}_climax_s,ch{i}_end_s,ch{i}_outcome,ch{i}_falls,ch{i}_retries,ch{i}_population,ch{i}_climax_meteors,ch{i}_climax_blocked,ch{i}_climax_armor,ch{i}_shower_in_warning,ch{i}_summary");
            sb.Append('\n');
            foreach (var r in report.Results)
            {
                if (!(r.Extra is CampaignBotStats x))
                    continue;
                sb.Append(r.Seed).Append(',').Append(x.Finished ? 1 : 0).Append(',').Append(x.GameOver ? 1 : 0).Append(',').Append(F(x.FinishedAt)).Append(',')
                    .Append(r.Retries).Append(',').Append(x.Accepted).Append(',').Append(x.Partial).Append(',').Append(x.Refused).Append(',')
                    .Append(x.Offered).Append(',').Append(x.Boarded).Append(',').Append(F(x.ProbeAt)).Append(',').Append(F(x.PolicyAt)).Append(',')
                    .Append(x.Choices.Trim().Replace(' ', '|')).Append(',').Append(x.PrepHousing).Append(',').Append(x.PrepDefense)
                    .Append(',').Append(x.Trades).Append(',').Append(x.Negotiates).Append(',').Append(x.Guards).Append(',').Append(x.Scouts).Append(',').Append(x.Fleets)
                    .Append(',').Append(x.Flagships).Append(',').Append(x.Trump).Append(',').Append(x.TrumpUsed ? 1 : 0).Append(',').Append(x.DronesCleared)
                    .Append(',').Append(x.DronesMissed).Append(',').Append(x.GunnerHits);
                for (int i = 0; i < count; i++)
                {
                    var c = i < x.Chapters.Length ? x.Chapters[i] : new CampaignChapterRun();
                    sb.Append(',').Append(F(c.Start)).Append(',').Append(F(c.Warning)).Append(',').Append(F(c.Climax)).Append(',').Append(F(c.End))
                        .Append(',').Append(c.HasOutcome ? c.Outcome.ToString() : "").Append(',').Append(c.Falls).Append(',').Append(c.Retries).Append(',').Append(c.Population)
                        .Append(',').Append(c.ClimaxMeteors).Append(',').Append(c.ClimaxBlocked).Append(',').Append(c.ClimaxArmorHits).Append(',').Append(c.ShowerInWarning ? 1 : 0)
                        .Append(",\"").Append(c.Summary.Replace("\"", "'")).Append('"');
                }
                sb.Append('\n');
            }
            return sb.ToString();
        }

        private static string F(float v) => float.IsNaN(v) ? "" : v.ToString("0", Inv);
    }
}
