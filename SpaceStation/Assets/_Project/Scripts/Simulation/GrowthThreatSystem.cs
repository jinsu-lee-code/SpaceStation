using System;
using SpaceStation.Core;
using SpaceStation.Data;
using UnityEngine;

namespace SpaceStation.Simulation
{
    /// <summary>
    /// 13-2 타이쿤판 성장 비례 위협 (TYCOON.md K2-1, BALANCE 42번). 공통 고리(<see cref="IEventScale"/> · 파업 기준 보정)에 붙어
    /// 등급 표 대신 정거장 상태가 위기 크기를 정한다. 등급은 위기 종류만 연다(13-1 해금 선택).
    /// - 노출 면 총합(우주로 드러난 면) → 운석 · 유성우 개수, 이벤트 간격 — 넓게 퍼지면 커지고, 촘촘히 짓거나 덮으면 줄어듦
    /// - 모듈 수 → 이벤트 강도 (산소 누출 비율 · 태양 폭풍 시간 · 보급선 양)
    /// - 밀집도(인구 ÷ 거주 수용) → 파업 기준 만족도 +
    /// 칸 단위 열은 이미 발열 모듈 배치에 비례하므로 그대로.
    /// </summary>
    public sealed class GrowthThreatSystem : StationSystem, IEventScale
    {
        public const string SystemKey = "growth-threat";

        private readonly GrowthThreatConfig _config;
        private bool _dirty = true;
        private int _lastCount = -1;
        private float _hitsMin = 1f, _hitsMax = 1f, _interval = 1f, _intensity = 1f, _shower = -1f;

        public GrowthThreatSystem(GrowthThreatConfig config)
        {
            _config = config ? config : throw new ArgumentNullException(nameof(config));
        }

        /// <summary>
        /// 13-7 (사용자 결정 2026-10-16): 난이도의 등급별 이벤트 간격 배율도 성장 곡선에 곱함.
        /// 등급 i의 배율 = 난이도를 적용한 등급표 값 ÷ 원래 등급표 값 (원래 등급표가 없으면 1).
        /// </summary>
        private Func<int, float> _intervalScale = _ => 1f;

        /// <summary>지금 등급의 난이도 간격 배율 (쉬움 &gt; 1 = 덜 자주).</summary>
        public float DifficultyIntervalScale => _intervalScale(Sim.Progression.GradeIndex);

        /// <summary>시뮬레이션에 붙이고 이벤트 규모 · 파업 기준을 정하는 쪽으로 연결. 세이브 복원 전에 부른다.</summary>
        /// <param name="baseGrades">난이도를 적용하기 전 등급표 (난이도 간격 배율을 곡선에 곱할 때, null이면 곱하지 않음)</param>
        public static GrowthThreatSystem AttachTo(StationSimulation sim, GrowthThreatConfig config, StationGradeConfig baseGrades = null)
        {
            var system = sim.AddSystem(new GrowthThreatSystem(config), TickStepNames.Progression);
            if (baseGrades != null)
            {
                system._intervalScale = grade =>
                {
                    if (grade < 0 || grade >= baseGrades.Grades.Count || grade >= sim.Progression.GradeCount)
                        return 1f;
                    float b = baseGrades.Grades[grade].EventIntervalMultiplier;
                    return b > 0f ? sim.Progression.GetGrade(grade).EventIntervalMultiplier / b : 1f;
                };
            }
            sim.SetEventScale(system);
            if (sim.Crisis != null)
                sim.Crisis.ThresholdModifier = () => system.CrowdingThreshold;
            if (sim.MeteorShower != null)
                sim.MeteorShower.HitsMultiplier = () => system.ShowerMultiplier >= 0f ? system.ShowerMultiplier : sim.Balance.ShowerHitsMultiplier; // 작은 정거장 유성우 완화
            var info = sim.ModuleInfoText; // ⑦ 외곽 설계 한 줄 (판 고리 — 앞서 붙은 줄 뒤에)
            sim.ModuleInfoText = m =>
            {
                string a = info?.Invoke(m), b = system.ShellInfo(m);
                return string.IsNullOrEmpty(a) ? b : string.IsNullOrEmpty(b) ? a : a + "\n" + b;
            };
            return system;
        }

        public override string Key => SystemKey;
        public GrowthThreatConfig Config => _config;
        /// <summary>우주로 노출된 면 총합.</summary>
        public int Exposure { get; private set; }
        /// <summary>
        /// 연구 화면 ⑦ 외곽 설계 (다리): 위협 규모를 정하는 노출 면 = 구조 프레임 · 장갑 격벽 (<see cref="GrowthThreatConfig.ShellModules"/>)의 면만 × <see cref="ResearchEffects.FrameExposureScale"/>
        /// (1차 0.5 · 2차 0.25). 다리가 없으면 <see cref="Exposure"/>와 같음 (정수 합 그대로 → 운석 개수 · 간격 · 유성우가 예전 그대로).
        /// 운석이 맞을 곳 무게 (<see cref="DamageSystem.ModuleMeteorWeight"/>)는 바꾸지 않음.
        /// </summary>
        public float WeightedExposure { get; private set; }
        /// <summary>⑦ 외곽 설계가 덜 센 면 (= <see cref="Exposure"/> − <see cref="WeightedExposure"/>, 다리 없음 = 0).</summary>
        public float ShellSaved => Math.Max(0f, Exposure - WeightedExposure);
        /// <summary>등급 조건으로 세는 모듈 수.</summary>
        public int ModuleCount { get; private set; }
        /// <summary>밀집도 = 인구 ÷ 거주 수용 (수용 0이면 0).</summary>
        public float Crowding => Sim.Resources.HousingCapacity > 0 ? (float)Sim.Resources.Population / Sim.Resources.HousingCapacity : 0f;
        /// <summary>밀집도 때문에 파업 기준 만족도에 더해지는 값.</summary>
        public float CrowdingThreshold => _config.CrowdingThreshold(Crowding);

