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
        /// <summary>통합 연구: 앞 단계 (1차)를 아직 마치지 않음.</summary>
        PreviousTierMissing,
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
        public event Action<BridgeResearchData, int> BridgeCompleted;
        public event Action Changed;

        public ResearchExpansionSystem(ResearchExpansionConfig config)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
        }

        public override string Key => SystemKey;
        public ResearchExpansionConfig Config => _config;
        public IReadOnlyList<ExpansionProject> RecipeProjects => _recipeProjects;
        public IReadOnlyList<ExpansionProject> LinkedProjects => _linkedProjects;
        public IReadOnlyList<LinkedResearchData> Linked => _config.Linked;
        public IReadOnlyList<BridgeResearchData> Bridges => _config.Bridges;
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

        /// <summary>필요한 상위 모듈이 하나라도 가동 중인지.</summary>
        public bool HasModule(LinkedResearchData linked)
        {
            if (linked == null || linked.RequiredModule == null)
                return false;
            RefreshActiveData();
            return _activeData.Contains(linked.RequiredModule);
        }

        /// <summary>효과가 켜져 있는지 (연구 완료 + 모듈 가동 중).</summary>
        public bool IsActive(LinkedResearchData linked) => IsDone(linked) && HasModule(linked);

        public ExpansionProject ProjectOf(LinkedResearchData linked)
        {
            foreach (var p in _linkedProjects)
                if (p.Linked == linked)
                    return p;
            return null;
        }

        public ExpansionStartResult CanStart(LinkedResearchData linked)
        {
            if (linked == null || linked.Level == null)
                return ExpansionStartResult.Unknown;
            if (IsDone(linked))
                return ExpansionStartResult.AlreadyDone;
            if (ProjectOf(linked) != null)
                return ExpansionStartResult.AlreadyResearching;
            if (!HasModule(linked))
                return ExpansionStartResult.ModuleMissing;
            if (Sim.Research.Projects.Count + GeneralProjectCount >= Sim.Research.LabSlots)
                return ExpansionStartResult.NoFreeSlot;
            if (!Sim.Resources.CanAfford(linked.Level.StartCost))
                return ExpansionStartResult.InsufficientResources;
            return ExpansionStartResult.Ok;
        }

        public ExpansionStartResult TryStart(LinkedResearchData linked)
        {
            var result = CanStart(linked);
            if (result != ExpansionStartResult.Ok)
                return result;
            if (!Sim.Resources.TrySpend(linked.Level.StartCost))
                return ExpansionStartResult.InsufficientResources;
            _linkedProjects.Add(new ExpansionProject { Linked = linked, Duration = Math.Max(1f, linked.Level.Duration), PowerDemand = linked.Level.PowerDemand });
            Sim.Research.ReservedSlots = GeneralProjectCount;
            Sim.Report($"연계 연구 시작: {linked.DisplayName}", true);
            Changed?.Invoke();
            return ExpansionStartResult.Ok;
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
            if (bridge == null || bridge.TierCount == 0)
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
                // 필요한 모듈을 잃으면 멈춤 (진행률 유지)
                Advance(p, i >= free || !_activeData.Contains(p.Linked.RequiredModule), rate, dt);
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
            foreach (var m in Sim.Grid.Modules)
            {
                if (m.Data == null || !Sim.Connectivity.IsActive(m) || Sim.Damage.IsDamaged(m) || Sim.IsHalted(m))
                    continue;
                _activeData.Add(m.Data);
            }
        }

        private int CountRecipeSlots()
        {
            int n = 0;
            foreach (var m in Sim.Grid.Modules)
            {
                if (m.Data == null || m.Data.RecipeSlots <= 0)
                    continue;
                if (!Sim.Connectivity.IsActive(m) || Sim.Damage.IsDamaged(m) || Sim.IsHalted(m))
                    continue;
                n += m.Data.RecipeSlots;
            }
            return n;
        }

        /// <summary>켜진 연계 연구가 바뀌면 효과를 다시 넣음 (모듈을 잃거나 다시 지었을 때).</summary>
        private void RefreshLinkedEffects(bool force)
        {
            var key = new System.Text.StringBuilder();
            _linkedModifiers.Clear();
            foreach (var l in _config.Linked)
            {
                if (l == null || !_linkedDone.Contains(l) || l.RequiredModule == null || !_activeData.Contains(l.RequiredModule))
                    continue;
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
                if (l == null || _linkedDone.Contains(l) || ProjectOf(l) != null)
                    continue;
                _linkedProjects.Add(new ExpansionProject { Linked = l, Progress = Mathf.Clamp(p.Progress, 0f, 0.999f), Duration = Math.Max(1f, l.Level.Duration), PowerDemand = l.Level.PowerDemand });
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
