using System;
using System.Collections.Generic;
using SpaceStation.Core;
using SpaceStation.Data;

namespace SpaceStation.Simulation
{
    /// <summary>
    /// Phase 6 자동화 연구 (GDD 10번 정비 자동화). 연구를 끝내야 동작한다 (<see cref="Unlocked"/>).
    /// - 기준은 % (12-0, U-4): 내구도가 **그 모듈 최대 내구도 × 기준%** 미만이고 운석 파손(수리 대기·수리 중)이 아닌 모듈. 내구도 비율이 낮은 순서.
    ///   절대값이던 때는 정비 직후 최대 내구도가 기준 이하가 되면 곧바로 다시 대상이 되어 정비·재건축이 끝없이 반복됐다.
    ///   정비 직후는 항상 100%라 다시 대상이 되지 않는다.
    /// - 정비해도 최대 내구도가 **새 모듈(100) × 기준%** 미만이면 정비 대신 재건축.
    /// - 자동 실행은 자원 보호선을 지킨다: 낸 뒤에도 각 자원이 저장 한도 × 보호 비율 이상 남아야 한다.
    ///   못 내면 건너뛰고 더 싼 작업을 먼저 하되, 내구도가 <see cref="UrgentRatio"/> 아래인 모듈이면 거기서 멈춰 그 모듈 몫을 모은다 (M-125).
    /// - 일괄 정비(<see cref="RunBatch"/>)는 보호선을 무시하고 지금 낼 수 있는 만큼 처리한다.
    /// - 자동 수리(<see cref="AutoRepair"/>, M-125): 연구 화면 ⑨ (사용자 결정 2026-11-30)부터 자동 수리 규칙 (<see cref="AutomationSystem.AutoRepair"/>) 하나로 합침 —
    ///   여기 이름 (AutoRepair · AutoRepairCount · AutoRepairActive)은 판 (서사판 장 시스템) · 옛 창 단추 · 세이브가 쓰는 옛 이름으로 그 규칙을 가리킴.
    ///   켜면 = 판이 연구 없이 엶 (<see cref="AutomationSystem.AutoRepairGranted"/>, 정거장 전체) + 켬. 보호선은 기본 지킴 (옛 M-125 = 무시 → <see cref="AutomationSystem.AutoRepairKeepsReserve"/>).
    /// - 연구 화면 ⑨ (2026-11-30): 자동화 규칙 시스템 (<see cref="AutomationSystem"/>)의 "정비 규칙" 하나로 감싸짐 — 틱 · 세이브 (<see cref="AutomationState"/>)는 그대로.
    ///   정비 규칙 확장 (모듈 분류마다 다른 기준)은 <see cref="ThresholdFor"/> 고리로만 들어옴 (비어 있으면 모든 모듈 = <see cref="Threshold"/> — 지금과 같은 계산).
    /// </summary>
    public sealed class MaintenanceAutomation
    {
        // 기준 % (최대 내구도 대비). 세이브의 옛 절대값(30~90)도 같은 숫자로 읽어 그대로 쓴다.
        public const float DefaultThreshold = 55f;   // 새 모듈에서 효율 저하 기준(50) 직전
        public const float MinThreshold = 30f;
        public const float MaxThreshold = 90f;
        public const float DefaultReserveRatio = 0.4f;
        public const float MaxReserveRatio = 0.8f;
        private const float CheckInterval = 1f;
        /// <summary>내구도가 최대의 이 비율 아래면 파괴가 가까움 → 못 내도 건너뛰지 않고 그 모듈 몫을 모은다.</summary>
        public const float UrgentRatio = 0.25f;

        /// <summary>처리할 모듈 하나와 방법.</summary>
        public readonly struct Job
        {
            public readonly ModuleInstance Module;
            public readonly bool Rebuild;

            public Job(ModuleInstance module, bool rebuild)
            {
                Module = module;
                Rebuild = rebuild;
            }
        }

        private readonly StationSimulation _sim;
        private readonly List<DurabilityInfo> _candidates = new List<DurabilityInfo>();
        private readonly List<Job> _jobs = new List<Job>();
        private readonly float[] _required = new float[Enum.GetValues(typeof(ResourceType)).Length];
        private float _threshold = DefaultThreshold;
        private float _reserveRatio = DefaultReserveRatio;
        private float _timer;

        /// <summary>(정비 수, 재건축 수, 일괄 정비 여부). 하나 이상 처리했을 때만.</summary>
        public event Action<int, int, bool> Performed;
        /// <summary>(이전 모듈, 새 모듈). 선택 유지 등에 사용.</summary>
        public event Action<ModuleInstance, ModuleInstance> ModuleRebuilt;

