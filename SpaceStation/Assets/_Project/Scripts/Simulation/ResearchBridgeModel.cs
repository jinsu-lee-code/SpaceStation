using System;
using System.Collections.Generic;
using SpaceStation.Data;

namespace SpaceStation.Simulation
{
    /// <summary>
    /// 연구 화면 ⑥ 다리 마름모 한 겹 (안 = 1차, 바깥 테 = 2차). 상태는 줄기 노드와 같은 표 (<see cref="ResearchNodeState"/>) —
    /// 빈자리 (그 쌍에 다리 데이터가 없음 · 그 단계가 없음) · 아직 · 시작 가능 · 진행 중 · 멈춤 · 켜짐.
    /// <see cref="ResearchBridgeModel"/>이 갱신마다 같은 객체를 다시 채움.
    /// </summary>
    public sealed class ResearchBridgeTier
    {
        /// <summary>1 = 1차 (안 마름모), 2 = 2차 (바깥 테).</summary>
        public int Tier;
        public ResearchNodeState State;
        /// <summary>다음 단계의 시작 판정 (<see cref="ResearchExpansionSystem.CanStart(BridgeResearchData, int)"/> 그대로), 그 밖 = Unknown.</summary>
        public ExpansionStartResult Check = ExpansionStartResult.Unknown;
        /// <summary>지금 바로 시작할 수 있음 (Check == Ok) — 숨쉬기.</summary>
        public bool CanStartNow;
        /// <summary>두 분야 모두 이 레벨 이상이어야 (1차 3 · 2차 6).</summary>
        public int RequiredLevel;
        /// <summary>가운데 분야 · 이웃 분야가 조건 레벨을 채움 (선 밝기 · 조건 칩).</summary>
        public bool CenterMet, NeighborMet;
        /// <summary>앞 단계를 마침 (1차는 늘 참).</summary>
        public bool PreviousDone;
        /// <summary>진행 중 · 멈춤의 진행률 (0 ~ 1), 켜짐 = 1.</summary>
        public float Progress;
        public float RemainingSeconds = float.PositiveInfinity;
        public float Rate;
        /// <summary>막힌 까닭 (없으면 null) — <c>ResearchActions.BridgeReason</c>.</summary>
        public string Reason;
        /// <summary>비용 = 분야 A의 Lv.(CostLevel) 연구 값 (<see cref="ResearchExpansionSystem.CostLevelOf"/>) — 자원 · 전력 · 시간, 연구 포인트 없음.</summary>
        public readonly List<ResourceAmount> Cost = new List<ResourceAmount>();
        public bool HasCost;
        public float PowerDemand, Duration;
        /// <summary>그 단계 정의 (빈자리 = null).</summary>
        public BridgeTier Data;

        internal void Clear()
        {
            State = ResearchNodeState.Empty;
            Check = ExpansionStartResult.Unknown;
            CanStartNow = false;
            RequiredLevel = 0;
            CenterMet = NeighborMet = false;
            PreviousDone = Tier <= 1;
            Progress = 0f;
            RemainingSeconds = float.PositiveInfinity;
            Rate = 0f;
            Reason = null;
            Cost.Clear();
            HasCost = false;
            PowerDemand = Duration = 0f;
            Data = null;
        }
    }

    /// <summary>
    /// 연구 화면 ⑥ 다리 자리 하나 (가운데 분야 ↔ 그 쪽 이웃 사이). <see cref="Bridge"/> = null이면 빈 다리 자리 (점선 마름모 + 지나는 레시피 그림).
    /// </summary>
    public sealed class ResearchBridgeNode
    {
        /// <summary>빈 다리 자리에 그릴 지나는 레시피 수 (설계 Q8 "그림 작게" — 2 ~ 3).</summary>
        public const int MaxCross = 3;

