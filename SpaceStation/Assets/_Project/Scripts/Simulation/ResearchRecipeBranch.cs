using System.Collections.Generic;
using SpaceStation.Data;

namespace SpaceStation.Simulation
{
    /// <summary>연구 화면 ④ 레시피 네모 상태 (docs/DESIGN_research_screen.md 1-4 · 1-5 ② — 모양 · 밝기로 그림, <c>NodeLooks.For(RecipeNodeState)</c>).</summary>
    public enum RecipeNodeState
    {
        /// <summary>아직 공개 전 (담당 분야 Lv.(ShadowLevelOffset + 단계) 전) — 빈자리 점선.</summary>
        Hidden,
        /// <summary>그림자 (이름 + 검은 실루엣) — 해금 연구를 지금은 못 함 (슬롯 · 연구 포인트 · 자원).</summary>
        Shadow,
        /// <summary>그림자 + 해금 연구를 지금 시작할 수 있음 (<see cref="ResearchExpansionSystem.CanStart(RecipeData)"/> = Ok) — 숨쉬기.</summary>
        Startable,
        /// <summary>해금 연구 중 (둘레 테).</summary>
        Researching,
        /// <summary>해금 연구 멈춤 (레시피 연구 슬롯 부족, 진행률 유지).</summary>
        Paused,
        /// <summary>켜짐 (해금 — 자동 해금 레시피 포함). 합성까지 되는지는 <see cref="ResearchRecipeNode.RuleClosed"/>.</summary>
        Unlocked,
    }

    /// <summary>레시피 네모 하나. <see cref="ResearchRecipeBranch"/>가 갱신마다 같은 객체를 다시 채움.</summary>
    public sealed class ResearchRecipeNode
    {
        public RecipeData Recipe;
        /// <summary>공개 레벨 = <see cref="ResearchExpansionSystem.RevealLevel"/> (ShadowLevelOffset + 단계).</summary>
        public int RevealLevel;
        /// <summary>그릴 줄기 줄 (1 ~ 8 — 공개 레벨을 줄기 안으로 자름).</summary>
        public int Row;
        /// <summary>그 줄 안 순서 (0 = 줄기에 가장 가까움).</summary>
        public int Slot;
        /// <summary>그 줄의 네모 수.</summary>
        public int RowCount;
        public RecipeNodeState State;
        /// <summary>합성 창 상태 (<see cref="ResearchExpansionSystem.StateOf"/>) 그대로.</summary>
        public RecipeState RecipeState;
        /// <summary>해금 연구 시작 판정 (그림자 · 시작 가능일 때 = <see cref="ResearchExpansionSystem.CanStart(RecipeData)"/>, 그 밖 = Unknown).</summary>
        public ExpansionStartResult Check = ExpansionStartResult.Unknown;
        public bool CanStartNow;
        /// <summary>해금 연구 진행률 (0 ~ 1), 켜짐 = 1.</summary>
        public float Progress;
        public float RemainingSeconds = float.PositiveInfinity;
        public float Rate;
        /// <summary>정거장에 있는 결과 모듈 수 (켜짐에서 "×N" 배지).</summary>
        public int Count;
        /// <summary>
        /// 합성 단계 규칙이 닫힘 (해금 선택 필요 배지): 공통 규칙 판정 <see cref="StationSimulation.RuleOpen"/> (<see cref="StationRules.ForSynthesisStage"/>) —
        /// 규칙을 정하는 쪽 (타이쿤 해금 선택 · 서사판 장 틀)이 없으면 레시피 등급 조건. <see cref="SynthesisSystem.IsUnlocked"/>의 규칙 판정과 같음.
        /// </summary>
        public bool RuleClosed;
        /// <summary>규칙을 정하는 쪽이 있음 (글 = "'합성 N단계' 시스템이 열리면", 없으면 "N급 등급부터").</summary>
        public bool RuleByChooser;
        /// <summary>레시피 연구 슬롯이 0 (그림자 · 멈춤에서 카드에 "슬롯을 주는 모듈" 그림).</summary>
        public bool NoSlots;
        /// <summary>해금 연구 비용 (단계별, BALANCE 38).</summary>
        public RecipeResearchCost Cost;
        /// <summary>막힌 까닭 (합성 창과 같은 글, 없으면 null).</summary>
        public string Reason;
    }

