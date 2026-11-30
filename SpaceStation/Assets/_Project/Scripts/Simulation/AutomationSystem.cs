using System;
using System.Collections.Generic;
using SpaceStation.Core;
using SpaceStation.Data;
using UnityEngine;

namespace SpaceStation.Simulation
{
    /// <summary>자동화 규칙 하나 (연구 화면 ⑨, SPLIT 3-1 U3 "규칙 기반 자동" — 플레이어가 기준을 정하면 그대로 처리).</summary>
    public abstract class AutomationRule
    {
        /// <summary>화면 이름 (짧게).</summary>
        public abstract string Name { get; }
        /// <summary>지금 도는지 (칸 · 연구 · 모듈 · 켬이 모두 됨).</summary>
        public abstract bool Running { get; }
    }

    /// <summary>
    /// 정비 규칙 (칸 1 · 모든 모듈) = 지금 정비 자동화 (<see cref="MaintenanceAutomation"/>) 그대로 — 코드 · 세이브 (<see cref="AutomationState"/>)를 바꾸지 않고 감쌈.
    /// 정비 자동화 연구 (RC_Automation, 자동화 줄 ①)를 마치면 돎.
    /// </summary>
    public sealed class MaintenanceRule : AutomationRule
    {
        internal MaintenanceRule(MaintenanceAutomation automation)
        {
            Automation = automation;
        }

        public MaintenanceAutomation Automation { get; }
        public override string Name => "정비 규칙";
        public override bool Running => Automation.Unlocked && (Automation.AutoMaintain || Automation.AutoRebuild);
    }

    /// <summary>
    /// 정비 규칙 확장 칸 하나 (칸 2 · 3, 자동화 줄 ② — 설계 2-5 "정비 규칙 1 → 3 (모듈 분류마다 다른 기준)"): 고른 모듈 분류는 정비 규칙 1의 기준 대신 이 칸의 기준.
    /// 켜기 · 재건축 · 자원 보호선은 정비 규칙 1과 같은 것을 씀 (기준만 다름). 칸이 없어지면 (자동화 센터를 잃음) 고른 것은 남긴 채 멈춤.
    /// </summary>
    public sealed class MaintenanceCategoryRule : AutomationRule
    {
        private readonly AutomationSystem _owner;
        private float _threshold = MaintenanceAutomation.DefaultThreshold;

        internal MaintenanceCategoryRule(AutomationSystem owner, int slot)
        {
            _owner = owner;
            Slot = slot;
        }

        /// <summary>칸 번호 (2 · 3 — 정비 규칙 1 다음).</summary>
        public int Slot { get; }
        /// <summary>모듈 분류를 골랐는지 (false = 빈 칸).</summary>
        public bool Enabled { get; private set; }
        public ModuleCategory Category { get; private set; }

        /// <summary>기준 % (정비 규칙 1과 같은 30 ~ 90).</summary>
        public float Threshold
        {
            get => _threshold;
            set
            {
                _threshold = Math.Max(MaintenanceAutomation.MinThreshold, Math.Min(MaintenanceAutomation.MaxThreshold, value));
                _owner.RefreshRules();
            }
        }

        /// <summary>정비 규칙 확장이 이 칸을 열었는지 (<see cref="AutomationSystem.RuleSlots"/>).</summary>
        public bool HasSlot => _owner.RuleSlots >= Slot;

        public override string Name => Enabled ? $"{Category.DisplayName()} 모듈" : "빈 칸";
        public override bool Running => Enabled && HasSlot && _owner.Maintenance.Unlocked;

        internal void Set(bool enabled, ModuleCategory category)
        {
            Enabled = enabled;
            Category = category;
        }

        internal void SetThresholdRaw(float value)
            => _threshold = Math.Max(MaintenanceAutomation.MinThreshold, Math.Min(MaintenanceAutomation.MaxThreshold, value));
    }

