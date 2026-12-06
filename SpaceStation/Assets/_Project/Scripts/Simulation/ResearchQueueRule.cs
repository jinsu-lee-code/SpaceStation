using System;
using System.Collections.Generic;
using SpaceStation.Data;

namespace SpaceStation.Simulation
{
    /// <summary>연구 대기열 한 칸의 종류 (일반 연구소 슬롯을 쓰는 연구 셋 — 레시피 해금 연구는 레시피 슬롯이 따로라 넣지 않음).</summary>
    public enum ResearchQueueKind
    {
        /// <summary>분야 레벨 연구 (줄기 노드 · 자동화 줄 ① 정비 자동화).</summary>
        Level,
        /// <summary>연계 연구 (연계 방패 · 자동화 줄 ② ~ ④).</summary>
        Linked,
        /// <summary>통합 연구 (다리) 한 단계.</summary>
        Bridge,
    }

    /// <summary>
    /// 연구 대기열 한 칸 (또는 넣을 대상): 분야 레벨 (목표 레벨) · 연계 연구 · 통합 연구 (단계). default = 빈 칸 (<see cref="IsValid"/> = false).
    /// 세이브는 에셋 이름 + 단계로 (<see cref="AutomationSystem"/> 상태).
    /// </summary>
    public readonly struct ResearchQueueEntry
    {
        public readonly ResearchQueueKind Kind;
        public readonly ResearchCategoryData Category;
        public readonly LinkedResearchData Linked;
        public readonly BridgeResearchData Bridge;
        /// <summary>레벨 = 목표 레벨 (1 ~), 다리 = 단계 (1 · 2), 연계 = 0.</summary>
        public readonly int Step;

        private ResearchQueueEntry(ResearchQueueKind kind, ResearchCategoryData category, LinkedResearchData linked, BridgeResearchData bridge, int step)
        {
            Kind = kind;
            Category = category;
            Linked = linked;
            Bridge = bridge;
            Step = step;
        }

        public static ResearchQueueEntry ForLevel(ResearchCategoryData category, int level) => new ResearchQueueEntry(ResearchQueueKind.Level, category, null, null, level);
        public static ResearchQueueEntry ForLinked(LinkedResearchData linked) => new ResearchQueueEntry(ResearchQueueKind.Linked, null, linked, null, 0);
        public static ResearchQueueEntry ForBridge(BridgeResearchData bridge, int tier) => new ResearchQueueEntry(ResearchQueueKind.Bridge, null, null, bridge, tier);

        /// <summary>대상이 있음 (레벨 = 분야 + 레벨 1 이상, 다리 = 다리 + 단계 1 이상).</summary>
        public bool IsValid
        {
            get
            {
                switch (Kind)
                {
                    case ResearchQueueKind.Level: return Category != null && Step >= 1;
                    case ResearchQueueKind.Linked: return Linked != null;
                    case ResearchQueueKind.Bridge: return Bridge != null && Step >= 1;
                    default: return false;
                }
            }
        }

        public bool Same(ResearchQueueEntry other)
            => Kind == other.Kind && Step == other.Step && ReferenceEquals(Category, other.Category) && ReferenceEquals(Linked, other.Linked) && ReferenceEquals(Bridge, other.Bridge);

        /// <summary>화면 이름: "생산 Lv.4" · "탐광" · "원거리 채굴 2차".</summary>
        public string DisplayName
        {
            get
            {
                switch (Kind)
                {
                    case ResearchQueueKind.Level: return Category != null ? $"{Category.DisplayName} Lv.{Step}" : "";
                    case ResearchQueueKind.Linked: return Linked != null ? Linked.DisplayName : "";
                    case ResearchQueueKind.Bridge: return Bridge != null ? $"{Bridge.DisplayName} {Step}차" : "";
                    default: return "";
                }
            }
        }

        /// <summary>세이브 이름 (에셋 이름).</summary>
        internal string AssetName
            => Kind == ResearchQueueKind.Level ? (Category != null ? Category.name : "")
             : Kind == ResearchQueueKind.Linked ? (Linked != null ? Linked.name : "")
             : Bridge != null ? Bridge.name : "";
    }

