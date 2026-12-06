using System;
using System.Collections.Generic;
using SpaceStation.Core;
using SpaceStation.Data;

namespace SpaceStation.Simulation
{
    /// <summary>파손된 모듈 하나의 상태.</summary>
    public sealed class DamageInfo
    {
        public ModuleInstance Module { get; }
        /// <summary>수리하지 않으면 파괴되기까지 남은 시간(초). 수리 중에는 멈춘다.</summary>
        public float TimeUntilDestroyed { get; internal set; }
        public bool IsRepairing { get; internal set; }
        /// <summary>수리 비용을 내고 빈 슬롯을 기다리는 중 (4-6). 대기 중에도 누출·파괴 타이머는 계속.</summary>
        public bool IsQueued { get; internal set; }
        public float RepairRemaining { get; internal set; }
        /// <summary>
        /// 이웃으로 번지기까지 남은 시간(초, 4-7). 수리 중·대기 중에는 멈춘다. 한 번 번지면 <see cref="HasSpread"/>.
        /// 확산이 꺼져 있으면(설정 0) 무한대.
        /// </summary>
        public float TimeUntilSpread { get; internal set; }
        public bool HasSpread { get; internal set; }
        /// <summary>아직 번지지 않았고 확산 타이머가 흐르는 중.</summary>
        public bool SpreadPending => !HasSpread && !IsRepairing && !(IsQueued && _queuePausesSpread) && !float.IsPositiveInfinity(TimeUntilSpread);
        /// <summary>
        /// 11-17 내부 현장 수리: 고친 손상 지점 (비트 i = i번 지점). 파손이 끝나면(수리 · 파괴) 함께 사라진다.
        /// 저장하지 않음 — 불러오면 처음부터 (지점 수가 2~3개라 부담 적음).
        /// </summary>
        public int FieldFixedMask { get; set; }
        /// <summary>8-3 지금 적용 중인 손상 통제 배율 (1 = 없음). 남은 시간은 이 배율이 반영된 실제 초.</summary>
        public DamageControlEffect Control { get; internal set; } = DamageControlEffect.None;
        /// <summary>방치해도 파괴되지 않음 (8-5 장갑 격벽).</summary>
        public bool NeverDestroyed => float.IsPositiveInfinity(TimeUntilDestroyed);
        /// <summary>
        /// 연구 화면 ⑩-3: 우선 수리 (R · 파손 목록 [우선])로 맨 앞에 둔 대기 — 수리 순서 규칙 (<see cref="DamageSystem.QueueKey"/>)이 있어도 앞에 남음 (시작 · 취소하면 풀림).
        /// 규칙이 없으면 읽지 않음 (지금 그대로 — 우선 수리 = 맨 앞으로 옮김).
        /// </summary>
        public bool Pinned { get; internal set; }
        public bool IsControlled => Control.DestroyMultiplier > 1.001f || Control.SpreadMultiplier > 1.001f;
        /// <summary>세이브 복원 직후: 저장된 시간에 이미 배율이 반영돼 있으므로 다음 갱신 때 배율만 받아들인다.</summary>
        internal bool AdoptControl;

        private readonly bool _queuePausesSpread;

        internal DamageInfo(ModuleInstance module, float destroyAfter, float spreadAfter, bool queuePausesSpread)
        {
            Module = module;
            _queuePausesSpread = queuePausesSpread;
            TimeUntilDestroyed = destroyAfter;
            TimeUntilSpread = spreadAfter > 0f ? spreadAfter : float.PositiveInfinity;
        }
    }

