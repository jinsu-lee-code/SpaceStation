using SpaceStation.Data;
using SpaceStation.Simulation;

namespace SpaceStation.UI
{
    /// <summary>
    /// 연구 화면 ⑪-1 항로 개설 글 (docs/DESIGN_research_screen.md 2-3 "항로 개설 | 건설 (Lv.8) | 모듈: 통신 중계소 3개 가동 | 화물 · 보급 간격 -20 %", 2026-12-01) — 순수 (시험 LinkedRemainderTests).
    /// - 연계 카드 (켜진 뒤) 두 줄: "화물선 간격 <b>-20%</b> · 화물 터미널 n곳" + 규칙 (금속은 더 자주 · 그만큼 적게 = 시간당 그대로, R11).
    /// - 모듈 정보 창 화물 터미널 줄 · 방 안 안내판: 남은 시간 · 간격이 짧아진 값 (CargoSystem.IntervalOf) + 정보 창 괄호 끝 " · 항로 개설 -20%" (켜졌을 때만).
    /// 글자 = 82 ~ 84 %. 글꼴에 없는 U+00A0 · U+2014 · U+2212를 쓰지 않음 (빼기 = '-').
    /// </summary>
    public static class CargoRouteUi
    {
        /// <summary>카드 · 정보 창 이름.</summary>
        public const string Title = "항로 개설";

        /// <summary>그 연계 연구가 화물선 간격을 줄이는지 (효과에 <see cref="ResearchStat.CargoIntervalMultiplier"/> &lt; 1).</summary>
        public static bool IsGiver(LinkedResearchData linked)
        {
            if (linked == null || linked.Level == null || linked.Level.Modifiers == null)
                return false;
            foreach (var m in linked.Level.Modifiers)
                if (m.Stat == ResearchStat.CargoIntervalMultiplier && m.Value < 1f)
                    return true;
            return false;
        }

        /// <summary>연계 카드에 항로 줄을 붙이는지 (마쳐서 효과가 켜짐 — 꺼짐이면 카드의 "효과 조건" 칩 · 까닭 줄이 말함).</summary>
        public static bool CardShown(StationSimulation sim, ResearchLinkedNode node)
            => sim != null && node != null && node.State == LinkedNodeState.Active && IsGiver(node.Linked);

        /// <summary>지금 간격 줄인 몫 (0.2 = 20 %, 꺼짐 = 0).</summary>
        public static float Cut(StationSimulation sim)
            => sim != null && sim.Cargo != null ? 1f - sim.Cargo.IntervalScale : 0f;

        /// <summary>카드 두 줄: "화물선 간격 <b>-20%</b> · 화물 터미널 2곳" (굵게 — 색만으로 X) + "금속을 가져오는 차례는 그만큼 적게 (시간당 금속 그대로) · 보급선은 그대로".</summary>
        public static string CardLines(StationSimulation sim)
        {
            if (sim == null || sim.Cargo == null)
                return string.Empty;
            int terminals = 0;
            foreach (var m in sim.Grid.Modules)
                if (m.Data != null && m.Data.IsCargoTerminal)
                    terminals++;
            return $"\n<size=84%>화물선 간격 <b>-{Cut(sim) * 100f:0.#}%</b> <color={HudText.Muted}>· 화물 터미널 {terminals}곳</color></size>"
                   + $"\n<size=82%><color={HudText.Muted}>금속을 가져오는 차례는 그만큼 적게 (시간당 금속 그대로) · 보급선은 그대로</color></size>";
        }

        /// <summary>정보 창 화물 터미널 줄 괄호 끝에 붙는 글 (켜졌을 때만, 아니면 ""): " · 항로 개설 -20%".</summary>
        public static string InfoNote(StationSimulation sim)
        {
            float cut = Cut(sim);
            return cut > 0.0005f ? $" · {Title} -{cut * 100f:0.#}%" : string.Empty;
        }
    }
}
