using System.Text;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Simulation;

namespace SpaceStation.UI
{
    /// <summary>
    /// 연구 화면 ⑩-5 이민선 예보 글 (설계 2-6, 2026-11-30) — 순수 (시험 ImmigrationForecastTests).
    /// - 자원 창 인구 묶음의 증가 칩 줄 끝 (묶음을 접어도 보임 — 오른쪽 자원 창 아래 알림 카드 자리는 쓰지 않음): 배 아이콘 + "1:20" (무료 몫 = 남은 시간만),
    ///   정시 운행이면 " · 4명" / 다 못 내리면 " · ▲ 2/4명" (▲ + 굵게 — 색만으로 X).
    /// - 마우스를 올리면 설명: 포트 · 간격 · 빈 집 · 만족도 (내리는 기준), 정시 운행이면 승객 · 내림 · 승객마다 특성 (못 내리는 승객은 "(못 내림)").
    /// 글꼴에 없는 U+00A0 · U+2014를 쓰지 않음 (가운뎃점 " · ").
    /// </summary>
    public static class ImmigrationForecastUi
    {
        /// <summary>자원 창 글의 링크 이름 (마우스 설명).</summary>
        public const string Link = "immigration";
        /// <summary>배 아이콘 (HUD 아이콘 묶음, 방 상태 화면 "이민선" 칩과 같은 그림).</summary>
        public const string ShipIcon = "adj_ship";
        /// <summary>마우스 설명에 승객마다 줄을 쓰는 최대 수 (넘치면 "외 N명").</summary>
        public const int MaxPassengerLines = 8;

        /// <summary>
        /// 자원 창 인구 줄 끝 칸 (보이지 않거나 포트 시계가 안 돌면 빈 글): "&lt;link=immigration&gt;{배} 1:20 · 4명&lt;/link&gt;".
        /// o = 다시 쓰는 그릇 (이 함수가 채움).
        /// </summary>
        public static string HudItem(StationSimulation sim, ImmigrationOutlook o)
        {
            if (!ImmigrationForecast.Shown(sim) || !ImmigrationForecast.TryGet(sim, o))
                return "";
            var sb = new StringBuilder(96);
            sb.Append("<link=").Append(Link).Append('>').Append(HudTheme.Icon(ShipIcon)).Append(' ').Append(TimeText.Clock(o.TimeLeft));
            if (o.Detailed)
            {
                if (o.Landing < o.Passengers)
                    sb.Append(" · <color=").Append(HudText.Orange).Append("><b>▲ ").Append(o.Landing).Append('/').Append(o.Passengers).Append("명</b></color>");
                else
                    sb.Append(" · ").Append(o.Passengers).Append("명");
            }
            sb.Append("</link>");
            return sb.ToString();
        }