    /// <summary>
    /// 자동 수리 (자동화 줄 ③ — 설계 2-5 "파손이 나면 수리 대기열에 저절로 등록 (보호선 지킴)"): 걸리지 않은 파손을 급한 순서 (파괴까지 남은 시간)로
    /// 수리 명령 (<see cref="StationSimulation.TryRepair"/> — 손으로 누르는 수리와 같은 비용 · 무료 수리권 · 대기열)에 넣음.
    /// 낸 뒤에도 각 자원이 저장 한도 × 자원 보호선 (정비 규칙과 같은 값) 이상 남을 때만 — 못 내면 가장 급한 파손 몫을 모으며 기다림.
    /// 연구 (정비 공창이 가동 중일 때만 효과) 또는 판이 연구 없이 엶 (<see cref="AutomationSystem.AutoRepairGranted"/> — 서사판 M-125를 합친 자리) + 정비 자동화 연구 + 켬 (기본 켬)일 때만 돎.
    /// 보호선을 따지지 않게 (<see cref="AutomationSystem.AutoRepairKeepsReserve"/> = false — 옛 M-125 방식: 못 내는 파손은 건너뛰고 다음)도 할 수 있음 (판이 정함, 기본 지킴).
    /// 연구 화면 ⑩-3 (2026-11-30): 수리 순서 연구가 켜지면 고른 규칙 (<see cref="AutomationSystem.RepairOrder"/>)의 순서로 (연구 전 = 확산 임박 = 위 순서 그대로).
    /// </summary>
    public sealed class AutoRepairRule : AutomationRule
    {
        private readonly AutomationSystem _owner;
        private readonly List<(RepairKey Key, int Order, ModuleInstance Module)> _targets = new List<(RepairKey, int, ModuleInstance)>();
        private readonly List<ResourceAmount> _free = new List<ResourceAmount>();
        private float _timer;

        internal AutoRepairRule(AutomationSystem owner)
        {
            _owner = owner;
        }

        /// <summary>플레이어 켬 · 끔 (기본 켬 — 연구를 마치면 바로 돎).</summary>
        public bool Enabled { get; set; } = true;
        /// <summary>연구 효과가 켜져 있음 (자동 수리 연구 완료 + 정비 공창 가동 중).</summary>
        public bool Researched => _owner.Sim != null && _owner.Sim.Effects.AutoRepair;
        /// <summary>쓸 수 있음 = 연구 효과 또는 판이 연구 없이 엶 (서사판).</summary>
        public bool Available => Researched || _owner.AutoRepairGranted;
        public override string Name => "자동 수리";
        public override bool Running => Available && _owner.Maintenance.Unlocked && Enabled;

        /// <summary>지금까지 대기열에 넣은 수 (세이브됨).</summary>
        public int Count { get; internal set; }
        /// <summary>마지막 검사에서 보호선 때문에 미룬 파손이 있었는지 · 막은 자원 · 더 필요한 양.</summary>
        public bool Waiting { get; private set; }
        public ResourceType WaitingResource { get; private set; }
        public float WaitingShortfall { get; private set; }
        /// <summary>한 번 검사에서 넣은 수 (하나 이상일 때만).</summary>
        public event Action<int> Registered;

        internal void Tick(float dt)
        {
            if (!Running)
            {
                Waiting = false;
                _timer = 0f;
                return;
            }
            _timer += dt;
            if (_timer < AutomationSystem.CheckSeconds)
                return;
            _timer = 0f;
            var sim = _owner.Sim;
            if (sim.Damage.DamagedCount == 0)
            {
                Waiting = false;
                return;
            }
            _targets.Clear();
            var modules = sim.Grid.Modules;
            for (int i = 0; i < modules.Count; i++)
            {
                var m = modules[i];
                if (sim.Damage.TryGetInfo(m, out var info) && !info.IsRepairing && !info.IsQueued && _owner.RepairReaches(m))
                    _targets.Add((_owner.RepairKeyOf(info), i, m)); // 연구 전 = (0, 파괴까지 남은 초, 0) — 방치해도 안 부서지는 것 (무한)은 자연히 마지막
            }
            _targets.Sort((a, b) =>
            {
                int c = a.Key.CompareTo(b.Key); // 연구 전 = 남은 초가 다르면 그 순서, 같으면 그리드 순서 (⑩-3 전 코드와 같은 순서)
                return c != 0 ? c : a.Order.CompareTo(b.Order);
            });
            bool wasWaiting = Waiting;
            Waiting = false;
            int registered = 0;
            foreach (var (_, _, module) in _targets)
            {
                var cost = sim.Supply.FreeRepairs > 0 ? _free : sim.Damage.GetRepairCost(module); // 무료 수리권이 있으면 수리 명령이 그것부터 씀
                if (!_owner.AutoRepairKeepsReserve)
                {
                    // 옛 M-125 방식 (판이 고름): 보호선을 따지지 않고 낼 수 있는 것부터, 못 내는 파손은 건너뜀
                    var free = sim.TryRepair(module);
                    if (free == RepairResult.Started || free == RepairResult.Queued)
                        registered++;
                    continue;
                }
                if (!_owner.KeepsReserve(cost, out var blocked, out float shortfall))
                {
                    Waiting = true;
                    WaitingResource = blocked;
                    WaitingShortfall = shortfall;
                    if (!wasWaiting)
                        sim.Report($"자동 수리 대기: {AutomationSystem.WaitLine(_owner.Maintenance, blocked, shortfall, "수리")}", false);
                    break; // 가장 급한 파손 몫을 모은다 (정비 규칙과 같은 순서 규칙)
                }
                var result = sim.TryRepair(module);
                if (result == RepairResult.Started || result == RepairResult.Queued)
                    registered++;
            }
            if (registered <= 0)
                return;
            Count += registered;
            Registered?.Invoke(registered);
            sim.Report($"자동 수리: 파손 {registered}곳을 수리 대기열에 등록", true);
        }
    }

