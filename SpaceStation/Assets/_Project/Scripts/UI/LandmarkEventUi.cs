using System.Text;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Simulation;

namespace SpaceStation.UI
{
    /// <summary>
    /// 연구 화면 ⑩-8 정거장 행사 글 · 판정 (docs/DESIGN_research_screen.md 2-6 · CONNECT R14, 2026-11-30) — 순수 (시험 LandmarkEventTests).
    /// - 모듈 정보 창 (<see cref="SelectionActionsPanel"/>) 수리 줄 아래 단추 한 줄: 정거장 행사 연구를 마쳤고 고른 모듈이 명소일 때만 (아니면 줄 없음 = 지금 창 그대로).
    ///   첫 줄 "정거장 행사 열기" / "정거장 행사" + 둘째 줄 = "{비용} · 2:00 상한 +8" / "행사 중 1:20 · 수리 슬롯 쉼" / "다시 열기까지 3:10" (흐린 단추) /
    ///   "유성우 예보 중에는 못 엶" / "가동 중일 때만" / "{비용} 부족" (흐린 단추 — 글로, 색만으로 X).
    /// - 정보 창 상태 줄 (쉬는 명소): "정거장 행사 중 1:20 (수리 슬롯 쉼 · 끝나면 다시 일함)".
    /// - 정거장 행사 연계 카드 (켜진 뒤) 세 줄: 지금 열 수 있는지 / 행사 중 · 다시 열기까지 · 예보 + 여는 곳 + 값.
    /// - 명소 등록 연계 카드 (켜진 뒤) 두 줄: 지금 더하는 이민선 승객 · 가동 중인 탄 탈것 종류 + 규칙. 이민선 예보 마우스 설명 "(명소 +2)".
    /// - 자원 창 만족도 마우스 설명 한 줄 (행사 중만).
    /// 둘째 줄 · 카드 줄 글자 = 82 ~ 84 % (단추 16 px × 84 % = 13.4 px, 최소 13 px). 글꼴에 없는 U+00A0 · U+2014를 쓰지 않음. 키 표시 없음 (단추만).
    /// </summary>
    public static class LandmarkEventUi
    {
        /// <summary>단추 · 카드 이름.</summary>
        public const string Title = "정거장 행사";

        /// <summary>그 연계 연구가 정거장 행사를 주는지 (효과에 <see cref="ResearchStat.StationEvents"/> &gt; 0 — 정거장 행사 연계).</summary>
        public static bool IsGiver(LinkedResearchData linked)
        {
            if (linked == null || linked.Level == null || linked.Level.Modifiers == null)
                return false;
            foreach (var m in linked.Level.Modifiers)
                if (m.Stat == ResearchStat.StationEvents && m.Value > 0.5f)
                    return true;
            return false;
        }

        /// <summary>모듈 정보 창에 단추 줄을 보이는지: 정거장 행사 연구를 마침 + 명소 모듈 (효과 꺼짐 · 행사 중 · 기다림 · 예보 · 비용 부족이면 흐린 단추로 보임).</summary>
        public static bool Shown(StationSimulation sim, ModuleInstance module)
            => sim != null && sim.LandmarkEvents != null && sim.LandmarkEvents.IsVenue(module) && sim.LandmarkEvents.Learned;

        /// <summary>단추를 누를 수 있는지 (지금 열 수 있음).</summary>
        public static bool CanUse(StationSimulation sim, ModuleInstance module)
            => sim != null && sim.LandmarkEvents != null && sim.LandmarkEvents.Check(module) == LandmarkEventStatus.Ready;

        /// <summary>그 모듈이 행사 동안 쉬는 일 (수리 슬롯 · 방어 · 서비스 · 연구 · 생산 / 본래 일).</summary>
        public static string RestText(ModuleData data)
        {
            if (data == null)
                return "본래 일 쉼";
            if (data.RepairSlots > 0)
                return "수리 슬롯 쉼";
            if (data.IsDefense)
                return "방어 쉼";
            if (data.IsService)
                return "서비스 쉼";
            if (data.ResearchSlots > 0)
                return "연구 쉼";
            if (data.Production != null && data.Production.Count > 0)
                return "생산 쉼";
            return "본래 일 쉼";
        }

