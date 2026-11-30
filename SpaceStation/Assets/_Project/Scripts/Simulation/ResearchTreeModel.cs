using System.Collections.Generic;
using SpaceStation.Data;

namespace SpaceStation.Simulation
{
    /// <summary>연구 화면 ③ 줄기 노드 상태 (docs/DESIGN_research_screen.md 1-4 표 — 모양 · 밝기로 그림, <c>NodeLooks</c>).</summary>
    public enum ResearchNodeState
    {
        /// <summary>빈자리 (준비 중) — 데이터에 그 레벨이 없음.</summary>
        Empty,
        /// <summary>아직 — 앞 레벨이 남았거나 그 레벨의 등급 · 인구 · 판 고리 조건이 안 됨.</summary>
        Locked,
        /// <summary>시작 가능 — 다음 레벨이고 조건을 채움 (자원 · 빈 연구소까지 되면 <see cref="ResearchLevelNode.CanStartNow"/>).</summary>
        Startable,
        /// <summary>진행 중.</summary>
        Researching,
        /// <summary>멈춤 (연구소가 모자라 멈춘 연구, 진행률 유지).</summary>
        Paused,
        /// <summary>켜짐 (완료).</summary>
        Lit,
    }

    /// <summary>줄기 노드 하나 (레벨 하나). <see cref="ResearchTreeModel"/>이 갱신마다 같은 객체를 다시 채움.</summary>
    public sealed class ResearchLevelNode
    {
        public int Level;
        public ResearchNodeState State;
        /// <summary>그 레벨 데이터 (빈자리면 null).</summary>
        public ResearchLevel Data;
        /// <summary>다음 레벨의 시작 판정 (<see cref="StationSimulation.CanStartResearch"/> 그대로), 그 밖 레벨 = Unknown.</summary>
        public ResearchStartResult Check = ResearchStartResult.Unknown;
        /// <summary>지금 바로 시작할 수 있음 (Check == Ok) — 숨쉬기 · 비용 칩 경고 없음.</summary>
        public bool CanStartNow;
        /// <summary>그 레벨 자신의 조건 (등급 · 인구 · 판 고리)이 안 됨 → 자물쇠 배지.</summary>
        public bool ConditionUnmet;
        public bool GradeMet, PopulationMet, PreviousDone;
        public int RequiredGrade, RequiredPopulation;
        /// <summary>진행 중 · 멈춤의 진행률 (0 ~ 1), 켜짐 = 1.</summary>
        public float Progress;
        /// <summary>남은 시간 (초, 멈춤 = 무한대).</summary>
        public float RemainingSeconds = float.PositiveInfinity;
        /// <summary>이번 틱 진행 속도 배율 (전력 효율).</summary>
        public float Rate;
        /// <summary>막힌 까닭 (없으면 null) — 다음 레벨은 옛 연구 창 (ResearchView.Reason)과 같은 판정 · 같은 글.</summary>
        public string Reason;
        /// <summary>시작 비용 (다음 레벨 = 연구 포인트 할인 반영, 그 밖 = 데이터 값).</summary>
        public readonly List<ResourceAmount> Cost = new List<ResourceAmount>();
        /// <summary>대표 비용 하나 (가장 모자란 자원, 모자란 것이 없으면 가장 큰 비용) — 비용 칩.</summary>
        public bool HasKeyCost;
        public ResourceAmount KeyCost;
        /// <summary>대표 비용이 모자란 자원인지.</summary>
        public bool KeyCostShort;
        /// <summary>⑩-1 연구 대기열 차례 (1부터, 0 = 대기열에 없음) — 노드 배지.</summary>
        public int Queued;

        public float Duration => Data != null ? Data.Duration : 0f;
        public float PowerDemand => Data != null ? Data.PowerDemand : 0f;
    }

    /// <summary>이웃 분야 노드 (연구 화면 상하좌우 끝).</summary>
    public struct ResearchNeighborNode
    {
        public ResearchCategory Category;
        /// <summary>그 분야 데이터 (판에 없으면 null).</summary>
        public ResearchCategoryData Data;
        public int Level;
        public int MaxLevel;
        /// <summary>그 분야에 지금 시작할 수 있는 것이 있음 (다음 레벨 · 연계 연구 · ⑥ 그 분야가 낀 다리, <see cref="ResearchStartable.CountIn"/>) → 숨쉬기.</summary>
        public bool HasStartable;
    }

