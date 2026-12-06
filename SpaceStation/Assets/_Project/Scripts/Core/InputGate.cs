namespace SpaceStation.Core
{
    /// <summary>
    /// 게임 조작 키 차단 (5-9 일시정지 메뉴가 열려 있는 동안). 건설·선택·단축키 처리기가 확인한다.
    /// </summary>
    public static class InputGate
    {
        public static bool Blocked;

        /// <summary>11-12 내부 방문 중: 배속 순환 키(기본 Tab)를 휴대 패드 확대가 씀 — 배속 순환은 건너뜀.</summary>
        public static bool SpeedCycleTaken;

        /// <summary>
        /// 패드 바로가기 (2026-12-01): 1인칭 내부에서 바깥 관리 창 (연구 화면 · 주민 · 정책 …)이 화면을 덮은 동안 true (휴대 패드가 켜고 끔).
        /// 내부에선 <see cref="Blocked"/>가 늘 켜져 있어 창이 Esc · 창 단축키를 못 받으므로, 창의 키는 <see cref="WindowKeysBlocked"/>를 본다
        /// (건설 · 선택 · 정거장 카메라는 그대로 <see cref="Blocked"/>).
        /// </summary>
        public static bool WindowFocus;

        /// <summary>창 키 (Esc 닫기 · 창 단축키 · 창 안 조작)가 막혔는지 = <see cref="Blocked"/>이고 <see cref="WindowFocus"/>가 아님.</summary>
        public static bool WindowKeysBlocked => Blocked && !WindowFocus;

        private static int _escapeConsumedFrame = -1;

        /// <summary>창(연구 등)이 이번 프레임 Esc를 써서 닫혔음을 알린다 — 다른 Esc 처리(배치 취소·일시정지 메뉴)는 건너뛴다.</summary>
        public static void ConsumeEscape() => _escapeConsumedFrame = UnityEngine.Time.frameCount;

        public static bool EscapeConsumedThisFrame => _escapeConsumedFrame == UnityEngine.Time.frameCount;

        private static float _selectionEndedAt = -100f;

        /// <summary>
        /// 고른 모듈 · 배치를 막 끝냄 (Esc · 철거 · 배치 취소). 바로 뒤 Esc가 일시정지 메뉴를 열지 않게 — 2026-12-06 4번 검증:
        /// 선택을 풀려고 Esc를 한 번 더 누르거나 철거로 선택이 이미 풀린 뒤 누른 Esc가 메뉴(저장 창까지)를 엶 (판 0 · 1 · 2).
        /// </summary>
        public static void NoteSelectionEnded() => _selectionEndedAt = UnityEngine.Time.unscaledTime;

        /// <summary>선택 · 배치가 끝난 지 이 시간(실제 초) 안인지.</summary>
        public static bool SelectionEndedWithin(float seconds) => UnityEngine.Time.unscaledTime - _selectionEndedAt < seconds;

        private static int _clickConsumedFrame = -1;

        /// <summary>12-3b: 이번 프레임 좌클릭을 써서 모드가 끝났음 (이동 확정) — 선택 클릭으로 다시 쓰지 않게.</summary>
        public static void ConsumeClick() => _clickConsumedFrame = UnityEngine.Time.frameCount;

        public static bool ClickConsumedThisFrame => _clickConsumedFrame == UnityEngine.Time.frameCount;
    }

    /// <summary>빌드 설정의 씬 이름.</summary>
    public static class SceneNames
    {
        public const string MainMenu = "MainMenu";
        public const string Game = "Main";
    }
}
