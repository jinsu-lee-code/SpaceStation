using System.Collections.Generic;
using SpaceStation.Core;
using SpaceStation.Data;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpaceStation.Simulation
{
    /// <summary>
    /// 씬에서 <see cref="StationSimulation"/>을 소유하고 SimulationClock 틱에 연결한다.
    /// 다른 컨트롤러(StationController, ResourceController 등)는 이 호스트를 통해 시뮬레이션에 접근한다.
    /// 디버그: F5 = 가중치 랜덤 이벤트 즉시 발생 — 에디터·Development Build에서만 (배포 빌드에서는 꺼짐).
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class SimulationHost : MonoBehaviour
    {
        [SerializeField] private BalanceConfig _balance;
        [SerializeField] private StationGradeConfig _grades;
        [SerializeField] private ModuleData _coreModule;
        [SerializeField] private AdjacencyRuleSet _adjacencyRules;
        [Tooltip("랜덤 이벤트 후보")]
        [SerializeField] private List<GameEventData> _events = new List<GameEventData>();
        [SerializeField] private SimulationClock _clock;
        [SerializeField] private bool _enableDebugEventTrigger = true;
        [Tooltip("메인 메뉴를 거치지 않고 이 씬을 바로 실행할 때의 난이도 (5-9)")]
        [SerializeField] private DifficultyPreset _defaultDifficulty;
        [Header("Research (Phase 6)")]
        [SerializeField] private List<ResearchCategoryData> _researchCategories = new List<ResearchCategoryData>();
        [SerializeField] private ResearchLevelCapConfig _researchCaps;
        [Tooltip("12-4 연구 확장 — 레시피 그림자 · 해금 연구 · 연계 연구 (메뉴 SpaceStation/Research/Setup Expansion이 채움). 비면 레시피는 자동 해금만")]
        [SerializeField] private ResearchExpansionConfig _researchExpansion;
        [Header("Save (Phase 6)")]
        [Tooltip("저장의 난이도 이름을 찾을 목록 (이지/노멀/하드)")]
        [SerializeField] private List<DifficultyPreset> _difficulties = new List<DifficultyPreset>();
        [Header("Tutorial (Phase 9)")]
        [Tooltip("첫 새 게임(설정 '다음 새 게임에서 튜토리얼')에서 시작할 튜토리얼")]
        [SerializeField] private TutorialData _tutorial;
        [Header("Residents (Phase 10)")]
        [SerializeField] private ResidentConfig _residents;
        [Header("Synthesis (12-3)")]
        [Tooltip("합성 레시피 (메뉴 SpaceStation/Recipes/Setup이 채움). 비면 합성 없음")]
        [SerializeField] private List<RecipeData> _recipes = new List<RecipeData>();
        [Header("Grade Rules (12-3c)")]
        [Tooltip("국가급 상시 정책 · 사회 위기 (메뉴 SpaceStation/Grade Rules/Setup Policies가 채움). 비면 없음")]
        [SerializeField] private PolicyConfig _policies;
        [Tooltip("지구급 방문 세력 + 평판 (메뉴 SpaceStation/Grade Rules/Setup Contact가 채움). 비면 없음")]
        [SerializeField] private ContactConfig _contact;
        [Header("Modes (합본)")]
        [Tooltip("저장의 모드 Id로 모드를 되살릴 목록 (메뉴 SpaceStation/Combined/Setup Modes가 채움). 캠페인 = 아래 Chapters 칸 · 엔드리스 = 아래 Tycoon 칸만 붙임")]
        [SerializeField] private List<GameModeData> _modes = new List<GameModeData>();
        [Tooltip("메인 메뉴를 거치지 않고 이 씬을 바로 실행할 때의 모드 (비면 엔드리스)")]
        [SerializeField] private GameModeData _defaultMode;
        [Header("Tycoon (13-1)")]
        [Tooltip("타이쿤판 해금 선택 (메뉴 SpaceStation/Tycoon/Setup Unlock Choices가 채움). 비면 등급 숫자로 시스템이 열림")]
        [SerializeField] private UnlockChoiceConfig _unlockChoices;
        [Tooltip("타이쿤판 성장 비례 위협 (메뉴 SpaceStation/Tycoon/Setup Growth Threat가 채움). 비면 등급 표가 위기 크기를 정함")]
        [SerializeField] private GrowthThreatConfig _growthThreat;
        [Tooltip("타이쿤판 사회 사건 '역병' (메뉴 SpaceStation/Tycoon/Setup Needs가 채움). 비면 없음")]
        [SerializeField] private PlagueConfig _plague;
        [Tooltip("타이쿤판 1인칭 가볍게 — 사고 손실 없음 · 보급 상자 자동 회수 · 등급 보상 연구 포인트 (메뉴 SpaceStation/Tycoon/Setup Interior Bonus가 채움). 비면 지금 동작 그대로")]
        [SerializeField] private InteriorBonusConfig _interiorBonus;
        [Tooltip("타이쿤판 등급 중간 단계 — 중형 안에서 대형 모듈 일부를 먼저 엶 (메뉴 SpaceStation/Tycoon/Setup Mid Grade가 채움). 비면 없음")]
        [SerializeField] private MidGradeConfig _midGrade;
        [Header("Chapters (13-1)")]
        [Tooltip("장 틀 (메뉴 SpaceStation/Chapters/Setup Greybox가 채움). 비면 등급 방식 (해금 · 이벤트 규모를 등급이 정함)")]
        [SerializeField] private ChapterConfig _chapters;
        [Tooltip("13-2 코어 성격 4축 · 문장 표 (메뉴 SpaceStation/Chapters/Setup Greybox가 채움). 비면 코어 성격 없음")]
        [SerializeField] private CoreConfig _core;
        [Tooltip("13-3 이민선 시계 + 종족 (메뉴 SpaceStation/Chapters/Setup Greybox가 채움). 비면 이민선 · 종족 없음 (장 틀이 있을 때만)")]
        [SerializeField] private ArkShipConfig _arkShips;
        [Tooltip("13-5a 탐사 (메뉴 SpaceStation/Chapters/Setup Greybox가 채움). 비면 탐사 없음 (장 틀이 있을 때만)")]
        [SerializeField] private ExplorationConfig _exploration;
        [Tooltip("13-5b 기록 복원 (메뉴 SpaceStation/Chapters/Setup Greybox가 채움). 비면 연구가 공통 틀 그대로 (장 틀이 있을 때만)")]
        [SerializeField] private RecordConfig _records;
        [Tooltip("13-6a 종족 정책 반응 · 긴장도 (메뉴 SpaceStation/Chapters/Setup Greybox가 채움). 비면 반응 · 긴장도 없음 (장 정책은 그대로)")]
        [SerializeField] private SocietyConfig _society;
        [Tooltip("합본: 캠페인 튜토리얼 (서사판 = 코어 기동, 메뉴 Chapters/Setup Greybox가 채움). 엔드리스는 위 Tutorial 칸 (공통 튜토리얼)")]
        [SerializeField] private TutorialData _campaignTutorial;
        [Tooltip("합본: 캠페인 연구 목록 (기록 4갈래 + 정비 자동화, 메뉴 Chapters/Setup Greybox가 채움). 엔드리스는 위 Research 칸 (공통 6분야)")]
        [SerializeField] private List<ResearchCategoryData> _campaignResearchCategories = new List<ResearchCategoryData>();
        [Tooltip("합본 (2026-12-06): 캠페인 이웃 효과 규칙 (서사판 AdjacencyRules 사본 Data/Campaign, 메뉴 Combined/Setup Modes가 채움). 비면 위 공통 칸")]
        [SerializeField] private AdjacencyRuleSet _campaignAdjacencyRules;
        [Tooltip("합본: 캠페인 정책 (서사판 PolicyConfig 사본). 비면 위 공통 칸")]
        [SerializeField] private PolicyConfig _campaignPolicies;
        [Tooltip("합본: 캠페인 방문 세력 (서사판 ContactConfig 사본 — 7장 함대). 비면 위 공통 칸")]
        [SerializeField] private ContactConfig _campaignContact;
        [Tooltip("합본: 캠페인 연구 확장 (서사판 ResearchExpansionConfig 사본 — 다리 숨김 · 판이 여는 효과). 비면 위 공통 칸")]
        [SerializeField] private ResearchExpansionConfig _campaignResearchExpansion;

        /// <summary>합본: 캠페인 모드 Id (서사판 GM_Campaign — CampaignMenuSetup).</summary>
        public const string CampaignModeId = "campaign";
        /// <summary>이번 판의 모드 (저장 · 메인 메뉴에서, 없으면 씬 기본 · null = 모드 구분 없음 → 엔드리스).</summary>
        public GameModeData Mode { get; private set; }
        /// <summary>이번 판이 캠페인 모드인지 (장 · 코어 · 이민선 · 탐사 · 기록 · 긴장도를 붙임). 아니면 엔드리스 (해금 선택 · 성장 비례 위협 등).</summary>
        public bool IsCampaign => Mode != null && Mode.Id == CampaignModeId;
        [Tooltip("타이쿤판 광맥 — 중형부터 제자리 채굴 도킹 고갈 · 광맥 2배 (메뉴 SpaceStation/Tycoon/Setup Ore Veins가 채움, CONNECT_1121 1번). 비면 없음")]
        [SerializeField] private OreVeinConfig _oreVeins;
        [Tooltip("타이쿤판 초반 생존 안내 — 밤 전력 예고 · 노후 파괴 예고 · 수리 슬롯 · 방어 안내 (메뉴 SpaceStation/Tycoon/Setup Survival Guide가 채움, 4번 검증 뒤 4a). 비면 없음")]
        [SerializeField] private SurvivalGuideConfig _survivalGuide;
        [Tooltip("타이쿤판 열 온기 · 과부하 — 모듈마다 알맞은 온도 · 배전 범위 (메뉴 SpaceStation/Tycoon/Setup Heat Comfort가 채움, CONNECT_1121 A10 · A11). 비면 예전 열")]
        [SerializeField] private HeatPowerConfig _heatPower;
        [Tooltip("타이쿤판 국가급 사회 사건 '비리' (메뉴 SpaceStation/Tycoon/Setup Corruption이 채움, CONNECT_1121 7번 ②). 비면 없음")]
        [SerializeField] private CorruptionConfig _corruption;
        [Tooltip("타이쿤판 대륙급 공급 사슬 — 고급 모듈이 금속 · 식량 · 물을 먹어야 제 성능 (메뉴 SpaceStation/Tycoon/Setup Supply Chain이 채움, CONNECT_1121 7번 ③). 비면 없음")]
        [SerializeField] private SupplyChainConfig _supplyChain;
        [Tooltip("타이쿤판 지구급 상징 모듈 · 엔드리스 시작 (메뉴 SpaceStation/Tycoon/Setup Symbol이 채움, CONNECT_1121 7번 ④). 비면 없음")]
        [SerializeField] private SymbolConfig _symbol;

        public StationSimulation Simulation { get; private set; }
        public SimulationClock Clock => _clock;
        /// <summary>이번 판에 적용된 난이도 (없으면 null = 에셋 값 그대로). 자유 건설이면 노멀 바탕 판 전용 복사본.</summary>
        public DifficultyPreset Difficulty { get; private set; }
        /// <summary>12-12 이번 판이 자유 건설인지 (게임 씬만).</summary>
        public bool Sandbox { get; private set; }
        /// <summary>12-12 자유 건설 위기 세기.</summary>
        public SandboxCrisis SandboxCrisis { get; private set; }
        /// <summary>이번 판을 저장에서 불러왔으면 그 저장 (카메라 복원·알림용), 새 게임이면 null.</summary>
        public Save.SaveFile LoadedSave { get; private set; }
        /// <summary>불러올 때 찾지 못해 건너뛴 항목 수.</summary>
        public int LoadMissingCount { get; private set; }

        private void Awake()
        {
            // 불러오기는 게임 씬에서만 (메인 메뉴 전시 정거장도 이 호스트를 쓴다)
            var pending = gameObject.scene.name == SceneNames.Game ? GameStartOptions.PendingLoad : null;
            if (pending != null)
            {
                GameStartOptions.PendingLoad = null;
                var saved = FindDifficulty(pending.Meta.Difficulty);
                if (saved != null)
                    GameStartOptions.Difficulty = saved; // 재시작해도 같은 난이도
                GameStartOptions.Mode = FindMode(pending.Meta?.Mode); // 합본: 저장의 모드로 (모드 없는 예전 저장 = 엔드리스)
                GameStartOptions.Sandbox = pending.Meta.Sandbox; // 12-12 자유 건설은 저장 정보로 (예전 저장 = 엔드리스)
                GameStartOptions.SandboxCrisis = (SandboxCrisis)pending.Meta.SandboxCrisis;
            }
            else if (GameStartOptions.Mode == null && gameObject.scene.name == SceneNames.Game)
                GameStartOptions.Mode = _defaultMode;
            Mode = gameObject.scene.name == SceneNames.Game ? GameStartOptions.Mode : null; // 메인 메뉴 전시 정거장 = 엔드리스 틀
            bool campaign = IsCampaign;
            Difficulty = GameStartOptions.Difficulty != null ? GameStartOptions.Difficulty : _defaultDifficulty;
            // 12-12 자유 건설 (게임 씬만 — 메인 메뉴 전시 정거장은 그대로): 노멀 바탕 + 위기 세기 · 게임 오버 끔
            Sandbox = GameStartOptions.Sandbox && gameObject.scene.name == SceneNames.Game && !campaign; // 합본: 자유 건설은 엔드리스 모드만
            SandboxCrisis = Sandbox ? GameStartOptions.SandboxCrisis : SandboxCrisis.Normal;
            if (Sandbox && Difficulty != null)
                Difficulty = Difficulty.ForSandbox(SandboxCrisis, _balance, _grades);
            var balance = Difficulty != null ? Difficulty.ApplyTo(_balance) : _balance;
            var grades = Difficulty != null ? Difficulty.ApplyTo(_grades) : _grades;
            var chapterSource = campaign ? _chapters : null; // 합본: 장 틀은 캠페인에서만 (비면 등급 방식 = 엔드리스)
            var chapters = chapterSource != null && Difficulty != null ? Difficulty.ApplyTo(chapterSource) : chapterSource;
            var research = campaign && _campaignResearchCategories.Count > 0 ? _campaignResearchCategories : _researchCategories;
            Simulation = new StationSimulation(new StationSimulationSettings
            {
                Balance = balance,
                Grades = grades,
                CoreModule = _coreModule,
                Events = _events,
                AdjacencyRules = campaign && _campaignAdjacencyRules != null ? _campaignAdjacencyRules : _adjacencyRules, // 합본: 모드마다 데이터 (캠페인 = 서사판 사본)
                Random01 = () => Random.value * 0.99999f, // [0, 1) 보장
                ResearchCategories = research,
                ResearchCaps = _researchCaps,
                Residents = _residents,
                Recipes = _recipes.Count > 0 ? _recipes : null,
                Policies = campaign && _campaignPolicies != null ? _campaignPolicies : _policies,
                Contact = campaign && _campaignContact != null ? _campaignContact : _contact,
                ResearchExpansion = campaign && _campaignResearchExpansion != null ? _campaignResearchExpansion : _researchExpansion,
                Chapters = chapters,
            });
            // 합본: 엔드리스(타이쿤판) 시스템은 캠페인이 아닐 때만
            if (_unlockChoices != null && !campaign && !Sandbox)
                UnlockChoiceSystem.AttachTo(Simulation, _unlockChoices); // 13-1 타이쿤판 (세이브 복원 전에) · 자유 건설은 규칙 모두 열림 (SandboxSystem)
            if (_growthThreat != null && !campaign)
                GrowthThreatSystem.AttachTo(Simulation, _growthThreat, Difficulty != null ? _grades : null); // 13-2 타이쿤판 (13-7 난이도 간격 배율도 곡선에)
            PlagueSystem plague = null;
            if (_plague != null && !campaign)
                plague = PlagueSystem.AttachTo(Simulation, _plague, () => Random.value * 0.99999f); // 13-3 타이쿤판
            if (_interiorBonus != null && !campaign)
                InteriorBonusSystem.AttachTo(Simulation, _interiorBonus); // 13-6 타이쿤판
            if (_midGrade != null && !campaign)
                MidGradeSystem.AttachTo(Simulation, _midGrade); // 13-7 타이쿤판
            if (_survivalGuide != null && !campaign && !Sandbox)
                SurvivalGuideSystem.AttachTo(Simulation, _survivalGuide); // 4a 초반 생존 안내 (자유 건설은 게임 오버가 없어 뺌, 합본: 엔드리스만 — 캠페인은 장이 안내)
            CorruptionSystem corruption = null;
            if (!campaign)
            {
                if (_oreVeins != null)
                    OreVeinSystem.AttachTo(Simulation, _oreVeins, () => Random.value * 0.99999f); // CONNECT_1121 1번 타이쿤판 광맥 (세이브 복원 전에)
                if (_heatPower != null && Simulation.Heat != null)
                    Simulation.Heat.Comfort = _heatPower; // CONNECT_1121 A10 온기 · A11 과부하 (타이쿤판)
                if (_heatPower != null)
                    EndlessHomeComfort.AttachTo(Simulation, _heatPower); // CONNECT_1121 7번 ① 방사선 힘든 주민 (보통 한도 + 특성)
                if (_corruption != null)
                    corruption = CorruptionSystem.AttachTo(Simulation, _corruption, () => Random.value * 0.99999f); // CONNECT_1121 7번 ② 비리 · 파업 연결 (성장 위협 뒤 — 파업 기준 고리를 감쌈)
                if (_supplyChain != null)
                    SupplyChainSystem.AttachTo(Simulation, _supplyChain); // CONNECT_1121 7번 ③ 공급 사슬 (광맥 뒤 — 생산 · 정보 창 고리를 감쌈)
                if (_symbol != null)
                    SymbolSystem.AttachTo(Simulation, _symbol); // CONNECT_1121 7번 ④ 상징 모듈 · 엔드리스 (공급 사슬 뒤)
            }
            if (Sandbox)
                SandboxSystem.AttachTo(Simulation, SandboxCrisis, plague, corruption); // 12-12 자유 건설 (모든 붙이기 뒤 — 규칙 · 해금 · 위기 고리를 덮음, 합본: 엔드리스만)
            // 13-2 서사판 코어 성격 (공통 틀 시스템으로 위에 얹음 — 세이브 복원 전에 붙여야 상태가 돌아옴, 합본: 캠페인에서만)
            if (_core != null && campaign && gameObject.scene.name == SceneNames.Game)
                Simulation.AddSystem(new CorePersonalitySystem(_core), TickStepNames.Progression);
            // 13-3 서사판 이민선 시계 + 종족 (장 틀 위에서만)
            if (_arkShips != null && Simulation.Chapters != null && gameObject.scene.name == SceneNames.Game)
                Simulation.AddSystem(new ArkShipSystem(_arkShips), TickStepNames.Population);
            // 13-5a 서사판 탐사 (장 틀 위에서만)
            if (_exploration != null && Simulation.Chapters != null && gameObject.scene.name == SceneNames.Game)
            {
                var explore = Simulation.AddSystem(new ExplorationSystem(_exploration), TickStepNames.Population);
                Simulation.AddSystem(new ChapterExploration(), explore.Key); // CONNECT M8: 공통 탐사 틀 위에 장 신호 · 표시 · 기록
            }
            // 13-5c 서사판 장 유성우 규칙 (첫 유성우 앞당김 · '유성우 버티기' 표시, 장 틀 위에서만)
            if (Simulation.Chapters != null && gameObject.scene.name == SceneNames.Game)
                Simulation.AddSystem(new ChapterShowerSystem(), TickStepNames.Events);
            // 13-5b 서사판 기록 복원 (장 틀 위에서만 — 연구 판 고리 M-19를 꽂음)
            if (_records != null && Simulation.Chapters != null && gameObject.scene.name == SceneNames.Game)
                Simulation.AddSystem(new RecordArchiveSystem(_records), TickStepNames.Research);
            // 13-6a 서사판 장 정책 (정책 판 고리 M-22를 꽂음) · 긴장도 (장 틀 위에서만)
            if (Simulation.Policies != null && Simulation.Chapters != null && gameObject.scene.name == SceneNames.Game)
                Simulation.AddSystem(new ChapterPolicySystem(_society), TickStepNames.Population);
            if (_society != null && Simulation.Chapters != null && gameObject.scene.name == SceneNames.Game)
                Simulation.AddSystem(new TensionSystem(_society), TickStepNames.Population);
            // 14-2b 서사판 집 환경 (종족 견딤 × 열 · 방사선, 명단 고리 M-120을 꽂음)
            if (_society != null && Simulation.Chapters != null && gameObject.scene.name == SceneNames.Game)
                Simulation.AddSystem(new HomeComfortSystem(_society), TickStepNames.Population);
            // 14-4 서사판 사회 사건 (긴장도 뒤, 장 틀 위에서만)
            if (_society != null && _society.Events != null && Simulation.Chapters != null && gameObject.scene.name == SceneNames.Game)
                Simulation.AddSystem(new SocialEventSystem(_society, _society.Events), TickStepNames.Population);
            // 14-5 서사판 7장 방문 세력 · 함대 습격 (목표 표시 · 위기 대함대, 장 틀 위에서만)
            if (Simulation.Contact != null && Simulation.Chapters != null && gameObject.scene.name == SceneNames.Game)
                Simulation.AddSystem(new ChapterRaid(), TickStepNames.Events);
            // 14-7c 서사판 추모관 (처음 지을 때 코어 축 · 혼잣말, 장 설정에 추모관이 있을 때)
            if (Simulation.Chapters != null && Simulation.Chapters.Config.MemorialModule != null && gameObject.scene.name == SceneNames.Game)
                Simulation.AddSystem(new MemorialSystem(Simulation.Chapters.Config), TickStepNames.Events);
            // Phase 9: 새 게임은 설정 값, 불러온 판은 저장에 진행 중 튜토리얼이 있을 때만 (게임 씬에서만). 합본: 모드마다 튜토리얼
            var tutorial = campaign && _campaignTutorial != null ? _campaignTutorial : _tutorial;
            if (tutorial != null && gameObject.scene.name == SceneNames.Game && !Sandbox) // 12-12 자유 건설은 튜토리얼 없음
            {
                bool start = pending != null
                    ? pending.Station != null && pending.Station.Tutorial != null && pending.Station.Tutorial.Active
                    : Settings.GameSettings.TutorialPending;
                if (start)
                    Simulation.StartTutorial(tutorial);
            }
            // 11-18 튜토리얼 중에는 그 단계의 조작만 (화면 쪽이 묻는 공용 관문)
            var sim = Simulation;
            _gate = (action, data) => sim.Tutorial == null || sim.Tutorial.Allows(action, data);
            Core.TutorialGate.Allows = _gate;
            if (pending != null)
            {
                LoadedSave = pending;
                LoadMissingCount = StationStateSerializer.Restore(Simulation, pending.Station); // 뷰·UI가 생기기 전에 복원
                if (LoadMissingCount > 0)
                    Debug.LogWarning($"[Save] 불러오기: 찾을 수 없는 항목 {LoadMissingCount}개 건너뜀");
            }
            // 12-13 도전 과제 (판을 넘어 누적 · 자유 건설 판은 꺼짐 — 사용자 결정 2026-11-29): 목록 = Resources/AchievementConfig. 합본: 엔드리스 모드만 (캠페인은 장 진행)
            if (!Sandbox && !campaign && gameObject.scene.name == SceneNames.Game)
            {
                var achievements = Resources.Load<AchievementConfig>(AchievementConfig.ResourcePath);
                if (achievements != null)
                    gameObject.AddComponent<AchievementTracker>().Init(Simulation, new AchievementBook(achievements, AchievementBook.DefaultPath));
            }
            if (Debug.isDebugBuild) // 진단 로그는 개발 빌드에서만
            {
                Simulation.Resources.DepletionChanged += HandleDepletionChanged;
                Simulation.Events.EventStarted += HandleEventStarted;
                Simulation.Events.EventEnded += HandleEventEnded;
            }
        }

        private void Start()
        {
            // SimulationClock.Awake 이후
            _clock.Clock.Ticked += HandleTicked;
        }

        private System.Func<Core.TutorialAction, ModuleData, bool> _gate;

        private void OnDestroy()
        {
            if (_clock != null && _clock.Clock != null)
                _clock.Clock.Ticked -= HandleTicked;
            if (Core.TutorialGate.Allows == _gate) // 다음 씬 호스트가 이미 바꿔 끼웠으면 그대로
                Core.TutorialGate.Allows = null;
        }

        private void Update()
        {
            // 배포 빌드에서는 끔 (에디터·Development Build에서만)
            if (!_enableDebugEventTrigger || !Debug.isDebugBuild || _clock.InputLocked)
                return;
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f5Key.wasPressedThisFrame && Simulation.TriggerRandomEvent() == null)
                Debug.Log("[이벤트] 발생 가능한 이벤트 없음 (모두 진행 중)");
        }

        /// <summary>난이도 에셋 이름 → 프리셋 (목록·기본값에서 찾음).</summary>
        public DifficultyPreset FindDifficulty(string assetName)
        {
            if (string.IsNullOrEmpty(assetName))
                return null;
            foreach (var d in _difficulties)
                if (d != null && d.name == assetName)
                    return d;
            return _defaultDifficulty != null && _defaultDifficulty.name == assetName ? _defaultDifficulty : null;
        }

        /// <summary>합본: 저장의 모드 Id → 모드 (없거나 모르는 Id = null → 엔드리스).</summary>
        public GameModeData FindMode(string id)
        {
            if (string.IsNullOrEmpty(id))
                return null;
            foreach (var m in _modes)
                if (m != null && m.Id == id)
                    return m;
            return null;
        }

        private void HandleTicked(long tick)
        {
            if (Simulation.Session.IsGameOver)
                return; // M-118 판이 끝나면 멈춤: 시계가 다시 돌아도 파괴 · 이탈과 그 소리가 이어지지 않음
            Simulation.Tick(_clock.Clock.TickInterval);
        }

        private static void HandleDepletionChanged(ResourceType type, bool depleted)
        {
            if (type == ResourceType.Metal)
                return; // 금속 0은 건설로 다 쓴 정상 상황
            if (depleted)
                Debug.LogWarning($"[자원] {type} 고갈");
            else
                Debug.Log($"[자원] {type} 고갈 해소");
        }

        private static void HandleEventStarted(GameEventData data)
        {
            Debug.Log($"[이벤트] 발생: {data.DisplayName}" + (data.IsTimed ? $" ({data.Duration:0}초)" : ""));
        }

        private static void HandleEventEnded(ActiveEvent active)
        {
            Debug.Log($"[이벤트] 종료: {active.Data.DisplayName}");
        }
    }
}