    /// <summary>대기열에 넣을 수 있는지 (<see cref="ResearchQueueRule.CanAdd"/>).</summary>
    public enum ResearchQueueAdd
    {
        Ok,
        /// <summary>대기열을 아직 익히지 않음 (학습 경로 전).</summary>
        NotLearned,
        /// <summary>칸이 가득 참.</summary>
        Full,
        AlreadyQueued,
        /// <summary>이미 마침.</summary>
        Done,
        /// <summary>지금 연구 중 (손으로 시작함).</summary>
        Running,
        /// <summary>앞 레벨 · 앞 단계가 연구 중도 대기열에도 없음 (차례대로만 넣음).</summary>
        NotNext,
        /// <summary>이 판에 없음 · 준비 중 · 이웃이 아닌 다리 · 연구가 닫힘.</summary>
        Unavailable,
    }

    /// <summary>대기열이 마지막 검사에서 무엇을 기다렸는지.</summary>
    public enum ResearchQueueWait
    {
        /// <summary>기다리지 않음 (비었음 · 이번에 시작함).</summary>
        None,
        /// <summary>처리 모듈 (AI 중추)이 가동 중이 아님 — 칸은 남고 돌지 않음.</summary>
        Paused,
        /// <summary>빈 연구소 없음 (연구소가 비면 시작).</summary>
        Slot,
        /// <summary>맨 앞 차례가 자원을 모으는 중 (자원 보호선 · 부족) — 뒤 칸도 기다림.</summary>
        Resources,
        /// <summary>남은 칸이 모두 조건 (등급 · 인구 · 앞 레벨 · 모듈 · 분야 레벨)을 기다림.</summary>
        Blocked,
        /// <summary>판 고리가 연구를 닫음.</summary>
        Closed,
    }

    /// <summary>
    /// 연구 화면 ⑩-1 연구 대기열 (docs/DESIGN_research_screen.md 2-6 "연구 대기열 — 연구 몫 = 학습 경로: 대기열 3칸, AI 중추 가동 중일 때만 돎" · SPLIT 3-1 U2 · U3, 2026-11-30):
    /// 자동화 규칙 하나 (<see cref="AutomationSystem"/>의 규칙 목록 끝). 플레이어가 고른 연구를 순서대로 담아 두면, 일반 연구소 슬롯이 빌 때 앞에서부터 저절로 시작.
    /// - 칸 수 = 연구 효과 <see cref="ResearchEffects.ResearchQueueSlots"/> (학습 경로 3 — 해 봄형 + 처리 모듈 AI 중추라 AI 중추가 가동 중일 때만 들어옴).
    ///   AI 중추가 멈추면 담아 둔 칸은 그대로 남고 돌지 않음 (<see cref="ResearchQueueWait.Paused"/>), 넣고 빼기는 익힌 칸 수 (<see cref="LearnedSlots"/>)까지 그대로 됨.
    /// - 넣기: 레벨 = 그 분야의 다음 차례 레벨 (마친 · 연구 중 · 이미 담은 레벨 다음 — <see cref="QueueableLevel"/>), 다리 = 다음 차례 단계, 연계 = 끝나지 않은 것.
    ///   조건 (등급 · 인구 · 분야 레벨 · 모듈)은 넣을 때 묻지 않음 (미리 계획 — 그 칸은 조건이 될 때까지 건너뜀). 빼면 그 분야 · 다리의 뒤 레벨 · 뒤 단계도 함께 빠짐.
    /// - 시작 (검사 1초마다 · 자동화 단계 = 연구 · 연구 확장 틱 뒤): 앞에서부터 — 조건이 안 되는 칸은 건너뛰고 (남김), 시작할 수 있는 칸은
    ///   시작 비용을 낸 뒤에도 자원 보호선 (정비 규칙과 같은 선 <see cref="MaintenanceAutomation.ReserveRatio"/>) 위일 때만 시작 — 아니면 그 칸 몫을 모으며 기다림
    ///   (뒤 칸도 기다림, 자동 수리와 같은 순서 규칙). 손으로 누르는 시작과 같은 명령 (<see cref="StationSimulation.TryStartResearch"/> · <see cref="ResearchExpansionSystem.TryStart(LinkedResearchData)"/> ·
    ///   <see cref="ResearchExpansionSystem.TryStart(BridgeResearchData)"/>), 연구 포인트 할인은 쓰지 않음.
    /// - 손으로 시작했거나 마친 칸 · 이 판에 없는 칸은 저절로 빠짐.
    /// - 끈 상태 (대기열을 익히지 않음 · 비었음): 아무것도 하지 않음 · 세이브 칸 없음 → 게임 결과 · 세이브 그대로 (시험 ResearchQueueTests).
    /// 공통 코드 (main): 판 전용 시스템을 부르지 않음.
    /// </summary>
    public sealed class ResearchQueueRule : AutomationRule
    {
        private enum CheckResult
        {
            /// <summary>시작할 수 있음 (자원은 보호선 검사에서 — 모자라면 기다림).</summary>
            Ready,
            /// <summary>조건을 기다림 (건너뜀).</summary>
            Blocked,
            /// <summary>빈 연구소 없음.</summary>
            NoSlot,
            /// <summary>마침 · 연구 중 · 이 판에 없음 → 뺌.</summary>
            Gone,
        }