    /// <summary>
    /// 연구 화면 ⑨ 자동화 규칙 (docs/DESIGN_research_screen.md 2-5 · SPLIT 3-1 구현 원칙 "AutomationSystem 하나 + 규칙 데이터"): 규칙 목록 · 규칙 칸 수 · 닿는 범위 · 처리 속도.
    /// - 규칙 = 정비 규칙 (칸 1, <see cref="MaintenanceRule"/> = 지금 <see cref="MaintenanceAutomation"/> 그대로) · 정비 규칙 확장 칸 둘 (<see cref="MaintenanceCategoryRule"/>) ·
    ///   자동 수리 (<see cref="AutoRepairRule"/>) · ⑩-1 연구 대기열 (<see cref="ResearchQueueRule"/>, 학습 경로 — 2026-11-30: 비었으면 아무것도 안 함).
    /// - 칸 수 (모듈이 정함, U3): 기본 1, 자동화 센터 가동 + 정비 규칙 확장 = 3 (<see cref="ResearchEffects.AutomationRuleSlots"/> — 모듈 가동형 연계 연구라 센터를 잃으면 다시 1).
    /// - 범위 (U3 "반경 / 정거장 전체"): 정비 규칙 1 = 정거장 전체 (지금 그대로). 분류 규칙 · 자동 수리 = 연구 확장 설정의 닿는 거리
    ///   (<see cref="ResearchExpansionConfig.AutomationReach"/>, 0 = 정거장 전체 · 기본) 안 — 그 연구의 필요 모듈 (자동화 센터 · 정비 공창) 둘레, AI 중추
    ///   (<see cref="ResearchExpansionConfig.AutomationHub"/>)가 가동 중이면 정거장 전체.
    /// - 처리 속도: 검사 간격 <see cref="CheckSeconds"/> (= 틱 1초, 더 빠를 수 없음 — 개수 제한도 없음). 모듈이 정하는 처리 속도는 연구 대기열 (⑩)처럼 느린 처리에서.
    /// - 다른 시스템 내부를 고치지 않음 — 부르는 명령: 정비 · 재건축 (<see cref="StationSimulation.TryMaintain"/> · <see cref="StationSimulation.TryRebuild"/>,
    ///   정비 규칙이 부름) · 수리 등록 (<see cref="StationSimulation.TryRepair"/>). 봇도 같은 규칙으로 돎 (같은 틱 단계).
    /// - 틱 자리 = 옛 "automation" 단계 그대로 (화물 뒤 · 합성 앞, 키 = <see cref="TickStepNames.Automation"/>). 규칙 하나일 때 (분류 규칙 · 자동 수리가 돌지 않을 때)
    ///   정비 규칙만 지금 코드 그대로 돌아 결과가 같음 (시험 AutomationSystemTests).
    /// - 세이브: 정비 규칙은 지금 칸 (<see cref="StationState.Automation"/>), 이 시스템 몫 (분류 규칙 · 자동 수리 켬 · 횟수 · ⑩-1 연구 대기열 칸 · 시작 수)은 시스템 상태 — 기본값이면 저장 칸 없음 (= 전과 같은 세이브),
    ///   옛 세이브 = 기본 (규칙 하나 · 자동 수리 켬 · 빈 대기열).
    /// - ⑩-3 수리 순서 (2026-11-30, 수리 순서 연구 = <see cref="ResearchEffects.RepairPriorityRules"/>): 고른 규칙 (<see cref="RepairOrder"/>, 기본 확산 임박)이
    ///   수리 대기열 다음 차례 (<see cref="DamageSystem.QueueKey"/>) · 자동 수리 등록 순서를 정함. 연구 전 = 둘 다 지금 그대로 (대기열 = 들어온 순서). 세이브 = 고른 규칙 · 우선 수리로 고정한 대기
    ///   (기본 규칙 + 고정 없음이면 칸을 JSON에서 떼어 = 전과 같은 글자).
    /// 공통 코드 (main): 판 전용 시스템을 부르지 않음.
    /// </summary>
    public sealed class AutomationSystem : StationSystem
    {
        public const string SystemKey = TickStepNames.Automation;
        /// <summary>정비 규칙 칸 최대 (정비 규칙 1 + 분류 규칙 2).</summary>
        public const int MaxRuleSlots = 3;
        /// <summary>처리 속도 = 검사 간격 (초). 정비 규칙 (<see cref="MaintenanceAutomation"/>)과 같은 1초.</summary>
        public const float CheckSeconds = 1f;