        /// <summary>단추 글 두 줄.</summary>
        public static string ButtonText(StationSimulation sim, ModuleInstance module)
        {
            var events = sim != null ? sim.LandmarkEvents : null;
            var status = events != null ? events.Check(module) : LandmarkEventStatus.Locked;
            var config = events != null ? events.Config : null;
            string head = Title;
            string sub;
            switch (status)
            {
                case LandmarkEventStatus.Ready:
                    head = Title + " 열기";
                    sub = $"{HudText.Cost(config.EventCost)} · {TimeText.Clock(config.EventSeconds)} 상한 +{config.EventCapBonus:0}";
                    break;
                case LandmarkEventStatus.Busy:
                    sub = events.IsResting(module)
                        ? $"행사 중 {TimeText.Clock(events.TimeLeft)} · {RestText(module.Data)}"
                        : $"{VenueName(events.Venue)}에서 행사 중 {TimeText.Clock(events.TimeLeft)}";
                    break;
                case LandmarkEventStatus.CoolingDown:
                    sub = $"다시 열기까지 {TimeText.Clock(events.CooldownLeft)}";
                    break;
                case LandmarkEventStatus.Threat:
                    sub = $"{LandmarkEventSystem.ThreatName(sim)} 예보 중에는 못 엶";
                    break;
                case LandmarkEventStatus.NotRunning:
                    sub = "가동 중일 때만";
                    break;
                case LandmarkEventStatus.InsufficientResources:
                    sub = $"{HudText.Cost(config.EventCost)} <b>부족</b>";
                    break;
                case LandmarkEventStatus.ResearchOff:
                    sub = $"{GiverModule(events)} 가동 중일 때만";
                    break;
                default:
                    sub = status == LandmarkEventStatus.NotVenue ? "명소 모듈만" : $"연구 '{Title}' 뒤";
                    break;
            }
            return $"{head}\n<size=84%>{sub}</size>";
        }

        /// <summary>정보 창 상태 줄 (행사로 쉬는 명소): "정거장 행사 중 1:20 (수리 슬롯 쉼 · 끝나면 다시 일함)". 쉬지 않으면 "".</summary>
        public static string InfoLine(StationSimulation sim, ModuleInstance module)
        {
            if (sim == null || !sim.IsEventResting(module))
                return string.Empty;
            return $"<color={HudText.Yellow}><b>{Title} 중</b> {TimeText.Clock(sim.LandmarkEvents.TimeLeft)}</color> <color={HudText.Muted}>({RestText(module.Data)} · 끝나면 다시 일함)</color>";
        }

        /// <summary>못 열었을 때 알림 (오류음은 정보 창 실패 알림이 냄). 열었을 때 알림은 시뮬레이션이 냄 (행사 시작 · 끝 · 일찍 끝).</summary>
        public static string FailText(StationSimulation sim, ModuleInstance module, LandmarkEventStatus status)
        {
            var events = sim != null ? sim.LandmarkEvents : null;
            switch (status)
            {
                case LandmarkEventStatus.Busy:
                    return $"{Title}: 이미 {VenueName(events.Venue)}에서 행사 중 ({TimeText.Clock(events.TimeLeft)} 남음)";
                case LandmarkEventStatus.CoolingDown:
                    return $"{Title}: 다시 열기까지 {TimeText.Clock(events.CooldownLeft)}";
                case LandmarkEventStatus.Threat:
                    return $"{Title}: {LandmarkEventSystem.ThreatName(sim)} 예보 중에는 열 수 없습니다";
                case LandmarkEventStatus.NotRunning:
                    return $"{Title}: 가동 중인 명소에서만 열 수 있습니다";
                case LandmarkEventStatus.InsufficientResources:
                    return $"{Title} 비용이 부족합니다 ({HudText.Cost(events.Config.EventCost)})";
                case LandmarkEventStatus.NotVenue:
                    return $"{Title}는 명소 모듈에서만 열 수 있습니다";
                case LandmarkEventStatus.ResearchOff:
                    return $"{Title}: {GiverModule(events)}이 가동 중일 때 열 수 있습니다";
                default:
                    return $"{Title}는 연구 '{Title}'를 마친 뒤 열 수 있습니다";
            }
        }