        public MaintenanceAutomation(StationSimulation sim)
        {
            _sim = sim ?? throw new ArgumentNullException(nameof(sim));
        }

        public bool Unlocked => _sim.Effects.MaintenanceAutomation;
        public bool AutoMaintain { get; set; } = true;
        public bool AutoRebuild { get; set; } = true;
        /// <summary>
        /// M-125 공통 고리 (⑨부터 자동 수리 규칙을 가리키는 옛 이름): 판이 연 자동 수리가 켜져 있는지. 기본 꺼짐 (창의 단추 또는 모드가 켬).
        /// 켬 = 판이 연구 없이 엶 (<see cref="AutomationSystem.AutoRepairGranted"/>) + 규칙 켬, 끔 = 판이 연 것일 때만 규칙 끔 (판이 연 것은 그대로 — 새 화면 카드에서 다시 켤 수 있음).
        /// </summary>
        public bool AutoRepair
        {
            get => Rules != null && Rules.AutoRepairGranted && Rules.AutoRepair.Enabled;
            set
            {
                if (Rules == null)
                    return;
                if (value)
                {
                    Rules.AutoRepairGranted = true;
                    Rules.AutoRepair.Enabled = true;
                }
                else if (Rules.AutoRepairGranted)
                    Rules.AutoRepair.Enabled = false; // 판이 열지 않은 자동 수리 (연구 몫)는 옛 이름 · 옛 세이브 칸으로 끄지 않음
            }
        }

        /// <summary>⑨ 자동화 규칙 (시뮬레이션이 이 객체 다음에 만듦 — 만들기 전에는 null).</summary>
        private AutomationSystem Rules => _sim.AutomationRules;

        /// <summary>기준 % (30~90). 내구도가 최대 내구도의 이 % 미만이면 정비/재건축 대상.</summary>
        public float Threshold
        {
            get => _threshold;
            set => _threshold = Math.Max(MinThreshold, Math.Min(MaxThreshold, value));
        }

        /// <summary>
        /// 연구 화면 ⑨ 정비 규칙 확장 고리: 모듈마다 기준 % (null = 모든 모듈 <see cref="Threshold"/> — 지금 그대로). <see cref="AutomationSystem"/>이 분류 규칙이 돌 때만 넣음.
        /// 정비 대상 · 재건축 판정 (<see cref="Plan"/>) 둘 다 그 모듈의 기준으로.
        /// </summary>
        public Func<ModuleInstance, float> ThresholdFor { get; set; }

        /// <summary>그 모듈의 기준 % (고리가 없으면 <see cref="Threshold"/>).</summary>
        public float ThresholdOf(ModuleInstance module) => ThresholdFor != null ? ThresholdFor(module) : _threshold;

        /// <summary>자동 실행 후에도 남겨야 할 자원 (저장 한도 대비 비율).</summary>
        public float ReserveRatio
        {
            get => _reserveRatio;
            set => _reserveRatio = Math.Max(0f, Math.Min(MaxReserveRatio, value));
        }

        public int AutoMaintainCount { get; internal set; }
        public int AutoRebuildCount { get; internal set; }
        /// <summary>자동 수리가 대기열에 넣은 수 (⑨ 규칙의 횟수 — 옛 세이브 칸도 이 이름).</summary>
        public int AutoRepairCount
        {
            get => Rules != null ? Rules.AutoRepair.Count : 0;
            internal set
            {
                if (Rules != null)
                    Rules.AutoRepair.Count = Math.Max(0, value);
            }
        }
        /// <summary>자동 수리가 실제로 돌고 있는지 (⑨ 규칙: 연구 또는 판이 엶 + 정비 자동화 + 켬) — 파손 알림 문구용.</summary>
        public bool AutoRepairActive => Rules != null && Rules.AutoRepair.Running;
        /// <summary>
        /// 자동 정비 · 일괄 정비가 모듈을 처리하는 중 (M-49): 화면 쪽(소리 등)이 모듈마다 반응하지 않게.
        /// 사용자 피드백 2026-10-25: 모듈이 많아지면 자동 정비 소리가 끊이지 않아 다른 소리가 안 들림.
        /// </summary>
        public bool Executing { get; private set; }
        /// <summary>마지막 자동 검사에서 보호선 때문에 미룬 모듈이 있었는지.</summary>
        public bool WaitingForReserve { get; private set; }
        /// <summary>보호선 때문에 미뤘을 때 막은 자원 (대기 중이 아니면 의미 없음).</summary>
        public ResourceType WaitingResource { get; private set; }
        /// <summary>그 자원이 이만큼 더 모이면 가장 급한 모듈을 처리할 수 있음 (남겨 둘 양 + 비용 − 지금 재고).</summary>
        public float WaitingShortfall { get; private set; }
        /// <summary>보호선 때문에 기다리기 시작함 (자원, 더 필요한 양). 대기가 풀렸다가 다시 시작될 때만 — 상태 줄 알림 1회용.</summary>
        public event Action<ResourceType, float> ReserveWaitStarted;