    /// <summary>
    /// 모듈 파손/수리/파괴 (GDD 12-2, BALANCE.md 10번).
    /// 파손: 생산 배율 감소 + 산소 누출. 수리 시작 시 누출·파괴 타이머 정지, 수리 중 생산 0.
    /// 방치 시간이 다 되면 <see cref="Destroyed"/>를 발생시키고 상태를 지운다 (실제 제거는 소유자가 한다).
    /// 4-6: 동시 수리 수는 <see cref="RepairCapacity"/>까지. 넘치면 대기열(FIFO, 우선 수리로 맨 앞)에 들어간다.
    /// 연구 화면 ⑩-3 (2026-11-30): 수리 순서 규칙 (<see cref="QueueKey"/>, 수리 순서 연구)이 있으면 대기열 = 우선 수리로 고정한 것 → 규칙 열쇠 순 (같으면 들어온 순서), 없으면 지금 그대로.
    /// </summary>
    public sealed class DamageSystem
    {
        private readonly BalanceConfig _config;
        private readonly Dictionary<ModuleInstance, DamageInfo> _damaged = new Dictionary<ModuleInstance, DamageInfo>();
        private readonly List<DamageInfo> _queue = new List<DamageInfo>();
        private readonly List<RepairKey> _keys = new List<RepairKey>();
        private Func<DamageInfo, RepairKey> _queueKey;
        private readonly List<DamageInfo> _finished = new List<DamageInfo>();
        private readonly List<ModuleInstance> _spreading = new List<ModuleInstance>();
        private readonly List<bool> _finishedRepaired = new List<bool>();
        private int _repairCapacity = int.MaxValue;
        private readonly List<float> _weights = new List<float>();
        private readonly List<ModuleInstance> _picked = new List<ModuleInstance>();

        public event Action<DamageInfo> Damaged;
        public event Action<DamageInfo> RepairStarted;
        public event Action<ModuleInstance> Repaired;
        /// <summary>방치로 파괴됨. 구독자가 그리드에서 제거해야 한다 (환급 없음).</summary>
        public event Action<ModuleInstance> Destroyed;
        /// <summary>확산 시점 도달 (4-7). 구독자가 이웃을 골라 파손시킨다 (그리드를 모르므로).</summary>
        public event Action<ModuleInstance> SpreadDue;
        /// <summary>타이머 등 표시값 변경 (UI 갱신용).</summary>
        public event Action Changed;

        public IReadOnlyCollection<DamageInfo> DamagedModules => _damaged.Values;
        public int DamagedCount => _damaged.Count;
        /// <summary>수리 대기열 (앞이 먼저 시작).</summary>
        public IReadOnlyList<DamageInfo> Queue => _queue;

        /// <summary>
        /// 동시 수리 슬롯 수 (소유자가 코어·정비 베이 수로 갱신, 기본 무제한).
        /// 줄어도 진행 중인 수리는 끝까지 간다. 늘면 대기열에서 바로 시작.
        /// </summary>
        public int RepairCapacity
        {
            get => _repairCapacity;
            set
            {
                value = Math.Max(0, value);
                if (value == _repairCapacity)
                    return;
                _repairCapacity = value;
                if (StartQueued())
                    Changed?.Invoke();
            }
        }

        public int RepairingCount
        {
            get
            {
                int n = 0;
                foreach (var info in _damaged.Values)
                {
                    if (info.IsRepairing)
                        n++;
                }
                return n;
            }
        }

        public bool HasFreeRepairSlot => RepairingCount < _repairCapacity;

        /// <summary>
        /// 연구 화면 ⑩-3 수리 순서 규칙 (수리 순서 연구 — <see cref="AutomationSystem"/>가 넣고 뺌): null = 들어온 순서 (지금 그대로).
        /// 있으면 대기열을 늘 [우선 수리로 고정한 것 (<see cref="DamageInfo.Pinned"/>, 넣은 순서)] → [열쇠가 작은 것 (같으면 들어온 순서)]으로 둠 —
        /// 빈 슬롯은 맨 앞부터 시작하므로 "슬롯이 비면 규칙으로 다음 수리를 고름", 순번 · 저장 순서도 이 순서. 넣거나 빼면 바로 다시 줄 세움.
        /// </summary>
        public Func<DamageInfo, RepairKey> QueueKey
        {
            get => _queueKey;
            set
            {
                if (_queueKey == value)
                    return;
                _queueKey = value;
                if (SortQueue())
                    Changed?.Invoke();
            }
        }

        /// <summary>⑩-3 규칙을 바꾼 뒤 (고른 순서) 대기열을 다시 줄 세움. 순서가 바뀌었으면 true (규칙이 없으면 늘 false).</summary>
        public bool ReorderQueue()
        {
            bool moved = SortQueue();
            if (moved)
                Changed?.Invoke();
            return moved;
        }

