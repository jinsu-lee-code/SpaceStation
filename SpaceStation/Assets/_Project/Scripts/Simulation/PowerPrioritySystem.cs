using System;
using System.Collections.Generic;
using System.Text;
using SpaceStation.Core;
using SpaceStation.Data;
using UnityEngine;

namespace SpaceStation.Simulation
{
    /// <summary>
    /// 연구 화면 ⑩-4 전력 배분 우선순위 (docs/DESIGN_research_screen.md 2-6, 2026-11-30): 전력이 모자랄 때 끄는 분류 차례 · 고른 방식 · 지금 꺼 둔 모듈.
    /// - 무료 몫 (등급 = 판 데이터 <see cref="ResearchExpansionConfig.PowerOrderGrade"/>, -1 = 없음): 그 등급에 한 번이라도 닿으면 자원 창 전력 줄을 눌러 작은 카드에서
    ///   방식 (고르게 낮춤 = 지금 / 차례대로 끄기) · 분류 넷의 끄는 차례를 고름. 고르기 전 (기본 = 고르게 낮춤)은 지금 그대로 (끄는 모듈 없음 · 저장 칸 없음).
    /// - 연구 몫 (부하 분산 1차 <see cref="ResearchEffects.PowerPriorityAuto"/>): 차례대로 끄기를 켠 판에서 모자라기 전에 미리 끔 (<see cref="PowerPriority.FitsNow"/> 앞날 판정).
    ///   다리를 익히면 등급 전이라도 카드가 열림.
    /// - 판정은 자원 틱 안 (<see cref="ResourceSimulation.PowerShedding"/> → <see cref="Decide"/>) — 꺼진 모듈은 그 틱부터 전력 · 생산 · 소비 · 가동률 0
    ///   (가동 판정 <see cref="StationSimulation.IsRunning"/> · 수용 · 저장은 그대로). 이 시스템의 틱 (자원 바로 뒤)은 알림만.
    /// - 세이브: 방식 · 차례 · 꺼 둔 모듈 (모듈 번호). 기본 (고르게 낮춤 · 기본 차례 · 꺼진 것 없음)이면 저장 칸 없음 (= 전과 같은 세이브). 발전 추세는 저장하지 않음 (불러오면 0부터).
    /// 공통 코드 (main): 판 전용 시스템을 부르지 않음. 연구 확장 설정이 있는 판에만 붙음 (<see cref="StationSimulation.PowerPriority"/>).
    /// </summary>
    public sealed class PowerPrioritySystem : StationSystem, IPowerShedder
    {
        public const string SystemKey = "power-priority";

        private readonly ModuleCategory[] _order = (ModuleCategory[])PowerPriority.DefaultOrder.Clone();
        private readonly HashSet<ModuleInstance> _shed = new HashSet<ModuleInstance>();
        private readonly List<PowerShedEntry> _entries = new List<PowerShedEntry>();
        private readonly List<ModuleInstance> _scratch = new List<ModuleInstance>();
        private readonly HashSet<ModuleInstance> _next = new HashSet<ModuleInstance>();
        private PowerShedMode _mode;
        private float _lastSupply = -1f;
        private int _lastCount;
        private bool _noticed;
        private float _lastNoticeAt = float.NegativeInfinity;

        public override string Key => SystemKey;

        /// <summary>꺼짐 · 켜짐이 바뀐 모듈 (자원 틱 안 — 뷰가 어둡게 / 다시 밝게).</summary>
        public event Action<ModuleInstance, bool> ShedChanged;
        /// <summary>방식 · 차례가 바뀜 (카드 · 자원 창).</summary>
        public event Action Changed;

        /// <summary>고른 방식 (기본 = 고르게 낮춤 = 지금 그대로). 고르게 낮춤으로 바꾸면 꺼 둔 모듈을 바로 모두 켬.</summary>
        public PowerShedMode Mode
        {
            get => _mode;
            set
            {
                if (value != PowerShedMode.Ordered)
                    value = PowerShedMode.Even;
                if (_mode == value)
                    return;
                _mode = value;
                if (!Active)
                    ClearShed();
                Changed?.Invoke();
            }
        }

        /// <summary>끄는 차례 (먼저 끄는 분류부터, 분류 넷).</summary>
        public IReadOnlyList<ModuleCategory> Order => _order;