        /// <summary>분류 규칙이 고를 수 있는 모듈 분류 (건설 탭 넷 — 진화 탭은 에셋에 쓰지 않음).</summary>
        public static readonly ModuleCategory[] RuleCategories = { ModuleCategory.Power, ModuleCategory.Life, ModuleCategory.Industry, ModuleCategory.Defense };

        private readonly MaintenanceCategoryRule[] _categoryRules;
        private readonly List<AutomationRule> _rules = new List<AutomationRule>(4);
        private readonly Func<ModuleInstance, float> _thresholdFor;
        private readonly float[] _required = new float[Enum.GetValues(typeof(ResourceType)).Length];
        private readonly List<ModuleInstance> _ruleCenters = new List<ModuleInstance>();
        private readonly List<ModuleInstance> _repairCenters = new List<ModuleInstance>();
        private int _slots = 1;
        private int _reach;
        private bool _wholeStation = true;
        private readonly Func<DamageInfo, RepairKey> _queueKey;
        private RepairOrder _repairOrder;

        public AutomationSystem(MaintenanceAutomation maintenance)
        {
            if (maintenance == null)
                throw new ArgumentNullException(nameof(maintenance));
            Maintenance = maintenance;
            MaintenanceRule = new MaintenanceRule(maintenance);
            _categoryRules = new MaintenanceCategoryRule[MaxRuleSlots - 1];
            for (int i = 0; i < _categoryRules.Length; i++)
                _categoryRules[i] = new MaintenanceCategoryRule(this, i + 2);
            AutoRepair = new AutoRepairRule(this);
            ResearchQueue = new ResearchQueueRule(this);
            _rules.Add(MaintenanceRule);
            _rules.AddRange(_categoryRules);
            _rules.Add(AutoRepair);
            _rules.Add(ResearchQueue); // ⑩-1 (2026-11-30) 규칙 목록 끝
            _thresholdFor = RuleThreshold;
            _queueKey = info => RepairPriority.Key(_repairOrder, info, Sim?.Core); // ⑩-3 수리 대기열 줄 세우기 (연구가 켜졌을 때만 넣음)
        }

        public override string Key => SystemKey;

        /// <summary>정비 규칙 (칸 1) — 지금 정비 자동화 그대로.</summary>
        public MaintenanceAutomation Maintenance { get; }
        public MaintenanceRule MaintenanceRule { get; }
        /// <summary>정비 규칙 확장 칸 (칸 2 · 3).</summary>
        public IReadOnlyList<MaintenanceCategoryRule> CategoryRules => _categoryRules;
        public AutoRepairRule AutoRepair { get; }
        /// <summary>⑩-1 연구 대기열 (학습 경로 — 칸 수 = 연구 효과, AI 중추 가동 중일 때만 돎).</summary>
        public ResearchQueueRule ResearchQueue { get; }
        /// <summary>규칙 목록 (정비 규칙 · 분류 규칙 둘 · 자동 수리 · 연구 대기열).</summary>
        public IReadOnlyList<AutomationRule> Rules => _rules;

        /// <summary>정비 규칙 칸 수 (1 ~ <see cref="MaxRuleSlots"/>): 1 + 정비 규칙 확장 (자동화 센터 가동 중일 때만).</summary>
        public int RuleSlots => Sim != null ? Math.Max(1, Math.Min(MaxRuleSlots, 1 + Sim.Effects.AutomationRuleSlots)) : 1;

        /// <summary>분류 규칙 · 자동 수리가 정거장 전체에 닿는지 (닿는 거리 0 · AI 중추 가동 중).</summary>
        public bool WholeStation
        {
            get
            {
                RefreshScope();
                return _wholeStation;
            }
        }

        /// <summary>닿는 거리 (칸, 0 = 정거장 전체).</summary>
        public int Reach => Sim?.ResearchExpansion != null ? Sim.ResearchExpansion.Config.AutomationReach : 0;

