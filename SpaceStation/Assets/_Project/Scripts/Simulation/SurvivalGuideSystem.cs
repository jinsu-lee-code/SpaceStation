using System;
using System.Collections.Generic;
using System.Text;
using SpaceStation.Core;
using SpaceStation.Data;
using UnityEngine;

namespace SpaceStation.Simulation
{
    /// <summary>
    /// 4a 초반 생존 안내 (타이쿤판, 2026-12-06 4번 검증 뒤 사용자 결정 "안내로 먼저 — 수치는 그대로", <see cref="SurvivalGuideConfig"/>).
    /// 처음 하는 플레이어가 무너진 고리를 무너지기 전에 알림 한 줄로 (게임 수치는 바꾸지 않음):
    /// - 밤 전력 예고: 밤이 오기 전 (설정 초) 밤 동안 가동률을 어림해 모자라면 — 배터리 방전 한도 · 저장량 · 연료전지 정지 (물 20%)를 숫자로 (밤마다 한 번)
    /// - 노후 파괴 예고: 내구도가 낮아진 모듈 (모듈마다 한 번, 여럿이면 한 줄)
    /// - 수리 슬롯 안내: 수리 대기가 쌓였는데 슬롯을 늘리는 모듈이 없을 때 (판에 한 번)
    /// - 방어 안내: 운석이 한꺼번에 여러 곳을 맞혔는데 방어 모듈이 없을 때 (판에 한 번)
    /// 튜토리얼 중에는 쉼 (튜토리얼이 같은 것을 가르침).
    /// </summary>
    public sealed class SurvivalGuideSystem : StationSystem
    {
        public const string SystemKey = "survival-guide";

        private readonly SurvivalGuideConfig _config;
        private int _nightCycleWarned = -1;
        private readonly HashSet<ModuleInstance> _decayWarned = new HashSet<ModuleInstance>();
        private readonly List<DurabilityInfo> _decayNew = new List<DurabilityInfo>();
        private readonly List<ModuleInstance> _branch = new List<ModuleInstance>();
        private float _lastDecayWarnAt = float.NegativeInfinity;
        private bool _repairHinted, _defenseHinted;
        private int _lastDamagedCount;

        /// <summary>알림을 냄 (글, 경고인지) — 시험용 (화면은 시뮬레이션 알림 줄로 받음).</summary>
        public event Action<string> Guided;

        public SurvivalGuideSystem(SurvivalGuideConfig config)
        {
            _config = config ? config : throw new ArgumentNullException(nameof(config));
        }

        /// <summary>시뮬레이션에 붙임 (이벤트 단계 뒤 — 같은 틱의 운석 파손을 봄). 세이브 복원 전에 부른다.</summary>
        public static SurvivalGuideSystem AttachTo(StationSimulation sim, SurvivalGuideConfig config) =>
            sim.AddSystem(new SurvivalGuideSystem(config), TickStepNames.Events);

        public override string Key => SystemKey;
        public SurvivalGuideConfig Config => _config;

        public override void Tick(float dt)
        {
            var damage = Sim.Damage;
            if (dt <= 0f || Sim.Session.IsGameOver || (Sim.Tutorial != null && Sim.Tutorial.Active))
            {
                _lastDamagedCount = damage.DamagedCount;
                return;
            }
            CheckNight();
            CheckDecay();
            CheckRepairQueue();
            CheckMeteorBurst();
            _lastDamagedCount = damage.DamagedCount;
        }

        // ---------------- 밤 전력 ----------------

        /// <summary>밤 전력 어림 (순수 — 시험). 배터리는 초당 한도 안에서 모자란 만큼만 꺼내고, 저장이 바닥나면 그 뒤는 배터리 없이.</summary>
        public struct NightPlan
        {
            public float Demand, Supply, BatteryRate, BatteryCharge, NightLength;
            /// <summary>배터리가 버티는 동안 가동률 (0 ~ 1, 최소 효율 반영 전).</summary>
            public float BatteryEfficiency;
            /// <summary>배터리가 바닥난 뒤 가동률.</summary>
            public float AfterEfficiency;
            /// <summary>배터리가 버티는 시간 (밤보다 길면 밤 길이).</summary>
            public float BatterySeconds;

