using System;
using System.Collections.Generic;
using SpaceStation.Core;
using SpaceStation.Data;
using UnityEngine;

namespace SpaceStation.Simulation
{
    /// <summary>레시피 창 상태 (12-4, PHASESET E2).</summary>
    public enum RecipeState
    {
        /// <summary>미공개 (표시 안 함).</summary>
        Hidden,
        /// <summary>그림자 (이름 + 실루엣, 해금 연구 가능).</summary>
        Shadow,
        /// <summary>해금 (전체 정보, 합성 가능 — 등급 조건은 따로).</summary>
        Unlocked,
    }

    /// <summary>진행 중인 레시피 해금 연구 · 연계 연구 · 통합 연구(다리) 한 단계 하나.</summary>
    public sealed class ExpansionProject
    {
        public RecipeData Recipe { get; internal set; }
        public LinkedResearchData Linked { get; internal set; }
        /// <summary>통합 연구 (연구 화면 ①). 단계는 <see cref="Tier"/>.</summary>
        public BridgeResearchData Bridge { get; internal set; }
        /// <summary>통합 연구 단계 (1 = 1차, 2 = 2차). 다른 연구는 0.</summary>
        public int Tier { get; internal set; }
        public float Progress { get; internal set; }
        public bool Paused { get; internal set; }
        public float Rate { get; internal set; }
        public float Duration { get; internal set; }
        public float PowerDemand { get; internal set; }
        public float RemainingSeconds => Rate > 1e-4f ? (1f - Progress) * Duration / Rate : float.PositiveInfinity;
        public string DisplayName => Recipe != null ? Recipe.DisplayName : Linked != null ? Linked.DisplayName : Bridge != null ? Bridge.DisplayName : "";
    }

    /// <summary>시작할 수 없는 까닭 (UI 사유 표시).</summary>
    public enum ExpansionStartResult
    {
        Ok,
        Unknown,
        AlreadyDone,
        AlreadyResearching,
        NotRevealed,
        GradeTooLow,
        ModuleMissing,
        NoFreeSlot,
        NoResearchPoints,
        InsufficientResources,
        /// <summary>통합 연구: 두 분야 중 하나라도 단계 조건 레벨 (1차 3 · 2차 6) 미달.</summary>
        LevelTooLow,
        /// <summary>통합 연구: 앞 단계 (1차)를 아직 마치지 않음. 연계 연구 (연구 화면 ⑩-8): 선행 연계 연구 (<see cref="LinkedResearchData.AfterLinked"/>)를 아직 마치지 않음.</summary>
        PreviousTierMissing,
        /// <summary>연계 연구 (연구 화면 ⑧): 아직 기능이 없는 자리 (<see cref="LinkedResearchData.ComingSoon"/>) — 연구 · 효과 없음.</summary>
        ComingSoon,
    }

    /// <summary>연계 연구 칸 상태 (연구 화면 ⑧ — 화면 · 옛 창이 같이 씀, <see cref="ResearchExpansionSystem.StateOf(LinkedResearchData)"/>).</summary>
    public enum LinkedState
    {
        /// <summary>준비 중 (빈자리로 그림, 시작 불가).</summary>
        ComingSoon,
        /// <summary>모듈 가동형: 필요한 모듈이 가동 중이 아님.</summary>
        NeedsModule,
        /// <summary>해 봄형: 그 분야가 줄 레벨 전 (해 보면 그래도 켜짐 — <see cref="ResearchExpansionConfig.ExperienceWaitsForRow"/>가 끔일 때).</summary>
        LevelTooLow,
        /// <summary>지금 시작할 수 있음 (<see cref="ExpansionStartResult.Ok"/>).</summary>
        Startable,
        /// <summary>조건은 됐지만 지금 못 함 (빈 연구소 없음 · 자원 부족).</summary>
        Blocked,
        /// <summary>연구 중.</summary>
        Researching,
        /// <summary>연구 중 멈춤 (슬롯 모자람 · 모듈을 잃음).</summary>
        Paused,
        /// <summary>완료 · 효과 켜짐.</summary>
        Active,
        /// <summary>완료 · 모듈이 가동 중이 아니라 효과 꺼짐 (모듈 가동형만).</summary>
        Inactive,
    }

    /// <summary>
    /// 12-4 연구 확장 (사용자 결정 2026-10-14, PHASESET E2, RESEARCH.md 10번, BALANCE 38번).
    /// - 레시피 상태: 담당 카테고리 레벨이 (4 + 단계) 이상이면 그림자, 해금 연구를 마치면(또는 자동 해금 레시피) 해금.
    /// - 레시피 해금 연구: 레시피 연구 슬롯(가동 중인 연구소 계통 진화 모듈의 <see cref="ModuleData.RecipeSlots"/> 합, 레벨 연구와 따로)에서
    ///   단계별 비용(자원 + 연구 포인트 + 전력 + 시간). 슬롯이 모자라면 나중에 시작한 것부터 멈춤.
    /// - 연계 연구: 필요한 상위 모듈이 가동 중일 때 일반 연구 슬롯에서 1회 연구. 효과는 그 모듈이 가동 중일 때만.
    ///   일반 슬롯은 레벨 연구가 먼저 쓰고 남은 슬롯에서 진행 (새 레벨 연구는 연계 연구가 쓰는 슬롯을 빼고 판정).
    /// - 통합 연구 (다리, 연구 화면 ①, docs/DESIGN_research_screen.md 2-2): 이웃 두 분야가 모두 단계 조건 레벨 (1차 3 · 2차 6)이면
    ///   다음 단계를 일반 연구 슬롯에서 (연계 연구 다음 순서로 슬롯을 받음). 비용 · 전력 · 시간 = 분야 A의 Lv.(조건 + 1) 연구 값.
    ///   효과는 마치면 켜짐 (<see cref="ResearchEffects.SetBridges(IReadOnlyList{ResearchModifier}, IReadOnlyList{StationRule})"/>, 레벨 · 연계 층과 따로) —
    ///   다리의 효과 규칙 (<see cref="BridgeResearchData.RequiredRule"/>)이 닫혀 있는 동안은 읽는 곳에서 지금 값 (⑥).
    /// - 연구 화면 ⑧ 해 봄형 연계 연구 (설계 2-3, 사용자 결정 2026-11-29 Q12 "해 보면 저절로 켜짐 + 알림, 안 해 봤으면 자원 + 시간"):
    ///   해 봄 기록 (<see cref="StationSimulation.Experience"/>)이 필요 횟수에 닿으면 무료 · 바로 켜짐 + 알림 ("해 봄: ○○ 켜짐").
    ///   연구 중이었으면 그 진행을 끝내고 시작 비용을 돌려줌 (저장 한도 안에서). 기본은 분야 레벨과 상관없이 바로 켜짐 (<see cref="ResearchExpansionConfig.ExperienceWaitsForRow"/>).
    ///   그 설정이 켜져 레벨을 기다리면 해 본 순간 한 번 "해 봄 완료: ○○ · (분야) Lv.N에 닿으면 켜짐" (사용자 결정 2026-11-30, <see cref="NoticeExperienceWaiting"/>).
    ///   해 보기 전에는 분야가 줄 레벨 (<see cref="RowOf"/>)에 닿으면 바깥 비용 (구간 표) + 시간 + 일반 연구소 슬롯으로 연구. 효과는 켜지면 늘 켜짐.
    ///   준비 중 (<see cref="LinkedResearchData.ComingSoon"/>)은 연구 · 효과 없음. 모듈 가동형은 지금 그대로 (구간이 있으면 비용만 구간 표).
    /// 설정이 없으면 시스템 없음 (레시피는 자동 해금 표시만 = 12-3과 같음).
    /// </summary>
    public sealed class ResearchExpansionSystem : StationSystem
    {
        public const string SystemKey = "researchExpansion";