    /// <summary>
    /// 연구 화면 ③ (설계 1-4 · 1-5 · ③ 모양 결정 "A 줄기와 가지"): 분야 하나의 레벨 노드 8개 상태. 순수 C# (시험: ResearchTreeTests).
    /// - 상태: 빈자리 (데이터에 없는 레벨) · 켜짐 (마친 레벨) · 진행 중 · 멈춤 (다음 레벨 연구) · 시작 가능 · 아직
    /// - 다음 레벨 판정은 옛 연구 창과 같음 = <see cref="StationSimulation.CanStartResearch"/>: 등급 · 인구 · 판 고리 → 아직 (자물쇠),
    ///   빈 연구소 · 자원 부족 → 시작 가능이지만 지금은 못 함 (<see cref="ResearchLevelNode.CanStartNow"/> = false, 까닭 글 있음)
    /// - 그보다 뒤 레벨 = 아직: 자기 등급 · 인구 조건이 안 되면 그 까닭 (옛 창과 같은 글), 되면 "Lv.N 먼저"
    /// - 대표 비용 = 가장 모자란 자원 (재고 / 필요가 가장 낮은 것), 모자란 것이 없으면 가장 큰 비용
    /// - ④ 레시피 가지 = <see cref="Recipes"/> (<see cref="ResearchRecipeBranch"/>, 줄기 오른쪽), ⑧ 연계 가지 = <see cref="Linked"/> (<see cref="ResearchLinkedBranch"/>, 줄기 왼쪽)
    /// 공통 코드 (main): 판 전용 시스템을 부르지 않음.
    /// </summary>
    public sealed class ResearchTreeModel
    {
        /// <summary>줄기 레벨 수 (Lv.1 ~ 8, 설계 1-1).</summary>
        public const int Levels = 8;

        private readonly ResearchLevelNode[] _nodes = new ResearchLevelNode[Levels];

        public ResearchCategory Category { get; private set; }
        /// <summary>그 분야 데이터 (판에 없으면 null = 노드 모두 빈자리).</summary>
        public ResearchCategoryData Data { get; private set; }
        public int Level { get; private set; }
        public int MaxLevel { get; private set; }
        /// <summary>다음 레벨 (최고 레벨이면 0).</summary>
        public int NextLevel => Data != null && Level < MaxLevel ? Level + 1 : 0;

        /// <summary>④ 그 분야의 레시피 가지 (줄기 오른쪽 네모, <see cref="Refresh(StationSimulation, ResearchCategory, bool)"/>가 함께 채움).</summary>
        public ResearchRecipeBranch Recipes { get; } = new ResearchRecipeBranch();

        /// <summary>⑧ 그 분야의 연계 가지 (줄기 왼쪽 방패, <see cref="Refresh(StationSimulation, ResearchCategory, bool)"/>가 함께 채움).</summary>
        public ResearchLinkedBranch Linked { get; } = new ResearchLinkedBranch();

        /// <summary>⑥ 상하좌우 다리 마름모 넷 (배치를 받는 <see cref="Refresh(StationSimulation, ResearchScreenLayout, bool)"/>가 함께 채움).</summary>
        public ResearchBridgeModel Bridges { get; } = new ResearchBridgeModel();

        public ResearchTreeModel()
        {
            for (int i = 0; i < Levels; i++)
                _nodes[i] = new ResearchLevelNode { Level = i + 1 };
        }

        /// <summary>레벨 노드 (1 ~ 8).</summary>
        public ResearchLevelNode Node(int level) => level >= 1 && level <= Levels ? _nodes[level - 1] : null;

        /// <summary>그 분야의 지금 상태로 노드 8개를 다시 채움.</summary>
        /// <param name="usePoint">연구 포인트 할인을 켜 두었는지 (다음 레벨 판정 · 비용에만, 옛 창과 같이)</param>
        public void Refresh(StationSimulation sim, ResearchCategory category, bool usePoint = false)
        {
            Category = category;
            var research = sim?.Research;
            Data = research?.Find(category);
            Level = research != null ? research.GetLevel(Data) : 0;
            MaxLevel = Data != null ? Data.MaxLevel : 0;
            var project = Data != null ? research.GetProject(Data) : null;
            for (int i = 0; i < Levels; i++)
                Fill(_nodes[i], sim, project, usePoint);
            Recipes.Refresh(sim, category);
            Linked.Refresh(sim, category);
        }

        /// <summary>⑥ 그 배치의 가운데 분야 노드 8 · 레시피 가지 + 상하좌우 다리 넷.</summary>
        public void Refresh(StationSimulation sim, ResearchScreenLayout layout, bool usePoint = false)
        {
            Refresh(sim, layout.Center, usePoint);
            Bridges.Refresh(sim, layout);
        }