        /// <summary>무료 몫 등급 (판 데이터)에 한 번이라도 닿았는지.</summary>
        public bool FreeUnlocked
        {
            get
            {
                var config = Sim?.ResearchExpansion?.Config;
                if (config != null && Sim.Effects.BoardOpened(ConvenienceFeature.PowerOrder)) // D-21 판 (서사판 장)이 엶
                    return true;
                return config != null && config.PowerOrderGrade >= 0 && Sim.Progression != null && Sim.Progression.HighestGradeIndex >= config.PowerOrderGrade;
            }
        }

        /// <summary>부하 분산 1차를 익혔는지 (미리 끄기).</summary>
        public bool Researched => Sim != null && Sim.Effects.PowerPriorityAuto;

        /// <summary>카드를 열 수 있는지 (무료 몫 등급 · 부하 분산).</summary>
        public bool Unlocked => FreeUnlocked || Researched;

        /// <summary>지금 끄는 판단을 하는지 (차례대로 끄기 + 열림). 아니면 자원 틱이 부르지 않음 = 지금 그대로.</summary>
        public bool Active => _mode == PowerShedMode.Ordered && Unlocked;

        /// <summary>미리 끄기 (부하 분산)가 도는지.</summary>
        public bool Predictive => Active && Researched;

        /// <summary>전력 배분으로 꺼 둔 모듈인지.</summary>
        public bool IsShed(ModuleInstance module) => _shed.Count > 0 && module != null && _shed.Contains(module);

        /// <summary>지금 꺼 둔 모듈 수.</summary>
        public int ShedCount => _shed.Count;

        /// <summary>마지막 판단에서 꺼 둔 모듈의 전력 수요 합 (배율 뒤 = 아낀 전력).</summary>
        public float ShedPower { get; private set; }

        /// <summary>발전 추세 (초당 변화, 부드럽게 — 미리 끄기가 떨어지는 쪽만 봄).</summary>
        public float SupplySlope { get; private set; }

        /// <summary>판 데이터 (설정이 없으면 기본값).</summary>
        public PowerShedTuning Tuning
        {
            get
            {
                var c = Sim?.ResearchExpansion?.Config;
                return c == null ? PowerShedTuning.Default : new PowerShedTuning
                {
                    LookAhead = c.PowerLookAheadSeconds,
                    Hold = c.PowerRestoreHoldSeconds,
                    Margin = c.PowerRestoreMargin,
                    Reserve = c.PowerBatteryReserve,
                };
            }
        }

        private float TrendSeconds => Sim?.ResearchExpansion?.Config != null ? Sim.ResearchExpansion.Config.PowerTrendSeconds : 5f;
        private float NoticeSeconds => Sim?.ResearchExpansion?.Config != null ? Sim.ResearchExpansion.Config.PowerNoticeSeconds : 60f;

        /// <summary>그 분류의 끄는 차례 (0 = 먼저 끔).</summary>
        public int RankOf(ModuleCategory category) => PowerPriority.Rank(_order, category);

        /// <summary>그 분류를 차례에서 앞 (delta &lt; 0 = 먼저 끔) · 뒤로 한 칸씩 옮김. 옮겼으면 true.</summary>
        public bool Move(ModuleCategory category, int delta)
        {
            int i = RankOf(category);
            int j = i + Math.Sign(delta);
            if (i >= _order.Length || delta == 0 || j < 0 || j >= _order.Length)
                return false;
            (_order[i], _order[j]) = (_order[j], _order[i]);
            Changed?.Invoke();
            return true;
        }

        /// <summary>차례를 한꺼번에 정함 (분류 넷을 한 번씩 — 아니면 false).</summary>
        public bool SetOrder(IReadOnlyList<ModuleCategory> order)
        {
            if (!PowerPriority.IsValidOrder(order))
                return false;
            for (int i = 0; i < _order.Length; i++)
                _order[i] = order[i];
            Changed?.Invoke();
            return true;
        }

        /// <summary>차례가 기본 (산업 → 방어 → 생활 → 생산)인지.</summary>
        public bool OrderIsDefault
        {
            get
            {
                for (int i = 0; i < _order.Length; i++)
                    if (_order[i] != PowerPriority.DefaultOrder[i])
                        return false;
                return true;
            }
        }