        /// <summary>⑩-3 세이브 복원: 우선 수리로 고정했던 대기 (대기 중이 아니면 무시).</summary>
        internal void Pin(ModuleInstance module)
        {
            if (TryGetInfo(module, out var info) && info.IsQueued)
                info.Pinned = true;
        }

        /// <summary>
        /// 규칙이 있으면 대기열을 줄 세움 (안정 삽입 정렬 — 같은 열쇠는 들어온 순서, 고정한 것끼리는 넣은 순서). 규칙이 없거나 둘 미만이면 아무것도 안 함.
        /// 열쇠는 한 번만 셈 (틱마다 불러도 가벼움). 순서가 바뀌었으면 true.
        /// </summary>
        private bool SortQueue()
        {
            if (_queueKey == null || _queue.Count < 2)
                return false;
            _keys.Clear();
            for (int i = 0; i < _queue.Count; i++)
                _keys.Add(_queueKey(_queue[i]));
            bool moved = false;
            for (int i = 1; i < _queue.Count; i++)
            {
                var info = _queue[i];
                var key = _keys[i];
                int j = i - 1;
                while (j >= 0 && Before(info, key, _queue[j], _keys[j]))
                {
                    _queue[j + 1] = _queue[j];
                    _keys[j + 1] = _keys[j];
                    j--;
                }
                if (j + 1 != i)
                {
                    _queue[j + 1] = info;
                    _keys[j + 1] = key;
                    moved = true;
                }
            }
            return moved;
        }

        /// <summary>a가 b보다 엄격히 앞인지 (같으면 false = 지금 순서 유지): 고정한 것이 먼저, 고정끼리는 그대로, 나머지는 열쇠.</summary>
        private static bool Before(DamageInfo a, RepairKey ka, DamageInfo b, RepairKey kb)
        {
            if (a.Pinned != b.Pinned)
                return a.Pinned;
            if (a.Pinned)
                return false;
            return ka.CompareTo(kb) < 0;
        }

        /// <summary>대기 순번 (1부터). 대기 중이 아니면 0.</summary>
        public int GetQueuePosition(ModuleInstance module)
        {
            for (int i = 0; i < _queue.Count; i++)
            {
                if (_queue[i].Module == module)
                    return i + 1;
            }
            return 0;
        }

        public DamageSystem(BalanceConfig config)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            Effects = new ResearchEffects(config);
        }

        /// <summary>Phase 6 연구 효과 (수리 비용·시간). StationSimulation이 공유 인스턴스로 바꿔 끼운다.</summary>
        public ResearchEffects Effects { get; set; }

        /// <summary>
        /// 8-3 손상 통제: 모듈별 (확산, 파괴) 시간 배율. 소유자가 그리드 기준으로 제공 (null = 없음).
        /// 파손 시점과 매 틱에 다시 읽어, 배율이 바뀌면 남은 시간을 비례로 늘이고 줄인다 (통제실 건설·파손·전력 변화 즉시 반영).
        /// </summary>
        public Func<ModuleInstance, DamageControlEffect> ControlLookup { get; set; }

        /// <summary>CONNECT_1121 A14-2 인접 효과 조회 (모듈, 효과) → 값 (배율형은 1 + 합, 더하는 효과는 합). null이면 효과 없음.</summary>
        public Func<ModuleInstance, AdjacencyEffect, float> AdjacencyLookup { get; set; }

        private float Adj(ModuleInstance module, AdjacencyEffect effect) => AdjacencyLookup != null ? AdjacencyLookup(module, effect) : 1f;

        /// <summary>연구 화면 ⑪-1 전문가 조합: 모듈별 수리 시간 배율 (기술자 전문가의 일터 자신과 맞닿은 모듈, 수리를 시작할 때 읽음). null · 1 = 지금 그대로.</summary>
        public Func<ModuleInstance, float> RepairTimeScale { get; set; }

        public bool IsDamaged(ModuleInstance module) => module != null && _damaged.ContainsKey(module);

