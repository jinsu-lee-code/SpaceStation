using System;
using SpaceStation.Core;
using UnityEngine;

namespace SpaceStation.Simulation
{
    /// <summary>
    /// 여객 도킹 포트 도착 안내판(12-5 <c>InteriorArrivalBoard</c>)이 보는 이민선 일정 — <see cref="StationSimulation.Arrivals"/>.
    /// 기본 = 이 포트 시계, 이민선을 따로 정하는 쪽(서사판 이민선 시계)이 있으면 그쪽이 바꿈 (사용자 결정 2026-10-25).
    /// </summary>
    public interface IArrivalSchedule
    {
        /// <summary>다음 이민선까지 (초, 일정이 없으면 -1).</summary>
        float TimeLeft { get; }
        /// <summary>지금까지 내린 주민 수.</summary>
        int Arrived { get; }
        /// <summary>이민선이 다녀간 횟수 (내린 주민이 없어도 셈) — 안내판이 늘어난 것을 보고 도착을 알림.</summary>
        int Visits { get; }
    }

    /// <summary>
    /// 12-5 여객 도킹 포트 — 주기적 이민선 (사용자 결정 2026-10-14, BALANCE 39번).
    /// 가동 중인 포트가 있으면 간격(기본 180초 ÷ 포트 수)마다 이민선이 와서, 빈 수용 인원이 있고 만족도가 기준(60) 이상이면
    /// 주민을 한꺼번에(최대 4명, 빈 자리까지) 내려 준다. 조건이 안 맞으면 그냥 떠남 (알림). 포트가 없으면 시계가 멈춤.
    /// </summary>
    public sealed class ImmigrationSystem : StationSystem, IArrivalSchedule
    {
        public const string SystemKey = "immigration";

        private float _timer = -1f;

        public override string Key => SystemKey;
        /// <summary>다음 이민선까지 (포트가 없으면 -1).</summary>
        public float TimeLeft => _timer;
        public int Arrived { get; private set; }
        /// <summary>이번 실행에서 이민선이 온 횟수 (내린 주민이 없어도 셈, 저장 안 함) — 12-5 도착 안내판이 도착을 알아챔.</summary>
        public int Visits { get; private set; }
        /// <summary>13-3 공통 고리: 이민선을 따로 정하는 쪽(서사판 이민선 시계)이 있으면 이 포트 시계를 끔.</summary>
        public bool Suppressed { get; set; }

        // 연구 화면 ⑩-5 이민선 예보 (2026-11-30): 다음 배 승객 수 (이 시계와 같은 계산 — 예보 · 실제가 같은 함수) · 정시 운행의 도착 전 알림 (한 배에 한 번, 저장 안 함)
        private int _noticedVisit = -1;

        /// <summary>⑩-5: 지금 이민선 간격 (초, 포트가 없으면 -1).</summary>
        public float Interval => Sim.ImmigrationPorts > 0 ? Sim.Balance.ImmigrationInterval / Sim.ImmigrationPorts : -1f;

        /// <summary>
        /// ⑩-5: visit번째 (0부터) 이민선에 탄 승객 수 — 빈 집과 상관없이 (내리는 수 = 빈 집까지). 이민선 규모 × 정책 + 포트 인접 승객 (CONNECT A8), 최소 1 · 그 위에 ⑩-8 명소 등록 승객 (탄 탈것 종류마다, 판 데이터 최대).
        /// </summary>
        public int PassengersFor(int visit)
            => Math.Max(1, Mathf.RoundToInt(Sim.Balance.ImmigrationSize * Sim.Effects.Policy(SpaceStation.Data.PolicyStat.ImmigrationSize)
                                            + Sim.ImmigrationPassengerBonus(visit))) // REVIEW_1115 5번 정책 (귀환 허가) · CONNECT A8 유입 ← 주거 (마중 — 포트를 차례로)
               + (Sim.LandmarkEvents != null ? Sim.LandmarkEvents.RidePassengers : 0); // 연구 화면 ⑩-8 명소 등록: 탄 탈것 종류마다 + (연구 전 = 0 — 정수 0을 더함 = 지금 그대로)