        private readonly AutomationSystem _owner;
        private readonly List<ResearchQueueEntry> _entries = new List<ResearchQueueEntry>(4);
        private float _timer;

        internal ResearchQueueRule(AutomationSystem owner)
        {
            _owner = owner;
        }

        public override string Name => "연구 대기열";

        /// <summary>담아 둔 칸 (앞 = 먼저 시작).</summary>
        public IReadOnlyList<ResearchQueueEntry> Entries => _entries;
        public int Count => _entries.Count;

        /// <summary>지금 도는 칸 수 = 연구 효과 (학습 경로가 켜지고 AI 중추가 가동 중일 때만 — 아니면 0).</summary>
        public int Slots => _owner.Sim != null ? _owner.Sim.Effects.ResearchQueueSlots : 0;

        /// <summary>
        /// 익힌 칸 수 = 지금 효과와 마친 연계 연구의 값 (<see cref="ResearchStat.ResearchQueueSlots"/>) 가운데 큰 것 — AI 중추가 멈춰도 칸 (넣고 빼기)은 남음.
        /// </summary>
        public int LearnedSlots
        {
            get
            {
                int best = Slots;
                var ex = _owner.Sim?.ResearchExpansion;
                var linked = ex?.Linked;
                if (linked == null)
                    return best;
                for (int i = 0; i < linked.Count; i++)
                {
                    var l = linked[i];
                    if (l == null || l.Level == null || !ex.IsDone(l))
                        continue;
                    foreach (var m in l.Level.Modifiers)
                        if (m.Stat == ResearchStat.ResearchQueueSlots)
                            best = Math.Max(best, (int)Math.Round(m.Value));
                }
                return Math.Max(0, best);
            }
        }

        /// <summary>대기열을 익힘 (칸이 하나라도 있음).</summary>
        public bool Learned => LearnedSlots > 0;
        /// <summary>지금 돌 수 있음 (처리 모듈 가동 중).</summary>
        public bool Active => Slots > 0;
        public override bool Running => Active && _entries.Count > 0;

        /// <summary>마지막 검사에서 기다린 것 · 그 칸 번호 (0부터, 없으면 -1) · 모으는 자원 · 더 필요한 양.</summary>
        public ResearchQueueWait Wait { get; private set; }
        public int WaitIndex { get; private set; } = -1;
        public ResourceType WaitingResource { get; private set; }
        public float WaitingShortfall { get; private set; }

        /// <summary>지금까지 저절로 시작한 수 (세이브됨).</summary>
        public int StartedCount { get; internal set; }

        /// <summary>대기열이 연구 하나를 시작함 (화면 연출 · 알림).</summary>
        public event Action<ResearchQueueEntry> Started;

        // ---------------- 넣기 · 빼기 ----------------

        /// <summary>그 칸의 차례 (0부터, 없으면 -1).</summary>
        public int IndexOf(ResearchQueueEntry entry)
        {
            if (!entry.IsValid)
                return -1;
            for (int i = 0; i < _entries.Count; i++)
                if (_entries[i].Same(entry))
                    return i;
            return -1;
        }