        /// <summary>그 모듈이 끄는 대상인지 (가동 중 · 전력을 씀 · 끄지 않는 모듈이 아님) — 카드 줄 수 · 정보 창.</summary>
        public bool IsCandidate(ModuleInstance module)
            => module != null && module.Data != null && Sim != null && Sim.IsRunning(module) && PowerPriority.PowerUse(module.Data) > 0f
               && !PowerPriority.IsProtected(module.Data, module == Sim.Core);

        /// <summary>분류 하나의 형편 (카드 줄): 끄는 대상 모듈 수 · 그 전력 (자료 값 합) · 지금 꺼 둔 수.</summary>
        public void CategoryStatus(ModuleCategory category, out int modules, out float power, out int shed)
        {
            modules = 0;
            power = 0f;
            shed = 0;
            if (Sim == null)
                return;
            foreach (var m in Sim.Grid.Modules)
            {
                if (m.Data == null || m.Data.Category != category || !IsCandidate(m))
                    continue;
                modules++;
                power += PowerPriority.PowerUse(m.Data);
                if (IsShed(m))
                    shed++;
            }
        }

        /// <summary>꺼 둔 모듈을 분류 차례대로 "산업 2곳 · 방어 1곳" (없으면 빈 글).</summary>
        public string ShedSummary()
        {
            if (_shed.Count == 0)
                return string.Empty;
            var sb = new StringBuilder();
            foreach (var c in _order)
            {
                int n = 0;
                foreach (var m in _shed)
                    if (m.Data != null && m.Data.Category == c)
                        n++;
                if (n == 0)
                    continue;
                if (sb.Length > 0)
                    sb.Append(" · ");
                sb.Append(c.DisplayName()).Append(' ').Append(n).Append("곳");
            }
            return sb.ToString();
        }

        // ---------------- 자원 틱 안 판단 ----------------

        public bool Decide(in PowerBudget budget, IReadOnlyList<float> demands, List<bool> shed)
        {
            var modules = Sim != null ? Sim.ActiveModuleInstances : null;
            if (!Active || modules == null || modules.Count != demands.Count || shed.Count != demands.Count)
            {
                ClearShed();
                return false;
            }
            UpdateTrend(budget);
            float scale = budget.DemandScale;
            float total = Math.Max(0f, budget.FixedDemand);
            _entries.Clear();
            for (int k = 0; k < demands.Count; k++)
            {
                float d = demands[k];
                if (d <= 0f)
                    continue;
                total += d * scale;
                var m = modules[k];
                if (m == null || PowerPriority.IsProtected(m.Data, m == Sim.Core))
                    continue;
                _entries.Add(new PowerShedEntry(k, d * scale, RankOf(m.Data.Category), _shed.Contains(m)));
            }
            _entries.Sort(PowerPriority.CompareShedOrder);
            PowerPriority.Plan(budget, total, _entries, Predictive, SupplySlope, Tuning);

            _next.Clear();
            float saved = 0f;
            foreach (var e in _entries)
            {
                if (!e.Shed)
                    continue;
                shed[e.Index] = true;
                saved += e.Demand;
                _next.Add(modules[e.Index]);
            }
            ShedPower = saved;
            bool any = _next.Count > 0;
            Swap(); // _next를 비움 — 돌려줄 값은 먼저
            return any;
        }

        /// <summary>새로 정한 꺼짐 목록 (<see cref="_next"/>)으로 바꾸고 바뀐 모듈마다 알림.</summary>
        private void Swap()
        {
            _scratch.Clear();
            foreach (var m in _shed)
                if (!_next.Contains(m))
                    _scratch.Add(m);
            foreach (var m in _scratch)
            {
                _shed.Remove(m);
                ShedChanged?.Invoke(m, false);
            }
            _scratch.Clear();
            foreach (var m in _next)
                if (_shed.Add(m))
                    _scratch.Add(m);
            foreach (var m in _scratch)
                ShedChanged?.Invoke(m, true);
            _scratch.Clear();
            _next.Clear();
        }

        /// <summary>꺼 둔 모듈을 모두 켬 (방식을 바꿈 · 꺼짐).</summary>
        private void ClearShed()
        {
            ShedPower = 0f;
            _lastSupply = -1f;
            SupplySlope = 0f;
            if (_shed.Count == 0)
                return;
            _next.Clear();
            Swap();
        }

