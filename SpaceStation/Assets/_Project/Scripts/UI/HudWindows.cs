using System;

namespace SpaceStation.UI
{
    /// <summary>
    /// 11-15 바깥 HUD 창(연구 · 주민 등)은 한 번에 하나만: 창이 열릴 때 알리면 다른 창은 스스로 닫는다 (겹쳐 보이지 않게).
    /// </summary>
    public static class HudWindows
    {
        public static event Action<object> Opened;

        public static void NotifyOpened(object window) => Opened?.Invoke(window);

        /// <summary>
        /// 연구 화면 ② (docs/DESIGN_research_screen.md 1-8 · 1-9): 화면 전체를 덮는 창이 열린 동안 true.
        /// 정거장 카메라 (이동 · 회전 · 확대 · 드래그) · 건설 단축키 · 모듈 선택 · 옮기기 · 합성 위치 지정이 이 깃발을 보고 멈춘다 (일시정지 · 배속 키만 통과).
        /// </summary>
        public static bool FullScreen { get; set; }
    }
}