        public ResearchScreenSide Side;
        /// <summary>가운데 분야 (줄기 쪽).</summary>
        public ResearchCategory Center;
        /// <summary>그 쪽 이웃 분야.</summary>
        public ResearchCategory Neighbor;
        /// <summary>그 쌍의 통합 연구 (null = 빈자리).</summary>
        public BridgeResearchData Bridge;
        /// <summary>마친 단계 (0 · 1 · 2).</summary>
        public int Stage;
        public int CenterLevel, NeighborLevel;
        /// <summary>두 분야가 이 판에 있는지 (없으면 그 쪽은 "준비 중").</summary>
        public bool HasCenter, HasNeighbor;
        public readonly ResearchBridgeTier Inner = new ResearchBridgeTier { Tier = 1 };
        public readonly ResearchBridgeTier Outer = new ResearchBridgeTier { Tier = 2 };
        /// <summary>효과가 걸리는 규칙 (<see cref="BridgeResearchData.RequiredRule"/>, 빈자리 = None).</summary>
        public StationRule Rule;
        /// <summary>효과 규칙이 지금 닫힘 (<see cref="StationSimulation.EffectRuleOpen"/>) — 연구는 되고 효과는 규칙이 열리면 켜짐 (해금 선택 배지 · 카드 한 줄).</summary>
        public bool RuleClosed;
        /// <summary>그 두 분야를 함께 지나는 레시피 (다리 데이터의 목록, 비면 자동 계산 — <see cref="ResearchBridgeCross"/>), 최대 <see cref="MaxCross"/>.</summary>
        public readonly List<RecipeData> Cross = new List<RecipeData>(MaxCross);
        /// <summary>지나는 레시피마다 합성 창 상태 (공개 전 = 그림 없음 · 그림자 = 실루엣 · 해금 = 그림).</summary>
        public readonly List<RecipeState> CrossState = new List<RecipeState>(MaxCross);
        /// <summary>⑩-1 연구 대기열에 담긴 단계 (가장 앞 차례, 0 = 없음) · 그 차례 (1부터, 0 = 없음) — 마름모 배지.</summary>
        public int QueuedTier, Queued;

        public bool IsEmpty => Bridge == null;

        /// <summary>단계 (1 = 안 · 2 = 바깥 테, 그 밖 = null).</summary>
        public ResearchBridgeTier Tier(int tier) => tier == 1 ? Inner : tier == 2 ? Outer : null;

        /// <summary>다음에 연구할 단계 (빈자리 · 다 마침 = null).</summary>
        public ResearchBridgeTier Next => Bridge == null ? null : Stage < 1 ? Inner : Stage < 2 && Bridge.TierCount >= 2 ? Outer : null;

        /// <summary>진행 중 · 멈춘 단계 (없으면 null).</summary>
        public ResearchBridgeTier Running
            => Inner.State == ResearchNodeState.Researching || Inner.State == ResearchNodeState.Paused ? Inner
             : Outer.State == ResearchNodeState.Researching || Outer.State == ResearchNodeState.Paused ? Outer : null;

        // 지나는 레시피를 다시 계산할지 (쌍 · 다리 · 레시피 목록이 바뀔 때만)
        internal ResearchCategory CrossCenter, CrossNeighbor;
        internal BridgeResearchData CrossBridge;
        internal int CrossVersion = -1;
    }

    /// <summary>
    /// 연구 화면 ⑥ 다리 마름모 넷 (docs/DESIGN_research_screen.md 1-4 · 1-5 ④ · 2-1 · 2-2, 사용자 결정 Q5 · Q7 · Q8): 지금 배치의 상하좌우 다리 자리 상태. 순수 C# (시험: ResearchBridgeScreenTests).
    /// - 쌍의 통합 연구 = 설정의 다리 목록에서 두 분야를 잇는 것 (<see cref="BridgeResearchData.Connects"/>), 없으면 빈 다리 자리
    /// - 단계 상태 (안 = 1차 · 바깥 테 = 2차): 마친 단계 = 켜짐, 진행 중인 단계 = 진행 중 · 멈춤 (연구소 부족), 다음 단계 = 시작 판정
    ///   (<see cref="ResearchExpansionSystem.CanStart(BridgeResearchData, int)"/>: Ok = 시작 가능 · 빈 연구소 없음 · 자원 부족 = 시작 가능이지만 지금은 못 함 ·
    ///   레벨 미달 · 분야 없음 = 아직 — 자물쇠 없이), 그보다 뒤 단계 = 아직 ("1차 먼저")
    /// - 효과 규칙이 닫혀 있으면 <see cref="ResearchBridgeNode.RuleClosed"/> (연구는 됨)
    /// - 지나는 레시피 = 다리 데이터의 목록, 비면 자동 계산 (<see cref="ResearchBridgeCross"/>)
    /// 공통 코드 (main): 판 전용 시스템을 부르지 않음.
    /// </summary>
    public sealed class ResearchBridgeModel
    {
        private readonly ResearchBridgeNode[] _nodes = new ResearchBridgeNode[4];
        private readonly ResearchBridgeCross _cross = new ResearchBridgeCross();