        private readonly ResearchExpansionConfig _config;
        private readonly HashSet<RecipeData> _researched = new HashSet<RecipeData>();
        private readonly HashSet<LinkedResearchData> _linkedDone = new HashSet<LinkedResearchData>();
        private readonly List<ExpansionProject> _recipeProjects = new List<ExpansionProject>();
        private readonly List<ExpansionProject> _linkedProjects = new List<ExpansionProject>();
        private readonly List<ExpansionProject> _finished = new List<ExpansionProject>();
        private readonly HashSet<ModuleData> _activeData = new HashSet<ModuleData>();
        private readonly Dictionary<ModuleData, int> _activeCount = new Dictionary<ModuleData, int>(); // ⑪-1 종류마다 가동 수
        private readonly List<ResearchModifier> _linkedModifiers = new List<ResearchModifier>();
        private string _linkedKey = "";
        private readonly Dictionary<BridgeResearchData, int> _bridgeStage = new Dictionary<BridgeResearchData, int>();
        private readonly List<ExpansionProject> _bridgeProjects = new List<ExpansionProject>();
        private readonly List<ResearchModifier> _bridgeModifiers = new List<ResearchModifier>();
        private readonly List<StationRule> _bridgeModifierRules = new List<StationRule>(); // ⑥ 값마다 그 다리의 효과 규칙
        private string _bridgeKey = "";

        /// <summary>레시피가 해금됨 · 연계 연구가 끝남 · 통합 연구 한 단계가 끝남 (UI 알림).</summary>
        public event Action<RecipeData> RecipeUnlocked;
        public event Action<LinkedResearchData> LinkedCompleted;
        /// <summary>연구 화면 ⑧ 해 봄으로 무료로 켜짐 (<see cref="LinkedCompleted"/>도 함께 옴 — 화면이 "해 봄" 연출을 따로 할 때).</summary>
        public event Action<LinkedResearchData> LinkedByExperience;
        public event Action<BridgeResearchData, int> BridgeCompleted;
        public event Action Changed;

        public ResearchExpansionSystem(ResearchExpansionConfig config)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
        }

        /// <summary>연구 화면 ⑧: 해 봄 기록을 들음 (기록은 늘 이 시스템보다 먼저 붙음 — StationSimulation).</summary>
        protected override void OnAttached()
        {
            if (Sim.Experience != null)
                Sim.Experience.MarkedFrom += HandleExperienceMarked; // 앞 횟수도 받음 (해 봄 완료 알림이 "이번에 찼는지"를 가름)
        }

        private void HandleExperienceMarked(string key, int before, int count)
        {
            NoticeExperienceWaiting(key, before); // 연구 화면 ⑧ 해 봄 완료 · 레벨 대기 알림 (사용자 결정 2026-11-30)
            CompleteByExperience();
        }

        public override string Key => SystemKey;
        public ResearchExpansionConfig Config => _config;
        public IReadOnlyList<ExpansionProject> RecipeProjects => _recipeProjects;
        public IReadOnlyList<ExpansionProject> LinkedProjects => _linkedProjects;
        public IReadOnlyList<LinkedResearchData> Linked => _config.Linked;
        /// <summary>통합 연구 (다리) 목록 — 판 고리가 숨기면 (<see cref="ResearchSystem.ShowBridges"/>, 서사판) 빈 목록 (화면 · 셈 · 봇이 모두 이것을 봄).</summary>
        public IReadOnlyList<BridgeResearchData> Bridges => BridgesShown ? _config.Bridges : (IReadOnlyList<BridgeResearchData>)NoBridges;

        private static readonly BridgeResearchData[] NoBridges = new BridgeResearchData[0];

        private bool BridgesShown => Sim == null || Sim.Research == null || Sim.Research.ShowBridges;
        public IReadOnlyList<ExpansionProject> BridgeProjects => _bridgeProjects;
        /// <summary>레시피 연구 슬롯 (마지막 틱 기준).</summary>
        public int RecipeSlots { get; private set; }

        /// <summary>일반 연구 슬롯을 쓰는 확장 연구 수 (연계 + 통합) = <see cref="ResearchSystem.ReservedSlots"/>.</summary>
        public int GeneralProjectCount => _linkedProjects.Count + _bridgeProjects.Count;

        /// <summary>진행 중인 연구(레시피 · 연계 · 통합, 멈추지 않은 것)의 전력 수요 합.</summary>
        public float RunningPowerDemand
        {
            get
            {
                float sum = 0f;
                foreach (var p in _recipeProjects)
                    if (!p.Paused)
                        sum += p.PowerDemand;
                foreach (var p in _linkedProjects)
                    if (!p.Paused)
                        sum += p.PowerDemand;
                foreach (var p in _bridgeProjects)
                    if (!p.Paused)
                        sum += p.PowerDemand;
                return sum;
            }
        }

        // ---------------- 레시피 ----------------

        public bool IsResearched(RecipeData recipe) => recipe != null && _researched.Contains(recipe);

        /// <summary>그림자 공개에 필요한 담당 카테고리 레벨.</summary>
        public int RevealLevel(RecipeData recipe) => _config.ShadowLevelOffset + (recipe != null ? recipe.Stage : 1);

        public RecipeState StateOf(RecipeData recipe)
        {
            if (recipe == null)
                return RecipeState.Hidden;
            if (_researched.Contains(recipe) || (Sim.Synthesis != null ? Sim.Synthesis.IsOpenedDirectly(recipe) : recipe.UnlockedByDefault))
                return RecipeState.Unlocked; // M-50: 장이 바로 연 레시피도
            var category = Sim.Research.Find(recipe.ResearchCategory);
            return category != null && Sim.Research.GetLevel(category) >= RevealLevel(recipe) ? RecipeState.Shadow : RecipeState.Hidden;
        }