        /// <summary>그 분야에서 다음에 넣을 수 있는 레벨 (마친 · 연구 중 · 이미 담은 레벨 다음, 없으면 0).</summary>
        public int QueueableLevel(ResearchCategoryData category)
        {
            var research = _owner.Sim?.Research;
            if (category == null || research == null || research.Find(category.Category) != category)
                return 0;
            int next = research.GetLevel(category) + 1;
            var project = research.GetProject(category);
            if (project != null && project.TargetLevel >= next)
                next = project.TargetLevel + 1;
            while (IndexOf(ResearchQueueEntry.ForLevel(category, next)) >= 0)
                next++;
            return next <= category.MaxLevel && category.GetLevel(next) != null ? next : 0;
        }

        /// <summary>그 다리에서 다음에 넣을 수 있는 단계 (없으면 0).</summary>
        public int QueueableTier(BridgeResearchData bridge)
        {
            var ex = _owner.Sim?.ResearchExpansion;
            if (bridge == null || ex == null)
                return 0;
            int next = ex.NextTier(bridge);
            var project = ex.ProjectOf(bridge);
            if (project != null && project.Tier >= next)
                next = project.Tier + 1;
            while (IndexOf(ResearchQueueEntry.ForBridge(bridge, next)) >= 0)
                next++;
            return next <= bridge.TierCount ? next : 0;
        }

        /// <summary>그 다리에서 대기열에 담긴 단계 (가장 앞 차례, 없으면 0).</summary>
        public int QueuedTier(BridgeResearchData bridge)
        {
            if (bridge == null)
                return 0;
            for (int i = 0; i < _entries.Count; i++)
                if (_entries[i].Kind == ResearchQueueKind.Bridge && ReferenceEquals(_entries[i].Bridge, bridge))
                    return _entries[i].Step;
            return 0;
        }

        /// <summary>넣을 수 있는지 (조건 — 등급 · 인구 · 모듈 — 은 묻지 않음: 그 칸은 조건이 될 때까지 건너뜀).</summary>
        public ResearchQueueAdd CanAdd(ResearchQueueEntry entry)
        {
            var sim = _owner.Sim;
            if (!entry.IsValid || sim == null)
                return ResearchQueueAdd.Unavailable;
            int learned = LearnedSlots;
            if (learned <= 0)
                return ResearchQueueAdd.NotLearned;
            if (IndexOf(entry) >= 0)
                return ResearchQueueAdd.AlreadyQueued;
            if (!sim.Research.IsOpen)
                return ResearchQueueAdd.Unavailable;
            var research = sim.Research;
            var ex = sim.ResearchExpansion;
            switch (entry.Kind)
            {
                case ResearchQueueKind.Level:
                {
                    var c = entry.Category;
                    if (research.Find(c.Category) != c || c.GetLevel(entry.Step) == null)
                        return ResearchQueueAdd.Unavailable;
                    if (entry.Step <= research.GetLevel(c))
                        return ResearchQueueAdd.Done;
                    var project = research.GetProject(c);
                    if (project != null && project.TargetLevel == entry.Step)
                        return ResearchQueueAdd.Running;
                    if (entry.Step != QueueableLevel(c))
                        return ResearchQueueAdd.NotNext;
                    break;
                }
                case ResearchQueueKind.Linked:
                {
                    var l = entry.Linked;
                    if (ex == null || !Contains(ex.Linked, l) || l.ComingSoon || l.Level == null || research.Find(l.Category) == null)
                        return ResearchQueueAdd.Unavailable;
                    if (ex.IsDone(l))
                        return ResearchQueueAdd.Done;
                    if (ex.ProjectOf(l) != null)
                        return ResearchQueueAdd.Running;
                    break;
                }
                default:
                {
                    var b = entry.Bridge;
                    if (ex == null || !Contains(ex.Bridges, b) || !ResearchOctahedron.Default.AreNeighbors(b.A, b.B) || entry.Step > b.TierCount)
                        return ResearchQueueAdd.Unavailable;
                    if (entry.Step <= ex.StageOf(b))
                        return ResearchQueueAdd.Done;
                    var project = ex.ProjectOf(b);
                    if (project != null && project.Tier == entry.Step)
                        return ResearchQueueAdd.Running;
                    if (entry.Step != QueueableTier(b))
                        return ResearchQueueAdd.NotNext;
                    break;
                }
            }
            return _entries.Count >= learned ? ResearchQueueAdd.Full : ResearchQueueAdd.Ok;
        }

