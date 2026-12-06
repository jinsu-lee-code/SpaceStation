using System.Collections.Generic;
using SpaceStation.Data;

namespace SpaceStation.Simulation
{
    /// <summary>
    /// 연구 화면 ⑧ 연계 연구 방패 상태 (docs/DESIGN_research_screen.md 1-4 표 — 모양 · 밝기로 그림, <c>NodeLooks.For(LinkedNodeState)</c>).
    /// 시스템 상태 (<see cref="LinkedState"/>)에 "해 봄 완료 · 줄 레벨 대기" 하나를 더 나눔 (사용자 결정 2026-11-30: 해 본 뒤 레벨에 닿을 때 켜짐).
    /// </summary>
    public enum LinkedNodeState
    {
        /// <summary>준비 중 (<see cref="LinkedResearchData.ComingSoon"/>) — 점선 빈자리.</summary>
        ComingSoon,
        /// <summary>모듈 가동형: 필요한 모듈이 가동 중이 아님 — 아직 + 자물쇠.</summary>
        NeedsModule,
        /// <summary>해 봄형: 그 분야가 줄 레벨 전 (아직 해 보지 않음) — 아직 (자물쇠 없음, 줄기 "앞 레벨이 남음"과 같음).</summary>
        LevelTooLow,
        /// <summary>해 봄형: 해 봤지만 켜지기를 기다림 (<see cref="ResearchExpansionConfig.ExperienceWaitsForRow"/> — 그 분야가 줄 레벨에 닿으면 무료로 켜짐).</summary>
        ExperienceWaiting,
        /// <summary>지금 시작할 수 있음 (<see cref="ExpansionStartResult.Ok"/>) — 숨쉬기.</summary>
        Startable,
        /// <summary>조건은 됐지만 지금 못 함 (빈 연구소 없음 · 자원 부족) — 실선 70 % 멈춘 채.</summary>
        Blocked,
        /// <summary>연구 중 (둘레 테).</summary>
        Researching,
        /// <summary>연구 중 멈춤 (연구소 슬롯 부족 · 모듈을 잃음, 진행률 유지).</summary>
        Paused,
        /// <summary>켜짐 (완료 · 효과 켜짐).</summary>
        Active,
        /// <summary>완료 · 효과 꺼짐 (모듈 가동형이 모듈을 잃음) — 굵은 실선 45 % + 경고 배지.</summary>
        Inactive,
    }