        public RecipeResearchCost CostOf(RecipeData recipe) => _config.CostFor(recipe != null ? recipe.Stage : 1);

        public List<ResourceAmount> StartCost(RecipeData recipe)
        {
            var cost = new List<ResourceAmount>();
            foreach (var a in CostOf(recipe).StartCost)
                cost.Add(new ResourceAmount(a.Type, a.Amount));
            return cost;
        }

        public ExpansionProject ProjectOf(RecipeData recipe)
        {
            foreach (var p in _recipeProjects)
                if (p.Recipe == recipe)
                    return p;
            return null;
        }

        public ExpansionStartResult CanStart(RecipeData recipe)
        {
            if (recipe == null)
                return ExpansionStartResult.Unknown;
            var state = StateOf(recipe);
            if (state == RecipeState.Unlocked)
                return ExpansionStartResult.AlreadyDone;
            if (ProjectOf(recipe) != null)
                return ExpansionStartResult.AlreadyResearching;
            if (state == RecipeState.Hidden)
                return ExpansionStartResult.NotRevealed;
            if (_recipeProjects.Count >= CountRecipeSlots())
                return ExpansionStartResult.NoFreeSlot;
            var cost = CostOf(recipe);
            if (Sim.Supply.ResearchPoints < cost.ResearchPoints)
                return ExpansionStartResult.NoResearchPoints;
            if (!Sim.Resources.CanAfford(cost.StartCost))
                return ExpansionStartResult.InsufficientResources;
            return ExpansionStartResult.Ok;
        }

        public ExpansionStartResult TryStart(RecipeData recipe)
        {
            var result = CanStart(recipe);
            if (result != ExpansionStartResult.Ok)
                return result;
            var cost = CostOf(recipe);
            if (!Sim.Resources.TrySpend(cost.StartCost))
                return ExpansionStartResult.InsufficientResources;
            Sim.Supply.SetCounts(Sim.Supply.ResearchPoints - cost.ResearchPoints, Sim.Supply.FreeRepairs);
            _recipeProjects.Add(new ExpansionProject { Recipe = recipe, Duration = cost.Duration, PowerDemand = cost.PowerDemand });
            Sim.Report($"레시피 연구 시작: {recipe.DisplayName}", true);
            Changed?.Invoke();
            return ExpansionStartResult.Ok;
        }

        /// <summary>진행 중인 레시피 연구 취소 (비용 · 포인트 환급 없음).</summary>
        public bool Cancel(RecipeData recipe)
        {
            var p = ProjectOf(recipe);
            if (p == null)
                return false;
            _recipeProjects.Remove(p);
            Changed?.Invoke();
            return true;
        }

        // ---------------- 연계 연구 ----------------

        public bool IsDone(LinkedResearchData linked) => linked != null && _linkedDone.Contains(linked);

        /// <summary>필요한 상위 모듈 (⑩-8 계통 모듈 포함)이 하나라도 가동 중인지 (⑪-1 가동 수 <see cref="LinkedResearchData.ModuleCount"/>가 2 이상이면 그 수만큼).</summary>
        public bool HasModule(LinkedResearchData linked)
        {
            if (linked == null || linked.RequiredModule == null)
                return false;
            RefreshActiveData();
            return ModuleActiveNow(linked);
        }

        /// <summary>
        /// 지금 가동 중 모듈 종류 (<see cref="RefreshActiveData"/>가 채운 것)에 필요 모듈이 있는지 — 연구 화면 ⑩-8 계통 모듈 (<see cref="LinkedResearchData.LineModules"/>)도 셈.
        /// 계통이 빈 옛 에셋 = 필요 모듈만 (지금 그대로).
        /// </summary>
        private bool ModuleActiveNow(LinkedResearchData linked)
        {
            if (linked.ModuleCount > 1)
                return RunningCountNow(linked) >= linked.ModuleCount; // ⑪-1 그 수만큼 가동 (항로 개설 = 통신 중계소 3) — 1 = 아래 옛 판정 그대로
            if (linked.RequiredModule != null && _activeData.Contains(linked.RequiredModule))
                return true;
            var line = linked.LineModules;
            if (line != null)
                for (int i = 0; i < line.Count; i++)
                    if (line[i] != null && _activeData.Contains(line[i]))
                        return true;
            return false;
        }

        /// <summary>
        /// 연구 화면 ⑪-1: 필요 모듈 (계통 포함)이 지금 몇 개 가동 중인지 (가동 = 연결 · 파손 아님 · 합성 중 아님 — <see cref="HasModule"/>와 같은 판정).
        /// 필요 수 = <see cref="LinkedResearchData.ModuleCount"/> (카드 "지금 n" · 시험).
        /// </summary>
        public int RunningModuleCount(LinkedResearchData linked)
        {
            if (linked == null || linked.RequiredModule == null)
                return 0;
            RefreshActiveData();
            return RunningCountNow(linked);
        }

        private int RunningCountNow(LinkedResearchData linked)
        {
            int n = 0;
            if (linked.RequiredModule != null && _activeCount.TryGetValue(linked.RequiredModule, out int c))
                n += c;
            var line = linked.LineModules;
            if (line != null)
                for (int i = 0; i < line.Count; i++)
                    if (line[i] != null && line[i] != linked.RequiredModule && _activeCount.TryGetValue(line[i], out int lc))
                        n += lc;
            return n;
        }

        /// <summary>효과가 켜져 있는지 (연구 완료 + 모듈 가동 중 — 해 봄형은 켜지면 늘 (⑨ 처리 모듈이 있으면 그 모듈이 가동 중일 때만), 준비 중은 늘 꺼짐).</summary>
        public bool IsActive(LinkedResearchData linked)
            => IsDone(linked) && !linked.ComingSoon && (!NeedsModule(linked) || HasModule(linked));

        /// <summary>
        /// 연구 · 효과에 모듈 가동이 필요한지: 모듈 가동형 = 늘 (지금 그대로), 해 봄형 = 필요 모듈을 정해 둔 것만
        /// (연구 화면 ⑨ 2026-11-30, 설계 2-3 "효과가 자동 처리면 그 처리를 하는 모듈이 가동 중일 때만 (U2)" — 학습 경로 = AI 중추. 옛 해 봄형 에셋은 모듈이 비어 있어 그대로).
        /// </summary>
        public static bool NeedsModule(LinkedResearchData linked)
            => linked != null && (!linked.IsExperience || linked.RequiredModule != null);

        public ExpansionProject ProjectOf(LinkedResearchData linked)
        {
            foreach (var p in _linkedProjects)
                if (p.Linked == linked)
                    return p;
            return null;
        }

