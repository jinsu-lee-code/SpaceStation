using System;
using SpaceStation.Core;
using SpaceStation.Data;
using UnityEngine;

namespace SpaceStation.Simulation
{
    /// <summary>
    /// CONNECT_1121 7번 ④ 타이쿤판 지구급 상징 모듈 · 엔드리스 시작 (사용자 결정 2026-11-28, 추천안 — 값 = <see cref="SymbolConfig"/>).
    /// - 가동 중(연결 · 파손 아님 · 합성 중 아님)인 상징 모듈이 하나라도 있으면: 정거장 전체 생산 +10% (<see cref="StationSimulation.ModuleProductionScale"/>) ·
    ///   만족도 상한 +5 (<see cref="StationSimulation.SatisfactionCapBonus"/>) · 상인 · 학술 평판 +1/분. 여러 개 지어도 겹치지 않음.
    /// - 처음 가동되면 엔드리스 시작 → 10분마다 단계 +1: 방문 간격 −5%/단계 (바닥 50%, <see cref="ContactSystem.IntervalScale"/>) · 무법 선단 경계 습격 확률 +3%/단계 (최대 +30%, <see cref="ContactSystem.RaidChanceBonus"/>).
    ///   엔드리스는 상징 모듈이 부서져도 이어짐 (보너스 · 평판만 멈춤).
    /// - 엔드리스 2차 (외부 위협 2차 ⑥, 사용자 결정 2026-12-22): 단계마다 습격 규모 +5% (최대 +50%, <see cref="RaidFleetSystem.EndlessScale"/>) ·
    ///   5단계부터 정예 기함 (<see cref="RaidFleetSystem.EliteFlagship"/>) · 습격 중 가동 중이면 40초마다 빛줄기로 노림 대상을 침 (<see cref="RaidFleetSystem.FireBeam"/>).
    /// </summary>
    public sealed class SymbolSystem : StationSystem
    {
        public const string SystemKey = "symbol";

        private readonly SymbolConfig _config;
        private float _endlessSeconds;
        private float _beamCharge;

        public event Action Changed;
        /// <summary>상징 모듈이 처음 가동된 순간 = 엔드리스 시작 (세이브를 불러올 때는 오지 않음) — 결과 화면 완성 배너 (2026-12-05).</summary>
        public event Action Completed;

        public SymbolSystem(SymbolConfig config) => _config = config ? config : throw new ArgumentNullException(nameof(config));

        /// <summary>시뮬레이션에 붙임 (세이브 복원 전에, 공급 사슬 뒤) — 생산 · 만족도 상한 · 정보 창 · 외부 접촉 고리를 감쌈.</summary>
        public static SymbolSystem AttachTo(StationSimulation sim, SymbolConfig config)
        {
            if (sim == null || config == null || config.Symbol == null)
                return null;
            var system = sim.AddSystem(new SymbolSystem(config), TickStepNames.Progression);
            var production = sim.ModuleProductionScale;
            sim.ModuleProductionScale = m => (production != null ? production(m) : 1f) * system.ProductionMultiplier;
            var cap = sim.SatisfactionCapBonus;
            sim.SatisfactionCapBonus = () => (cap != null ? cap() : 0f) + system.SatisfactionBonus;
            var info = sim.ModuleInfoText;
            sim.ModuleInfoText = m =>
            {
                string a = info?.Invoke(m), b = system.Info(m);
                return string.IsNullOrEmpty(a) ? b : string.IsNullOrEmpty(b) ? a : a + "\n" + b;
            };
            if (sim.Contact != null)
            {
                var interval = sim.Contact.IntervalScale;
                sim.Contact.IntervalScale = () => (interval != null ? interval() : 1f) * system.IntervalScale;
                var raid = sim.Contact.RaidChanceBonus;
                sim.Contact.RaidChanceBonus = () => (raid != null ? raid() : 0f) + system.RaidBonus;
            }
            if (sim.RaidFleet != null)
            {
                var scale = sim.RaidFleet.EndlessScale;
                sim.RaidFleet.EndlessScale = () => (scale != null ? scale() : 1f) * system.RaidScale;
                var elite = sim.RaidFleet.EliteFlagship;
                sim.RaidFleet.EliteFlagship = () => (elite != null && elite()) || system.EliteNow;
            }
            return system;
        }

        public override string Key => SystemKey;
        public SymbolConfig Config => _config;

        /// <summary>상징 모듈이 처음 가동된 뒤 (엔드리스).</summary>
        public bool Started { get; private set; }
        /// <summary>지금 가동 중인 상징 모듈이 있는지 (지난 틱).</summary>
        public bool Active { get; private set; }
        /// <summary>엔드리스가 이어진 시간 (초).</summary>
        public float EndlessSeconds => _endlessSeconds;
        /// <summary>상징 모듈이 처음 가동된 플레이 시각 (시뮬레이션 초) — 엔드리스 전이면 -1. 결과 화면 기록 줄 (2026-12-05).</summary>
        public float CompletedAtSeconds => Started && Sim != null ? Math.Max(0f, Sim.ElapsedSeconds - _endlessSeconds) : -1f;
        /// <summary>엔드리스 단계 (시작 전 0, 완성 = 1).</summary>
        public int Level => Started ? 1 + (int)Math.Floor(_endlessSeconds / (_config.LevelMinutes * 60f)) : 0;