        /// <summary>
        /// 판이 연구 없이 자동 수리를 엶 (기본 false — 타이쿤 = 자동 수리 연구 + 정비 공창). 서사판은 main M-125 고리 (<c>MaintenanceAutomation.AutoRepair</c>)가
        /// 이 칸을 켬 (2026-11-30 결정: M-125 자동 수리를 ⑨ 규칙 하나로 합침). 연 판의 자동 수리는 닿는 거리와 상관없이 정거장 전체 (옛 M-125와 같음).
        /// </summary>
        public bool AutoRepairGranted { get; set; }

        /// <summary>
        /// 자동 수리가 자원 보호선을 지키는지 (기본 true = 설계 2-5 "보호선 지킴"). false = 옛 M-125 방식 (보호선 무시 · 못 내는 파손은 건너뜀) — 판이 예전 그대로를 원할 때만.
        /// </summary>
        public bool AutoRepairKeepsReserve { get; set; } = true;

        // ---------------- ⑩-3 수리 순서 ----------------

        /// <summary>수리 순서 연구 효과가 켜졌는지 (해 봄형 연계 — 익히면 늘 켜짐). 아니면 대기열 = 들어온 순서 · 자동 수리 = 확산 임박 (지금 그대로).</summary>
        public bool RepairRulesOn => Sim != null && Sim.Effects.RepairPriorityRules;

        /// <summary>
        /// 고른 수리 순서 규칙 (기본 = 확산 임박 = 지금 자동 수리 순서). 연구 전에도 값은 남지만 돌지 않음 (고르는 단추는 연구 뒤에만 — 연계 카드 · HUD 파손 목록).
        /// 바꾸면 수리 대기열을 바로 다시 줄 세움.
        /// </summary>
        public RepairOrder RepairOrder
        {
            get => _repairOrder;
            set
            {
                if ((int)value < 0 || (int)value >= RepairPriority.OrderCount)
                    value = RepairOrder.Urgent;
                if (_repairOrder == value)
                    return;
                _repairOrder = value;
                RefreshRules();
                Sim?.Damage.ReorderQueue();
            }
        }

        /// <summary>지금 도는 규칙 (연구 전 = 확산 임박).</summary>
        public RepairOrder ActiveRepairOrder => RepairRulesOn ? _repairOrder : RepairOrder.Urgent;

        /// <summary>다음 규칙으로 (확산 임박 → 코어 가까움 → 거주 먼저 → …).</summary>
        public void CycleRepairOrder() => RepairOrder = RepairPriority.Next(_repairOrder);

        /// <summary>그 파손의 수리 순서 열쇠 (지금 도는 규칙 — 자동 수리 · HUD 목록이 씀).</summary>
        public RepairKey RepairKeyOf(DamageInfo info) => RepairPriority.Key(ActiveRepairOrder, info, Sim?.Core);

        /// <summary>분류 규칙 하나라도 지금 도는지 (정비 규칙 고리 <see cref="MaintenanceAutomation.ThresholdFor"/>를 넣는 때).</summary>
        public bool CategoryRulesRunning
        {
            get
            {
                foreach (var r in _categoryRules)
                    if (r.Running)
                        return true;
                return false;
            }
        }

        public override void Tick(float dt)
        {
            RefreshRules();
            AutoRepair.Tick(dt);   // 파손 먼저 (파괴 · 확산까지 시간이 걸려 있음) — 연구 · 정비 공창 · 켬이 아니면 아무것도 안 함
            Maintenance.Tick(dt);  // 정비 규칙 (지금 코드 그대로)
            ResearchQueue.Tick(dt); // ⑩-1 연구 대기열 (정비 · 수리 뒤 — 같은 보호선을 먼저 지킨 뒤 연구, 비었으면 아무것도 안 함)
        }

        // ---------------- 분류 규칙 (정비 규칙 확장) ----------------

        /// <summary>
        /// 그 칸의 분류를 다음 것으로 (빈 칸 → 생산 → 생활 → 산업 → 방어 → 빈 칸, 다른 칸이 고른 분류는 건너뜀). 칸이 없어도 고를 수 있음 (열리면 바로 돎).
        /// </summary>
        public void CycleCategory(int slot)
        {
            var rule = RuleAt(slot);
            if (rule == null)
                return;
            int start = rule.Enabled ? Array.IndexOf(RuleCategories, rule.Category) + 1 : 0;
            for (int i = start; i < RuleCategories.Length; i++)
            {
                if (!Taken(RuleCategories[i], rule))
                {
                    rule.Set(true, RuleCategories[i]);
                    RefreshRules();
                    return;
                }
            }
            rule.Set(false, default);
            RefreshRules();
        }