        // ---- 연구 화면 ⑧: 줄 · 비용 · 해 봄 진행 (화면 · 옛 창 · 봇이 같이 씀) ----

        /// <summary>
        /// 기둥 줄 (Lv): 에셋에 정해 둔 줄 (<see cref="LinkedResearchData.Row"/> &gt; 0)이면 그 값, 0이면 자동 —
        /// 모듈 가동형 = 그 모듈을 만드는 레시피의 공개 레벨 (<see cref="RevealLevel"/>, 레시피가 없으면 구간 줄 · 없으면 1),
        /// 해 봄형 = 구간 표의 줄 (<see cref="LinkedBracket.Row"/>: 중형 3 · 도시 5 · 국가 6 · 대륙 7 · 지구 8, 구간이 없으면 1).
        /// </summary>
        public int RowOf(LinkedResearchData linked)
        {
            if (linked == null)
                return 1;
            if (linked.Row > 0)
                return linked.Row;
            if (!linked.IsExperience)
            {
                var recipe = RecipeFor(linked.RequiredModule);
                if (recipe != null)
                    return RevealLevel(recipe);
            }
            var bracket = _config.BracketFor(linked.Bracket);
            return bracket != null ? Math.Max(1, bracket.Row) : 1;
        }

        /// <summary>그 모듈을 결과로 만드는 레시피 (없으면 null).</summary>
        public RecipeData RecipeFor(ModuleData module)
        {
            if (module == null || Sim.Synthesis == null)
                return null;
            foreach (var r in Sim.Synthesis.Recipes)
                if (r != null && r.Result == module)
                    return r;
            return null;
        }

        /// <summary>시작 비용 (구간이 있으면 구간 표, 없으면 에셋의 Level — 옛 연계 연구 셋). 복사본.</summary>
        public List<ResourceAmount> StartCost(LinkedResearchData linked)
        {
            var cost = new List<ResourceAmount>();
            var source = CostList(linked);
            if (source != null)
                foreach (var a in source)
                    cost.Add(new ResourceAmount(a.Type, a.Amount));
            return cost;
        }

        /// <summary>연구 중 전력 수요 (구간 표 또는 Level).</summary>
        public float PowerDemandOf(LinkedResearchData linked)
        {
            if (linked == null)
                return 0f;
            var b = _config.BracketFor(linked.Bracket);
            return b != null ? b.PowerDemand : linked.Level != null ? linked.Level.PowerDemand : 0f;
        }

        /// <summary>전력 100% 기준 소요 시간 (초, 구간 표 또는 Level, 1초 아래로 내리지 않음).</summary>
        public float DurationOf(LinkedResearchData linked)
        {
            if (linked == null)
                return 1f;
            var b = _config.BracketFor(linked.Bracket);
            return Math.Max(1f, b != null ? b.Duration : linked.Level != null ? linked.Level.Duration : 1f);
        }

        private IReadOnlyList<ResourceAmount> CostList(LinkedResearchData linked)
        {
            if (linked == null)
                return null;
            var b = _config.BracketFor(linked.Bracket);
            if (b != null)
                return b.StartCost;
            return linked.Level != null ? linked.Level.StartCost : null;
        }

        /// <summary>
        /// 해 봄 진행 (기록 have / 필요 need): 키마다 min(기록 횟수, 필요 횟수)의 합 / (키 수 × 필요 횟수).
        /// 예 현장 교범 = 0/1 → 1/1, 사고 대응 훈련 (기본 사고 넷 각 1회) = 0/4 ~ 4/4. 해 봄형이 아니거나 키가 없으면 0/0.
        /// </summary>
        public void ExperienceProgress(LinkedResearchData linked, out int have, out int need)
        {
            have = need = 0;
            if (linked == null || !linked.IsExperience)
                return;
            var keys = linked.ExperienceKeyList;
            int per = linked.ExperienceCount;
            var log = Sim.Experience;
            foreach (var key in keys)
            {
                need += per;
                have += Math.Min(per, log != null ? log.Count(key) : 0);
            }
        }

        /// <summary>해 봄 조건을 채웠는지 (해 봄형 · 키가 있고 기록이 모두 닿음).</summary>
        public bool HasExperience(LinkedResearchData linked)
        {
            ExperienceProgress(linked, out int have, out int need);
            return need > 0 && have >= need;
        }

        /// <summary>키 하나의 횟수만 countForKey로 바꿔 본 해 봄 조건 (이번 기록 전에도 찼었는지 — <see cref="NoticeExperienceWaiting"/>).</summary>
        private bool HasExperienceWith(LinkedResearchData linked, string key, int countForKey)
        {
            if (linked == null || !linked.IsExperience)
                return false;
            int per = linked.ExperienceCount, have = 0, need = 0;
            var log = Sim.Experience;
            foreach (var k in linked.ExperienceKeyList)
            {
                need += per;
                int n = string.Equals(k, key, StringComparison.Ordinal) ? countForKey : log != null ? log.Count(k) : 0;
                have += Math.Min(per, n);
            }
            return need > 0 && have >= need;
        }

        /// <summary>
        /// 연구 화면 ⑧ 해 봄 완료 알림 (사용자 결정 2026-11-30): 이번 기록 (key: before → 지금)으로 해 봄 조건이 막 찼는데
        /// 설정 "해 봄 대기" (<see cref="ResearchExpansionConfig.ExperienceWaitsForRow"/>)로 그 분야가 줄 레벨 전이라 아직 안 켜질 때 한 번
        /// "해 봄 완료: ○○ · (분야) Lv.N에 닿으면 켜짐" (줄표 "—"는 글꼴에 없어 " · "). 레벨에 닿아 켜질 때의 "해 봄: ○○ 켜짐"은 그대로 (<see cref="CompleteByExperience"/>).
        /// - 기록이 늘 때만 봄 (틱 · 세이브 복원은 알리지 않음 → 불러온 직후 다시 안 나옴).
        /// - 조건이 이번 기록으로 찬 것만 (전에도 찼으면 X) — 기록은 줄지 않으므로 같은 연구로 두 번 안 나옴.
        /// - 그 분야가 이 판에 없으면 (레벨에 닿을 길이 없음) 알리지 않음. 설정이 끔 (기본)이면 바로 켜지므로 이 알림 없음.
        /// </summary>
        private void NoticeExperienceWaiting(string key, int before)
        {
            if (!_config.ExperienceWaitsForRow)
                return;
            foreach (var l in _config.Linked)
            {
                if (l == null || !l.IsExperience || l.ComingSoon || _linkedDone.Contains(l))
                    continue;
                if (!HasExperience(l) || HasExperienceWith(l, key, before))
                    continue; // 아직 안 참 · 전에도 찼음 (이 키를 안 쓰는 연구도 여기서 빠짐)
                var category = Sim.Research.Find(l.Category);
                if (category == null || RowReached(l))
                    continue; // 분야 없음 · 이미 레벨에 닿음 (= CompleteByExperience가 바로 켜고 "해 봄: ○○ 켜짐")
                string field = string.IsNullOrEmpty(category.DisplayName) ? "" : category.DisplayName + " ";
                Sim.Report($"체험 완료: {l.DisplayName} · {field}Lv.{RowOf(l)}에 닿으면 켜짐", true);
            }
        }

