namespace SpaceStation.Core
{
    /// <summary>
    /// 창이 열린 동안 게임 시간 멈춤 (연구 화면 ②, 사용자 결정 2026-11-29 Q3: 설정 "연구 화면이 열린 동안" = 시간 그대로 흐름 (기본) / 일시정지).
    /// - 열 때: 설정이 일시정지이고 시간이 흐르고 있으면 멈춤 (이미 멈춰 있었으면 손대지 않음)
    /// - 닫을 때: <b>우리가 멈춘 경우에만</b> 다시 흐르게. 열린 동안 사용자가 일시정지 · 배속을 바꿨으면 그대로 둠
    /// - 결과 화면처럼 시계 조작이 잠긴 동안 닫히면 (resume = false) 되돌리지 않음
    /// 순수 C# (시험: ResearchScreenTests). 옛 연구 창 · 새 연구 화면이 하나씩 가짐.
    /// </summary>
    public sealed class PauseWhileOpen
    {
        private TickClock _clock;
        private bool _pausedByUs;

        /// <summary>지금 우리가 멈춰 둔 상태 (닫으면 다시 흐르게 할 것).</summary>
        public bool PausedByUs => _clock != null && _pausedByUs;

        /// <param name="pause">설정 값 (true = 열린 동안 일시정지)</param>
        public void Open(TickClock clock, bool pause)
        {
            if (_clock != null || clock == null || !pause || clock.IsPaused)
                return;
            clock.SetPaused(true);
            _clock = clock;
            _pausedByUs = true;
            // 우리가 멈춘 뒤의 변화 = 사용자 조작 (일시정지 키 · 배속 버튼)
            clock.PausedChanged += HandlePausedChanged;
            clock.SpeedChanged += HandleSpeedChanged;
        }

        /// <param name="resume">false = 되돌리지 않음 (시계 조작이 잠김 · 게임 끝)</param>
        public void Close(bool resume = true)
        {
            if (_clock == null)
                return;
            var clock = _clock;
            clock.PausedChanged -= HandlePausedChanged;
            clock.SpeedChanged -= HandleSpeedChanged;
            bool ours = _pausedByUs;
            _clock = null;
            _pausedByUs = false;
            if (ours && resume && clock.IsPaused)
                clock.SetPaused(false);
        }

        private void HandlePausedChanged(bool paused) => _pausedByUs = false;

        private void HandleSpeedChanged(float speed) => _pausedByUs = false;
    }
}