        // ---------------- 연구 카드 (정거장 행사, 켜진 뒤) ----------------

        /// <summary>연계 카드에 정거장 행사 줄을 붙이는지 (정거장 행사 연구를 마쳐 효과가 켜짐).</summary>
        public static bool CardShown(StationSimulation sim, ResearchLinkedNode node)
            => sim != null && sim.LandmarkEvents != null && node != null && node.State == LinkedNodeState.Active && IsGiver(node.Linked);

        /// <summary>
        /// 카드 세 줄: 지금 형편 ("<b>지금 열 수 있음</b>" / "<b>드론 정비창에서 행사 중</b> · 남은 <b>1:20</b>" / "다시 열기까지 <b>3:10</b>" / "<b>유성우 예보 중</b>에는 못 엶" /
        /// "정거장에 명소가 아직 없음") + "명소 (드론 정비창 · 요새 포대) 정보 창에서 열기 · {비용}" + "만족도 +4 · 2:00 상한 +8 · 그동안 그 모듈은 쉼 · 다시 열기까지 6:00".
        /// </summary>
        public static string CardLines(StationSimulation sim)
        {
            var events = sim != null ? sim.LandmarkEvents : null;
            var config = events != null ? events.Config : null;
            if (config == null)
                return string.Empty;
            string state;
            string threat = LandmarkEventSystem.ThreatName(sim);
            if (events.Active)
                state = $"<b>{VenueName(events.Venue)}에서 행사 중</b> <color={HudText.Muted}>· 남은</color> <b>{TimeText.Clock(events.TimeLeft)}</b>";
            else if (events.CooldownLeft > 0f)
                state = $"<color={HudText.Muted}>· 다시 열기까지</color> <b>{TimeText.Clock(events.CooldownLeft)}</b>";
            else if (threat != null)
                state = $"<color={HudText.Muted}>·</color> <b>{threat} 예보 중</b><color={HudText.Muted}>에는 못 엶</color>";
            else if (!VenueBuilt(sim))
                state = $"<color={HudText.Muted}>· 정거장에 명소가 아직 없음</color>";
            else
                state = "<b>지금 열 수 있음</b>";
            return $"\n<size=84%>{Title} {state}</size>"
                   + $"\n<size=82%><color={HudText.Muted}>명소 ({VenueNames(config)}) 정보 창에서 열기 · {HudText.Cost(config.EventCost)}</color></size>"
                   + $"\n<size=82%><color={HudText.Muted}>만족도 +{config.EventSatisfaction:0} · {TimeText.Clock(config.EventSeconds)} 상한 +{config.EventCapBonus:0} · 그동안 그 모듈은 쉼 · 다시 열기까지 {TimeText.Clock(events.CooldownSeconds)}</color></size>";
        }

        // ---------------- 자원 창 만족도 마우스 설명 ----------------

        /// <summary>만족도 마우스 설명에 붙는 한 줄 (행사 중만, 아니면 ""): "정거장 행사 상한 +8 · 남은 1:20 (드론 정비창)".</summary>
        public static string CapLine(StationSimulation sim)
        {
            var events = sim != null ? sim.LandmarkEvents : null;
            if (events == null || !events.Active || events.CapBonus <= 0f)
                return string.Empty;
            return $"\n{Title} 상한 +{events.CapBonus:0} <color={HudText.Muted}>· 남은 {TimeText.Clock(events.TimeLeft)} ({VenueName(events.Venue)})</color>";
        }

        // ---------------- 명소 등록 (탄 탈것 종류마다 이민선 승객 +) ----------------