        /// <summary>그 분야가 줄 레벨에 닿았는지 (분야가 이 판에 없으면 false).</summary>
        public bool RowReached(LinkedResearchData linked)
        {
            var category = linked != null ? Sim.Research.Find(linked.Category) : null;
            return category != null && Sim.Research.GetLevel(category) >= RowOf(linked);
        }

        /// <summary>칸 상태 (화면 · 옛 창).</summary>
        public LinkedState StateOf(LinkedResearchData linked)
        {
            if (linked == null || linked.ComingSoon)
                return LinkedState.ComingSoon;
            if (IsDone(linked))
                return IsActive(linked) ? LinkedState.Active : LinkedState.Inactive;
            var project = ProjectOf(linked);
            if (project != null)
                return project.Paused ? LinkedState.Paused : LinkedState.Researching;
            switch (CanStart(linked))
            {
                case ExpansionStartResult.Ok: return LinkedState.Startable;
                case ExpansionStartResult.ModuleMissing: return LinkedState.NeedsModule;
                case ExpansionStartResult.LevelTooLow:
                case ExpansionStartResult.PreviousTierMissing: // ⑩-8 선행 연계 연구 전 = 아직 (레벨 전과 같은 모습)
                case ExpansionStartResult.Unknown: return LinkedState.LevelTooLow;
                default: return LinkedState.Blocked;
            }
        }

        /// <summary>
        /// 시작 판정. 모듈 가동형 = 지금 그대로 (모듈 가동 중 · 빈 일반 연구소 · 자원). 해 봄형 = 그 분야가 줄 레벨 (<see cref="RowOf"/>) 이상 · 빈 일반 연구소 · 바깥 비용.
        /// ⑨ 줄을 정해 둔 모듈 가동형 (<see cref="LinkedResearchData.Row"/> &gt; 0)도 줄 레벨 먼저, 필요 모듈을 정해 둔 해 봄형도 그 모듈 가동 (<see cref="NeedsModule"/>).
        /// 준비 중 = <see cref="ExpansionStartResult.ComingSoon"/>.
        /// </summary>
        public ExpansionStartResult CanStart(LinkedResearchData linked)
        {
            if (linked == null || linked.Level == null)
                return ExpansionStartResult.Unknown;
            if (linked.ComingSoon)
                return ExpansionStartResult.ComingSoon;
            if (IsDone(linked))
                return ExpansionStartResult.AlreadyDone;
            if (ProjectOf(linked) != null)
                return ExpansionStartResult.AlreadyResearching;
            if (linked.IsExperience || linked.Row > 0)
            {
                // 해 봄형 · ⑨ 줄을 정해 둔 모듈 가동형 (자동화 줄 = Row 1 = 정비 자동화를 마친 뒤): 그 분야가 줄 레벨에 닿아야 (옛 모듈 가동형 = Row 0 = 지금 그대로)
                if (Sim.Research.Find(linked.Category) == null)
                    return ExpansionStartResult.Unknown; // 이 판에 없는 분야
                if (!RowReached(linked))
                    return ExpansionStartResult.LevelTooLow;
            }
            if (linked.AfterLinked != null && !IsDone(linked.AfterLinked))
                return ExpansionStartResult.PreviousTierMissing; // ⑩-8 선행 연계 연구를 아직 마치지 않음 (정거장 행사 = 명소 등록 뒤 — 옛 에셋은 선행이 없어 그대로)
            if (NeedsModule(linked) && !HasModule(linked))
                return ExpansionStartResult.ModuleMissing; // ⑨ 해 봄형도 처리 모듈을 정해 두었으면 (학습 경로 = AI 중추)
            if (Sim.Research.Projects.Count + GeneralProjectCount >= Sim.Research.LabSlots)
                return ExpansionStartResult.NoFreeSlot;
            var cost = CostList(linked);
            if (cost != null && !Sim.Resources.CanAfford(cost))
                return ExpansionStartResult.InsufficientResources;
            return ExpansionStartResult.Ok;
        }

        public ExpansionStartResult TryStart(LinkedResearchData linked)
        {
            var result = CanStart(linked);
            if (result != ExpansionStartResult.Ok)
                return result;
            var cost = CostList(linked);
            if (cost != null && !Sim.Resources.TrySpend(cost))
                return ExpansionStartResult.InsufficientResources;
            _linkedProjects.Add(new ExpansionProject { Linked = linked, Duration = DurationOf(linked), PowerDemand = PowerDemandOf(linked) });
            Sim.Research.ReservedSlots = GeneralProjectCount;
            Sim.Report($"연계 연구 시작: {linked.DisplayName}", true);
            Changed?.Invoke();
            return ExpansionStartResult.Ok;
        }

        /// <summary>
        /// 연구 화면 ⑧ 해 봄형: 기록이 필요 횟수에 닿은 것을 무료 · 바로 켬 + 알림 (기록이 늘 때 · 매 틱 — 불러온 세이브 · 레벨 대기도 여기서).
        /// 연구 중이었으면 진행을 끝내고 시작 비용을 돌려줌 (저장 한도를 넘는 몫은 버려짐). 반환 = 하나라도 켰는지.
        /// </summary>
        private bool CompleteByExperience()
        {
            bool any = false;
            foreach (var l in _config.Linked)
            {
                if (l == null || !l.IsExperience || l.ComingSoon || _linkedDone.Contains(l) || !HasExperience(l))
                    continue;
                if (_config.ExperienceWaitsForRow && !RowReached(l))
                    continue; // 설정: 줄 레벨에 닿을 때까지 기다림 (기본 끔)
                string refund = "";
                var project = ProjectOf(l);
                if (project != null)
                {
                    _linkedProjects.Remove(project);
                    var cost = CostList(l);
                    if (cost != null)
                        foreach (var a in cost)
                            Sim.Resources.AddStock(a.Type, a.Amount);
                    refund = " · 연구 중이던 시작 비용을 돌려받음";
                }
                _linkedDone.Add(l);
                any = true;
                Sim.Report($"체험 완료: {l.DisplayName} 켜짐{refund}", true);
                LinkedCompleted?.Invoke(l);
                LinkedByExperience?.Invoke(l);
            }
            if (!any)
                return false;
            Sim.Research.ReservedSlots = GeneralProjectCount;
            RefreshActiveData();
            RefreshLinkedEffects(true);
            Changed?.Invoke();
            return true;
        }

