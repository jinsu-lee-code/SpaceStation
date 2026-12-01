using SpaceStation.Data;
using SpaceStation.Simulation;

namespace SpaceStation.UI
{
    /// <summary>
    /// 연구 글 정적 도우미 (옛 이름 그대로): <see cref="Reason"/> · <see cref="FormatTime"/> · <see cref="WaitText"/>는 main · 서사판 공통 코드
    /// (합성 창 · 상태 줄 · 진행 추적기 · 시험)가 이 이름으로 불러 남겨 둠 — 글은 새 연구 화면과 같은 <see cref="ResearchActions"/> · <see cref="AutomationSettingsCard"/>.
    /// 지난 몸체: 11-13 1인칭 휴대 패드 연구 탭 (분야 목록 · 상세 · 자동화 설정, ⑪-3에서 다리 · 연계 줄 더함) · 11-15 ② 옛 바깥 연구 창 (⑪-4에서 지움).
    /// 사용자 결정 2026-12-01: 패드 연구 = 바깥과 같은 새 연구 화면 (<see cref="ResearchScreen"/>)을 화면 가득 → 패드 전용 목록 (이 몸체 · ResearchPadLists · ResearchPadTests)을 지움.
    /// 패드에서는 [관리] 메뉴 칸 그대로 (<see cref="HudLauncher.Open(HudLauncher.Entry)"/>, <see cref="SpaceStation.Interior.InteriorPad"/> 바로가기 줄)로 엶.
    /// </summary>
    public static class ResearchView
    {
        /// <summary>대기 사유: "금속을 80개 남겨 두느라 멈춤 · 35 더 모이면 정비 (보호선을 낮추면 바로)" — ⑨ 새 화면 자동화 카드와 같은 글 (<see cref="AutomationSettingsCard.WaitText"/>, 상태 줄 알림도 이 이름으로 부름).</summary>
        public static string WaitText(MaintenanceAutomation auto) => AutomationSettingsCard.WaitText(auto);

        /// <summary>연구를 시작할 수 없는 사유 (없으면 null) — 새 연구 화면과 같은 글 (<see cref="ResearchActions.Reason"/>).</summary>
        public static string Reason(StationSimulation sim, ResearchStartResult result, ResearchCategoryData category, int nextLevel)
            => ResearchActions.Reason(sim, result, category, nextLevel);

        public static string FormatTime(float seconds) => ResearchActions.FormatTime(seconds);
    }
}