        /// <summary>⑩-5: 다음 이민선에 탄 승객 수 (지금 그대로면).</summary>
        public int NextPassengers => PassengersFor(Visits);

        public override void Tick(float dt)
        {
            if (dt <= 0f || Sim.Session.IsGameOver)
                return;
            int ports = Sim.ImmigrationPorts;
            if (ports <= 0 || Suppressed)
            {
                _timer = -1f;
                return;
            }
            float interval = Sim.Balance.ImmigrationInterval / ports;
            if (_timer < 0f || _timer > interval)
                _timer = interval;
            _timer -= dt;
            if (_timer > 0f)
            {
                NoticeAhead();
                return;
            }
            _timer = interval;
            Visits++;
            var r = Sim.Resources;
            int room = r.HousingCapacity - r.Population;
            if (room <= 0)
            {
                Sim.Report("이민선이 왔지만 빈 거주 공간이 없어 돌아갔습니다", false);
                return;
            }
            if (Sim.Population.Satisfaction < Sim.Balance.ImmigrationMinSatisfaction)
            {
                Sim.Report($"이민선이 왔지만 만족도가 낮아(기준 {Sim.Balance.ImmigrationMinSatisfaction:0}) 아무도 내리지 않았습니다", false);
                return;
            }
            int n = Math.Min(room, PassengersFor(Visits - 1)); // ⑩-5 예보와 같은 함수 (값 · 계산 순서 그대로)
            Sim.Population.Add(n, PopulationChangeReason.Immigration);
            Arrived += n;
            Sim.Report($"이민선 도착: 주민 {n}명이 들어왔습니다", true);
        }

        /// <summary>
        /// ⑩-5 정시 운행 ("더 일찍"): 다음 배가 판 데이터 초 (<see cref="SpaceStation.Data.ResearchExpansionConfig.ImmigrationNoticeSeconds"/>) 안으로 다가오면 알림 카드 한 번
        /// (승객 수 · 특성 · 내릴 수 있는지 — <see cref="ImmigrationForecast.NoticeText"/>). 연구 전 · 설정이 없는 판은 아무것도 안 함 (= 지금 그대로). 보이기만 (예보는 복사본).
        /// </summary>
        private void NoticeAhead()
        {
            if (_noticedVisit == Visits || !Sim.Effects.ImmigrationForecast)
                return;
            float lead = Sim.ResearchExpansion != null && Sim.ResearchExpansion.Config != null ? Sim.ResearchExpansion.Config.ImmigrationNoticeSeconds : 0f;
            if (lead <= 0f || _timer > lead)
                return;
            _noticedVisit = Visits;
            var outlook = new ImmigrationOutlook();
            if (ImmigrationForecast.TryGet(Sim, outlook))
                Sim.Report(ImmigrationForecast.NoticeText(outlook, Sim.Residents != null ? Sim.Residents.Config : null), outlook.Landing >= outlook.Passengers);
        }

        /// <summary>개발 메뉴 전용 (⑩-5 화면 확인): 다음 이민선까지 남은 초를 바꿈 (포트 시계가 돌 때만, 간격보다 길게는 못 함).</summary>
        public void DevSetTimeLeft(float seconds)
        {
            if (_timer >= 0f)
                _timer = Math.Max(0.1f, Math.Min(seconds, Interval > 0f ? Interval : seconds));
        }

        [Serializable]
        private sealed class State
        {
            public float Timer;
            public int Arrived;
        }

        public override string Capture(Func<ModuleInstance, int> indexOf)
            => _timer < 0f && Arrived == 0 ? null : JsonUtility.ToJson(new State { Timer = _timer, Arrived = Arrived });

        public override void Restore(string state, Func<int, ModuleInstance> moduleAt)
        {
            if (string.IsNullOrEmpty(state))
                return;
            var s = JsonUtility.FromJson<State>(state);
            if (s == null)
                return;
            _timer = s.Timer;
            Arrived = s.Arrived;
        }
    }
}
