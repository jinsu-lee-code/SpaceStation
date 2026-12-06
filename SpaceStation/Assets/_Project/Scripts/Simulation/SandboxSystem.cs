using System;
using SpaceStation.Data;

namespace SpaceStation.Simulation
{
    /// <summary>
    /// 12-12 타이쿤판 자유 건설 (사용자 결정 2026-11-20 · 2026-11-29, TYCOON.md K3): 엔드리스와 같은 시스템 위의 새 게임 설정.
    /// - 자원 무한: 저장 자원 늘 가득 · 짓기 · 합성 비용 없음 · 전력은 그대로 (<see cref="ResourceSimulation.Unlimited"/>)
    /// - 모든 모듈: 기본 + 진화 (건설 메뉴에 바로 — 메뉴 쪽은 <see cref="StationSimulation.FreeBuild"/>를 봄) · 모든 레시피 (<see cref="SynthesisSystem.AllRecipesOpen"/>)
    /// - 해금 선택 규칙 모두 열림 (이 시스템이 <see cref="IStationRules"/>) · 등급 한도 없음 (<see cref="StationProgression.NoLimits"/>) · 게임 오버 없음
    /// - 위기 세기: 끔 = 위기 멈춤 (<see cref="EventScheduler.Suppressed"/>) · 피해 없음 · 내부 사고 손실 없음 /
    ///   약하게 = 이벤트 간격 2배 (난이도 복사본 + 유성우 · 방문) · 운석 수 · 이벤트 강도 · 습격 포격 절반 · 역병 · 비리 확률 절반 / 보통 = 노멀 그대로.
    /// 저장할 상태 없음 (판 설정은 저장 정보 <see cref="SpaceStation.Save.SaveMeta.Sandbox"/>).
    /// </summary>
    public sealed class SandboxSystem : IStationRules
    {
        public SandboxCrisis Crisis { get; }

        private SandboxSystem(SandboxCrisis crisis) => Crisis = crisis;

        public bool Allows(StationRule rule) => true;

        /// <summary>모든 붙이기 (성장 위협 · 역병 · 비리 · 중간 등급 · 상징 모듈) 뒤, 세이브 복원 전에.</summary>
        public static SandboxSystem AttachTo(StationSimulation sim, SandboxCrisis crisis, PlagueSystem plague = null, CorruptionSystem corruption = null)
        {
            if (sim == null)
                return null;
            var system = new SandboxSystem(crisis);
            sim.FreeBuild = true;
            sim.SetRules(system);
            sim.Resources.Unlimited = true;
            if (sim.Synthesis != null)
                sim.Synthesis.AllRecipesOpen = true;
            sim.Progression.NoLimits = true;
            sim.Progression.ExtraUnlock = _ => true; // 중간 등급 고리를 덮음 (모두 열림)
            sim.Session.NoGameOver = true;
            switch (crisis)
            {
                case SandboxCrisis.Off:
                    sim.Events.Suppressed = true;
                    sim.Damage.Immune = true;
                    sim.Incidents.MissScale = 0f;
                    break;
                case SandboxCrisis.Weak:
                {
                    var inner = sim.EventScale;
                    Func<IEventScale> source = inner is StationGrade ? () => sim.Progression.Current : (Func<IEventScale>)(() => inner);
                    sim.SetEventScale(new HalfScale(source));
                    if (sim.MeteorShower != null)
                    {
                        sim.MeteorShower.IntervalScale = () => 2f;
                        var hits = sim.MeteorShower.HitsMultiplier;
                        sim.MeteorShower.HitsMultiplier = () => (hits != null ? hits() : 1f) * 0.5f;
                        var raid = sim.MeteorShower.RaidHitScale;
                        sim.MeteorShower.RaidHitScale = () => (raid != null ? raid() : 1f) * 0.5f;
                    }
                    if (sim.Contact != null)
                    {
                        var interval = sim.Contact.IntervalScale;
                        sim.Contact.IntervalScale = () => (interval != null ? interval() : 1f) * 2f;
                    }
                    if (plague != null)
                        plague.ChanceScale = 0.5f;
                    if (corruption != null)
                        corruption.ChanceScale = 0.5f;
                    break;
                }
            }
            return system;
        }

        /// <summary>위기 약하게: 운석 수 · 이벤트 강도 절반 (간격은 난이도 복사본이 이미 2배).</summary>
        private sealed class HalfScale : IEventScale
        {
            private readonly Func<IEventScale> _inner;

            public HalfScale(Func<IEventScale> inner) => _inner = inner;

            public int MeteorHitsMin => Math.Max(1, (int)Math.Round(_inner().MeteorHitsMin * 0.5));
            public int MeteorHitsMax => Math.Max(MeteorHitsMin, (int)Math.Round(_inner().MeteorHitsMax * 0.5));
            public float EventIntervalMultiplier => _inner().EventIntervalMultiplier;
            public float EventIntensityMultiplier => _inner().EventIntensityMultiplier * 0.5f;
        }
    }
}