        /// <summary>자동 정비 · 재건축이 남겨 두는 양 (저장 한도 × 보호 비율, 개수).</summary>
        public float ReserveLine(ResourceType type) => _sim.Resources.GetCapacity(type) * _reserveRatio;

        /// <summary>자동 정비 · 재건축이 켜져 있어 보호선이 의미 있는지 (연구 완료 + 하나라도 켜짐 + 보호선 &gt; 0).</summary>
        public bool ReserveActive => Unlocked && (AutoMaintain || AutoRebuild) && _reserveRatio > 0f;

        /// <summary>지금 기준값 미만인 모듈과 처리 방법 (UI 미리보기·일괄 정비).</summary>
        public IReadOnlyList<Job> Plan()
        {
            _jobs.Clear();
            _candidates.Clear();
            foreach (var info in _sim.Durability.Modules)
            {
                if (NeedsWork(info, ThresholdOf(info.Module)) && !_sim.Damage.IsDamaged(info.Module) && _sim.IsRemovableKind(info.Module))
                    _candidates.Add(info);
            }
            _candidates.Sort((a, b) => Ratio(a).CompareTo(Ratio(b)));
            foreach (var info in _candidates)
            {
                bool rebuild = ShouldRebuild(_sim.Durability.MaxAfterMaintenance(info), ThresholdOf(info.Module));
                if (rebuild && _sim.CanRebuildKind(info.Module))
                    _jobs.Add(new Job(info.Module, true));
                else if (info.Current < info.Max - 1e-4f)
                    _jobs.Add(new Job(info.Module, false)); // 재건축할 수 없으면(등급 잠김 등) 정비라도
            }
            return _jobs;
        }

        /// <summary>내구도가 최대 내구도의 기준% 미만인지.</summary>
        public static bool NeedsWork(DurabilityInfo info, float thresholdPercent)
            => info.Max > 0f && info.Current < info.Max * thresholdPercent / 100f;

        /// <summary>정비 후 최대 내구도가 새 모듈의 기준% 미만이면 재건축.</summary>
        public static bool ShouldRebuild(float maxAfterMaintenance, float thresholdPercent)
            => maxAfterMaintenance < DurabilityInfo.FullDurability * thresholdPercent / 100f;

        private static float Ratio(DurabilityInfo info) => info.Max > 0f ? info.Current / info.Max : 0f;

        public List<ResourceAmount> CostOf(Job job)
            => job.Rebuild ? _sim.GetRebuildCost(job.Module) : _sim.Durability.GetMaintenanceCost(job.Module);

        /// <summary>계획 전체의 비용 합 (자원별 한 줄).</summary>
        public List<ResourceAmount> TotalCost(IReadOnlyList<Job> jobs)
        {
            Array.Clear(_required, 0, _required.Length);
            foreach (var job in jobs)
                foreach (var a in CostOf(job))
                    _required[(int)a.Type] += a.Amount;
            var total = new List<ResourceAmount>();
            for (int i = 0; i < _required.Length; i++)
                if (_required[i] > 1e-4f)
                    total.Add(new ResourceAmount((ResourceType)i, _required[i]));
            return total;
        }