        public ResearchBridgeModel()
        {
            for (int i = 0; i < _nodes.Length; i++)
                _nodes[i] = new ResearchBridgeNode { Side = (ResearchScreenSide)i };
        }

        /// <summary>그 쪽 다리 자리.</summary>
        public ResearchBridgeNode Node(ResearchScreenSide side) => _nodes[(int)side];

        /// <summary>지나는 레시피 계산 (레시피 목록마다 한 번 굽고 다시 씀).</summary>
        public ResearchBridgeCross Cross => _cross;

        /// <summary>그 배치의 다리 자리 넷을 지금 상태로 (0.25초마다 · 돌 때 — 같은 객체를 다시 채움, 할당 없음).</summary>
        public void Refresh(StationSimulation sim, ResearchScreenLayout layout)
        {
            var ex = sim?.ResearchExpansion;
            _cross.Ensure(sim?.Synthesis?.Recipes);
            foreach (ResearchScreenSide side in ResearchScreenLayout.Sides)
                Fill(_nodes[(int)side], sim, ex, layout.Center, layout.At(side));
        }

        private void Fill(ResearchBridgeNode node, StationSimulation sim, ResearchExpansionSystem ex, ResearchCategory center, ResearchCategory neighbor)
        {
            FillState(node, sim, ex, center, neighbor, ex != null ? Find(ex.Bridges, center, neighbor) : null);
            FillCross(node, ex);
        }

        /// <summary>
        /// 다리 하나 (가운데 = 분야 A, 이웃 = 분야 B)를 화면 마름모와 같은 판정으로 채움 (단계 상태 · 까닭 · 비용 · 효과 규칙). 지나는 레시피는 채우지 않음.
        /// 연구 확장이 없는 판 = 빈자리. ⑪-3 패드 연구 탭 다리 줄이 쓰던 공통 판정 — 2026-12-01 패드 연구 = 새 연구 화면 (패드 목록을 지움) 뒤에도
        /// 화면 밖에서 다리 하나를 화면과 같게 판정할 곳 (알림 · 추적기 등)을 위해 남김.
        /// </summary>
        public static void FillBridge(ResearchBridgeNode node, StationSimulation sim, BridgeResearchData bridge)
        {
            if (node == null)
                return;
            var ex = sim?.ResearchExpansion;
            FillState(node, sim, ex, bridge != null ? bridge.A : default, bridge != null ? bridge.B : default, ex != null ? bridge : null);
        }