            public bool BatteryRunsOut => BatterySeconds < NightLength - 0.5f;
            public float Worst => BatteryRunsOut ? Mathf.Min(BatteryEfficiency, AfterEfficiency) : BatteryEfficiency;

            public static NightPlan Estimate(float demand, float supply, float batteryRate, float batteryCharge, float nightLength)
            {
                var p = new NightPlan { Demand = demand, Supply = supply, BatteryRate = batteryRate, BatteryCharge = batteryCharge, NightLength = nightLength };
                if (demand <= 0f)
                {
                    p.BatteryEfficiency = p.AfterEfficiency = 1f;
                    p.BatterySeconds = nightLength;
                    return p;
                }
                float shortfall = Mathf.Max(0f, demand - supply);
                float use = Mathf.Min(batteryRate, shortfall);
                p.BatterySeconds = use > 0f ? Mathf.Min(nightLength, batteryCharge / use) : nightLength;
                p.BatteryEfficiency = Mathf.Min(1f, (supply + use) / demand);
                p.AfterEfficiency = Mathf.Min(1f, supply / demand);
                return p;
            }
        }

        private void CheckNight()
        {
            var day = Sim.DayNight;
            if (day == null || !day.Enabled)
                return;
            float t = Sim.ElapsedSeconds;
            if (!day.IsDay(t) || day.TimeUntilPhaseChange(t) > _config.NightLead)
                return;
            int cycle = Mathf.FloorToInt(t / day.Period);
            if (cycle == _nightCycleWarned)
                return;
            _nightCycleWarned = cycle;

            var r = Sim.Resources;
            float baseSupply = 0f;
            bool fuelHeld = false;
            ModuleData fuelCell = null;
            foreach (var m in Sim.Grid.Modules)
            {
                var data = m.Data;
                if (data == null || !Sim.Connectivity.IsActive(m) || Sim.Damage.IsDamaged(m))
                    continue;
                if (data.OnDemandPower)
                {
                    fuelCell = data;
                    if (r.IsHeldByReserve(data))
                        fuelHeld = true;
                    continue;
                }
                if (data.SolarPowered)
                    continue;
                foreach (var a in data.Production)
                    if (a.Type == ResourceType.Power)
                        baseSupply += a.Amount;
            }
            var plan = NightPlan.Estimate(r.PowerDemand, baseSupply + r.OnDemandCapacity, r.BatteryRate, r.BatteryCharge, day.NightLength);
            if (plan.Worst >= _config.NightWarnEfficiency)
                return;
            float floor = r.Effects != null ? r.Effects.MinPowerEfficiency : 0f;
            var sb = new StringBuilder(160);
            sb.Append($"밤 {day.TimeUntilPhaseChange(t):0}초 전 · 밤 전력 부족 예상: 수요 {plan.Demand:0.#} · 밤 발전 {plan.Supply:0.#} + 배터리 초당 최대 {plan.BatteryRate:0.#}");
            sb.Append($" → 가동률 약 {Mathf.Max(floor, plan.Worst) * 100f:0}%");
            if (plan.BatteryRunsOut && plan.BatteryRate > 0f)
                sb.Append($" (배터리 저장 {plan.BatteryCharge:0}은 밤 {plan.NightLength:0}초 중 {plan.BatterySeconds:0}초분)");
            if (fuelHeld && fuelCell != null)
                sb.Append($" · {fuelCell.DisplayName} 멈춤 (물 {fuelCell.InputReserveRatio * 100f:0}% 이하)");
            sb.Append(" · 배터리 · 보조 발전을 더하거나 전력 쓰는 모듈을 줄이세요");
            Guide(sb.ToString());
        }

        // ---------------- 노후 ----------------

