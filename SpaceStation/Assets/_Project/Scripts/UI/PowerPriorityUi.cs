using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Simulation;

namespace SpaceStation.UI
{
    /// <summary>
    /// 연구 화면 ⑩-4 전력 배분 우선순위 글 (설계 2-6, 2026-11-30) — 순수 (시험 PowerPriorityTests).
    /// - 무료 몫 = 자원 창 전력 줄을 누르면 뜨는 작은 카드 (<see cref="PowerPriorityCard"/>): 방식 (고르게 낮춤 · 차례대로 끄기 — ■ / □ + 굵게, 색만으로 X) ·
    ///   분류 넷의 끄는 차례 줄 (차례 번호 · 분류 · 끌 수 있는 모듈 수 · 전력 · 지금 꺼짐 수) · 끄지 않는 것 · 부하 분산 줄 · 지금 형편.
    /// - 꺼진 모듈: 정보 창 한 줄 "꺼짐 · 전력 배분" (끊김 "비활성 (코어와 분리됨)"과 글로 구분) · 자원 창 경고 칩 "끔 N" + 마우스를 올린 설명.
    /// 글꼴에 없는 U+00A0 · U+2014를 쓰지 않음 (가운뎃점 " · ").
    /// </summary>
    public static class PowerPriorityUi
    {
        /// <summary>닫기 단추 글.</summary>
        public const string CloseText = "닫기";
        /// <summary>끄지 않는 모듈 (<see cref="PowerPriority.IsProtected"/>와 같은 뜻).</summary>
        public const string ProtectedLine = "끄지 않음: 코어 · 발전 · 배터리 · 생명 유지 (산소 · 물 · 식량 생산)";

        /// <summary>자원 창 전력 줄을 눌러 카드를 열 수 있는지 (무료 몫 등급 · 부하 분산 다리).</summary>
        public static bool CanOpen(StationSimulation sim) => sim?.PowerPriority != null && sim.PowerPriority.Unlocked;

        public static string ModeName(PowerShedMode mode) => mode == PowerShedMode.Ordered ? "차례대로 끄기" : "고르게 낮춤";

        public static string ModeHint(PowerShedMode mode) => mode == PowerShedMode.Ordered
            ? "모자라면 아래 차례대로 모듈을 꺼서 남은 모듈은 제 효율로 돌아요"
            : "모자라면 전력을 쓰는 모듈이 모두 함께 느려져요 (기본)";

        /// <summary>방식 단추 글: 고른 것 = ■ + 굵게, 아닌 것 = □ (모양 · 굵기로 구분).</summary>
        public static string ModeButton(PowerShedMode mode, bool selected) => selected ? $"<b>■ {ModeName(mode)}</b>" : $"□ {ModeName(mode)}";

        public static string Title => $"{HudTheme.Icon("power")} <b>전력이 모자랄 때</b>";

        public static string OrderHead(PowerShedMode mode) => mode == PowerShedMode.Ordered
            ? "먼저 끄는 차례 (위부터 · 같은 분류는 나중에 지은 것부터)"
            : "먼저 끄는 차례 (차례대로 끄기를 고르면 씀)";

        /// <summary>차례 줄 하나: "1  산업  7곳 · 전력 32  꺼짐 3" (끌 모듈이 없으면 "끌 모듈 없음").</summary>
        public static string RowText(PowerPrioritySystem p, int rank)
        {
            if (p == null || rank < 0 || rank >= p.Order.Count)
                return string.Empty;
            var category = p.Order[rank];
            p.CategoryStatus(category, out int modules, out float power, out int shed);
            string head = $"<b>{rank + 1}</b>  {category.DisplayName()}  ";
            if (modules == 0)
                return head + $"<color={HudText.Muted}>끌 모듈 없음</color>";
            return head + $"<color={HudText.Muted}>{modules}곳 · 전력 {power:0.#}</color>" + (shed > 0 ? $"  {HudTheme.Icon("pause")} <b>꺼짐 {shed}</b>" : string.Empty);
        }

        /// <summary>부하 분산 줄 (익힘 = 미리 끄기 설명, 아님 = 얻는 법).</summary>
        public static string AutoLine(PowerPrioritySystem p)
        {
            if (p == null)
                return string.Empty;
            if (!p.Researched)
                return $"<color={HudText.Muted}>부하 분산 (에너지 × 유지보수 다리)을 익히면 모자라기 전에 미리 꺼요</color>";
            var t = p.Tuning;
            return $"<b>부하 분산</b>: 모자라기 {t.LookAhead:0}초 전에 미리 끄고 배터리 {t.Reserve * 100f:0}%를 남겨요"
                   + (p.Mode == PowerShedMode.Ordered ? string.Empty : $" <color={HudText.Muted}>(차례대로 끄기에서)</color>");
        }

        /// <summary>지금 형편 한 줄 (카드 맨 아래).</summary>
        public static string StatusLine(StationSimulation sim)
        {
            var p = sim?.PowerPriority;
            if (p == null)
                return string.Empty;
            if (p.ShedCount > 0)
                return $"{HudTheme.Icon("pause")} <b>지금 꺼 둠</b> {p.ShedSummary()} · 아낀 전력 {p.ShedPower:0.#}";
            float eff = sim.Resources.PowerEfficiency;
            if (eff < 1f - 1e-4f)
                return $"지금 전력 효율 {eff * 100f:0}% <color={HudText.Muted}>(모두 함께 느려짐)</color>";
            return $"<color={HudText.Muted}>지금 전력 충분 · 꺼 둔 모듈 없음</color>";
        }

        /// <summary>정보 창 한 줄 (전력 배분으로 꺼진 모듈): 끊김 · 입력 부족과 글로 구분.</summary>
        public static string InfoLine(StationSimulation sim, ModuleInstance module)
        {
            var p = sim?.PowerPriority;
            if (p == null || module == null || module.Data == null)
                return string.Empty;
            int rank = p.RankOf(module.Data.Category);
            return $"{HudTheme.Icon("pause")} <b>꺼짐 · 전력 배분</b> <color={HudText.Muted}>(끄는 차례 {rank + 1}번 {module.Data.Category.DisplayName()} · 전력이 돌아오면 다시 켜져요)</color>";
        }

        /// <summary>자원 창 경고 칩 글 (꺼 둔 수).</summary>
        public static string ChipText(PowerPrioritySystem p) => p != null ? $"끔 {p.ShedCount}" : string.Empty;

        /// <summary>자원 창 경고 칩에 마우스를 올린 설명.</summary>
        public static string ChipHover(StationSimulation sim)
        {
            var p = sim?.PowerPriority;
            if (p == null)
                return string.Empty;
            return $"<b>{HudTheme.Icon("power")} 전력 배분 · 꺼 둔 모듈 {p.ShedCount}곳</b>\n{p.ShedSummary()} · 아낀 전력 {p.ShedPower:0.#}\n"
                   + $"<color={HudText.Muted}>전력이 돌아오면 늦게 끄는 차례부터 다시 켜요 · 전력 줄을 눌러 차례 바꾸기</color>";
        }

        /// <summary>자원 창 전력 줄 설명 끝 (카드를 열 수 있을 때만 — 아니면 빈 글 = 지금 그대로).</summary>
        public static string PowerHoverTail(StationSimulation sim)
            => CanOpen(sim) ? $"\n<color={HudText.Muted}>눌러서 끄는 차례 정하기 (지금: {ModeName(sim.PowerPriority.Mode)})</color>" : string.Empty;
    }
}