        private static void FillState(ResearchBridgeNode node, StationSimulation sim, ResearchExpansionSystem ex, ResearchCategory center, ResearchCategory neighbor,
            BridgeResearchData bridge)
        {
            node.Center = center;
            node.Neighbor = neighbor;
            node.Bridge = bridge;
            var research = sim?.Research;
            var a = research?.Find(center);
            var b = research?.Find(neighbor);
            node.HasCenter = a != null;
            node.HasNeighbor = b != null;
            node.CenterLevel = a != null ? research.GetLevel(a) : 0;
            node.NeighborLevel = b != null ? research.GetLevel(b) : 0;
            node.Stage = node.Bridge != null ? ex.StageOf(node.Bridge) : 0;
            var project = node.Bridge != null ? ex.ProjectOf(node.Bridge) : null;
            FillTier(node.Inner, node, sim, ex, project);
            FillTier(node.Outer, node, sim, ex, project);
            node.Rule = node.Bridge != null ? node.Bridge.RequiredRule : StationRule.None;
            node.RuleClosed = node.Rule != StationRule.None && sim != null && !sim.EffectRuleOpen(node.Rule);
            var queue = sim?.AutomationRules?.ResearchQueue; // ⑩-1
            node.QueuedTier = queue != null && node.Bridge != null ? queue.QueuedTier(node.Bridge) : 0;
            node.Queued = node.QueuedTier > 0 ? queue.IndexOf(ResearchQueueEntry.ForBridge(node.Bridge, node.QueuedTier)) + 1 : 0;
        }

        private static void FillTier(ResearchBridgeTier t, ResearchBridgeNode node, StationSimulation sim, ResearchExpansionSystem ex, ExpansionProject project)
        {
            t.Clear();
            var bridge = node.Bridge;
            t.Data = bridge != null ? bridge.GetTier(t.Tier) : null;
            if (t.Data == null)
                return; // 빈자리 (다리 데이터 · 그 단계가 없음)
            t.RequiredLevel = t.Data.RequiredLevel;
            t.CenterMet = node.HasCenter && node.CenterLevel >= t.RequiredLevel;
            t.NeighborMet = node.HasNeighbor && node.NeighborLevel >= t.RequiredLevel;
            t.PreviousDone = t.Tier <= node.Stage + 1;
            var cost = ex.CostLevelOf(bridge, t.Tier);
            if (cost != null)
            {
                t.Cost.AddRange(cost.StartCost);
                t.PowerDemand = cost.PowerDemand;
                t.Duration = Math.Max(1f, cost.Duration);
                t.HasCost = true;
            }
            if (t.Tier <= node.Stage)
            {
                t.State = ResearchNodeState.Lit;
                t.Progress = 1f;
                return;
            }
            if (project != null && project.Tier == t.Tier)
            {
                t.State = project.Paused ? ResearchNodeState.Paused : ResearchNodeState.Researching;
                t.Progress = project.Progress;
                t.RemainingSeconds = project.RemainingSeconds;
                t.Rate = project.Rate;
                if (project.Paused)
                    t.Reason = "연구소 부족";
                return;
            }
            if (!t.PreviousDone)
            {
                t.State = ResearchNodeState.Locked;
                t.Reason = SpaceStation.UI.ResearchActions.BridgeReason(sim, ExpansionStartResult.PreviousTierMissing, bridge, t.Tier);
                return;
            }
            t.Check = ex.CanStart(bridge, t.Tier);
            t.Reason = SpaceStation.UI.ResearchActions.BridgeReason(sim, t.Check, bridge, t.Tier);
            switch (t.Check)
            {
                case ExpansionStartResult.Ok:
                    t.State = ResearchNodeState.Startable;
                    t.CanStartNow = true;
                    break;
                case ExpansionStartResult.NoFreeSlot:
                case ExpansionStartResult.InsufficientResources:
                    t.State = ResearchNodeState.Startable; // 조건은 채움 — 지금은 못 함 (숨쉬기 없음 · 까닭은 카드)
                    break;
                default: // 레벨 미달 · 분야 없음 = 아직 (자물쇠 없이 가는 실선)
                    t.State = ResearchNodeState.Locked;
                    break;
            }
        }