        /// <summary>그 칸의 분류를 정함 (null = 빈 칸). 다른 칸이 이미 고른 분류면 false.</summary>
        public bool SetCategory(int slot, ModuleCategory? category)
        {
            var rule = RuleAt(slot);
            if (rule == null)
                return false;
            if (category.HasValue && (Array.IndexOf(RuleCategories, category.Value) < 0 || Taken(category.Value, rule)))
                return false;
            rule.Set(category.HasValue, category ?? default);
            RefreshRules();
            return true;
        }

        /// <summary>칸 번호 (2 · 3)의 분류 규칙 (없으면 null).</summary>
        public MaintenanceCategoryRule RuleAt(int slot)
        {
            int i = slot - 2;
            return i >= 0 && i < _categoryRules.Length ? _categoryRules[i] : null;
        }

        private bool Taken(ModuleCategory category, MaintenanceCategoryRule except)
        {
            foreach (var r in _categoryRules)
                if (r != except && r.Enabled && r.Category == category)
                    return true;
            return false;
        }

        /// <summary>그 모듈에 걸리는 기준 % (분류 규칙이 닿으면 그 칸 · 아니면 정비 규칙 1).</summary>
        public float ThresholdOf(ModuleInstance module) => RuleThreshold(module);

        /// <summary>그 모듈에 걸리는 규칙 칸 (1 = 정비 규칙 1, 2 · 3 = 분류 규칙).</summary>
        public int RuleSlotOf(ModuleInstance module)
        {
            var rule = RuleFor(module);
            return rule != null ? rule.Slot : 1;
        }

        private float RuleThreshold(ModuleInstance module)
        {
            var rule = RuleFor(module);
            return rule != null ? rule.Threshold : Maintenance.Threshold;
        }

        private MaintenanceCategoryRule RuleFor(ModuleInstance module)
        {
            var data = module != null ? module.Data : null;
            if (data == null)
                return null;
            for (int i = 0; i < _categoryRules.Length; i++)
            {
                var r = _categoryRules[i];
                if (r.Enabled && r.Slot <= _slots && data.Category == r.Category && Within(module, _ruleCenters))
                    return r;
            }
            return null;
        }

        /// <summary>
        /// 칸 수 · 범위를 다시 읽고 정비 규칙 고리를 정함: 분류 규칙이 하나라도 돌면 <see cref="MaintenanceAutomation.ThresholdFor"/> = 이 시스템, 아니면 비움 (= 지금 코드 그대로).
        /// ⑩-3: 수리 순서 연구가 켜졌으면 수리 대기열 줄 세우기 (<see cref="DamageSystem.QueueKey"/>) = 고른 규칙, 아니면 비움 (= 들어온 순서 그대로).
        /// 틱마다 · 칸을 고칠 때 · 복원 뒤.
        /// </summary>
        public void RefreshRules()
        {
            if (Sim == null)
                return;
            _slots = RuleSlots;
            RefreshScope();
            Maintenance.ThresholdFor = CategoryRulesRunning ? _thresholdFor : null;
            Sim.Damage.QueueKey = RepairRulesOn ? _queueKey : null;
        }

        // ---------------- 범위 ----------------

        /// <summary>자동 수리가 그 모듈에 닿는지 (정거장 전체 · 정비 공창 둘레 닿는 거리 안 · 판이 연 자동 수리 = 늘 정거장 전체).</summary>
        public bool RepairReaches(ModuleInstance module) => AutoRepairGranted || Within(module, _repairCenters);

        /// <summary>분류 규칙이 그 모듈에 닿는지 (정거장 전체 · 자동화 센터 둘레 닿는 거리 안).</summary>
        public bool RuleReaches(ModuleInstance module) => Within(module, _ruleCenters);

        private bool Within(ModuleInstance module, List<ModuleInstance> centers)
        {
            if (_wholeStation)
                return true;
            if (module == null)
                return false;
            for (int i = 0; i < centers.Count; i++)
                if (centers[i] == module || DefenseSystem.InRange(module.Cells, centers[i].Cells, _reach))
                    return true;
            return false;
        }