        /// <summary>대기열 끝에 넣음.</summary>
        public ResearchQueueAdd Add(ResearchQueueEntry entry)
        {
            var result = CanAdd(entry);
            if (result == ResearchQueueAdd.Ok)
                _entries.Add(entry);
            return result;
        }

        /// <summary>뺌 — 그 분야 · 다리의 뒤 레벨 · 뒤 단계도 함께 (앞이 빠지면 이어서 시작할 수 없음). 반환 = 뺐는지.</summary>
        public bool Remove(ResearchQueueEntry entry)
        {
            int index = IndexOf(entry);
            if (index < 0)
                return false;
            _entries.RemoveAt(index);
            for (int i = _entries.Count - 1; i >= 0; i--)
            {
                var e = _entries[i];
                bool after = e.Kind == entry.Kind && e.Step > entry.Step
                    && (entry.Kind == ResearchQueueKind.Level ? ReferenceEquals(e.Category, entry.Category)
                        : entry.Kind == ResearchQueueKind.Bridge && ReferenceEquals(e.Bridge, entry.Bridge));
                if (after)
                    _entries.RemoveAt(i);
            }
            if (_entries.Count == 0)
                ClearWait();
            return true;
        }

        /// <summary>모두 뺌.</summary>
        public void Clear()
        {
            _entries.Clear();
            ClearWait();
        }

        /// <summary>그 칸의 차례 (1부터, 없으면 0) — 화면 노드 배지.</summary>
        public static int OrderOf(StationSimulation sim, ResearchQueueEntry entry)
        {
            var q = sim?.AutomationRules?.ResearchQueue;
            return q != null ? q.IndexOf(entry) + 1 : 0;
        }

        // ---------------- 틱 ----------------

        internal void Tick(float dt)
        {
            if (_entries.Count == 0)
            {
                ClearWait();
                _timer = 0f;
                return; // 끈 상태 = 아무것도 하지 않음
            }
            Prune();
            if (_entries.Count == 0)
            {
                ClearWait();
                return;
            }
            if (!Active)
            {
                SetWait(ResearchQueueWait.Paused, -1);
                _timer = 0f;
                return;
            }
            _timer += dt;
            if (_timer < AutomationSystem.CheckSeconds)
                return;
            _timer = 0f;
            var sim = _owner.Sim;
            var research = sim.Research;
            if (!research.IsOpen)
            {
                SetWait(ResearchQueueWait.Closed, -1);
                return;
            }
            bool wasWaiting = Wait == ResearchQueueWait.Resources;
            var wait = ResearchQueueWait.None;
            int waitIndex = -1;
            for (int i = 0; i < _entries.Count;)
            {
                if (!research.HasFreeSlot)
                {
                    wait = ResearchQueueWait.Slot;
                    break;
                }
                var e = _entries[i];
                var check = Check(e);
                if (check == CheckResult.Gone)
                {
                    _entries.RemoveAt(i);
                    continue;
                }
                if (check == CheckResult.NoSlot)
                {
                    wait = ResearchQueueWait.Slot;
                    break;
                }
                if (check == CheckResult.Blocked)
                {
                    i++;
                    continue; // 조건을 기다리는 칸은 건너뜀 (남김)
                }
                if (!_owner.KeepsReserve(CostOf(e), out var blocked, out float shortfall))
                {
                    wait = ResearchQueueWait.Resources;
                    waitIndex = i;
                    WaitingResource = blocked;
                    WaitingShortfall = shortfall;
                    if (!wasWaiting)
                        sim.Report($"연구 대기열 대기: {e.DisplayName} · {AutomationSystem.WaitLine(_owner.Maintenance, blocked, shortfall, "시작")}", false);
                    break; // 그 칸 몫을 모음 (뒤 칸도 기다림 — 자동 수리와 같은 순서 규칙)
                }
                if (Start(e))
                {
                    _entries.RemoveAt(i);
                    StartedCount++;
                    Started?.Invoke(e);
                    continue;
                }
                i++; // 시작이 안 됨 (드묾) → 다음 칸
            }
            if (wait == ResearchQueueWait.None && _entries.Count > 0)
                wait = ResearchQueueWait.Blocked; // 끝까지 봤는데 남은 칸 = 모두 조건을 기다림
            SetWait(wait, waitIndex);
        }