        public int MeteorHitsMin
        {
            get
            {
                Refresh();
                var (now, next) = Band();
                return Math.Max(1, Mathf.RoundToInt(Clamp(_hitsMin, now?.MeteorHitsMin, next?.MeteorHitsMin)));
            }
        }

        public int MeteorHitsMax
        {
            get
            {
                Refresh();
                var (now, next) = Band();
                return Math.Max(MeteorHitsMin, Mathf.RoundToInt(Clamp(_hitsMax, now?.MeteorHitsMax, next?.MeteorHitsMax)));
            }
        }

        public float EventIntervalMultiplier
        {
            get
            {
                Refresh();
                var (now, next) = Band();
                float curve = _interval * DifficultyIntervalScale; // 13-7 난이도 배율
                // 간격은 작을수록 위험 → 지금 등급 값이 상한, 다음 등급 값이 하한 (등급표는 이미 난이도가 적용된 값)
                if (now == null)
                    return Mathf.Max(0.05f, curve);
                float v = Mathf.Min(curve, now.EventIntervalMultiplier);
                if (next != null && next.EventIntervalMultiplier < now.EventIntervalMultiplier)
                    v = Mathf.Max(v, next.EventIntervalMultiplier);
                return Mathf.Max(0.05f, v);
            }
        }

        /// <summary>
        /// 13-2 보강 (사용자 결정 2026-10-15: 등급 띠 안에서만 비례): 위협은 지금 등급 값 ~ 다음 등급 값 사이.
        /// 다음 등급 값이 지금보다 크지 않으면(도시급부터 등급 표가 같음) 상한 없이 계속 커짐. 등급 띠를 끄면 (null, null).
        /// </summary>
        private (StationGrade Now, StationGrade Next) Band()
        {
            if (!_config.ClampToGradeBand)
                return (null, null);
            return (Sim.Progression.Current, Sim.Progression.Next);
        }

        /// <summary>value를 [now, next] 사이로 (next가 now보다 크지 않으면 하한만). now가 null이면 그대로.</summary>
        private static float Clamp(float value, float? now, float? next)
        {
            if (now == null)
                return value;
            float v = Mathf.Max(value, now.Value);
            if (next != null && next.Value > now.Value)
                v = Mathf.Min(v, next.Value);
            return v;
        }

        /// <summary>유성우 배율 (노출 면 기준, 기준점이 없으면 -1).</summary>
        public float ShowerMultiplier
        {
            get
            {
                Refresh();
                return _shower;
            }
        }

        public float EventIntensityMultiplier
        {
            get
            {
                Refresh();
                var (now, next) = Band();
                return Mathf.Max(0.05f, Clamp(_intensity, now?.EventIntensityMultiplier, next?.EventIntensityMultiplier));
            }
        }

        public override void Tick(float dt) => Refresh();

        public override void OnModulePlaced(ModuleInstance module) => _dirty = true;
        public override void OnModuleRemoved(ModuleInstance module) => _dirty = true;
        public override void OnModuleMoved(ModuleInstance module) => _dirty = true;

        /// <summary>모듈이 바뀌었으면 노출 면 · 모듈 수를 다시 센다 (틱마다 · 규모를 읽을 때).</summary>
        public void Refresh()
        {
            int count = Sim.Grid.Modules.Count;
            float scale = Sim.Effects.FrameExposureScale; // ⑦ 외곽 설계 (다리 없음 = 1)
            if (!_dirty && count == _lastCount && scale == _lastScale)
                return; // 알림 없이 바뀐 경우(세이브 복원 등)도 개수로 잡음 · 다리를 마치면 배율로 잡음
            _dirty = false;
            _lastCount = count;
            _lastScale = scale;
            int exposure = 0;
            float weighted = 0f;
            foreach (var m in Sim.Grid.Modules)
            {
                int faces = DamageSystem.CountExposedFaces(Sim.Grid, m);
                exposure += faces;
                weighted += scale < 1f && _config.IsShell(m.Data) ? faces * scale : faces;
            }
            Exposure = exposure;
            WeightedExposure = weighted;
            ModuleCount = StationProgression.CountGradeModules(Sim.Grid);
            (_hitsMin, _hitsMax, _interval) = _config.AtExposure(weighted);
            _shower = _config.ShowerAt(weighted);
            _intensity = _config.IntensityAt(ModuleCount);
        }

        private float _lastScale = 1f;

        /// <summary>⑦ 모듈 정보 창 한 줄: 외곽 설계로 위협 셈에서 덜 세는 모듈 (다리 없음 · 대상 아님 = null).</summary>
        public string ShellInfo(ModuleInstance module)
        {
            float scale = Sim.Effects.FrameExposureScale;
            if (module == null || scale >= 1f || !_config.IsShell(module.Data))
                return null;
            return $"외곽 설계: 위협 규모 셈 노출 면 ×{scale:0.##} (운석이 맞을 곳은 그대로)";
        }
    }
}