        /// <summary>닿는 거리 · 정거장 전체 모듈 · 센터 (그 효과를 준 연계 연구의 필요 모듈 중 가동 중인 것)를 다시 셈.</summary>
        private void RefreshScope()
        {
            _ruleCenters.Clear();
            _repairCenters.Clear();
            var ex = Sim?.ResearchExpansion;
            _reach = ex != null ? Math.Max(0, ex.Config.AutomationReach) : 0;
            _wholeStation = _reach <= 0 || ex == null || (ex.Config.AutomationHub != null && AnyRunning(ex.Config.AutomationHub));
            if (_wholeStation)
                return;
            ModuleData ruleModule = null, repairModule = null;
            foreach (var l in ex.Linked)
            {
                if (l == null || l.RequiredModule == null || l.Level == null || !ex.IsActive(l))
                    continue;
                foreach (var m in l.Level.Modifiers)
                {
                    if (m.Stat == ResearchStat.AutomationRuleSlots && ruleModule == null)
                        ruleModule = l.RequiredModule;
                    else if (m.Stat == ResearchStat.AutoRepair && repairModule == null)
                        repairModule = l.RequiredModule;
                }
            }
            if (ruleModule == null && repairModule == null)
                return;
            foreach (var m in Sim.Grid.Modules)
            {
                if (m.Data == null || (m.Data != ruleModule && m.Data != repairModule) || !Working(m))
                    continue;
                if (m.Data == ruleModule)
                    _ruleCenters.Add(m);
                if (m.Data == repairModule)
                    _repairCenters.Add(m);
            }
        }

        private bool AnyRunning(ModuleData data)
        {
            foreach (var m in Sim.Grid.Modules)
                if (m.Data == data && Working(m))
                    return true;
            return false;
        }

        /// <summary>가동 중 (연결 · 파손 아님 · 합성 중 아님) — 연계 연구 "모듈 가동"과 같은 판정.</summary>
        private bool Working(ModuleInstance m) => Sim.IsRunning(m) && !Sim.Damage.IsDamaged(m) && !Sim.IsHalted(m);

        // ---------------- 자원 보호선 (정비 규칙과 같은 선) ----------------

        /// <summary>비용을 낸 뒤에도 각 자원이 저장 한도 × 보호선 이상 남는지 (정비 규칙의 보호선 = <see cref="MaintenanceAutomation.ReserveRatio"/>). 아니면 막은 자원 · 더 필요한 양.</summary>
        internal bool KeepsReserve(IReadOnlyList<ResourceAmount> cost, out ResourceType blocked, out float shortfall)
        {
            blocked = default;
            shortfall = 0f;
            Array.Clear(_required, 0, _required.Length);
            foreach (var a in cost)
                _required[(int)a.Type] += a.Amount;
            var res = Sim.Resources;
            float ratio = Maintenance.ReserveRatio;
            for (int i = 0; i < _required.Length; i++)
            {
                if (_required[i] <= 0f)
                    continue;
                var type = (ResourceType)i;
                if (!ResourceSimulation.IsStock(type))
                {
                    blocked = type;
                    return false;
                }
                float line = res.GetCapacity(type) * ratio;
                if (res.GetStock(type) - _required[i] < line)
                {
                    blocked = type;
                    shortfall = Math.Max(0f, line + _required[i] - res.GetStock(type));
                    return false;
                }
            }
            return true;
        }

        /// <summary>대기 까닭 한 줄 (알림 · 카드): "금속 80개를 남겨 두느라 멈춤 · 35 더 모이면 수리".</summary>
        public static string WaitLine(MaintenanceAutomation automation, ResourceType type, float shortfall, string what)
        {
            string name = type.DisplayName();
            if (!ResourceSimulation.IsStock(type))
                return $"{name} 부족으로 멈춤";
            return $"{name} {automation.ReserveLine(type):0}개를 남겨 두느라 멈춤 · {Math.Ceiling(shortfall):0} 더 모이면 {what}";
        }

        // ---------------- 세이브 ----------------

        [Serializable]
        private sealed class State
        {
            public List<RuleState> Rules = new List<RuleState>();
            /// <summary>자동 수리를 끔 (기본 켬 — 켠 채면 저장하지 않음).</summary>
            public bool AutoRepairOff;
            public int AutoRepairCount;
            /// <summary>⑩-1 연구 대기열 칸 (차례대로 · 에셋 이름 + 단계). 옛 세이브 = 없음 → 빈 대기열.</summary>
            public List<ResearchQueueRule.EntryState> Queue = new List<ResearchQueueRule.EntryState>();
            public int QueueStarted;
            /// <summary>⑩-3 고른 수리 순서 규칙 (<see cref="Simulation.RepairOrder"/> 정수) · 우선 수리로 고정한 대기 (모듈 번호). 맨 끝 두 칸 — 기본이면 JSON에서 뗌 (<see cref="RepairTail"/>).</summary>
            public int RepairOrder;
            public List<int> RepairPinned = new List<int>();
        }

