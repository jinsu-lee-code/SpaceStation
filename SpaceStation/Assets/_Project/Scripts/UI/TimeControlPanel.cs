using SpaceStation.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceStation.UI
{
    /// <summary>우측 상단 일시정지/배속 버튼. 단축키(기본 P, F1~F3, 7-5에서 변경 가능)는 SimulationClock이 처리한다.</summary>
    public sealed class TimeControlPanel : MonoBehaviour
    {
        [SerializeField] private SimulationClock _clock;
        [SerializeField] private Button _pauseButton;
        [SerializeField] private TMP_Text _pauseLabel;
        [Tooltip("SimulationClock의 배속 프리셋 순서와 동일")]
        [SerializeField] private Button[] _speedButtons;

        private TickClock _tickClock;

        private void Start()
        {
            _tickClock = _clock.Clock;
            _pauseButton.onClick.AddListener(() =>
            {
                if (!_clock.InputLocked)
                    _tickClock.TogglePause();
            });
            for (int i = 0; i < _speedButtons.Length; i++)
            {
                int index = i;
                _speedButtons[i].onClick.AddListener(() => _clock.SetSpeedPreset(index));
            }
            _tickClock.SpeedChanged += HandleSpeedChanged;
            _tickClock.PausedChanged += HandlePausedChanged;
            KeyBindings.Changed += Refresh; // 7-5: 버튼의 키 표시
            Refresh();
        }

        private void OnDestroy()
        {
            KeyBindings.Changed -= Refresh;
            if (_tickClock == null)
                return;
            _tickClock.SpeedChanged -= HandleSpeedChanged;
            _tickClock.PausedChanged -= HandlePausedChanged;
        }

        private void HandleSpeedChanged(float _) => Refresh();
        private void HandlePausedChanged(bool _) => Refresh();

        private void Refresh()
        {
            bool paused = _tickClock.IsPaused;
            string pauseKey = KeyBindings.Label(GameAction.Pause);
            // 11-15 " (키)"는 테크 버튼(HoloSkin)이 오른쪽 위 배지로 옮김
            _pauseLabel.SetText(paused
                ? $"{HudTheme.Icon("play")} 재개 ({pauseKey})"
                : $"{HudTheme.Icon("pause")} 일시정지 ({pauseKey})");
            SetColor(_pauseButton, paused ? HudTheme.ButtonWarning : HudTheme.ButtonNormal);

            var presets = _clock.SpeedPresets;
            for (int i = 0; i < _speedButtons.Length; i++)
            {
                bool current = i < presets.Length && Mathf.Approximately(presets[i], _tickClock.Speed);
                // 2026-12-06 4번 검증 판 1: 멈춘 동안 배속 단추가 모두 꺼져 2배속인 줄 모르고 다시 돌림 → 멈춤 중에도 재개될 배속을 반쯤 밝게 (색이 아니라 밝기)
                SetColor(_speedButtons[i], !current ? HudTheme.ButtonNormal : paused ? Color.Lerp(HudTheme.ButtonNormal, HudTheme.ButtonSelected, 0.5f) : HudTheme.ButtonSelected);
                var label = _speedButtons[i].GetComponentInChildren<TMP_Text>();
                if (label != null && i < presets.Length)
                    label.SetText($"{presets[i]:0}x ({KeyBindings.Label(SpeedAction(i))})");
            }
        }

        private static GameAction SpeedAction(int index)
            => index == 0 ? GameAction.Speed1 : index == 1 ? GameAction.Speed2 : GameAction.Speed3;

        private static void SetColor(Button button, Color color)
        {
            if (button.targetGraphic != null)
                button.targetGraphic.color = color;
        }
    }
}