        private void SetWait(ResearchQueueWait wait, int index)
        {
            Wait = wait;
            WaitIndex = wait == ResearchQueueWait.Resources ? index : -1;
            if (wait != ResearchQueueWait.Resources)
                WaitingShortfall = 0f;
        }

        private void ClearWait() => SetWait(ResearchQueueWait.None, -1);

        /// <summary>마친 · 손으로 시작한 · 이 판에 없는 칸을 뺌.</summary>
        private void Prune()
        {
            for (int i = _entries.Count - 1; i >= 0; i--)
                if (Fulfilled(_entries[i]))
                    _entries.RemoveAt(i);
        }

        private bool Fulfilled(ResearchQueueEntry e)
        {
            var sim = _owner.Sim;
            var research = sim.Research;
            var ex = sim.ResearchExpansion;
            switch (e.Kind)
            {
                case ResearchQueueKind.Level:
                {
                    var c = e.Category;
                    if (research.Find(c.Category) != c || e.Step > c.MaxLevel || e.Step <= research.GetLevel(c))
                        return true;
                    var project = research.GetProject(c);
                    return project != null && project.TargetLevel == e.Step;
                }
                case ResearchQueueKind.Linked:
                {
                    var l = e.Linked;
                    return ex == null || !Contains(ex.Linked, l) || l.ComingSoon || ex.IsDone(l) || ex.ProjectOf(l) != null;
                }
                default:
                {
                    var b = e.Bridge;
                    if (ex == null || !Contains(ex.Bridges, b) || e.Step > b.TierCount || e.Step <= ex.StageOf(b))
                        return true;
                    var project = ex.ProjectOf(b);
                    return project != null && project.Tier == e.Step;
                }
            }
        }

        private CheckResult Check(ResearchQueueEntry e)
        {
            var sim = _owner.Sim;
            var research = sim.Research;
            var ex = sim.ResearchExpansion;
            switch (e.Kind)
            {
                case ResearchQueueKind.Level:
                {
                    if (e.Step != research.GetLevel(e.Category) + 1)
                        return CheckResult.Blocked; // 앞 레벨이 남음 (연구 중 · 대기열 앞)
                    switch (sim.CanStartResearch(e.Category))
                    {
                        case ResearchStartResult.Ok:
                        case ResearchStartResult.InsufficientResources:
                            return CheckResult.Ready;
                        case ResearchStartResult.NoFreeLab:
                            return CheckResult.NoSlot;
                        case ResearchStartResult.MaxLevel:
                        case ResearchStartResult.Unknown:
                            return CheckResult.Gone;
                        default: // 연구 중 · 등급 · 인구 · 판 고리
                            return CheckResult.Blocked;
                    }
                }
                case ResearchQueueKind.Linked:
                    switch (ex.CanStart(e.Linked))
                    {
                        case ExpansionStartResult.Ok:
                        case ExpansionStartResult.InsufficientResources:
                            return CheckResult.Ready;
                        case ExpansionStartResult.NoFreeSlot:
                            return CheckResult.NoSlot;
                        case ExpansionStartResult.LevelTooLow:
                        case ExpansionStartResult.ModuleMissing:
                        case ExpansionStartResult.PreviousTierMissing: // ⑩-8 선행 연계 연구 전 (조건 기다림)
                            return CheckResult.Blocked;
                        default: // 마침 · 연구 중 · 준비 중 · 이 판에 없는 분야
                            return CheckResult.Gone;
                    }
                default:
                    if (e.Step != ex.NextTier(e.Bridge))
                        return CheckResult.Blocked; // 앞 단계가 남음
                    switch (ex.CanStart(e.Bridge, e.Step))
                    {
                        case ExpansionStartResult.Ok:
                        case ExpansionStartResult.InsufficientResources:
                            return CheckResult.Ready;
                        case ExpansionStartResult.NoFreeSlot:
                            return CheckResult.NoSlot;
                        case ExpansionStartResult.AlreadyDone:
                        case ExpansionStartResult.Unknown:
                            return CheckResult.Gone;
                        default: // 두 분야 레벨 · 앞 단계 · 다른 단계 연구 중
                            return CheckResult.Blocked;
                    }
            }
        }

