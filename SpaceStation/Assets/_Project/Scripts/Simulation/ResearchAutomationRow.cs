using SpaceStation.Data;

namespace SpaceStation.Simulation
{
    /// <summary>자동화 줄 칸 하나의 종류.</summary>
    public enum AutomationCellKind
    {
        /// <summary>빈자리 (그 칸의 연계 연구가 이 판에 없음 · 판 고리가 연계 칸을 숨김) — 점선 20 %.</summary>
        Empty,
        /// <summary>① 정비 자동화 (RC_Automation 1레벨 연구 — 줄기 레벨 노드와 같은 상태).</summary>
        Research,
        /// <summary>② ~ ④ 자동화 줄 연계 연구 (<see cref="ResearchCategory.Automation"/> — 연계 방패와 같은 상태).</summary>
        Linked,
    }

    /// <summary>자동화 줄 칸 하나. <see cref="ResearchAutomationRow"/>가 갱신마다 같은 객체를 다시 채움.</summary>
    public sealed class ResearchAutomationCell
    {
        /// <summary>0 = ① 정비 자동화 · 1 ~ 3 = ② 정비 규칙 확장 · ③ 자동 수리 · ④ 학습 경로 (연계 연구 목록 순서).</summary>
        public int Index;
        public AutomationCellKind Kind;
        /// <summary>① 레벨 노드 (Research 칸만, 아니면 null).</summary>
        public ResearchLevelNode Level;
        /// <summary>② ~ ④ 연계 방패 상태 (Linked 칸만, 아니면 null).</summary>
        public ResearchLinkedNode Linked;
        /// <summary>칸 아래 조건 그림 = 그 연구 · 효과에 필요한 모듈 (② 자동화 센터 · ③ 정비 공창 · ④ AI 중추, ① · 빈자리 = null).</summary>
        public ModuleData Module;
        /// <summary>그 모듈이 가동 중 (그림 밝게 — 아니면 흐리게 · 칸은 "아직").</summary>
        public bool ModuleRunning;
        /// <summary>켜짐 (① 완료 · 연계 켜짐).</summary>
        public bool Lit;
        /// <summary>지금 바로 시작할 수 있음 (숨쉬기 — 시작 가능 배지와 같은 판정).</summary>
        public bool CanStartNow;
        /// <summary>⑩-1 연구 대기열 차례 (1부터, 0 = 없음) — ① 정비 자동화 · ② ③ 연계 칸도 대기열에 넣을 수 있음.</summary>
        public int Queued;
        /// <summary>⑩-1 이 칸의 연계 연구가 연구 대기열 칸을 주는지 (④ 학습 경로 — <see cref="ResearchStat.ResearchQueueSlots"/>) → 칸 배지 = 담은 수 / 칸 수, 카드 = 대기열 목록.</summary>
        public bool QueueGiver;
    }

    /// <summary>
    /// 연구 화면 ⑨ 자동화 줄 (docs/DESIGN_research_screen.md 2-5 · 사용자 결정 9 "왼쪽 아래 자동화 줄, 늘 보임"): 화살표 칸 넷의 상태. 순수 C# (시험: AutomationSystemTests).
    /// - 분야 = <see cref="ResearchCategory.Automation"/> 하나로 <see cref="ResearchTreeModel"/>을 채워 그대로 씀 → ① = 그 분야 Lv.1 노드 (옛 창 · 줄기와 같은 판정 · 비용 · 까닭),
    ///   ② ~ ④ = 그 분야 연계 연구 (목록 순서 — 연계 방패와 같은 판정, 카드 글 · 시작 · 취소도 연계 방패와 같음).
    /// - 정비 자동화 연구가 이 판에 없으면 줄 없음 (<see cref="Visible"/> = false). 연계 칸이 없거나 숨겨졌으면 (판 고리) 그 칸은 빈자리.
    /// 공통 코드 (main): 판 전용 시스템을 부르지 않음.
    /// </summary>
    public sealed class ResearchAutomationRow
    {
        /// <summary>칸 수 (① 정비 자동화 + 연계 셋).</summary>
        public const int Cells = 4;

        private readonly ResearchAutomationCell[] _cells = new ResearchAutomationCell[Cells];

        public ResearchAutomationRow()
        {
            for (int i = 0; i < Cells; i++)
                _cells[i] = new ResearchAutomationCell { Index = i };
        }

        /// <summary>분야 = 자동화로 채운 모델 (① 카드 글 · 시작 판정 · ② ~ ④ 연계 방패).</summary>
        public ResearchTreeModel Model { get; } = new ResearchTreeModel();

        /// <summary>이 판에 정비 자동화 연구가 있음 (없으면 줄을 그리지 않음).</summary>
        public bool Visible => Model.Data != null;

        /// <summary>① 정비 자동화를 마쳤는지 (① 고정 카드 = 자동화 설정).</summary>
        public bool AutomationDone => Model.Data != null && Model.Level >= Model.MaxLevel && Model.MaxLevel > 0;

        public ResearchAutomationCell Cell(int index) => index >= 0 && index < Cells ? _cells[index] : null;

        /// <summary>지금 바로 시작할 수 있는 칸 수.</summary>
        public int StartableCount
        {
            get
            {
                int n = 0;
                foreach (var c in _cells)
                    if (c.CanStartNow)
                        n++;
                return n;
            }
        }

        /// <summary>지금 상태로 다시 채움 (0.25초마다 — 같은 객체를 다시 씀).</summary>
        public void Refresh(StationSimulation sim, bool usePoint = false)
        {
            Model.Refresh(sim, ResearchCategory.Automation, usePoint);
            var first = _cells[0];
            var level = Model.Node(1);
            bool has = Model.Data != null && level != null && level.Data != null;
            first.Kind = has ? AutomationCellKind.Research : AutomationCellKind.Empty;
            first.Level = has ? level : null;
            first.Linked = null;
            first.Module = null;
            first.ModuleRunning = false;
            first.Lit = has && level.State == ResearchNodeState.Lit;
            first.CanStartNow = has && level.CanStartNow;
            first.Queued = has ? level.Queued : 0;
            first.QueueGiver = false;
            var ex = sim?.ResearchExpansion;
            for (int i = 1; i < Cells; i++)
            {
                var cell = _cells[i];
                var node = Model.Linked.Node(i - 1);
                cell.Kind = node != null ? AutomationCellKind.Linked : AutomationCellKind.Empty;
                cell.Level = null;
                cell.Linked = node;
                cell.Module = node != null && ResearchExpansionSystem.NeedsModule(node.Linked) ? node.Linked.RequiredModule : null;
                cell.ModuleRunning = cell.Module != null && ex != null && ex.HasModule(node.Linked);
                cell.Lit = node != null && node.State == LinkedNodeState.Active;
                cell.CanStartNow = node != null && node.CanStartNow;
                cell.Queued = node != null ? node.Queued : 0;
                cell.QueueGiver = node != null && GivesQueue(node.Linked);
            }
        }

        /// <summary>⑩-1 그 연계 연구가 연구 대기열 칸을 주는지 (효과에 <see cref="ResearchStat.ResearchQueueSlots"/> &gt; 0).</summary>
        public static bool GivesQueue(LinkedResearchData linked)
        {
            if (linked == null || linked.Level == null)
                return false;
            foreach (var m in linked.Level.Modifiers)
                if (m.Stat == ResearchStat.ResearchQueueSlots && m.Value > 0.5f)
                    return true;
            return false;
        }
    }
}