        private void FillCross(ResearchBridgeNode node, ResearchExpansionSystem ex)
        {
            if (node.CrossVersion != _cross.Version || node.CrossCenter != node.Center || node.CrossNeighbor != node.Neighbor || node.CrossBridge != node.Bridge)
            {
                node.CrossVersion = _cross.Version;
                node.CrossCenter = node.Center;
                node.CrossNeighbor = node.Neighbor;
                node.CrossBridge = node.Bridge;
                node.Cross.Clear();
                var listed = node.Bridge != null ? node.Bridge.CrossRecipes : null;
                if (listed != null && listed.Count > 0)
                {
                    for (int i = 0; i < listed.Count && node.Cross.Count < ResearchBridgeNode.MaxCross; i++)
                        if (listed[i] != null)
                            node.Cross.Add(listed[i]);
                }
                else
                    _cross.Find(node.Center, node.Neighbor, node.Cross, ResearchBridgeNode.MaxCross);
            }
            node.CrossState.Clear();
            for (int i = 0; i < node.Cross.Count; i++)
                node.CrossState.Add(ex != null ? ex.StateOf(node.Cross[i]) : RecipeState.Unlocked); // 확장 연구가 없는 판 = 레시피는 자동 해금 (12-3)
        }

        /// <summary>두 분야를 잇는 다리 (순서 상관없음, 없으면 null).</summary>
        public static BridgeResearchData Find(IReadOnlyList<BridgeResearchData> bridges, ResearchCategory a, ResearchCategory b)
        {
            if (bridges == null)
                return null;
            for (int i = 0; i < bridges.Count; i++)
                if (bridges[i] != null && bridges[i].Connects(a, b))
                    return bridges[i];
            return null;
        }
    }

    /// <summary>
    /// 연구 화면 ⑥ "그 두 분야를 함께 지나는 레시피" (사용자 결정 Q8 · 설계 예: 유지보수 × 생산 = 자재 재생 플랜트 · 조선소). 데이터에서 정하는 기준:
    /// - 레시피가 지나는 분야 = 그 레시피의 담당 분야 (<see cref="RecipeData.ResearchCategory"/>) + 재료 모듈마다의 분야.
    /// - 재료 모듈의 분야: 진화 모듈 (어느 레시피의 결과) = 그 레시피의 담당 분야. 기본 모듈 = 그 모듈을 재료로 쓰는 레시피들의 담당 분야 가운데
    ///   쓰는 개수 합이 가장 많은 분야, 같으면 (단계 → 목록 순서로) 먼저 쓰는 레시피의 분야 (= 계통표의 시작 재료, PHASESET C2-1 — 제련소 = 광물 처리 · 생산).
    /// - 두 분야를 모두 지나면 그 쌍의 "지나는 레시피", 단 지구급 (단계 <see cref="SymbolStage"/> 이상 — 심우주 통신기지 · 항성 프리즘처럼 여러 분야를 다 지나는 최종 모듈)은 뺌
    ///   (사용자 결정 2026-11-30 — 그 쌍만의 성격이 드러나는 레시피만, 생산 × 거주환경 · 유지보수 × 거주환경은 점선만). 순서 = 단계 → 목록 순서.
    /// 레시피 목록이 바뀔 때만 다시 구움 (<see cref="Ensure"/>), 찾기는 할당 없음. 순수 C# (시험: ResearchBridgeScreenTests).
    /// </summary>
    public sealed class ResearchBridgeCross
    {
        private IReadOnlyList<RecipeData> _source;
        private int _sourceCount = -1;
        private readonly List<RecipeData> _ordered = new List<RecipeData>();
        private readonly List<int> _masks = new List<int>();
        private readonly Dictionary<ModuleData, ResearchCategory> _home = new Dictionary<ModuleData, ResearchCategory>();

        /// <summary>다시 구울 때마다 하나씩 늘어남 (쓰는 쪽이 다시 찾을지 봄).</summary>
        public int Version { get; private set; }

        public static int Bit(ResearchCategory category) => 1 << (int)category;

        /// <summary>이 단계 이상 (지구급 — 심우주 통신기지 · 항성 프리즘) 레시피는 지나는 레시피에서 뺌 (분야 비트는 그대로 셈).</summary>
        public const int SymbolStage = 4;

        /// <summary>레시피 목록이 바뀌었으면 (다른 목록 · 수) 다시 구움.</summary>
        public void Ensure(IReadOnlyList<RecipeData> recipes)
        {
            int count = recipes != null ? recipes.Count : 0;
            if (ReferenceEquals(recipes, _source) && count == _sourceCount)
                return;
            _source = recipes;
            _sourceCount = count;
            Version++;
            Build(recipes);
        }