    /// <summary>연계 연구 방패 하나. <see cref="ResearchLinkedBranch"/>가 갱신마다 같은 객체를 다시 채움.</summary>
    public sealed class ResearchLinkedNode
    {
        public LinkedResearchData Linked;
        /// <summary>그 연구의 줄 레벨 (<see cref="ResearchExpansionSystem.RowOf"/> 그대로 — 카드 글 "Lv.N").</summary>
        public int RowLevel;
        /// <summary>그릴 줄기 줄 (<see cref="ResearchLinkedBranch.MinRow"/> ~ 8 — <see cref="ResearchLinkedBranch.ClampRow"/>).</summary>
        public int Row;
        /// <summary>그 줄 안 순서 (0 = 줄기에 가장 가까움 — 바깥 (왼쪽)으로 늘어놓음).</summary>
        public int Slot;
        /// <summary>그 줄의 방패 수.</summary>
        public int RowCount;
        public LinkedNodeState State;
        /// <summary>시스템 상태 (<see cref="ResearchExpansionSystem.StateOf(LinkedResearchData)"/>) 그대로.</summary>
        public LinkedState Source;
        /// <summary>시작 판정 (완료 · 연구 중이 아닐 때 = <see cref="ResearchExpansionSystem.CanStart(LinkedResearchData)"/>, 그 밖 = Unknown).</summary>
        public ExpansionStartResult Check = ExpansionStartResult.Unknown;
        /// <summary>지금 바로 시작할 수 있음 (Check == Ok, 해 봐서 켜지기를 기다리는 것은 빼고).</summary>
        public bool CanStartNow;
        public bool IsExperience;
        /// <summary>해 봄 진행 n / m (<see cref="ResearchExpansionSystem.ExperienceProgress"/>, 모듈 가동형 = 0 / 0).</summary>
        public int ExperienceHave, ExperienceNeed;
        /// <summary>그 분야 지금 레벨 · 줄 레벨에 닿았는지.</summary>
        public int FieldLevel;
        public bool RowReached;
        /// <summary>모듈 가동형: 필요한 모듈이 가동 중 (해 봄형 = false, ⑨ 처리 모듈을 정해 둔 해 봄형 = 그 모듈 — <see cref="ResearchExpansionSystem.NeedsModule"/>).</summary>
        public bool ModuleActive;
        /// <summary>⑪-1 가동 수가 정해진 연구 (<see cref="SpaceStation.Data.LinkedResearchData.ModuleCount"/> &gt; 1 — 항로 개설): 지금 가동 중인 필요 모듈 수 (그 밖 = 0).</summary>
        public int ModuleRunning;
        /// <summary>⑩-8 선행 연계 연구 (<see cref="SpaceStation.Data.LinkedResearchData.AfterLinked"/>)를 마쳤는지 (선행이 없으면 true).</summary>
        public bool AfterDone = true;
        /// <summary>진행률 (0 ~ 1), 켜짐 · 효과 꺼짐 = 1.</summary>
        public float Progress;
        public float RemainingSeconds = float.PositiveInfinity;
        public float Rate;
        /// <summary>시작 비용 (구간 표 또는 에셋 값, 연구가 바뀔 때만 다시 채움) · 연구 중 전력 · 시간 (전력 100 %).</summary>
        public readonly List<ResourceAmount> Cost = new List<ResourceAmount>();
        public float PowerDemand, Duration;
        /// <summary>막힌 까닭 (옛 창과 같은 글 <c>ResearchActions.LinkedReason</c>, 없으면 null).</summary>
        public string Reason;
        /// <summary>⑩-1 연구 대기열 차례 (1부터, 0 = 대기열에 없음) — 방패 배지.</summary>
        public int Queued;

        // 글 · 비용을 같은 연구 · 같은 판정이면 다시 만들지 않음 (0.25초마다 할당 없게)
        internal LinkedResearchData CostFor, ReasonFor;
        internal ExpansionStartResult ReasonCheck = (ExpansionStartResult)(-1);
        internal string CachedReason;

        /// <summary>해 봄 조건을 채움 (해 봄형 · 키가 있고 기록이 모두 닿음).</summary>
        public bool HasExperience => IsExperience && ExperienceNeed > 0 && ExperienceHave >= ExperienceNeed;
    }

    /// <summary>
    /// 연구 화면 ⑧ 연계 가지 (설계 1-1 · 1-5 ③ · 2-3 · ③ 모양 결정 "A 줄기와 가지" — 레시피 = 오른쪽 가지, 연계 = 왼쪽 가지): 분야 하나의 연계 연구 방패 목록과 상태.
    /// 순수 C# (시험: ResearchLinkedScreenTests). <see cref="ResearchRecipeBranch"/>와 같은 틀.
    /// - 줄 = 그 연구의 줄 레벨 (<see cref="ResearchExpansionSystem.RowOf"/>: 정해 둔 줄 · 모듈 가동형 = 그 모듈 레시피의 공개 레벨 · 해 봄형 = 구간 줄),
    ///   그 분야 연구만 (분야마다 화면이 다름), 한 줄 순서 = 연계 연구 목록 순서 (줄기 옆부터 바깥 = 왼쪽으로)
    /// - 상태 = 옛 창 · 시작 가능 배지와 같은 판정 (<see cref="ResearchExpansionSystem.StateOf(LinkedResearchData)"/> · <see cref="ResearchExpansionSystem.CanStart(LinkedResearchData)"/>),
    ///   해 봄형이 해 봤는데 아직 안 켜졌으면 (줄 레벨 대기) = <see cref="LinkedNodeState.ExperienceWaiting"/>
    /// - 판 고리가 연계 칸을 숨기면 (<see cref="ResearchSystem.ShowLinked"/>, 서사판) · 연구 확장 설정이 없는 판 · 판에 없는 분야 = 가지 없음
    /// 공통 코드 (main): 판 전용 시스템을 부르지 않음.
    /// </summary>
    public sealed class ResearchLinkedBranch
    {
        /// <summary>한 줄 최대 (설계 1-1 "한 줄 최대 3" — 지금 데이터 최대 = 유지보수 Lv.3 둘). 넘으면 자리 계산이 더 촘촘히 (시험은 3까지).</summary>
        public const int MaxPerRow = 3;
        /// <summary>
        /// 그릴 가장 낮은 줄 (2026-11-30): Lv.1 줄 왼쪽은 분야 이름 · 칩 줄 자리 (<see cref="SpaceStation.UI.ResearchTreeLayout.TitleAnchor"/>) — 줄 레벨 1인 연구 (구간 · 레시피가 없는 모듈 가동형)는
        /// Lv.2 줄에 그림 (카드 글은 실제 줄 레벨 그대로). 지금 데이터에는 없음.
        /// </summary>
        public const int MinRow = 2;