        public float ProductionMultiplier => Active ? 1f + _config.ProductionBonus : 1f;
        public float SatisfactionBonus => Active ? _config.SatisfactionBonus : 0f;
        public float IntervalScale => Started ? Math.Max(_config.MinIntervalScale, 1f - _config.IntervalStep * Level) : 1f;
        public float RaidBonus => Started ? Math.Min(_config.MaxRaidBonus, _config.RaidStep * Level) : 0f;

        /// <summary>엔드리스 2차: 습격 규모 배율 (시작 전 1).</summary>
        public float RaidScale => Started ? 1f + Math.Min(_config.MaxRaidScale, _config.RaidScaleStep * Level) : 1f;
        /// <summary>엔드리스 2차: 지금 오는 기함이 정예인지.</summary>
        public bool EliteNow => Started && _config.EliteLevel > 0 && Level >= _config.EliteLevel;
        /// <summary>빛 반격이 모인 정도 (0 ~ 1, 습격이 없으면 0).</summary>
        public float BeamCharge => _config.BeamSeconds > 0f ? Mathf.Clamp01(_beamCharge / _config.BeamSeconds) : 0f;

        /// <summary>습격 중 프리즘이 가동 중이면 빛을 모아 쏨. 멈추면 모으던 빛이 그대로 남고, 습격이 끝나면 비움.</summary>
        private void TickBeam(float dt, ModuleInstance prism)
        {
            var raid = Sim.RaidFleet;
            if (raid == null || !raid.Active)
            {
                _beamCharge = 0f;
                return;
            }
            if (prism == null || _config.BeamSeconds <= 0f || _config.BeamDamage <= 0f)
                return;
            _beamCharge += dt;
            if (_beamCharge >= _config.BeamSeconds && raid.FireBeam(prism, _config.BeamDamage))
                _beamCharge = 0f;
        }

        private bool Running(ModuleInstance m)
            => m.Data == _config.Symbol && Sim.IsRunning(m) && !Sim.Damage.IsDamaged(m) && !Sim.IsHalted(m);

        public override void Tick(float dt)
        {
            if (dt <= 0f || Sim.Session.IsGameOver)
                return;
            ModuleInstance prism = null;
            foreach (var m in Sim.Grid.Modules)
            {
                if (Running(m))
                {
                    prism = m;
                    break;
                }
            }
            bool active = prism != null;
            int before = Level;
            if (active && !Started)
            {
                Started = true;
                Sim.Report($"상징 모듈 '{_config.Symbol.DisplayName}' 완성 · 엔드리스 시작: 정거장 생산 +{_config.ProductionBonus * 100f:0}% · 만족도 상한 +{_config.SatisfactionBonus:0}, {_config.LevelMinutes:0}분마다 방문이 잦아지고 습격이 커집니다", true);
                Completed?.Invoke();
            }
            if (active != Active)
            {
                Active = active;
                if (Started && !active)
                    Sim.Report($"상징 모듈이 멈췄습니다 · 생산 · 만족도 보너스와 명성이 멈춤 (엔드리스는 이어짐)", false);
                Changed?.Invoke();
            }
            if (Started)
                _endlessSeconds += dt;
            TickBeam(dt, prism);
            if (active && Sim.Contact != null && _config.FameReputationPerMinute > 0f)
            {
                float rep = _config.FameReputationPerMinute * dt / 60f;
                Sim.Contact.AdjustReputation(ContactFaction.Merchant, rep);
                Sim.Contact.AdjustReputation(ContactFaction.Scholar, rep);
            }
            if (Level != before && before > 0)
            {
                Sim.Report($"엔드리스 {Level}단계: 방문 간격 {IntervalScale * 100f:0}% · 무법 선단 습격 +{RaidBonus * 100f:0}% · 습격 규모 +{(RaidScale - 1f) * 100f:0}%{(EliteNow && before < _config.EliteLevel ? " · 이제 정예 기함이 옵니다" : "")}", false);
                Changed?.Invoke();
            }
        }

        /// <summary>정보 창 두세 줄 (한 줄 24자 안쪽).</summary>
        public string Info(ModuleInstance module)
        {
            if (module == null || module.Data != _config.Symbol)
                return null;
            string line1 = $"상징 · 생산 +{_config.ProductionBonus * 100f:0}% · 상한 +{_config.SatisfactionBonus:0}";
            if (!Started)
                return line1 + "\n가동되면 엔드리스 시작";
            string line2 = $"\n엔드리스 {Level}단계 · 방문 {IntervalScale * 100f:0}%";
            return line1 + line2 + (Sim.RaidFleet != null ? $"\n습격 +{(RaidScale - 1f) * 100f:0}% · 빛 반격 {_config.BeamSeconds:0}초마다" : "");
        }

        // ---------------- 세이브 ----------------

        [Serializable]
        private sealed class State
        {
            public bool Started;
            public float Seconds;
            public float Beam;
        }

        public override string Capture(Func<ModuleInstance, int> indexOf)
            => Started ? JsonUtility.ToJson(new State { Started = true, Seconds = _endlessSeconds, Beam = _beamCharge }) : null;

        public override void Restore(string state, Func<int, ModuleInstance> moduleAt)
        {
            if (string.IsNullOrEmpty(state))
                return;
            var s = JsonUtility.FromJson<State>(state);
            if (s == null)
                return;
            Started = s.Started;
            _endlessSeconds = s.Seconds;
            _beamCharge = Math.Max(0f, s.Beam);
        }
    }
}