        /// <summary>그 모듈의 분야 (재료로도 결과로도 안 나오면 false).</summary>
        public bool HomeOf(ModuleData module, out ResearchCategory field)
        {
            field = default;
            return module != null && _home.TryGetValue(module, out field);
        }

        /// <summary>그 레시피가 지나는 분야 비트 (<see cref="Bit"/>, 목록에 없으면 0).</summary>
        public int Mask(RecipeData recipe)
        {
            for (int i = 0; i < _ordered.Count; i++)
                if (_ordered[i] == recipe)
                    return _masks[i];
            return 0;
        }

        /// <summary>두 분야를 함께 지나는 레시피 (지구급 뺌)를 results에 (비우고, 최대 max, 단계 → 목록 순서). 할당 없음.</summary>
        public void Find(ResearchCategory a, ResearchCategory b, List<RecipeData> results, int max)
        {
            results.Clear();
            if (a == b)
                return;
            int need = Bit(a) | Bit(b);
            for (int i = 0; i < _ordered.Count && results.Count < max; i++)
                if ((_masks[i] & need) == need && _ordered[i].Stage < SymbolStage)
                    results.Add(_ordered[i]);
        }

        private void Build(IReadOnlyList<RecipeData> recipes)
        {
            _ordered.Clear();
            _masks.Clear();
            _home.Clear();
            if (recipes == null)
                return;
            // 단계 → 목록 순서 (넣으면서 자리 찾기 — 같은 단계는 목록 순서 그대로)
            for (int k = 0; k < recipes.Count; k++)
            {
                var r = recipes[k];
                if (r == null)
                    continue;
                int at = _ordered.Count;
                while (at > 0 && _ordered[at - 1].Stage > r.Stage)
                    at--;
                _ordered.Insert(at, r);
            }
            // 진화 모듈 = 그것을 만드는 레시피의 담당 분야
            foreach (var r in _ordered)
                if (r.Result != null && !_home.ContainsKey(r.Result))
                    _home[r.Result] = r.ResearchCategory;
            // 기본 모듈 = 쓰는 개수 합이 가장 많은 분야 (같으면 먼저 쓰는 레시피의 분야)
            var tally = new Dictionary<ModuleData, int[]>();
            var first = new Dictionary<ModuleData, int[]>();
            int fields = Enum.GetValues(typeof(ResearchCategory)).Length;
            for (int i = 0; i < _ordered.Count; i++)
            {
                var r = _ordered[i];
                int f = (int)r.ResearchCategory;
                foreach (var ing in r.Ingredients)
                {
                    var m = ing.Module;
                    if (m == null || _home.ContainsKey(m))
                        continue;
                    if (!tally.TryGetValue(m, out var counts))
                    {
                        tally[m] = counts = new int[fields];
                        var order = new int[fields];
                        for (int j = 0; j < fields; j++)
                            order[j] = int.MaxValue;
                        first[m] = order;
                    }
                    counts[f] += Math.Max(1, ing.Count);
                    if (first[m][f] == int.MaxValue)
                        first[m][f] = i;
                }
            }
            foreach (var pair in tally)
            {
                var counts = pair.Value;
                var order = first[pair.Key];
                int best = -1;
                for (int j = 0; j < counts.Length; j++)
                {
                    if (counts[j] <= 0)
                        continue;
                    if (best < 0 || counts[j] > counts[best] || (counts[j] == counts[best] && order[j] < order[best]))
                        best = j;
                }
                if (best >= 0)
                    _home[pair.Key] = (ResearchCategory)best;
            }
            // 레시피마다 지나는 분야
            foreach (var r in _ordered)
            {
                int mask = Bit(r.ResearchCategory);
                foreach (var ing in r.Ingredients)
                    if (ing.Module != null && _home.TryGetValue(ing.Module, out var field))
                        mask |= Bit(field);
                _masks.Add(mask);
            }
        }
    }
}
