using System;
using System.Collections.Generic;
using System.Text;
using SpaceStation.Core;
using SpaceStation.Data;

namespace SpaceStation.Simulation
{
    /// <summary>
    /// 연구 화면 ⑩-5 이민선 예보 한 번의 값 (<see cref="ImmigrationForecast.TryGet"/>가 채움 — 다시 쓰는 그릇, UI가 들고 있다가 다시 채움).
    /// "지금 그대로면": 남은 시간 = 포트 시계 그대로 (1인칭 도착 안내판과 같은 값), 승객 · 내림 · 특성 = 지금 빈 집 · 만족도 · 난수 상태로 계산.
    /// </summary>
    public sealed class ImmigrationOutlook
    {
        private readonly List<List<ResidentTrait>> _traits = new List<List<ResidentTrait>>();

        /// <summary>다음 이민선까지 (초) — 포트 시계 (<see cref="ImmigrationSystem.TimeLeft"/>).</summary>
        public float TimeLeft;
        /// <summary>이민선 간격 (초) · 가동 중인 여객 도킹 포트 수.</summary>
        public float Interval;
        public int Ports;
        /// <summary>정시 운행 연구 (승객 수 · 특성까지).</summary>
        public bool Detailed;
        /// <summary>다음 배에 탄 승객 (빈 집과 상관없이, <see cref="ImmigrationSystem.PassengersFor"/>).</summary>
        public int Passengers;
        /// <summary>빈 집 (수용 − 인구, 0 아래 = 0).</summary>
        public int Room;
        /// <summary>지금 만족도 · 내리는 기준.</summary>
        public float Satisfaction, MinSatisfaction;
        /// <summary>만족도가 기준 아래 = 아무도 안 내림.</summary>
        public bool LowSatisfaction;
        /// <summary>지금 그대로면 내리는 주민 수 (만족도 미달 = 0, 아니면 빈 집까지).</summary>
        public int Landing;
        /// <summary>승객마다 특성을 미리 굴렸는지 (정시 운행 + 명단 난수가 복사 가능한 판).</summary>
        public bool TraitsKnown;
        /// <summary>귀환 허가 정책 중이고 돌아올 수 있는 기록이 있음 = 떠났던 주민이 섞일 수 있음 (그 자리는 예보가 모름).</summary>
        public bool ReturnPossible;

        /// <summary>i번째 승객의 특성 (앞 <see cref="Landing"/>명 = 내리는 주민, <see cref="TraitsKnown"/>일 때만).</summary>
        public IReadOnlyList<ResidentTrait> TraitsOf(int passenger) => _traits[passenger];

        internal List<List<ResidentTrait>> TraitLists => _traits;

        internal void Clear()
        {
            TimeLeft = -1f;
            Interval = -1f;
            Ports = 0;
            Detailed = false;
            Passengers = 0;
            Room = 0;
            Satisfaction = MinSatisfaction = 0f;
            LowSatisfaction = false;
            Landing = 0;
            TraitsKnown = false;
            ReturnPossible = false;
        }
    }