        /// <summary>마우스 설명 (자원 창 왼쪽 툴팁). 보이지 않으면 빈 글.</summary>
        public static string Hover(StationSimulation sim, ImmigrationOutlook o)
        {
            if (!ImmigrationForecast.Shown(sim) || !ImmigrationForecast.TryGet(sim, o))
                return "";
            var sb = new StringBuilder(512);
            sb.Append("<b>").Append(HudTheme.Icon(ShipIcon)).Append(" 다음 이민선</b> ").Append(TimeText.Clock(o.TimeLeft)).Append(" 후\n");
            sb.Append("여객 포트 ").Append(o.Ports).Append("곳 · ").Append(TimeText.Clock(o.Interval)).Append("마다\n");
            sb.Append("빈 집 ").Append(o.Room).Append(" · 만족도 ").Append(System.Math.Floor(o.Satisfaction).ToString("0"))
              .Append(" <color=").Append(HudText.Muted).Append(">(내리는 기준 ").Append(o.MinSatisfaction.ToString("0")).Append(")</color>");
            if (!o.Detailed)
            {
                var giver = Giver(sim);
                if (giver != null)
                    sb.Append("\n<color=").Append(HudText.Muted).Append(">연구 '").Append(giver.DisplayName).Append("' 완료 뒤 승객 수 · 특성까지")
                      .Append(NoticeSeconds(sim) > 0f ? $" · 도착 {NoticeSeconds(sim):0}초 전 알림" : "").Append("</color>");
                return sb.ToString();
            }
            sb.Append('\n').Append("승객 ").Append(o.Passengers).Append("명").Append(LandmarkEventUi.RideNote(sim)); // ⑩-8 명소 등록 승객이 있으면 " (명소 +N)"
            if (o.Landing >= o.Passengers)
                sb.Append(" · 모두 내림");
            else
                sb.Append(" → <b>").Append(o.Landing).Append("명 내림</b>\n<color=").Append(HudText.Orange).Append("><b>▲</b> ").Append(ImmigrationForecast.LandingNote(o)).Append("</color>");
            if (o.TraitsKnown)
            {
                var config = sim.Residents != null ? sim.Residents.Config : null;
                int lines = System.Math.Min(o.Passengers, MaxPassengerLines);
                for (int i = 0; i < lines; i++)
                {
                    sb.Append('\n').Append(i + 1).Append(". ").Append(PassengerTraits(config, o, i));
                    if (i >= o.Landing)
                        sb.Append(" <color=").Append(HudText.Muted).Append(">(못 내림)</color>");
                }
                if (o.Passengers > lines)
                    sb.Append("\n<color=").Append(HudText.Muted).Append(">외 ").Append(o.Passengers - lines).Append("명</color>");
                sb.Append("\n<color=").Append(HudText.Muted).Append(">지금 그대로면 · 그 전에 주민이 늘거나 정책이 바뀌면 달라져요</color>");
            }
            else
                sb.Append("\n<color=").Append(HudText.Muted).Append(">승객 특성은 이 판에서 미리 알 수 없어요</color>");
            if (o.ReturnPossible)
                sb.Append("\n<color=").Append(HudText.Muted).Append(">귀환 허가: 떠났던 주민이 대신 올 수 있어요</color>");
            return sb.ToString();
        }

        /// <summary>승객 한 명의 특성 ("기술자 · 낙천가" — 이름이 상태를 말함, 색은 덧붙임 / 없으면 "특성 없음").</summary>
        public static string PassengerTraits(ResidentConfig config, ImmigrationOutlook o, int index)
        {
            var traits = o.TraitsOf(index);
            if (traits.Count == 0)
                return $"<color={HudText.Muted}>특성 없음</color>";
            var sb = new StringBuilder();
            foreach (var t in traits)
            {
                if (sb.Length > 0)
                    sb.Append(" · ");
                sb.Append(ResidentText.TraitName(config, t));
            }
            return sb.ToString();
        }

        /// <summary>정시 운행 도착 전 알림 초 (판 데이터, 설정이 없으면 0).</summary>
        public static float NoticeSeconds(StationSimulation sim)
            => sim?.ResearchExpansion?.Config != null ? sim.ResearchExpansion.Config.ImmigrationNoticeSeconds : 0f;

        /// <summary>이 판에서 이민선 예보 (승객 · 특성)를 주는 연계 연구 (없으면 null — 마우스 설명의 안내 줄을 뺌).</summary>
        public static LinkedResearchData Giver(StationSimulation sim)
        {
            var ex = sim?.ResearchExpansion;
            if (ex == null)
                return null;
            foreach (var l in ex.Linked)
                if (IsGiver(l))
                    return l;
            return null;
        }

        /// <summary>그 연계 연구의 효과에 이민선 예보가 있는지 (정시 운행).</summary>
        public static bool IsGiver(LinkedResearchData l)
        {
            if (l == null || l.ComingSoon || l.Level == null || l.Level.Modifiers == null)
                return false;
            foreach (var m in l.Level.Modifiers)
                if (m.Stat == ResearchStat.ImmigrationForecast && m.Value > 0.5f)
                    return true;
            return false;
        }

        /// <summary>자원 창이 다시 그릴 때를 알려는 값 (남은 초 올림 · 안 보이면 -1) — 예보 전체를 계산하지 않음.</summary>
        public static int ShownSecond(StationSimulation sim)
        {
            if (!ImmigrationForecast.Shown(sim))
                return -1;
            var immigration = sim.Immigration;
            if (immigration == null || immigration.Suppressed || immigration.TimeLeft < 0f)
                return -1;
            return UnityEngine.Mathf.CeilToInt(immigration.TimeLeft);
        }
    }
}