        public bool Cancel(LinkedResearchData linked)
        {
            var p = ProjectOf(linked);
            if (p == null)
                return false;
            _linkedProjects.Remove(p);
            Sim.Research.ReservedSlots = GeneralProjectCount;
            Changed?.Invoke();
            return true;
        }

        // ---------------- 통합 연구 (다리, 연구 화면 ①) ----------------

        /// <summary>마친 단계 (0 = 아직, 1 = 1차, 2 = 2차).</summary>
        public int StageOf(BridgeResearchData bridge) => bridge != null && _bridgeStage.TryGetValue(bridge, out int s) ? s : 0;

        /// <summary>그 단계를 마쳤는지.</summary>
        public bool IsDone(BridgeResearchData bridge, int tier) => bridge != null && tier >= 1 && StageOf(bridge) >= tier;

        /// <summary>다음에 연구할 단계 (모두 마쳤으면 단계 수 + 1).</summary>
        public int NextTier(BridgeResearchData bridge) => StageOf(bridge) + 1;

        public ExpansionProject ProjectOf(BridgeResearchData bridge)
        {
            foreach (var p in _bridgeProjects)
                if (p.Bridge == bridge)
                    return p;
            return null;
        }

        /// <summary>
        /// 그 단계의 비용 · 전력 · 시간을 가져오는 줄기 레벨 = 분야 A (없으면 B)의 Lv.(<see cref="BridgeTier.CostLevel"/>).
        /// 레벨 표의 그 객체를 그대로 돌려줌 (값을 따로 두지 않음). 찾지 못하면 null.
        /// </summary>
        public ResearchLevel CostLevelOf(BridgeResearchData bridge, int tier)
        {
            var def = bridge != null ? bridge.GetTier(tier) : null;
            if (def == null)
                return null;
            var a = Sim.Research.Find(bridge.A);
            var level = a != null ? a.GetLevel(def.CostLevel) : null;
            if (level != null)
                return level;
            var b = Sim.Research.Find(bridge.B);
            return b != null ? b.GetLevel(def.CostLevel) : null;
        }

        public List<ResourceAmount> StartCost(BridgeResearchData bridge, int tier)
        {
            var cost = new List<ResourceAmount>();
            var level = CostLevelOf(bridge, tier);
            if (level != null)
                foreach (var a in level.StartCost)
                    cost.Add(new ResourceAmount(a.Type, a.Amount));
            return cost;
        }

        /// <summary>다음 단계를 시작할 수 있는지.</summary>
        public ExpansionStartResult CanStart(BridgeResearchData bridge) => CanStart(bridge, NextTier(bridge));

        /// <summary>그 단계를 시작할 수 있는지 (화면의 바깥 테 = 2차처럼 단계를 골라 물을 때).</summary>
        public ExpansionStartResult CanStart(BridgeResearchData bridge, int tier)
        {
            if (bridge == null || bridge.TierCount == 0 || !BridgesShown) // 판 고리가 다리를 숨김 (서사판) = 시작 안 됨
                return ExpansionStartResult.Unknown;
            if (!ResearchOctahedron.Default.AreNeighbors(bridge.A, bridge.B))
                return ExpansionStartResult.Unknown; // 이웃 쌍만 (정반대 · 같은 분야 · 자동화는 다리가 아님)
            int stage = StageOf(bridge);
            if (tier < 1 || tier > bridge.TierCount)
                return stage >= bridge.TierCount ? ExpansionStartResult.AlreadyDone : ExpansionStartResult.Unknown;
            if (tier <= stage)
                return ExpansionStartResult.AlreadyDone;
            if (ProjectOf(bridge) != null)
                return ExpansionStartResult.AlreadyResearching;
            if (tier > stage + 1)
                return ExpansionStartResult.PreviousTierMissing;
            var a = Sim.Research.Find(bridge.A);
            var b = Sim.Research.Find(bridge.B);
            var cost = CostLevelOf(bridge, tier);
            if (a == null || b == null || cost == null)
                return ExpansionStartResult.Unknown;
            int need = bridge.GetTier(tier).RequiredLevel;
            if (Sim.Research.GetLevel(a) < need || Sim.Research.GetLevel(b) < need)
                return ExpansionStartResult.LevelTooLow;
            if (Sim.Research.Projects.Count + GeneralProjectCount >= Sim.Research.LabSlots)
                return ExpansionStartResult.NoFreeSlot;
            if (!Sim.Resources.CanAfford(cost.StartCost))
                return ExpansionStartResult.InsufficientResources;
            return ExpansionStartResult.Ok;
        }

        /// <summary>다음 단계 시작 (시작 비용 1회 · 환급 없음, 연구 포인트 없음).</summary>
        public ExpansionStartResult TryStart(BridgeResearchData bridge)
        {
            int tier = NextTier(bridge);
            var result = CanStart(bridge, tier);
            if (result != ExpansionStartResult.Ok)
                return result;
            var cost = CostLevelOf(bridge, tier);
            if (!Sim.Resources.TrySpend(cost.StartCost))
                return ExpansionStartResult.InsufficientResources;
            _bridgeProjects.Add(new ExpansionProject { Bridge = bridge, Tier = tier, Duration = Math.Max(1f, cost.Duration), PowerDemand = cost.PowerDemand });
            Sim.Research.ReservedSlots = GeneralProjectCount;
            Sim.Report($"통합 연구 시작: {bridge.DisplayName} {tier}차", true);
            Changed?.Invoke();
            return ExpansionStartResult.Ok;
        }