        public bool TryGetInfo(ModuleInstance module, out DamageInfo info)
        {
            info = null;
            return module != null && _damaged.TryGetValue(module, out info);
        }

        /// <summary>1 = 정상, 파손 배율(0.5), 수리 중 0.</summary>
        public float GetProductionMultiplier(ModuleInstance module)
        {
            if (!TryGetInfo(module, out var info))
                return 1f;
            return info.IsRepairing ? 0f : _config.DamagedProductionMultiplier;
        }

        /// <summary>수리 중이 아닌 파손 모듈들의 산소 누출 합 (초당).</summary>
        public float OxygenLeakPerSecond
        {
            get
            {
                int leaking = 0;
                foreach (var info in _damaged.Values)
                {
                    if (!info.IsRepairing && !(info.Module.Data != null && info.Module.Data.Armored))
                        leaking++;
                }
                return leaking * _config.DamagedOxygenLeakPerSecond;
            }
        }

        /// <summary>수리 비용 = 건설 비용 × 수리 비율.</summary>
        public List<ResourceAmount> GetRepairCost(ModuleInstance module)
        {
            var cost = new List<ResourceAmount>();
            if (module?.Data == null)
                return cost;
            foreach (var a in module.Data.BuildCost)
                cost.Add(new ResourceAmount(a.Type, a.Amount * Effects.RepairCostRate));
            return cost;
        }

        /// <summary>12-12 자유 건설 공통 고리 (위기 끔): true면 어떤 모듈도 파손되지 않음 (운석 · 열 · 습격 · 확산 모두). 기본 false.</summary>
        public bool Immune { get; set; }