        private readonly List<ResearchLinkedNode> _nodes = new List<ResearchLinkedNode>();
        private readonly int[] _rowCounts = new int[ResearchTreeModel.Levels + 1];
        private int _count;

        public ResearchCategory Category { get; private set; }
        /// <summary>방패 수.</summary>
        public int Count => _count;

        /// <summary>방패 하나 (0 ~ Count - 1, 줄 오름차순 · 그 줄 순서).</summary>
        public ResearchLinkedNode Node(int index) => index >= 0 && index < _count ? _nodes[index] : null;

        /// <summary>그 줄기 줄 (1 ~ 8)의 방패 수.</summary>
        public int RowCount(int row) => row >= 1 && row < _rowCounts.Length ? _rowCounts[row] : 0;

        /// <summary>그 연계 연구의 방패 번호 (없으면 -1).</summary>
        public int IndexOf(LinkedResearchData linked)
        {
            for (int i = 0; i < _count; i++)
                if (_nodes[i].Linked == linked)
                    return i;
            return -1;
        }

        /// <summary>지금 바로 시작할 수 있는 방패 수 (숨쉬는 것 — 시작 가능 배지 <see cref="ResearchStartable"/>의 연계 몫과 같은 판정).</summary>
        public int StartableCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _count; i++)
                    if (_nodes[i].CanStartNow)
                        n++;
                return n;
            }
        }

        /// <summary>줄 레벨 → 그릴 줄 (<see cref="MinRow"/> ~ 8).</summary>
        public static int ClampRow(int rowLevel) => rowLevel < MinRow ? MinRow : rowLevel > ResearchTreeModel.Levels ? ResearchTreeModel.Levels : rowLevel;

        /// <summary>그 분야의 지금 상태로 다시 채움 (0.25초마다 — 같은 객체를 다시 씀).</summary>
        public void Refresh(StationSimulation sim, ResearchCategory category)
        {
            Category = category;
            _count = 0;
            for (int i = 0; i < _rowCounts.Length; i++)
                _rowCounts[i] = 0;
            var ex = sim?.ResearchExpansion;
            var research = sim?.Research;
            var linked = ex?.Linked;
            if (ex == null || linked == null || research == null || !research.ShowLinked)
                return; // M-21 판 고리가 연계 칸을 숨김 (옛 창 · 시작 가능 배지와 같음)
            var data = research.Find(category);
            if (data == null)
                return;
            int level = research.GetLevel(data);
            // 줄 오름차순 · 같은 줄은 목록 순서 (목록 인터페이스 foreach는 열거자를 만듦 → 번호로)
            for (int row = 1; row <= ResearchTreeModel.Levels; row++)
            {
                for (int k = 0; k < linked.Count; k++)
                {
                    var l = linked[k];
                    if (l == null || l.Category != category)
                        continue;
                    int rowLevel = ex.RowOf(l);
                    if (ClampRow(rowLevel) != row)
                        continue;
                    var node = Next();
                    node.Linked = l;
                    node.RowLevel = rowLevel;
                    node.Row = row;
                    node.Slot = _rowCounts[row]++;
                    Fill(node, sim, ex, level);
                }
            }
            for (int i = 0; i < _count; i++)
                _nodes[i].RowCount = _rowCounts[_nodes[i].Row];
        }

        private ResearchLinkedNode Next()
        {
            if (_count == _nodes.Count)
                _nodes.Add(new ResearchLinkedNode());
            return _nodes[_count++];
        }

        private static void Fill(ResearchLinkedNode node, StationSimulation sim, ResearchExpansionSystem ex, int fieldLevel)
        {
            var l = node.Linked;
            node.IsExperience = l.IsExperience;
            node.FieldLevel = fieldLevel;
            node.RowReached = fieldLevel >= node.RowLevel;
            ex.ExperienceProgress(l, out node.ExperienceHave, out node.ExperienceNeed);
            node.ModuleActive = ResearchExpansionSystem.NeedsModule(l) && ex.HasModule(l);
            node.ModuleRunning = l.ModuleCount > 1 ? ex.RunningModuleCount(l) : 0; // ⑪-1 카드 "지금 n"
            node.AfterDone = l.AfterLinked == null || ex.IsDone(l.AfterLinked); // ⑩-8 선행 칩
            if (node.CostFor != l)
            {
                node.CostFor = l;
                node.Cost.Clear();
                node.Cost.AddRange(ex.StartCost(l)); // 복사본 (연구가 바뀔 때만)
                node.PowerDemand = ex.PowerDemandOf(l);
                node.Duration = ex.DurationOf(l);
            }
            node.Check = ExpansionStartResult.Unknown;
            node.CanStartNow = false;
            node.Progress = 0f;
            node.RemainingSeconds = float.PositiveInfinity;
            node.Rate = 0f;
            node.Reason = null;
            node.Queued = ResearchQueueRule.OrderOf(sim, ResearchQueueEntry.ForLinked(l)); // ⑩-1
            node.Source = ex.StateOf(l);
            switch (node.Source)
            {
                case LinkedState.ComingSoon:
                    node.State = LinkedNodeState.ComingSoon;
                    return;
                case LinkedState.Active:
                    node.State = LinkedNodeState.Active;
                    node.Progress = 1f;
                    return;
                case LinkedState.Inactive:
                    node.State = LinkedNodeState.Inactive;
                    node.Progress = 1f;
                    node.Reason = "필요 모듈이 가동 중이 아니라 효과 꺼짐";
                    return;
                case LinkedState.Researching:
                case LinkedState.Paused:
                    var project = ex.ProjectOf(l);
                    node.State = node.Source == LinkedState.Paused ? LinkedNodeState.Paused : LinkedNodeState.Researching;
                    if (project != null)
                    {
                        node.Progress = project.Progress;
                        node.RemainingSeconds = project.RemainingSeconds;
                        node.Rate = project.Rate;
                    }
                    if (node.State == LinkedNodeState.Paused) // 모듈 가동형이 모듈을 잃음 · 아니면 연구소 슬롯 부족 (시스템 틱과 같은 판정)
                        node.Reason = ResearchExpansionSystem.NeedsModule(l) && !node.ModuleActive ? "필요 모듈이 가동 중이 아님" : "연구소 부족";
                    return;
            }
            node.Check = ex.CanStart(l);
            if (node.HasExperience)
            {
                // 해 봤는데 아직 안 켜짐 = 줄 레벨 대기 (설정 ExperienceWaitsForRow) — 연구 시작 대신 무료로 켜지기를 기다림
                node.State = LinkedNodeState.ExperienceWaiting;
                return;
            }
            switch (node.Source)
            {
                case LinkedState.NeedsModule: node.State = LinkedNodeState.NeedsModule; break;
                case LinkedState.LevelTooLow: node.State = LinkedNodeState.LevelTooLow; break;
                case LinkedState.Startable: node.State = LinkedNodeState.Startable; break;
                default: node.State = LinkedNodeState.Blocked; break;
            }
            node.CanStartNow = node.Check == ExpansionStartResult.Ok;
            if (node.ReasonFor != l || node.ReasonCheck != node.Check)
            {
                node.ReasonFor = l;
                node.ReasonCheck = node.Check;
                node.CachedReason = SpaceStation.UI.ResearchActions.LinkedReason(sim, node.Check, l);
            }
            node.Reason = node.CachedReason;
        }
    }
}
