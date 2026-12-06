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
                GameStartOptions.Sandbox = pending.Meta.Sandbox; // 12-12 자유 건설은 저장 정보로 (예전 저장 = 엔드리스)
                GameStartOptions.SandboxCrisis = (SandboxCrisis)pending.Meta.SandboxCrisis;
            }
            Difficulty = GameStartOptions.Difficulty != null ? GameStartOptions.Difficulty : _defaultDifficulty;
            // 12-12 자유 건설 (게임 씬만 — 메인 메뉴 전시 정거장은 그대로): 노멀 바탕 + 위기 세기 · 게임 오버 끔
            Sandbox = GameStartOptions.Sandbox && gameObject.scene.name == SceneNames.Game;
            SandboxCrisis = Sandbox ? GameStartOptions.SandboxCrisis : SandboxCrisis.Normal;
            if (Sandbox && Difficulty != null)
                Difficulty = Difficulty.ForSandbox(SandboxCrisis, _balance, _grades);
            var balance = Difficulty != null ? Difficulty.ApplyTo(_balance) : _balance;
            var grades = Difficulty != null ? Difficulty.ApplyTo(_grades) : _grades;
            Simulation = new StationSimulation(new StationSimulationSettings
            {
                Balance = balance,
                Grades = grades,
                CoreModule = _coreModule,
                Events = _events,
                AdjacencyRules = _adjacencyRules,
                Random01 = () => Random.value * 0.99999f, // [0, 1) 보장
                ResearchCategories = _researchCategories,
                ResearchCaps = _researchCaps,
                Residents = _residents,
                Recipes = _recipes.Count > 0 ? _recipes : null,
                Policies = _policies,
                Contact = _contact,
                ResearchExpansion = _researchExpansion,
            });
            if (_unlockChoices != null && !Sandbox)
                UnlockChoiceSystem.AttachTo(Simulation, _unlockChoices); // 13-1 타이쿤판 (세이브 복원 전에) · 자유 건설은 규칙 모두 열림 (SandboxSystem)
            if (_growthThreat != null)
                GrowthThreatSystem.AttachTo(Simulation, _growthThreat, Difficulty != null ? _grades : null); // 13-2 타이쿤판 (13-7 난이도 간격 배율도 곡선에)
            PlagueSystem plague = null;
            if (_plague != null)
                plague = PlagueSystem.AttachTo(Simulation, _plague, () => Random.value * 0.99999f); // 13-3 타이쿤판
            if (_interiorBonus != null)
                InteriorBonusSystem.AttachTo(Simulation, _interiorBonus); // 13-6 타이쿤판
            if (_midGrade != null)
                MidGradeSystem.AttachTo(Simulation, _midGrade); // 13-7 타이쿤판
            if (_survivalGuide != null && !Sandbox)
                SurvivalGuideSystem.AttachTo(Simulation, _survivalGuide); // 4a 초반 생존 안내 (자유 건설은 게임 오버가 없어 뺌)
            if (_oreVeins != null)
                OreVeinSystem.AttachTo(Simulation, _oreVeins, () => Random.value * 0.99999f); // CONNECT_1121 1번 타이쿤판 광맥 (세이브 복원 전에)
            if (_heatPower != null && Simulation.Heat != null)
                Simulation.Heat.Comfort = _heatPower; // CONNECT_1121 A10 온기 · A11 과부하 (타이쿤판)
            if (_heatPower != null)
                EndlessHomeComfort.AttachTo(Simulation, _heatPower); // CONNECT_1121 7번 ① 방사선 힘든 주민 (보통 한도 + 특성)
            CorruptionSystem corruption = null;
            if (_corruption != null)
                corruption = CorruptionSystem.AttachTo(Simulation, _corruption, () => Random.value * 0.99999f); // CONNECT_1121 7번 ② 비리 · 파업 연결 (성장 위협 뒤 — 파업 기준 고리를 감쌈)
            if (_supplyChain != null)
                SupplyChainSystem.AttachTo(Simulation, _supplyChain); // CONNECT_1121 7번 ③ 공급 사슬 (광맥 뒤 — 생산 · 정보 창 고리를 감쌈)
            if (_symbol != null)
                SymbolSystem.AttachTo(Simulation, _symbol); // CONNECT_1121 7번 ④ 상징 모듈 · 엔드리스 (공급 사슬 뒤)
            if (Sandbox)
                SandboxSystem.AttachTo(Simulation, SandboxCrisis, plague, corruption); // 12-12 자유 건설 (모든 붙이기 뒤 — 규칙 · 해금 · 위기 고리를 덮음)
            // Phase 9: 새 게임은 설정 값, 불러온 판은 저장에 진행 중 튜토리얼이 있을 때만 (게임 씬에서만)
            if (_tutorial != null && gameObject.scene.name == SceneNames.Game && !Sandbox) // 12-12 자유 건설은 튜토리얼 없음
            {
                bool start = pending != null
                    ? pending.Station != null && pending.Station.Tutorial != null && pending.Station.Tutorial.Active
                    : Settings.GameSettings.TutorialPending;
                if (start)
                    Simulation.StartTutorial(_tutorial);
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
            // 12-13 도전 과제 (판을 넘어 누적 · 자유 건설 판은 꺼짐 — 사용자 결정 2026-11-29): 목록 = Resources/AchievementConfig
            if (!Sandbox && gameObject.scene.name == SceneNames.Game)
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

        private void HandleTicked(long tick)
        {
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