        /// <summary>파손시킨다. 이미 파손된 모듈이면 false.</summary>
        public bool Damage(ModuleInstance module)
        {
            if (module == null || Immune || _damaged.ContainsKey(module))
                return false;
            // 8-1: 모듈별 확산 시간 배율 (핵융합로 0.5 = 2배 빠름) · 연구 화면 ⑥ 피해 통제 (다리 — 없으면 밸런스 값 그대로)
            float baseSpread = Effects != null ? Effects.SpreadAfterSeconds : _config.SpreadAfterSeconds;
            float spreadAfter = baseSpread * (module.Data != null ? module.Data.SpreadTimeMultiplier : 1f)
                                * Adj(module, AdjacencyEffect.SpreadTime); // CONNECT A8 인화 위험 (산소원 ← 발열원)
            float destroyAfter = _config.DestroyAfterSeconds * (Effects != null ? Effects.Policy(PolicyStat.DestroyTimer) : 1f); // 12-3c 정책 (비상 대비)
            if (module.Data != null && module.Data.Armored) // 8-5 장갑 격벽: 확산·파괴 없음 (누출은 OxygenLeakPerSecond에서 제외)
            {
                spreadAfter = 0f;
                destroyAfter = float.PositiveInfinity;
            }
            var info = new DamageInfo(module, destroyAfter, spreadAfter, _config.QueuePausesSpread);
            ApplyControl(info);
            _damaged.Add(module, info);
            Damaged?.Invoke(info);
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// 세이브 복원: 파손 상태를 그대로 만든다 (이벤트 없음). 대기 중이면 호출 순서대로 대기열 끝에 들어간다.
        /// spreadAfter가 음수면 확산 없음(무한대).
        /// </summary>
        internal void Restore(ModuleInstance module, float timeUntilDestroyed, bool repairing, float repairRemaining,
            float spreadAfter, bool hasSpread, bool queued)
        {
            if (module == null || _damaged.ContainsKey(module))
                return;
            // 음수 = 파괴 없음 (8-5 장갑)
            var info = new DamageInfo(module, timeUntilDestroyed < 0f ? float.PositiveInfinity : Math.Max(0.01f, timeUntilDestroyed), 0f, _config.QueuePausesSpread)
            {
                IsRepairing = repairing,
                RepairRemaining = repairing ? Math.Max(0.01f, repairRemaining) : 0f,
                TimeUntilSpread = spreadAfter < 0f ? float.PositiveInfinity : spreadAfter,
                HasSpread = hasSpread,
                IsQueued = !repairing && queued,
                AdoptControl = true,
            };
            _damaged.Add(module, info);
            if (info.IsQueued)
                _queue.Add(info);
        }

        /// <summary>
        /// 수리 요청 (비용 지불은 호출자가 먼저 한다). 빈 슬롯이 있으면 바로 시작, 없으면 대기열 끝에 넣는다.
        /// 파손이 아니거나 이미 수리 중·대기 중이면 false.
        /// </summary>
        public bool StartRepair(ModuleInstance module)
        {
            if (!TryGetInfo(module, out var info) || info.IsRepairing || info.IsQueued)
                return false;
            if (HasFreeRepairSlot)
            {
                Begin(info);
            }
            else
            {
                info.IsQueued = true;
                _queue.Add(info);
                SortQueue(); // ⑩-3 규칙이 있으면 제자리로 (없으면 아무것도 안 함 = 끝에 섬)
            }
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// 대기 중인 모듈을 대기열 맨 앞으로 (우선 수리). ⑩-3: 고정 (<see cref="DamageInfo.Pinned"/>)도 함 — 수리 순서 규칙이 있어도 앞에 남음.
        /// 이미 맨 앞이면 false (규칙이 있고 아직 고정하지 않았으면 고정하고 true — 규칙이 뒤로 밀지 않게. 규칙이 없으면 지금 그대로 아무것도 안 함).
        /// </summary>
        public bool Prioritize(ModuleInstance module)
        {
            int position = GetQueuePosition(module);
            if (position == 0)
                return false;
            var info = _queue[position - 1];
            if (position == 1)
            {
                if (_queueKey == null || info.Pinned)
                    return false;
                info.Pinned = true;
                Changed?.Invoke();
                return true;
            }
            _queue.RemoveAt(position - 1);
            _queue.Insert(0, info);
            info.Pinned = true;
            Changed?.Invoke();
            return true;
        }

        /// <summary>대기 취소 (환불은 호출자). 대기 중이 아니면 false.</summary>
        public bool CancelQueued(ModuleInstance module)
        {
            int position = GetQueuePosition(module);
            if (position == 0)
                return false;
            _queue[position - 1].IsQueued = false;
            _queue[position - 1].Pinned = false;
            _queue.RemoveAt(position - 1);
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// 11-17 현장 수리 완료: 수리 슬롯 · 대기열 · 수리 시간 없이 바로 복구 (<see cref="Repaired"/> 발생, 비용은 호출자).
        /// 대기 중이었으면 대기열에서 빠지고, 수리 중이었으면 남은 시간 없이 끝난다. 파손이 아니면 false.
        /// </summary>
        public bool CompleteNow(ModuleInstance module)
        {
            if (!TryGetInfo(module, out var info))
                return false;
            _damaged.Remove(module);
            _queue.Remove(info);
            info.IsQueued = false;
            Repaired?.Invoke(module);
            StartQueued(); // 수리 중이던 슬롯이 비었으면 대기열에 넘김
            Changed?.Invoke();
            return true;
        }

        /// <summary>모듈이 다른 이유(철거 등)로 사라졌을 때 상태만 지운다.</summary>
        public void Forget(ModuleInstance module)
        {
            if (module == null || !_damaged.TryGetValue(module, out var info))
                return;
            _damaged.Remove(module);
            _queue.Remove(info);
            StartQueued();
            Changed?.Invoke();
        }

        private void Begin(DamageInfo info)
        {
            info.IsQueued = false;
            info.Pinned = false;
            info.IsRepairing = true;
            info.RepairRemaining = Effects.RepairDuration * (info.Module.Data != null ? info.Module.Data.RepairTimeMultiplier : 1f) // 8-5 장갑 격벽 절반
                                   * Adj(info.Module, AdjacencyEffect.RepairTime) // CONNECT A8 아무 방 ← 정비
                                   * (RepairTimeScale != null ? RepairTimeScale(info.Module) : 1f); // ⑪-1 전문가 조합 (기술자 일터 둘레, 없으면 1)
            RepairStarted?.Invoke(info);
        }

        /// <summary>빈 슬롯만큼 대기열 앞에서 시작. 하나라도 시작했으면 true. ⑩-3 규칙이 있으면 먼저 줄 세움 (= 규칙으로 다음 수리를 고름 · 틱마다 남은 시간이 바뀌어도 제자리).</summary>
        private bool StartQueued()
        {
            SortQueue();
            bool started = false;
            int repairing = RepairingCount;
            while (_queue.Count > 0 && repairing < _repairCapacity)
            {
                var info = _queue[0];
                _queue.RemoveAt(0);
                Begin(info);
                repairing++;
                started = true;
            }
            return started;
        }

        /// <summary>11-18 튜토리얼 중: 확산 · 파괴 타이머 멈춤 (수리 진행 · 산소 누출은 그대로).</summary>
        public bool TimersHeld { get; set; }

        public void Tick(float deltaSeconds)
        {
            if (_damaged.Count == 0)
                return;

            _finished.Clear();
            foreach (var info in _damaged.Values)
            {
                ApplyControl(info);
                if (info.IsRepairing)
                {
                    info.RepairRemaining -= deltaSeconds;
                    if (info.RepairRemaining <= 1e-4f)
                        _finished.Add(info);
                }
                else if (!TimersHeld)
                {
                    if (info.SpreadPending) // 대기 중이면 확산만 멈춤 (설정, 누출·파괴는 계속)
                    {
                        info.TimeUntilSpread -= deltaSeconds;
                        if (info.TimeUntilSpread <= 1e-4f)
                        {
                            info.TimeUntilSpread = 0f;
                            info.HasSpread = true;
                            _spreading.Add(info.Module);
                        }
                    }
                    info.TimeUntilDestroyed -= deltaSeconds;
                    if (info.TimeUntilDestroyed <= 1e-4f)
                        _finished.Add(info);
                }
            }

            // 먼저 끝난 모듈을 모두 빼고 결과를 확정한 뒤에 알린다.
            // (알림 도중 정비 베이 복구로 슬롯이 늘면 StartQueued가 도는데, 같은 틱에 파괴될 대기 모듈이
            //  아직 대기열에 남아 있으면 '수리 시작'으로 바뀌어 파괴 대신 수리 완료로 처리되는 문제 방지)
            _finishedRepaired.Clear();
            foreach (var info in _finished)
            {
                _damaged.Remove(info.Module);
                _queue.Remove(info); // 대기 중 파괴: 낸 수리 비용은 돌려받지 못함
                _finishedRepaired.Add(info.IsRepairing);
            }
            for (int i = 0; i < _finished.Count; i++)
            {
                if (_finishedRepaired[i])
                    Repaired?.Invoke(_finished[i].Module);
                else
                    Destroyed?.Invoke(_finished[i].Module);
            }
            StartQueued(); // 끝난 수리 슬롯을 대기열에 넘김

            // 4-7 확산: 순회가 끝난 뒤 알림 (구독자가 Damage()로 새 파손을 추가하므로). 새 파손은 이번 틱에 흐르지 않음
            if (_spreading.Count > 0)
            {
                foreach (var module in _spreading)
                    SpreadDue?.Invoke(module);
                _spreading.Clear();
            }
            Changed?.Invoke();
        }

        /// <summary>8-3: 현재 손상 통제 배율을 읽어, 바뀌었으면 남은 파괴·확산 시간을 비례로 조정한다.</summary>
        private void ApplyControl(DamageInfo info)
        {
            if (ControlLookup == null)
                return;
            var next = ControlLookup(info.Module);
            var prev = info.Control;
            info.Control = next;
            if (info.AdoptControl)
            {
                info.AdoptControl = false;
                return;
            }
            if (Math.Abs(next.DestroyMultiplier - prev.DestroyMultiplier) > 1e-5f)
                info.TimeUntilDestroyed *= next.DestroyMultiplier / prev.DestroyMultiplier;
            if (!info.HasSpread && !float.IsPositiveInfinity(info.TimeUntilSpread)
                && Math.Abs(next.SpreadMultiplier - prev.SpreadMultiplier) > 1e-5f)
                info.TimeUntilSpread *= next.SpreadMultiplier / prev.SpreadMultiplier;
        }

        /// <summary>
        /// 운석 대상 후보: 코어 제외, 이미 파손된 모듈 제외, 외곽(어느 셀이든 빈 면이 하나 이상) 모듈.
        /// </summary>
        public void FindMeteorCandidates(StationGrid grid, ModuleInstance core, List<ModuleInstance> results)
        {
            results.Clear();
            foreach (var module in grid.Modules)
            {
                if (module == core || _damaged.ContainsKey(module))
                    continue;
                if (IsExterior(grid, module))
                    results.Add(module);
            }
        }

        /// <summary>
        /// 운석 대상 여러 개 선택 (분산 타격, 중복 없음). 후보마다 가중치 = <see cref="GetMeteorWeight"/> (빈 면이 많을수록 잘 맞음).
        /// 후보가 count보다 적으면 후보 전부.
        /// </summary>
        public void PickMeteorTargets(StationGrid grid, ModuleInstance core, int count, Func<float> random01, List<ModuleInstance> results)
        {
            FindMeteorCandidates(grid, core, results);
            if (results.Count <= count)
                return;

            _weights.Clear();
            float total = 0f;
            foreach (var m in results)
            {
                float w = ModuleMeteorWeight(grid, m);
                _weights.Add(w);
                total += w;
            }

            _picked.Clear();
            for (int n = 0; n < count && results.Count > 0; n++)
            {
                float roll = random01() * total;
                int index = results.Count - 1;
                for (int i = 0; i < results.Count; i++)
                {
                    if (roll < _weights[i])
                    {
                        index = i;
                        break;
                    }
                    roll -= _weights[i];
                }
                _picked.Add(results[index]);
                total -= _weights[index];
                results.RemoveAt(index);
                _weights.RemoveAt(index);
            }
            results.Clear();
            results.AddRange(_picked);
        }

        /// <summary>후보 중 1곳을 노출 가중치로 고른다 (4-8 실드 튕김). 후보가 없거나 가중치 합이 0이면 null.</summary>
        public ModuleInstance PickWeighted(StationGrid grid, IReadOnlyList<ModuleInstance> candidates, Func<float> random01)
        {
            float total = 0f;
            foreach (var m in candidates)
                total += ModuleMeteorWeight(grid, m);
            if (total <= 0f)
                return null;
            float roll = random01() * total;
            foreach (var m in candidates)
            {
                float w = ModuleMeteorWeight(grid, m);
                if (roll < w)
                    return m;
                roll -= w;
            }
            return candidates[candidates.Count - 1];
        }

        /// <summary>모듈 피격 가중치 = 노출 면 가중치 × 모듈 배율 (8-5 장갑 격벽 ×3 = 미끼).</summary>
        public float ModuleMeteorWeight(StationGrid grid, ModuleInstance module)
            => GetMeteorWeight(CountExposedFaces(grid, module)) * (module.Data != null ? module.Data.MeteorWeightMultiplier : 1f)
               * Adj(module, AdjacencyEffect.HitWeight); // CONNECT A8 요격 ← 장갑 (엄폐)

        /// <summary>피격 가중치 = 기울기 × (노출 면 − 1) + 1 (BALANCE 13번). 노출 1면 = 1.</summary>
        public float GetMeteorWeight(int exposedFaces)
        {
            if (exposedFaces <= 0)
                return 0f;
            return _config.MeteorExposureSlope * (exposedFaces - 1) + 1f;
        }

        /// <summary>모듈의 모든 셀에서 빈 셀과 맞닿은 면의 수.</summary>
        public static int CountExposedFaces(StationGrid grid, ModuleInstance module)
        {
            int exposed = 0;
            foreach (var cell in module.Cells)
            {
                foreach (var dir in GridDirections.Faces)
                {
                    if (!grid.IsOccupied(cell + dir))
                        exposed++;
                }
            }
            return exposed;
        }

        public static bool IsExterior(StationGrid grid, ModuleInstance module)
        {
            foreach (var cell in module.Cells)
            {
                foreach (var dir in GridDirections.Faces)
                {
                    if (!grid.IsOccupied(cell + dir))
                        return true;
                }
            }
            return false;
        }
    }
}