        private void CheckDecay()
        {
            float line = _config.DecayWarnDurability;
            _decayNew.Clear();
            foreach (var info in Sim.Durability.Modules)
            {
                var m = info.Module;
                if (info.Current > line + 10f)
                {
                    _decayWarned.Remove(m); // 정비 · 재건축으로 올라감 → 다시 내려가면 다시 알림
                    continue;
                }
                if (info.Current <= line && !_decayWarned.Contains(m) && !Sim.Damage.IsDamaged(m))
                    _decayNew.Add(info);
            }
            if (_decayNew.Count == 0 || Sim.ElapsedSeconds - _lastDecayWarnAt < _config.DecayWarnInterval)
                return;
            _lastDecayWarnAt = Sim.ElapsedSeconds;
            DurabilityInfo lowest = null;
            foreach (var info in _decayNew)
            {
                _decayWarned.Add(info.Module);
                if (lowest == null || info.Current < lowest.Current)
                    lowest = info;
            }
            string name = lowest.Module.Data != null ? lowest.Module.Data.DisplayName : "모듈";
            string more = _decayNew.Count > 1 ? $" 외 {_decayNew.Count - 1}개" : "";
            Sim.CollectBranch(lowest.Module, _branch); // X3: 받치는 모듈 수
            int support = Mathf.Max(0, _branch.Count - 1);
            string cut = support > 0 ? $" · 받치는 {support}개도 끊김" : "";
            Guide($"곧 노후로 부서짐: {name}{more} (내구도 {lowest.Current:0}){cut} → 모듈을 골라 [정비]");
        }

        // ---------------- 한 번만 ----------------

        private void CheckRepairQueue()
        {
            var bay = _config.RepairBay;
            if (_repairHinted || bay == null || Sim.Damage.Queue.Count < _config.RepairQueueHint || !Sim.Progression.IsUnlocked(bay) || HasModule(d => d.RepairSlots > 0))
                return;
            _repairHinted = true;
            Guide($"수리 대기 {Sim.Damage.Queue.Count} · 수리는 한 번에 {Sim.Damage.RepairCapacity}곳씩 → {bay.DisplayName}을(를) 지으면 동시에 +{bay.RepairSlots} (산업 탭)");
        }

        private void CheckMeteorBurst()
        {
            int fresh = Sim.Damage.DamagedCount - _lastDamagedCount;
            if (_defenseHinted || fresh < _config.MeteorHitsHint || HasModule(d => d.IsDecoy || d.IsShield || d.IsTurret))
                return;
            var decoy = _config.Decoy;
            var shield = _config.Shield;
            bool decoyOpen = decoy != null && Sim.Progression.IsUnlocked(decoy);
            bool shieldOpen = shield != null && Sim.Progression.IsUnlocked(shield);
            if (!decoyOpen && !shieldOpen)
                return; // 아직 못 지음 — 열린 뒤 다음 큰 운석 때
            _defenseHinted = true;
            var sb = new StringBuilder($"운석이 한꺼번에 {fresh}곳 · 정거장이 커질수록 늘어남 → 방어 탭:");
            if (decoyOpen)
                sb.Append($" {decoy.DisplayName} = 근처 운석을 대신 맞음 ({decoy.DecoyChance * 100f:0}%)");
            if (shieldOpen)
                sb.Append($"{(decoyOpen ? " ·" : "")} {shield.DisplayName} = 반경 {shield.ShieldRadius}칸 운석 피해 -{shield.ShieldReduction * 100f:0}%");
            Guide(sb.ToString());
        }

        private bool HasModule(Func<ModuleData, bool> match)
        {
            foreach (var m in Sim.Grid.Modules)
                if (m.Data != null && Sim.Connectivity.IsActive(m) && match(m.Data))
                    return true;
            return false;
        }

        private void Guide(string message)
        {
            Sim.Report(message, false);
            Guided?.Invoke(message);
        }

        // ---------------- 세이브 ----------------

        [Serializable]
        private sealed class State
        {
            public bool RepairHinted, DefenseHinted;
        }

        public override string Capture(Func<ModuleInstance, int> indexOf) =>
            JsonUtility.ToJson(new State { RepairHinted = _repairHinted, DefenseHinted = _defenseHinted });

        public override void Restore(string state, Func<int, ModuleInstance> moduleAt)
        {
            if (string.IsNullOrEmpty(state))
                return;
            var s = JsonUtility.FromJson<State>(state);
            if (s == null)
                return;
            _repairHinted = s.RepairHinted;
            _defenseHinted = s.DefenseHinted;
        }
    }
}