    /// <summary>
    /// 연구 화면 ④ 레시피 가지 (설계 1-1 · 1-5 ② · ③ 모양 결정 "A 줄기와 가지"): 분야 하나의 레시피 네모 목록과 상태. 순수 C# (시험: ResearchRecipeTests).
    /// - 줄 = 그 레시피가 그림자로 공개되는 레벨 (<see cref="ResearchExpansionSystem.RevealLevel"/>), 한 줄 순서 = 레시피 목록 순서 (단계 → 목록)
    /// - 상태 = 합성 창과 같은 판정: <see cref="ResearchExpansionSystem.StateOf"/> (공개 전 · 그림자 · 해금) + 진행 (<see cref="ResearchExpansionSystem.ProjectOf(RecipeData)"/>) +
    ///   시작 판정 (<see cref="ResearchExpansionSystem.CanStart(RecipeData)"/>), 까닭 글 = <c>ResearchActions.RecipeReason</c>
    /// - 정거장 개수 = 결과 모듈이 격자에 있는 수 (가동 여부와 상관없이)
    /// - 연구 확장 설정이 없는 판 (12-3 그대로) · 레시피가 없는 판 = 가지 없음
    /// 공통 코드 (main): 판 전용 시스템을 부르지 않음 (해금 선택은 공통 규칙 판정으로).
    /// </summary>
    public sealed class ResearchRecipeBranch
    {
        /// <summary>한 줄 최대 (설계 1-1 — 지금 데이터 최대 = 거주환경 1단계 5개, 시험 RecipeAssets_RowsFitFive).</summary>
        public const int MaxPerRow = 5;

        private readonly List<ResearchRecipeNode> _nodes = new List<ResearchRecipeNode>();
        private readonly int[] _rowCounts = new int[ResearchTreeModel.Levels + 1];
        private readonly Dictionary<ModuleData, int> _stationCounts = new Dictionary<ModuleData, int>();
        private int _count;

        public ResearchCategory Category { get; private set; }
        /// <summary>네모 수.</summary>
        public int Count => _count;

        /// <summary>네모 하나 (0 ~ Count - 1, 줄 오름차순 · 그 줄 순서).</summary>
        public ResearchRecipeNode Node(int index) => index >= 0 && index < _count ? _nodes[index] : null;

        /// <summary>그 줄기 줄 (1 ~ 8)의 네모 수.</summary>
        public int RowCount(int row) => row >= 1 && row < _rowCounts.Length ? _rowCounts[row] : 0;

        /// <summary>그 레시피의 네모 번호 (없으면 -1).</summary>
        public int IndexOf(RecipeData recipe)
        {
            for (int i = 0; i < _count; i++)
                if (_nodes[i].Recipe == recipe)
                    return i;
            return -1;
        }

        /// <summary>그 분야의 지금 상태로 다시 채움 (0.25초마다 — 같은 객체를 다시 씀).</summary>
        public void Refresh(StationSimulation sim, ResearchCategory category)
        {
            Category = category;
            _count = 0;
            for (int i = 0; i < _rowCounts.Length; i++)
                _rowCounts[i] = 0;
            var ex = sim?.ResearchExpansion;
            var recipes = sim?.Synthesis?.Recipes;
            if (ex == null || recipes == null || sim.Research?.Find(category) == null)
                return;
            CountStation(sim);
            // 줄 오름차순 (단계가 낮은 줄부터) · 같은 줄은 목록 순서
            for (int row = 1; row <= ResearchTreeModel.Levels; row++)
            {
                for (int k = 0; k < recipes.Count; k++) // 목록 인터페이스 foreach는 열거자를 만듦 → 번호로
                {
                    var r = recipes[k];
                    if (r == null || r.ResearchCategory != category)
                        continue;
                    int reveal = ex.RevealLevel(r);
                    if (ClampRow(reveal) != row)
                        continue;
                    var node = Next();
                    node.Recipe = r;
                    node.RevealLevel = reveal;
                    node.Row = row;
                    node.Slot = _rowCounts[row]++;
                    Fill(node, sim, ex);
                }
            }
            for (int i = 0; i < _count; i++)
                _nodes[i].RowCount = _rowCounts[_nodes[i].Row];
        }

        /// <summary>
        /// ⑤ 그 규칙 (여러 비트 가능)이 막는 네모 번호 = 합성 단계 규칙 (<see cref="StationRules.ForSynthesisStage"/>)이 겹치는 네모, 지금 상태와 상관없이
        /// (해금 줄 칩에 마우스 → 그 칩이 여는 · 막는 네모 윤곽이 숨쉼). results는 비우고 채움 (할당 없음).
        /// </summary>
        public void GatedBy(StationRule rule, List<int> results)
        {
            results.Clear();
            if (rule == StationRule.None)
                return;
            for (int i = 0; i < _count; i++)
            {
                var r = _nodes[i].Recipe;
                if (r != null && (StationRules.ForSynthesisStage(r.Stage) & rule) != 0)
                    results.Add(i);
            }
        }