        /// <summary>⑩-3 칸이 기본 (확산 임박 · 고정 없음)일 때 JSON 끝 — 떼어 내면 ⑩-3 전과 같은 글자 (끈 상태 = 같은 세이브).</summary>
        internal const string RepairTail = ",\"RepairOrder\":0,\"RepairPinned\":[]}";

        [Serializable]
        private sealed class RuleState
        {
            public int Slot;
            public bool Enabled;
            public int Category;
            public float Threshold;
        }

        private bool IsDefault
        {
            get
            {
                if (!AutoRepair.Enabled || AutoRepair.Count != 0)
                    return false;
                if (ResearchQueue.Count != 0 || ResearchQueue.StartedCount != 0)
                    return false; // ⑩-1 대기열을 쓴 적이 없으면 저장 칸 없음 (끈 상태 = 전과 같은 세이브)
                if (_repairOrder != RepairOrder.Urgent || AnyRepairPinned())
                    return false; // ⑩-3 규칙을 고르지 않았고 (연구 뒤) 고정한 대기가 없으면 저장 칸 없음
                foreach (var r in _categoryRules)
                    if (r.Enabled || Math.Abs(r.Threshold - MaintenanceAutomation.DefaultThreshold) > 1e-4f)
                        return false;
                return true;
            }
        }

        /// <summary>기본값 (규칙 하나 · 자동 수리 켬 · 0회)이면 저장 칸 없음 (= 전과 같은 세이브).</summary>
        public override string Capture(Func<ModuleInstance, int> indexOf)
        {
            if (IsDefault)
                return null;
            var s = new State { AutoRepairOff = !AutoRepair.Enabled, AutoRepairCount = AutoRepair.Count, QueueStarted = ResearchQueue.StartedCount, RepairOrder = (int)_repairOrder };
            foreach (var r in _categoryRules)
                s.Rules.Add(new RuleState { Slot = r.Slot, Enabled = r.Enabled, Category = (int)r.Category, Threshold = r.Threshold });
            ResearchQueue.CaptureTo(s.Queue);
            if (RepairRulesOn && Sim != null) // ⑩-3 고정은 규칙이 돌 때만 뜻이 있음 (연구 전 = 지금 그대로 · 저장하지 않음)
            {
                foreach (var info in Sim.Damage.Queue)
                {
                    if (!info.Pinned)
                        continue;
                    int index = indexOf(info.Module);
                    if (index >= 0)
                        s.RepairPinned.Add(index);
                }
            }
            string json = JsonUtility.ToJson(s);
            if (json.EndsWith(RepairTail, StringComparison.Ordinal)) // ⑩-3 칸이 기본이면 떼어 냄 (⑩-3 전과 같은 글자)
                json = json.Substring(0, json.Length - RepairTail.Length) + "}";
            return json;
        }

        /// <summary>⑩-3 우선 수리로 고정한 대기가 있는지 (규칙이 돌 때만 셈 — 연구 전 고정은 뜻이 없어 저장하지 않음).</summary>
        private bool AnyRepairPinned()
        {
            if (!RepairRulesOn)
                return false;
            foreach (var info in Sim.Damage.Queue)
                if (info.Pinned)
                    return true;
            return false;
        }

        public override void Restore(string state, Func<int, ModuleInstance> moduleAt)
        {
            var s = string.IsNullOrEmpty(state) ? null : JsonUtility.FromJson<State>(state);
            if (s == null)
                return;
            AutoRepair.Enabled = !s.AutoRepairOff;
            AutoRepair.Count = Math.Max(0, s.AutoRepairCount);
            if (s.Rules != null)
            {
                foreach (var saved in s.Rules)
                {
                    var rule = RuleAt(saved.Slot);
                    if (rule == null)
                        continue;
                    var category = (ModuleCategory)saved.Category;
                    bool ok = saved.Enabled && Array.IndexOf(RuleCategories, category) >= 0 && !Taken(category, rule);
                    rule.Set(ok, ok ? category : default);
                    rule.SetThresholdRaw(saved.Threshold);
                }
            }
            ResearchQueue.RestoreFrom(s.Queue, s.QueueStarted); // ⑩-1 (칸이 없는 옛 세이브 = 빈 대기열)
            _repairOrder = s.RepairOrder >= 0 && s.RepairOrder < RepairPriority.OrderCount ? (RepairOrder)s.RepairOrder : RepairOrder.Urgent; // ⑩-3 (칸 없음 = 확산 임박)
            if (s.RepairPinned != null && Sim != null) // 파손 · 대기열은 시스템보다 먼저 복원됨 (StationStateSerializer)
                foreach (int index in s.RepairPinned)
                    Sim.Damage.Pin(moduleAt(index));
            RefreshRules();
        }
    }
}