        /// <summary>발전 추세: 한 틱 변화를 <see cref="ResearchExpansionConfig.PowerTrendSeconds"/>로 부드럽게 (0초 틱은 건너뜀).</summary>
        private void UpdateTrend(in PowerBudget b)
        {
            if (b.Dt <= 0f)
                return;
            if (_lastSupply < 0f)
            {
                _lastSupply = b.Supply;
                SupplySlope = 0f;
                return;
            }
            float raw = (b.Supply - _lastSupply) / b.Dt;
            float a = b.Dt / (Math.Max(0.1f, TrendSeconds) + b.Dt);
            SupplySlope += (raw - SupplySlope) * a;
            _lastSupply = b.Supply;
        }

        // ---------------- 알림 (자원 단계 바로 뒤) ----------------

        public override void Tick(float dt)
        {
            if (!Active)
            {
                if (_shed.Count > 0)
                    ClearShed();
                _lastCount = 0;
                _noticed = false;
                return;
            }
            int n = _shed.Count;
            if (dt > 0f && n > 0 && _lastCount == 0 && Sim.ElapsedSeconds - _lastNoticeAt >= NoticeSeconds)
            {
                _lastNoticeAt = Sim.ElapsedSeconds;
                _noticed = true;
                Sim.Report(Predictive
                    ? $"부하 분산: 곧 전력이 모자라 끄는 차례대로 {ShedSummary()}을 미리 껐어요"
                    : $"전력 부족: 끄는 차례대로 {ShedSummary()}을 껐어요 (나머지는 제 효율)", false);
            }
            else if (dt > 0f && n == 0 && _lastCount > 0 && _noticed)
            {
                _noticed = false;
                Sim.Report("전력 여유: 꺼 둔 모듈을 모두 다시 켰어요", true);
            }
            _lastCount = n;
        }

        public override void OnModuleRemoved(ModuleInstance module)
        {
            if (module != null && _shed.Remove(module))
                ShedChanged?.Invoke(module, false);
        }

        // ---------------- 세이브 ----------------

        [Serializable]
        private sealed class State
        {
            public int Mode;
            public List<int> Order = new List<int>();
            /// <summary>꺼 둔 모듈 (모듈 번호).</summary>
            public List<int> Shed = new List<int>();
        }

        /// <summary>기본 (고르게 낮춤 · 기본 차례 · 꺼진 것 없음)이면 저장 칸 없음 (= 전과 같은 세이브).</summary>
        public override string Capture(Func<ModuleInstance, int> indexOf)
        {
            if (_mode == PowerShedMode.Even && OrderIsDefault && _shed.Count == 0)
                return null;
            var s = new State { Mode = (int)_mode };
            foreach (var c in _order)
                s.Order.Add((int)c);
            foreach (var m in Sim != null ? (IEnumerable<ModuleInstance>)Sim.Grid.Modules : _shed) // 그리드 순서 (저장 글자가 늘 같게)
            {
                if (!_shed.Contains(m))
                    continue;
                int index = indexOf(m);
                if (index >= 0)
                    s.Shed.Add(index);
            }
            return JsonUtility.ToJson(s);
        }

        public override void Restore(string state, Func<int, ModuleInstance> moduleAt)
        {
            var s = string.IsNullOrEmpty(state) ? null : JsonUtility.FromJson<State>(state);
            if (s == null)
                return;
            _mode = s.Mode == (int)PowerShedMode.Ordered ? PowerShedMode.Ordered : PowerShedMode.Even;
            var order = new List<ModuleCategory>();
            if (s.Order != null)
                foreach (int c in s.Order)
                    order.Add((ModuleCategory)c);
            if (PowerPriority.IsValidOrder(order))
                for (int i = 0; i < _order.Length; i++)
                    _order[i] = order[i];
            _shed.Clear();
            if (s.Shed != null && _mode == PowerShedMode.Ordered)
            {
                foreach (int index in s.Shed)
                {
                    var m = moduleAt(index);
                    if (m != null)
                        _shed.Add(m);
                }
            }
            _lastCount = _shed.Count;
            Changed?.Invoke();
        }
    }
}