    /// <summary>
    /// 연구 화면 ⑩-5 이민선 예보 (2026-11-30, docs/DESIGN_research_screen.md 2-6 "이민선 예보" · 2-3 "정시 운행"):
    /// - 무료 몫 (등급 = 판 데이터 <see cref="ResearchExpansionConfig.ImmigrationForecastGrade"/>, 기본 -1 = 없음): 다음 이민선까지 남은 시간 (자원 창 인구 줄 끝 — 1인칭 도착 안내판과 같은 시계).
    /// - 연구 몫 (정시 운행 <see cref="ResearchStat.ImmigrationForecast"/>): 승객 수 · 내리는 수 · 승객마다 특성 + 도착 전 알림 카드 (<see cref="ImmigrationSystem"/>).
    ///   특성 = 명단 난수의 복사본으로 새 주민을 만들 때와 같은 순서로 미리 굴림 (<see cref="ResidentRoster.PreviewArrivals"/>) — 원래 난수는 그대로라 결과 · 세이브가 같음.
    /// 보이기만 (상태 · 세이브 없음). 공통 코드 (main): 서사판 이민선 시계가 포트 시계를 끄면 (<see cref="ImmigrationSystem.Suppressed"/>) 예보도 없음.
    /// </summary>
    public static class ImmigrationForecast
    {
        /// <summary>무료 몫이 열렸는지: 판 데이터 등급에 한 번 닿음 (-1 · 설정 없음 = 없음).</summary>
        public static bool FreeUnlocked(StationSimulation sim)
        {
            var config = sim?.ResearchExpansion?.Config;
            if (config == null)
                return false;
            if (sim.Effects.BoardOpened(ConvenienceFeature.ImmigrationForecast)) // D-21 판이 엶 (포트 시계를 쓰는 판만 뜻이 있음)
                return true;
            if (config.ImmigrationForecastGrade < 0 || sim.Progression == null)
                return false;
            return sim.Progression.HighestGradeIndex >= config.ImmigrationForecastGrade;
        }

        /// <summary>정시 운행을 익혔는지 (승객 수 · 특성 · 알림).</summary>
        public static bool DetailUnlocked(StationSimulation sim) => sim?.Effects != null && sim.Effects.ImmigrationForecast;

        /// <summary>예보를 보이는지 (무료 몫 등급 또는 정시 운행 — 연구를 먼저 익혀도 보임).</summary>
        public static bool Shown(StationSimulation sim) => FreeUnlocked(sim) || DetailUnlocked(sim);

        /// <summary>
        /// 지금 예보를 result에 채움. 포트 시계가 안 돌면 (포트 없음 · 서사판 시계 · 게임 오버 전 첫 틱) false. 보이는지 (<see cref="Shown"/>)는 묻지 않음 — 부르는 쪽이 정함.
        /// 정시 운행이면 승객 수 · 내림 · (명단 난수가 복사 가능하면) 승객마다 특성까지.
        /// </summary>
        public static bool TryGet(StationSimulation sim, ImmigrationOutlook result)
        {
            if (result == null)
                return false;
            result.Clear();
            var immigration = sim?.Immigration;
            if (immigration == null || immigration.Suppressed || immigration.TimeLeft < 0f || sim.ImmigrationPorts <= 0)
                return false;
            result.TimeLeft = immigration.TimeLeft;
            result.Interval = immigration.Interval;
            result.Ports = sim.ImmigrationPorts;
            result.Satisfaction = sim.Population.Satisfaction;
            result.MinSatisfaction = sim.Balance.ImmigrationMinSatisfaction;
            result.LowSatisfaction = result.Satisfaction < result.MinSatisfaction; // ImmigrationSystem.Tick과 같은 비교
            result.Room = Math.Max(0, sim.Resources.HousingCapacity - sim.Resources.Population);
            result.Detailed = DetailUnlocked(sim);
            if (!result.Detailed)
                return true;
            result.Passengers = immigration.NextPassengers;
            result.Landing = result.LowSatisfaction ? 0 : Math.Min(result.Room, result.Passengers);
            var roster = sim.Residents;
            result.TraitsKnown = roster != null && roster.PreviewArrivals(result.Passengers, result.TraitLists);
            result.ReturnPossible = ReturnPossible(sim);
            return true;
        }

        /// <summary>귀환 허가 (정책)가 켜졌고 아직 돌아오지 않은 떠난 주민 기록이 있음.</summary>
        private static bool ReturnPossible(StationSimulation sim)
        {
            var exile = sim.Exile;
            if (exile == null || sim.Effects.Policy(PolicyStat.ReturnChance) <= 0f)
                return false;
            foreach (var d in exile.Departed)
                if (d != null && !d.Returned)
                    return true;
            return false;
        }