        private void Fill(ResearchLevelNode node, StationSimulation sim, ResearchProject project, bool usePoint)
        {
            int level = node.Level;
            node.Data = Data != null ? Data.GetLevel(level) : null;
            node.Check = ResearchStartResult.Unknown;
            node.CanStartNow = false;
            node.ConditionUnmet = false;
            node.Progress = 0f;
            node.RemainingSeconds = float.PositiveInfinity;
            node.Rate = 0f;
            node.Reason = null;
            node.Cost.Clear();
            node.HasKeyCost = false;
            node.KeyCostShort = false;
            node.PreviousDone = level <= Level + 1;
            node.Queued = Data != null ? ResearchQueueRule.OrderOf(sim, ResearchQueueEntry.ForLevel(Data, level)) : 0; // ⑩-1
            if (node.Data == null)
            {
                node.State = ResearchNodeState.Empty;
                node.GradeMet = node.PopulationMet = true;
                node.RequiredGrade = node.RequiredPopulation = 0;
                return;
            }
            var research = sim.Research;
            node.RequiredGrade = research.RequiredGrade(Data, level);
            node.RequiredPopulation = research.RequiredPopulation(level);
            node.GradeMet = sim.Progression.GradeIndex >= node.RequiredGrade;
            node.PopulationMet = sim.Resources.Population >= node.RequiredPopulation;

            if (level <= Level)
            {
                node.State = ResearchNodeState.Lit;
                node.Progress = 1f;
                node.Cost.AddRange(node.Data.StartCost);
                return;
            }
            if (level == Level + 1)
            {
                node.Cost.AddRange(sim.GetResearchStartCost(Data, usePoint));
                SetKeyCost(node, sim.Resources);
                if (project != null)
                {
                    node.State = project.Paused ? ResearchNodeState.Paused : ResearchNodeState.Researching;
                    node.Progress = project.Progress;
                    node.RemainingSeconds = project.RemainingSeconds;
                    node.Rate = project.Rate;
                    if (project.Paused)
                        node.Reason = "연구소 부족";
                    return;
                }
                node.Check = sim.CanStartResearch(Data, usePoint);
                node.Reason = SpaceStation.UI.ResearchActions.Reason(sim, node.Check, Data, level);
                switch (node.Check)
                {
                    case ResearchStartResult.GradeTooLow:
                    case ResearchStartResult.PopulationTooLow:
                    case ResearchStartResult.Gated:
                        node.State = ResearchNodeState.Locked;
                        node.ConditionUnmet = true;
                        break;
                    default: // Ok · 빈 연구소 없음 · 자원 부족 = 조건은 채움
                        node.State = ResearchNodeState.Startable;
                        node.CanStartNow = node.Check == ResearchStartResult.Ok;
                        break;
                }
                return;
            }
            // 그보다 뒤 레벨: 앞 레벨이 남음 + 자기 조건 (판 고리는 다음 레벨만 물음)
            node.State = ResearchNodeState.Locked;
            node.Cost.AddRange(node.Data.StartCost);
            SetKeyCost(node, sim.Resources);
            var own = !node.GradeMet ? ResearchStartResult.GradeTooLow : !node.PopulationMet ? ResearchStartResult.PopulationTooLow : ResearchStartResult.Ok;
            node.ConditionUnmet = own != ResearchStartResult.Ok;
            node.Reason = node.ConditionUnmet ? SpaceStation.UI.ResearchActions.Reason(sim, own, Data, level) : $"Lv.{level - 1} 먼저";
        }

        private static void SetKeyCost(ResearchLevelNode node, ResourceSimulation resources)
        {
            node.HasKeyCost = KeyCost(node.Cost, resources, out node.KeyCost, out node.KeyCostShort);
        }

        /// <summary>
        /// 대표 비용 하나 (같은 자원 여러 줄은 합침): 가장 모자란 자원 (재고 / 필요가 가장 낮은 것, 같으면 큰 비용),
        /// 모자란 것이 없으면 (또는 자원 무한) 가장 큰 비용. 비용이 없으면 false.
        /// </summary>
        public static bool KeyCost(IReadOnlyList<ResourceAmount> cost, ResourceSimulation resources, out ResourceAmount key, out bool shortfall)
        {
            key = default;
            shortfall = false;
            if (cost == null || cost.Count == 0)
                return false;
            bool found = false;
            float bestCover = float.MaxValue;
            float bestAmount = -1f;
            for (int i = 0; i < cost.Count; i++)
            {
                var type = cost[i].Type;
                bool seen = false;
                for (int j = 0; j < i; j++)
                    if (cost[j].Type == type)
                        seen = true;
                if (seen)
                    continue;
                float amount = 0f;
                for (int j = i; j < cost.Count; j++)
                    if (cost[j].Type == type)
                        amount += cost[j].Amount;
                if (amount <= 0f)
                    continue;
                float stock = resources == null || resources.Unlimited ? float.MaxValue
                    : ResourceSimulation.IsStock(type) ? resources.GetStock(type) : 0f;
                float cover = stock >= amount ? float.MaxValue : stock / amount; // 모자라지 않으면 "모자람" 순서에서 빠짐
                bool better = !found
                    || cover < bestCover
                    || (cover == bestCover && amount > bestAmount);
                if (!better)
                    continue;
                found = true;
                bestCover = cover;
                bestAmount = amount;
                key = new ResourceAmount(type, amount);
                shortfall = cover < float.MaxValue;
            }
            return found;
        }

        /// <summary>이웃 분야 노드 정보 (분야 · Lv · 지금 시작 가능한 것이 있는지).</summary>
        /// <param name="tutorialAllowed">튜토리얼이 연구를 허락하는지 (화면 쪽 TutorialGate가 넘김)</param>
        public static ResearchNeighborNode Neighbor(StationSimulation sim, ResearchCategory category, bool tutorialAllowed = true)
        {
            var data = sim?.Research?.Find(category);
            return new ResearchNeighborNode
            {
                Category = category,
                Data = data,
                Level = data != null ? sim.Research.GetLevel(data) : 0,
                MaxLevel = data != null ? data.MaxLevel : 0,
                HasStartable = data != null && ResearchStartable.CountIn(sim, data, tutorialAllowed) > 0,
            };
        }
    }
}