        /// <summary>진행 중인 통합 연구 취소 (비용 환급 없음, 마친 단계는 그대로).</summary>
        public bool Cancel(BridgeResearchData bridge)
        {
            var p = ProjectOf(bridge);
            if (p == null)
                return false;
            _bridgeProjects.Remove(p);
            Sim.Research.ReservedSlots = GeneralProjectCount;
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// ⑥ 시험 · 개발 메뉴용: 진행 중인 다리 단계의 진행률을 정함 (0 ~ 0.999 — 끝내기는 다음 틱이 그대로 처리해 완료 알림 · 연출 · 효과가 평소와 같음).
        /// 진행 중인 단계가 없으면 false.
        /// </summary>
        public bool SetBridgeProgress(BridgeResearchData bridge, float progress)
        {
            var p = ProjectOf(bridge);
            if (p == null)
                return false;
            p.Progress = Math.Max(0f, Math.Min(0.999f, progress));
            Changed?.Invoke();
            return true;
        }

        /// <summary>시험 · 세이브용: 마친 단계를 직접 정함 (0 ~ 단계 수).</summary>
        public void SetStage(BridgeResearchData bridge, int stage)
        {
            if (bridge == null)
                return;
            stage = Math.Max(0, Math.Min(stage, bridge.TierCount));
            if (stage == 0)
                _bridgeStage.Remove(bridge);
            else
                _bridgeStage[bridge] = stage;
            RefreshBridgeEffects(false);
            Changed?.Invoke();
        }

        // ---------------- 틱 ----------------

        public override void Tick(float dt)
        {
            CompleteByExperience(); // 연구 화면 ⑧ 해 봄 (불러온 기록 · 줄 레벨 대기 — 해 봄형이 없으면 아무것도 안 함)
            RefreshActiveData();
            RecipeSlots = CountRecipeSlots();
            Sim.Research.ReservedSlots = GeneralProjectCount;
            float rate = Math.Max(0f, Sim.Resources.PowerEfficiency) * Sim.Effects.ResearchSpeedMultiplier;
            _finished.Clear();
            for (int i = 0; i < _recipeProjects.Count; i++)
                Advance(_recipeProjects[i], i >= RecipeSlots, rate, dt);
            int free = Sim.Research.LabSlots - Sim.Research.Projects.Count;
            for (int i = 0; i < _linkedProjects.Count; i++)
            {
                var p = _linkedProjects[i];
                // 필요한 모듈을 잃으면 멈춤 (진행률 유지) — 해 봄형은 모듈이 없음 (슬롯만, ⑨ 처리 모듈을 정해 둔 것은 그 모듈)
                Advance(p, i >= free || (NeedsModule(p.Linked) && !ModuleActiveNow(p.Linked)), rate, dt); // ⑩-8 계통 모듈도 셈
            }
            // 통합 연구: 레벨 연구 · 연계 연구가 쓰고 남은 일반 슬롯에서 (모자라면 멈춤, 진행률 유지)
            for (int i = 0; i < _bridgeProjects.Count; i++)
                Advance(_bridgeProjects[i], _linkedProjects.Count + i >= free, rate, dt);
            bool bridgeDone = false;
            foreach (var p in _finished)
            {
                if (p.Recipe != null)
                {
                    _recipeProjects.Remove(p);
                    _researched.Add(p.Recipe);
                    Sim.Report($"레시피 해금: {p.Recipe.DisplayName} · 합성 창(K)에서 재료 · 규격 확인", true);
                    RecipeUnlocked?.Invoke(p.Recipe);
                }
                else if (p.Linked != null)
                {
                    _linkedProjects.Remove(p);
                    _linkedDone.Add(p.Linked);
                    Sim.Report($"연계 연구 완료: {p.Linked.DisplayName}", true);
                    LinkedCompleted?.Invoke(p.Linked);
                }
                else if (p.Bridge != null)
                {
                    _bridgeProjects.Remove(p);
                    _bridgeStage[p.Bridge] = Math.Max(StageOf(p.Bridge), p.Tier);
                    bridgeDone = true;
                    Sim.Report($"통합 연구 완료: {p.Bridge.DisplayName} {p.Tier}차", true);
                    BridgeCompleted?.Invoke(p.Bridge, p.Tier);
                }
            }
            Sim.Research.ReservedSlots = GeneralProjectCount;
            RefreshLinkedEffects(_finished.Count > 0);
            if (bridgeDone)
                RefreshBridgeEffects(false);
            if (_finished.Count > 0 || _recipeProjects.Count > 0 || _linkedProjects.Count > 0 || _bridgeProjects.Count > 0)
                Changed?.Invoke();
        }

        private void Advance(ExpansionProject p, bool paused, float rate, float dt)
        {
            p.Paused = paused;
            p.Rate = paused ? 0f : rate;
            if (paused || dt <= 0f)
                return;
            p.Progress = Math.Min(1f, p.Progress + dt * p.Rate / Math.Max(1f, p.Duration));
            if (p.Progress >= 1f - 1e-5f)
                _finished.Add(p);
        }

        /// <summary>가동 중(연결 · 파손 아님 · 합성 중 아님)인 모듈 종류.</summary>
        private void RefreshActiveData()
        {
            _activeData.Clear();
            _activeCount.Clear();
            foreach (var m in Sim.Grid.Modules)
            {
                if (m.Data == null || !Sim.IsRunning(m) || Sim.Damage.IsDamaged(m) || Sim.IsHalted(m))
                    continue;
                _activeData.Add(m.Data);
                _activeCount[m.Data] = _activeCount.TryGetValue(m.Data, out int n) ? n + 1 : 1; // ⑪-1 가동 수 (항로 개설)
            }
        }

        private int CountRecipeSlots()
        {
            int n = 0;
            foreach (var m in Sim.Grid.Modules)
            {
                if (m.Data == null || m.Data.RecipeSlots <= 0)
                    continue;
                if (!Sim.IsRunning(m) || Sim.Damage.IsDamaged(m) || Sim.IsHalted(m))
                    continue;
                n += m.Data.RecipeSlots;
            }
            return n;
        }

        /// <summary>켜진 연계 연구가 바뀌면 효과를 다시 넣음 (모듈을 잃거나 다시 지었을 때). 해 봄형은 마치면 늘 켜짐, 준비 중은 늘 꺼짐 (⑧).</summary>
        private void RefreshLinkedEffects(bool force)
        {
            var key = new System.Text.StringBuilder();
            _linkedModifiers.Clear();
            foreach (var l in _config.Linked)
            {
                if (l == null || !_linkedDone.Contains(l) || l.ComingSoon)
                    continue;
                if (NeedsModule(l) && (l.RequiredModule == null || !ModuleActiveNow(l)))
                    continue; // ⑨ 처리 모듈을 정해 둔 해 봄형도 그 모듈이 가동 중일 때만 (⑩-8 계통 모듈도 셈)
                key.Append(l.name).Append('|');
                _linkedModifiers.AddRange(l.Level.Modifiers);
            }
            string k = key.ToString();
            if (!force && k == _linkedKey)
                return;
            _linkedKey = k;
            Sim.Effects.SetLinked(_linkedModifiers);
            Sim.ApplyConsumptionMultipliers(); // 폐쇄 순환 = 주민 소비 배율
        }

        /// <summary>
        /// 마친 통합 연구 단계가 바뀌면 다리 층 효과를 다시 넣음 (다리마다 1차 → 마친 단계 순서, 높은 단계가 덮어씀).
        /// ⑥ 값마다 그 다리의 효과 규칙을 함께 넣음 — 규칙이 닫혀 있으면 읽는 곳에서 지금 값 (<see cref="ResearchEffects.GetBridge"/>).
        /// </summary>
        private void RefreshBridgeEffects(bool force)
        {
            var key = new System.Text.StringBuilder();
            _bridgeModifiers.Clear();
            _bridgeModifierRules.Clear();
            foreach (var bridge in _config.Bridges)
            {
                int stage = StageOf(bridge);
                if (stage <= 0)
                    continue;
                key.Append(bridge.name).Append(':').Append(stage).Append('|');
                for (int t = 1; t <= stage; t++)
                {
                    var def = bridge.GetTier(t);
                    if (def == null || def.Modifiers == null)
                        continue;
                    foreach (var m in def.Modifiers)
                    {
                        _bridgeModifiers.Add(m);
                        _bridgeModifierRules.Add(bridge.RequiredRule);
                    }
                }
            }
            string k = key.ToString();
            if (!force && k == _bridgeKey)
                return;
            _bridgeKey = k;
            Sim.Effects.SetBridges(_bridgeModifiers, _bridgeModifierRules);
        }

        public override void OnModulePlaced(ModuleInstance module) => Changed?.Invoke();

        // ---------------- 세이브 ----------------

        [Serializable]
        private sealed class ProjectSave
        {
            public string Name;
            public float Progress;
        }

        /// <summary>통합 연구 마친 단계 (이름 → 단계).</summary>
        [Serializable]
        private sealed class BridgeSave
        {
            public string Name;
            public int Stage;
        }

        /// <summary>진행 중인 통합 연구 (이름 · 단계 · 진행률).</summary>
        [Serializable]
        private sealed class BridgeProjectSave
        {
            public string Name;
            public int Tier;
            public float Progress;
        }

        /// <summary>
        /// 칸을 더할 때는 끝에 (옛 세이브에 없는 칸은 JsonUtility가 초기값 = 빈 목록으로 둠 → 세이브 버전은 그대로).
        /// Bridges · BridgeProjects = 연구 화면 ① (2026-11-29).
        /// </summary>
        [Serializable]
        private sealed class State
        {
            public List<string> Researched = new List<string>();
            public List<string> LinkedDone = new List<string>();
            public List<ProjectSave> Recipes = new List<ProjectSave>();
            public List<ProjectSave> LinkedProjects = new List<ProjectSave>();
            public List<BridgeSave> Bridges = new List<BridgeSave>();
            public List<BridgeProjectSave> BridgeProjects = new List<BridgeProjectSave>();
        }

        public override string Capture(Func<ModuleInstance, int> indexOf)
        {
            if (_researched.Count == 0 && _linkedDone.Count == 0 && _recipeProjects.Count == 0 && _linkedProjects.Count == 0
                && _bridgeStage.Count == 0 && _bridgeProjects.Count == 0)
                return null;
            var s = new State();
            foreach (var r in _researched)
                s.Researched.Add(r.name);
            foreach (var l in _linkedDone)
                s.LinkedDone.Add(l.name);
            foreach (var p in _recipeProjects)
                s.Recipes.Add(new ProjectSave { Name = p.Recipe.name, Progress = p.Progress });
            foreach (var p in _linkedProjects)
                s.LinkedProjects.Add(new ProjectSave { Name = p.Linked.name, Progress = p.Progress });
            foreach (var pair in _bridgeStage)
                s.Bridges.Add(new BridgeSave { Name = pair.Key.name, Stage = pair.Value });
            foreach (var p in _bridgeProjects)
                s.BridgeProjects.Add(new BridgeProjectSave { Name = p.Bridge.name, Tier = p.Tier, Progress = p.Progress });
            return JsonUtility.ToJson(s);
        }

        public override void Restore(string state, Func<int, ModuleInstance> moduleAt)
        {
            if (string.IsNullOrEmpty(state))
                return;
            var s = JsonUtility.FromJson<State>(state);
            if (s == null)
                return;
            foreach (var name in s.Researched)
            {
                var r = Sim.Synthesis != null ? Sim.Synthesis.FindRecipe(name) : null;
                if (r != null)
                    _researched.Add(r);
            }
            foreach (var name in s.LinkedDone)
            {
                var l = FindLinked(name);
                if (l != null)
                    _linkedDone.Add(l);
            }
            foreach (var p in s.Recipes)
            {
                var r = Sim.Synthesis != null ? Sim.Synthesis.FindRecipe(p.Name) : null;
                if (r == null || _researched.Contains(r) || ProjectOf(r) != null)
                    continue;
                var cost = CostOf(r);
                _recipeProjects.Add(new ExpansionProject { Recipe = r, Progress = Mathf.Clamp(p.Progress, 0f, 0.999f), Duration = cost.Duration, PowerDemand = cost.PowerDemand });
            }
            foreach (var p in s.LinkedProjects)
            {
                var l = FindLinked(p.Name);
                if (l == null || l.ComingSoon || _linkedDone.Contains(l) || ProjectOf(l) != null)
                    continue;
                _linkedProjects.Add(new ExpansionProject { Linked = l, Progress = Mathf.Clamp(p.Progress, 0f, 0.999f), Duration = DurationOf(l), PowerDemand = PowerDemandOf(l) });
            }
            // 연구 화면 ① 통합 연구 (옛 세이브 = 빈 목록 → 아무 다리도 마치지 않은 상태)
            if (s.Bridges != null)
            {
                foreach (var b in s.Bridges)
                {
                    var bridge = b != null ? FindBridge(b.Name) : null;
                    if (bridge != null && b.Stage > 0)
                        _bridgeStage[bridge] = Math.Min(b.Stage, bridge.TierCount);
                }
            }
            if (s.BridgeProjects != null)
            {
                foreach (var p in s.BridgeProjects)
                {
                    var bridge = p != null ? FindBridge(p.Name) : null;
                    if (bridge == null || ProjectOf(bridge) != null || p.Tier != NextTier(bridge) || p.Tier > bridge.TierCount)
                        continue;
                    var cost = CostLevelOf(bridge, p.Tier);
                    if (cost == null)
                        continue;
                    _bridgeProjects.Add(new ExpansionProject
                    {
                        Bridge = bridge, Tier = p.Tier, Progress = Mathf.Clamp(p.Progress, 0f, 0.999f),
                        Duration = Math.Max(1f, cost.Duration), PowerDemand = cost.PowerDemand,
                    });
                }
            }
            Sim.Research.ReservedSlots = GeneralProjectCount;
            RefreshActiveData();
            RefreshLinkedEffects(true);
            RefreshBridgeEffects(false); // 다리가 없으면 효과 층을 건드리지 않음 (옛 결과 그대로)
        }

        private LinkedResearchData FindLinked(string name)
        {
            foreach (var l in _config.Linked)
                if (l != null && l.name == name)
                    return l;
            return null;
        }

        private BridgeResearchData FindBridge(string name)
        {
            foreach (var b in _config.Bridges)
                if (b != null && b.name == name)
                    return b;
            return null;
        }
    }
}