        internal void Tick(float dt)
        {
            if (!Unlocked || (!AutoMaintain && !AutoRebuild))
            {
                WaitingForReserve = false;
                return;
            }
            _timer += dt;
            if (_timer < CheckInterval)
                return;
            _timer = 0f;
            // M-125 자동 수리는 ⑨ 자동 수리 규칙 (AutomationSystem — 같은 틱 단계에서 정비 규칙 바로 앞)이 맡음

            int maintained = 0, rebuilt = 0;
            bool wasWaiting = WaitingForReserve;
            bool waiting = false;
            ResourceType waitResource = default;
            float waitShortfall = 0f;
            Executing = true;
            try
            {
                foreach (var job in new List<Job>(Plan()))
                {
                    if (job.Rebuild ? !AutoRebuild : !AutoMaintain)
                        continue;
                    var cost = CostOf(job);
                    if (OverCapacity(cost))
                        continue; // 저장 한도보다 비싸 영원히 못 모음 → 뒤 순번을 막지 않는다
                    if (!KeepsReserve(cost))
                    {
                        if (!waiting) // 표시는 가장 급한 모듈 기준
                        {
                            waiting = true;
                            waitResource = WaitingResource;
                            waitShortfall = WaitingShortfall;
                        }
                        if (IsUrgent(job.Module))
                            break; // 파괴가 가까우면 이 모듈 몫을 모은다
                        continue; // 아직 여유가 있으면 더 싼 작업을 먼저 (비싼 작업 하나가 전부를 기다리게 하지 않게)
                    }
                    if (Execute(job))
                    {
                        if (job.Rebuild) rebuilt++;
                        else maintained++;
                    }
                }
            }
            finally
            {
                Executing = false;
            }
            WaitingForReserve = waiting;
            if (waiting)
            {
                WaitingResource = waitResource;
                WaitingShortfall = waitShortfall;
                if (!wasWaiting)
                    ReserveWaitStarted?.Invoke(WaitingResource, WaitingShortfall);
            }
            AutoMaintainCount += maintained;
            AutoRebuildCount += rebuilt;
            if (maintained + rebuilt > 0)
                Performed?.Invoke(maintained, rebuilt, false);
        }

        private bool IsUrgent(ModuleInstance module)
            => _sim.Durability.TryGetInfo(module, out var info) && info.Max > 0f && info.Current < info.Max * UrgentRatio;

        /// <summary>일괄 정비: 기준값 미만 모듈을 지금 처리 (보호선 무시, 못 내는 모듈은 건너뜀). 반환: (정비, 재건축).</summary>
        public (int maintained, int rebuilt) RunBatch()
        {
            int maintained = 0, rebuilt = 0;
            if (!Unlocked)
                return (0, 0);
            Executing = true;
            try
            {
                foreach (var job in new List<Job>(Plan()))
                {
                    if (Execute(job))
                    {
                        if (job.Rebuild) rebuilt++;
                        else maintained++;
                    }
                }
            }
            finally
            {
                Executing = false;
            }
            if (maintained + rebuilt > 0)
                Performed?.Invoke(maintained, rebuilt, true);
            return (maintained, rebuilt);
        }

        private bool Execute(Job job)
        {
            if (!job.Rebuild)
                return _sim.TryMaintain(job.Module) == MaintainResult.Done;
            if (_sim.TryRebuild(job.Module, out var rebuilt) != RebuildResult.Done)
                return false;
            ModuleRebuilt?.Invoke(job.Module, rebuilt);
            return true;
        }

        /// <summary>어떤 자원이든 비용이 저장 한도보다 큼 (아무리 모아도 낼 수 없음).</summary>
        private bool OverCapacity(IReadOnlyList<ResourceAmount> cost)
        {
            foreach (var a in cost)
                if (ResourceSimulation.IsStock(a.Type) && a.Amount > _sim.Resources.GetCapacity(a.Type) + 1e-4f)
                    return true;
            return false;
        }

        /// <summary>비용을 낸 뒤에도 각 자원이 저장 한도 × 보호 비율 이상 남는지. 아니면 막은 자원 · 모자란 양을 기록.</summary>
        private bool KeepsReserve(IReadOnlyList<ResourceAmount> cost)
        {
            Array.Clear(_required, 0, _required.Length);
            foreach (var a in cost)
                _required[(int)a.Type] += a.Amount;
            var res = _sim.Resources;
            for (int i = 0; i < _required.Length; i++)
            {
                if (_required[i] <= 0f)
                    continue;
                var type = (ResourceType)i;
                if (!ResourceSimulation.IsStock(type))
                {
                    WaitingResource = type;
                    WaitingShortfall = 0f;
                    return false;
                }
                // 비용 + 보호선이 저장 한도를 넘으면 모아도 닿지 않음 → 꽉 찼을 때 처리 (안 그러면 자동 정비 전체가 멈춤)
                float capacity = res.GetCapacity(type);
                float line = Math.Min(capacity * _reserveRatio, Math.Max(0f, capacity - _required[i]));
                if (res.GetStock(type) - _required[i] < line)
                {
                    WaitingResource = type;
                    WaitingShortfall = Math.Max(0f, line + _required[i] - res.GetStock(type));
                    return false;
                }
            }
            return true;
        }
    }
}