        /// <summary>
        /// 승객 특성 묶음 글 (예: "기술자 2 · 낙천가 1 · 특성 없음 1") — from부터 count명. 색 없는 글 (알림 카드 · 시험).
        /// 특성이 둘인 주민은 두 곳에 셈 (그래서 "승객 N명"과 합이 다를 수 있음 — 앞에 "특성"을 붙여 씀).
        /// </summary>
        public static string TraitSummary(ImmigrationOutlook o, ResidentConfig config, int from, int count)
        {
            if (o == null || !o.TraitsKnown)
                return "";
            var order = new List<ResidentTrait>();
            var counts = new Dictionary<ResidentTrait, int>();
            int none = 0;
            for (int i = from; i < from + count && i < o.Passengers; i++)
            {
                var traits = o.TraitsOf(i);
                if (traits.Count == 0)
                    none++;
                foreach (var t in traits)
                {
                    if (!counts.ContainsKey(t))
                    {
                        counts[t] = 0;
                        order.Add(t);
                    }
                    counts[t]++;
                }
            }
            var sb = new StringBuilder();
            foreach (var t in order)
            {
                if (sb.Length > 0)
                    sb.Append(" · ");
                sb.Append(TraitName(config, t)).Append(' ').Append(counts[t]);
            }
            if (none > 0)
            {
                if (sb.Length > 0)
                    sb.Append(" · ");
                sb.Append("특성 없음 ").Append(none);
            }
            return sb.ToString();
        }

        /// <summary>특성 이름 (설정 → 없으면 열거 이름), 색 없음.</summary>
        public static string TraitName(ResidentConfig config, ResidentTrait trait)
        {
            var def = config != null ? config.Get(trait) : null;
            return def != null && !string.IsNullOrEmpty(def.DisplayName) ? def.DisplayName : trait.ToString();
        }

        /// <summary>
        /// 내릴 수 있는지 한 마디 (모두 내림 = 빈 글): "빈 집 2칸이라 2명만 내려요" · "빈 집이 없어 아무도 못 내려요" · "만족도 52 (기준 60)라 아무도 안 내려요".
        /// 상태를 글로 (색만으로 X).
        /// </summary>
        public static string LandingNote(ImmigrationOutlook o)
        {
            if (o == null || !o.Detailed || o.Landing >= o.Passengers)
                return "";
            if (o.LowSatisfaction)
                return $"만족도 {Math.Floor(o.Satisfaction):0} (기준 {o.MinSatisfaction:0})라 아무도 안 내려요";
            if (o.Landing <= 0)
                return "빈 집이 없어 아무도 못 내려요";
            return $"빈 집 {o.Room}칸이라 {o.Landing}명만 내려요";
        }

        /// <summary>
        /// 정시 운행 도착 전 알림 카드 글 (색 · 태그 없는 한 줄, 글꼴에 없는 U+00A0 · U+2014 없음):
        /// "이민선 0:30 뒤 도착: 승객 4명 · 특성 기술자 2 · 낙천가 1" (모두 내림) / "… 승객 4명 · 빈 집 2칸이라 2명만 내려요 (내리는 2명 특성 기술자 1 · 대식가 1)" / "… · 빈 집이 없어 아무도 못 내려요".
        /// </summary>
        public static string NoticeText(ImmigrationOutlook o, ResidentConfig config)
        {
            if (o == null)
                return "";
            var sb = new StringBuilder();
            sb.Append("이민선 ").Append(TimeText.Clock(o.TimeLeft)).Append(" 뒤 도착: 승객 ").Append(o.Passengers).Append("명");
            string note = LandingNote(o);
            if (note.Length == 0)
            {
                string all = TraitSummary(o, config, 0, o.Passengers);
                if (all.Length > 0)
                    sb.Append(" · 특성 ").Append(all);
                return sb.ToString();
            }
            sb.Append(" · ").Append(note);
            if (o.Landing > 0)
            {
                string landing = TraitSummary(o, config, 0, o.Landing);
                if (landing.Length > 0)
                    sb.Append(" (내리는 ").Append(o.Landing).Append("명 특성 ").Append(landing).Append(')');
            }
            return sb.ToString();
        }
    }
}