        private List<ResourceAmount> CostOf(ResearchQueueEntry e)
        {
            var sim = _owner.Sim;
            switch (e.Kind)
            {
                case ResearchQueueKind.Level: return sim.GetResearchStartCost(e.Category, false);
                case ResearchQueueKind.Linked: return sim.ResearchExpansion.StartCost(e.Linked);
                default: return sim.ResearchExpansion.StartCost(e.Bridge, e.Step);
            }
        }

        /// <summary>손으로 누르는 시작과 같은 명령 (연구 포인트 없이). 레벨 연구는 시작 알림이 따로 없어 여기서 한 줄 (연계 · 다리는 그 명령이 알림).</summary>
        private bool Start(ResearchQueueEntry e)
        {
            var sim = _owner.Sim;
            switch (e.Kind)
            {
                case ResearchQueueKind.Level:
                    if (sim.TryStartResearch(e.Category, false) != ResearchStartResult.Ok)
                        return false;
                    sim.Report($"연구 대기열: {e.DisplayName} 시작", true);
                    return true;
                case ResearchQueueKind.Linked:
                    return sim.ResearchExpansion.TryStart(e.Linked) == ExpansionStartResult.Ok;
                default:
                    return sim.ResearchExpansion.NextTier(e.Bridge) == e.Step && sim.ResearchExpansion.TryStart(e.Bridge) == ExpansionStartResult.Ok;
            }
        }

        private static bool Contains<T>(IReadOnlyList<T> list, T item) where T : class
        {
            if (list == null || item == null)
                return false;
            for (int i = 0; i < list.Count; i++)
                if (ReferenceEquals(list[i], item))
                    return true;
            return false;
        }

        // ---------------- 세이브 (AutomationSystem 상태 안) ----------------

        /// <summary>세이브 칸 (에셋 이름 + 단계).</summary>
        [Serializable]
        internal sealed class EntryState
        {
            public int Kind;
            public string Name;
            public int Step;
        }

        internal void CaptureTo(List<EntryState> list)
        {
            foreach (var e in _entries)
                list.Add(new EntryState { Kind = (int)e.Kind, Name = e.AssetName, Step = e.Step });
        }

        /// <summary>복원: 이름으로 찾음 (이 판에 없는 것 · 빈 이름은 버림). 옛 세이브 (칸 없음) = 빈 대기열.</summary>
        internal void RestoreFrom(List<EntryState> list, int started)
        {
            _entries.Clear();
            ClearWait();
            StartedCount = Math.Max(0, started);
            var sim = _owner.Sim;
            if (list == null || sim == null)
                return;
            var ex = sim.ResearchExpansion;
            foreach (var s in list)
            {
                if (s == null || string.IsNullOrEmpty(s.Name))
                    continue;
                ResearchQueueEntry entry = default;
                switch ((ResearchQueueKind)s.Kind)
                {
                    case ResearchQueueKind.Level:
                        foreach (var c in sim.Research.Categories)
                            if (c != null && c.name == s.Name)
                                entry = ResearchQueueEntry.ForLevel(c, s.Step);
                        break;
                    case ResearchQueueKind.Linked:
                        if (ex != null)
                            foreach (var l in ex.Linked)
                                if (l != null && l.name == s.Name)
                                    entry = ResearchQueueEntry.ForLinked(l);
                        break;
                    case ResearchQueueKind.Bridge:
                        if (ex != null)
                            foreach (var b in ex.Bridges)
                                if (b != null && b.name == s.Name)
                                    entry = ResearchQueueEntry.ForBridge(b, s.Step);
                        break;
                }
                if (entry.IsValid && IndexOf(entry) < 0)
                    _entries.Add(entry);
            }
        }
    }
}