        /// <summary>그 연계 연구가 탈것 승객 +를 주는지 (효과에 <see cref="ResearchStat.ImmigrantPerRide"/> &gt; 0 — 명소 등록).</summary>
        public static bool IsRideGiver(LinkedResearchData linked)
        {
            if (linked == null || linked.Level == null || linked.Level.Modifiers == null)
                return false;
            foreach (var m in linked.Level.Modifiers)
                if (m.Stat == ResearchStat.ImmigrantPerRide && m.Value > 0f)
                    return true;
            return false;
        }

        /// <summary>연계 카드에 명소 등록 줄을 붙이는지 (명소 등록을 마쳐 효과가 켜짐).</summary>
        public static bool RideCardShown(StationSimulation sim, ResearchLinkedNode node)
            => sim != null && sim.LandmarkEvents != null && node != null && node.State == LinkedNodeState.Active && IsRideGiver(node.Linked);

        /// <summary>
        /// 카드 두 줄: "이민선 승객 <b>+2</b> · 탄 탈것 2종 가동 중 (최대 +4)" (굵게 — 색만으로 X) +
        /// "2단계 탑승 체험에 타 본 모듈 종류가 정거장에서 가동 중이면 1종마다 · 다음 이민선부터".
        /// </summary>
        public static string RideCardLines(StationSimulation sim)
        {
            var events = sim != null ? sim.LandmarkEvents : null;
            var config = events != null ? events.Config : null;
            if (config == null)
                return string.Empty;
            int kinds = events.RiddenKindsRunning();
            return $"\n<size=84%>이민선 승객 <b>+{events.RidePassengers}</b> <color={HudText.Muted}>· 탄 탈것 {kinds}종 가동 중 (최대 +{config.RidePassengerMax})</color></size>"
                   + $"\n<size=82%><color={HudText.Muted}>2단계 탑승 체험에 타 본 모듈 종류가 정거장에서 가동 중이면 1종마다 · 다음 이민선부터</color></size>";
        }

        /// <summary>이민선 예보 마우스 설명 승객 줄 뒤에 붙는 글 (명소 등록 승객이 있을 때만, 아니면 ""): " (명소 +2)".</summary>
        public static string RideNote(StationSimulation sim)
        {
            int n = sim != null && sim.LandmarkEvents != null ? sim.LandmarkEvents.RidePassengers : 0;
            return n > 0 ? $" <color={HudText.Muted}>(명소 +{n})</color>" : string.Empty;
        }

        // ---------------- 도우미 ----------------

        /// <summary>정거장 행사 연구의 필요 모듈 이름 ("문화 센터 계통" — 판에 없으면 "필요 모듈").</summary>
        public static string GiverModule(LandmarkEventSystem events)
        {
            var giver = events != null ? events.Giver : null;
            return giver != null && giver.RequiredModule != null ? ResearchActions.ModuleName(giver) : "필요 모듈";
        }

        /// <summary>정거장에 명소 모듈이 하나라도 있는지.</summary>
        public static bool VenueBuilt(StationSimulation sim)
        {
            if (sim == null || sim.LandmarkEvents == null)
                return false;
            foreach (var m in sim.Grid.Modules)
                if (sim.LandmarkEvents.IsVenue(m))
                    return true;
            return false;
        }

        /// <summary>명소 종류 이름 (판 데이터 목록 차례, " · "로 이음 — 비면 "없음").</summary>
        public static string VenueNames(ResearchExpansionConfig config)
        {
            var sb = new StringBuilder();
            if (config != null)
                foreach (var v in config.EventVenues)
                {
                    if (v == null)
                        continue;
                    if (sb.Length > 0)
                        sb.Append(" · ");
                    sb.Append(v.DisplayName);
                }
            return sb.Length > 0 ? sb.ToString() : "없음";
        }

        private static string VenueName(ModuleInstance module) => module != null && module.Data != null ? module.Data.DisplayName : "명소";
    }
}