        /// <summary>공개 레벨 → 줄기 줄 (1 ~ 8).</summary>
        public static int ClampRow(int revealLevel) => revealLevel < 1 ? 1 : revealLevel > ResearchTreeModel.Levels ? ResearchTreeModel.Levels : revealLevel;

        private ResearchRecipeNode Next()
        {
            if (_count == _nodes.Count)
                _nodes.Add(new ResearchRecipeNode());
            return _nodes[_count++];
        }

        private void CountStation(StationSimulation sim)
        {
            _stationCounts.Clear();
            var modules = sim.Grid.Modules;
            for (int i = 0; i < modules.Count; i++)
            {
                var data = modules[i].Data;
                if (data == null)
                    continue;
                _stationCounts.TryGetValue(data, out int n);
                _stationCounts[data] = n + 1;
            }
        }

        private void Fill(ResearchRecipeNode node, StationSimulation sim, ResearchExpansionSystem ex)
        {
            var r = node.Recipe;
            node.Check = ExpansionStartResult.Unknown;
            node.CanStartNow = false;
            node.Progress = 0f;
            node.RemainingSeconds = float.PositiveInfinity;
            node.Rate = 0f;
            node.Reason = null;
            node.NoSlots = false;
            node.Cost = ex.CostOf(r);
            node.Count = r.Result != null && _stationCounts.TryGetValue(r.Result, out int n) ? n : 0;
            node.RuleByChooser = sim.Rules != null;
            node.RuleClosed = !SynthesisRuleOpen(sim, r);
            node.RecipeState = ex.StateOf(r);
            switch (node.RecipeState)
            {
                case RecipeState.Unlocked:
                    node.State = RecipeNodeState.Unlocked;
                    node.Progress = 1f;
                    return;
                case RecipeState.Hidden:
                    node.State = RecipeNodeState.Hidden;
                    return;
            }
            var project = ex.ProjectOf(r);
            if (project != null)
            {
                node.State = project.Paused ? RecipeNodeState.Paused : RecipeNodeState.Researching;
                node.Progress = project.Progress;
                node.RemainingSeconds = project.RemainingSeconds;
                node.Rate = project.Rate;
                if (project.Paused)
                {
                    node.Reason = "레시피 연구 슬롯 부족";
                    node.NoSlots = ex.RecipeSlots <= 0;
                }
                return;
            }
            node.Check = ex.CanStart(r);
            node.CanStartNow = node.Check == ExpansionStartResult.Ok;
            node.State = node.CanStartNow ? RecipeNodeState.Startable : RecipeNodeState.Shadow;
            node.Reason = SpaceStation.UI.ResearchActions.RecipeReason(node.Check, node.Cost, sim.Supply.ResearchPoints);
            node.NoSlots = node.Check == ExpansionStartResult.NoFreeSlot && ex.RecipeSlots <= 0;
        }

        /// <summary>
        /// 그 레시피 단계의 합성 규칙이 열렸는지 = <see cref="SynthesisSystem.IsUnlocked"/>의 규칙 판정 그대로
        /// (자유 건설 = 규칙만, 아니면 <see cref="StationSimulation.RuleOpen"/> — 규칙을 정하는 쪽이 없으면 레시피 등급).
        /// </summary>
        public static bool SynthesisRuleOpen(StationSimulation sim, RecipeData recipe)
        {
            if (sim == null || recipe == null)
                return false;
            var rule = StationRules.ForSynthesisStage(recipe.Stage);
            if (sim.Synthesis != null && sim.Synthesis.AllRecipesOpen)
                return sim.Rules == null || sim.Rules.Allows(rule);
            return sim.RuleOpen(rule, sim.Progression.GradeIndex >= recipe.UnlockGrade);
        }

        /// <summary>
        /// 레시피 연구 슬롯을 주는 모듈 (데이터에서 찾음: 레시피 결과 모듈 가운데 <see cref="ModuleData.RecipeSlots"/> &gt; 0 — 연구 단지 · 연구원 · 자동화 센터 · AI 중추 등),
        /// 레시피 목록 순서 · 겹치지 않게. 슬롯이 0일 때 카드에 그림으로 (설계 1-5 ② · R6-4).
        /// </summary>
        public static void SlotModules(StationSimulation sim, List<ModuleData> results)
        {
            results.Clear();
            var recipes = sim?.Synthesis?.Recipes;
            if (recipes == null)
                return;
            for (int k = 0; k < recipes.Count; k++)
            {
                var r = recipes[k];
                var m = r != null ? r.Result : null;
                if (m != null && m.RecipeSlots > 0 && !results.Contains(m))
                    results.Add(m);
            }
        }
    }
}
