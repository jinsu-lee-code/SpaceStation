using SpaceStation.Audio;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Save;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SpaceStation.UI
{
    /// <summary>
    /// 5-9 메인 메뉴: [새 게임] → 난이도 선택(이지/노멀/하드) → 게임 씬, [설정](5-10 SettingsPanel), [종료].
    /// Phase 6: [이어하기](가장 최근 저장, 없으면 숨김) · [불러오기](저장 창). 패널 전환은 UiTween, ESC는 뒤로.
    /// </summary>
    public sealed class MainMenuController : MonoBehaviour
    {
        [SerializeField] private CanvasGroup _mainPanel;
        [SerializeField] private CanvasGroup _difficultyPanel;
        [SerializeField] private Button _newGameButton;
        [SerializeField] private Button _settingsButton;
        [SerializeField] private Button _quitButton;
        [SerializeField] private Button _backButton;
        [SerializeField] private SettingsPanel _settingsPanel;
        [Tooltip("이지 / 노멀 / 하드 순서")]
        [SerializeField] private DifficultyPreset[] _difficulties = new DifficultyPreset[0];
        [SerializeField] private Button[] _difficultyButtons = new Button[0];
        [SerializeField] private TMP_Text[] _difficultyLabels = new TMP_Text[0];
        [Tooltip("처음 강조할 난이도 (노멀)")]
        [SerializeField] private int _recommendedIndex = 1;
        [Tooltip("11-18 처음 하는 사람에게 권할 난이도 (이지) — 노멀 초반이 빡빡해 첫 판은 이지 권장 (사용자 결정 2026-10-11)")]
        [SerializeField] private int _firstTimeIndex = 0;
        [Header("Save (Phase 6)")]
        [SerializeField] private Button _continueButton;
        [SerializeField] private TMP_Text _continueLabel;
        [SerializeField] private Button _loadButton;
        [SerializeField] private SaveLoadPanel _saveLoadPanel;

        private UiTween _mainTween;
        private UiTween _difficultyTween;
        private bool _choosingDifficulty;
        // 12-12 자유 건설 (사용자 결정 2026-11-29): 난이도 화면 4번째 칸 → 같은 칸 셋이 위기 세기 (끔 · 약하게 · 보통)로 바뀜
        private Button _sandboxButton;
        private bool _sandboxMode;
        private TMP_Text _difficultyHeader;
        private string _difficultyHeaderText;

        private void Start()
        {
            InputGate.Blocked = false;
            // 11-15 ③ 패널 전환: 미끄러짐 대신 제자리 페이드 + 홀로그램 켜짐 · 꺼짐 (패널에 HoloSkin이 있으면 흩어진 빛줄기가 모임)
            _mainTween = PanelTween(_mainPanel, 0.35f);
            _difficultyTween = PanelTween(_difficultyPanel, 0.3f);
            var title = transform.Find("Title");
            if (title != null && title.TryGetComponent<TMP_Text>(out var titleText))
            {
                // 큰 제목: 은은한 발광 + 살짝 색 번짐 (진하면 글자가 뭉개져 네모난 덩어리처럼 보였음)
                HoloUi.Glow(titleText, 0.3f);
                HoloChroma.Add(titleText, 1.2f, 0.55f);
            }
            _newGameButton.onClick.AddListener(ShowDifficulty);
            _quitButton.onClick.AddListener(Quit);
            _backButton.onClick.AddListener(ShowMain);
            if (_settingsButton != null)
            {
                _settingsButton.interactable = _settingsPanel != null;
                if (_settingsPanel != null)
                    _settingsButton.onClick.AddListener(_settingsPanel.Open);
            }

            for (int i = 0; i < _difficultyButtons.Length && i < _difficulties.Length; i++)
            {
                int index = i;
                var d = _difficulties[i];
                _difficultyButtons[i].onClick.AddListener(() => StartGame(index));
                if (i < _difficultyLabels.Length && _difficultyLabels[i] != null)
                {
                    string tag = i == _recommendedIndex ? $"  <size=70%><color={HudTheme.AccentHex}>기본</color></size>"
                        : i == _firstTimeIndex ? $"  <size=70%><color={HudTheme.GreenHex}>처음이면 추천</color></size>" : "";
                    _difficultyLabels[i].SetText($"<b>{d.DisplayName}</b>{tag}\n<size=68%><color=#AFC4D8>{d.Description}</color></size>");
                }
            }
            SetupSandboxButton();
            SetupSaveButtons();
            SetInteractable(_difficultyPanel, false);
            SetInteractable(_mainPanel, true);
            _mainTween.Play();
        }

        /// <summary>12-12: 마지막 난이도 칸을 복제해 "자유 건설" 칸을 바로 아래에 (메뉴 씬은 그대로).</summary>
        private void SetupSandboxButton()
        {
            if (_difficultyButtons.Length == 0 || _difficultyButtons[_difficultyButtons.Length - 1] == null)
                return;
            var last = _difficultyButtons[_difficultyButtons.Length - 1];
            _sandboxButton = Instantiate(last, last.transform.parent);
            _sandboxButton.name = "Sandbox";
            _sandboxButton.transform.SetSiblingIndex(last.transform.GetSiblingIndex() + 1);
            _sandboxButton.onClick.RemoveAllListeners();
            _sandboxButton.onClick.AddListener(ShowSandbox);
            var label = _sandboxButton.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
                label.SetText($"<b>자유 건설</b>  <size=70%><color={HudTheme.GreenHex}>새 게임 설정</color></size>\n<size=68%><color=#AFC4D8>자원 무한 · 모든 모듈 (진화 포함) · 규칙 모두 열림 · 게임 오버 없음</color></size>");
            foreach (var t in _difficultyPanel.GetComponentsInChildren<TMP_Text>(true))
            {
                if (t.text.Contains("난이도"))
                {
                    _difficultyHeader = t;
                    _difficultyHeaderText = t.text;
                    break;
                }
            }
        }

        /// <summary>12-12: 난이도 칸 셋을 위기 세기 칸으로 (끔 · 약하게 · 보통).</summary>
        private void ShowSandbox()
        {
            _sandboxMode = true;
            AudioService.TryPlay(l => l.UiOpen);
            if (_sandboxButton != null)
                _sandboxButton.gameObject.SetActive(false);
            if (_difficultyHeader != null)
                _difficultyHeader.SetText("자유 건설 · 위기 세기");
            string[] names = { "위기 끔", "위기 약하게", "위기 보통" };
            string[] notes =
            {
                "이벤트 · 위기 · 습격이 오지 않음 · 모듈이 부서지지 않음",
                "노멀보다 이벤트 간격 2배 · 운석 · 피해 절반",
                "노멀과 같은 위기 (게임 오버만 없음)",
            };
            for (int i = 0; i < _difficultyLabels.Length && i < names.Length; i++)
            {
                if (_difficultyLabels[i] == null)
                    continue;
                string tag = i == (int)SandboxCrisis.Weak ? $"  <size=70%><color={HudTheme.AccentHex}>기본</color></size>" : "";
                _difficultyLabels[i].SetText($"<b>{names[i]}</b>{tag}\n<size=68%><color=#AFC4D8>{notes[i]}</color></size>");
            }
        }

        /// <summary>12-12: 위기 세기 칸 → 난이도 칸으로 되돌림.</summary>
        private void HideSandbox()
        {
            _sandboxMode = false;
            if (_sandboxButton != null)
                _sandboxButton.gameObject.SetActive(true);
            if (_difficultyHeader != null && _difficultyHeaderText != null)
                _difficultyHeader.SetText(_difficultyHeaderText);
            for (int i = 0; i < _difficultyLabels.Length && i < _difficulties.Length; i++)
            {
                if (_difficultyLabels[i] == null)
                    continue;
                var d = _difficulties[i];
                string tag = i == _recommendedIndex ? $"  <size=70%><color={HudTheme.AccentHex}>기본</color></size>"
                    : i == _firstTimeIndex ? $"  <size=70%><color={HudTheme.GreenHex}>처음이면 추천</color></size>" : "";
                _difficultyLabels[i].SetText($"<b>{d.DisplayName}</b>{tag}\n<size=68%><color=#AFC4D8>{d.Description}</color></size>");
            }
        }

        /// <summary>[이어하기] = 가장 최근 저장 (없으면 숨김), [불러오기] = 저장 창.</summary>
        private void SetupSaveButtons()
        {
            string recent = SaveService.MostRecentSlot();
            if (_continueButton != null)
            {
                _continueButton.gameObject.SetActive(recent != null);
                if (recent != null)
                {
                    var meta = SaveService.Describe(recent).Meta;
                    if (_continueLabel != null && meta != null)
                        _continueLabel.SetText($"이어하기  <size=62%><color=#AFC4D8>{meta.GradeName} · 인구 {meta.Population} · {meta.SavedAt:MM-dd HH:mm}</color></size>");
                    _continueButton.onClick.AddListener(() =>
                    {
                        if (!SaveManager.LoadAndPlay(recent))
                            AudioService.TryPlay(l => l.UiError);
                        else
                            SetInteractable(_mainPanel, false);
                    });
                }
            }
            if (_loadButton != null)
            {
                _loadButton.interactable = _saveLoadPanel != null;
                if (_saveLoadPanel != null)
                    _loadButton.onClick.AddListener(_saveLoadPanel.OpenLoad);
            }
        }

        private void Update()
        {
            _mainTween.Update();
            _difficultyTween.Update();
            var keyboard = Keyboard.current;
            if (SettingsPanel.EscapeConsumedThisFrame || InputGate.EscapeConsumedThisFrame || (_settingsPanel != null && _settingsPanel.IsOpen)
                || (_saveLoadPanel != null && _saveLoadPanel.IsOpen))
                return;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && _choosingDifficulty)
            {
                if (_sandboxMode)
                {
                    HideSandbox(); // 12-12 위기 세기 → 난이도 칸으로
                    AudioService.TryPlay(l => l.UiClose);
                }
                else
                    ShowMain();
            }
        }

        private void ShowDifficulty()
        {
            _choosingDifficulty = true;
            _mainTween.Hide();
            SetInteractable(_mainPanel, false);
            _difficultyTween.Play();
            SetInteractable(_difficultyPanel, true);
            AudioService.TryPlay(l => l.UiOpen);
        }

        private void ShowMain()
        {
            if (_sandboxMode)
            {
                HideSandbox(); // 12-12 [뒤로] = 위기 세기 → 난이도 칸 (한 단계씩)
                AudioService.TryPlay(l => l.UiClose);
                return;
            }
            _choosingDifficulty = false;
            _difficultyTween.Hide();
            SetInteractable(_difficultyPanel, false);
            _mainTween.Play();
            SetInteractable(_mainPanel, true);
            AudioService.TryPlay(l => l.UiClose);
        }

        private void StartGame(int index)
        {
            if (SceneFader.Busy)
                return;
            SetInteractable(_difficultyPanel, false);
            if (_sandboxMode)
            {
                // 12-12 자유 건설: 노멀 바탕 + 고른 위기 세기 (칸 순서 = 끔 · 약하게 · 보통)
                var crisis = (SandboxCrisis)Mathf.Clamp(index, 0, 2);
                GameStartOptions.Difficulty = _difficulties[Mathf.Clamp(_recommendedIndex, 0, _difficulties.Length - 1)];
                GameStartOptions.Sandbox = true;
                GameStartOptions.SandboxCrisis = crisis;
                SceneFader.Load(SceneNames.Game, new LoadingCard { Title = "자유 건설", Detail = $"위기 {crisis.DisplayName()}" });
                return;
            }
            GameStartOptions.Difficulty = _difficulties[index];
            GameStartOptions.Sandbox = false;
            var d = _difficulties[index];
            SceneFader.Load(SceneNames.Game, new LoadingCard { Title = "새 정거장", Detail = d != null ? $"난이도 {d.DisplayName}" : null });
        }

        private static UiTween PanelTween(CanvasGroup panel, float inSeconds)
        {
            var rt = (RectTransform)panel.transform;
            var skin = panel.GetComponent<HoloSkin>();
            if (skin != null)
                HoloGlitch.Add(rt, skin.Art);
            return new UiTween(rt, panel, Vector2.zero, inSeconds, 0.2f, glitch: true);
        }

        private static void SetInteractable(CanvasGroup group, bool on)
        {
            group.interactable = on;
            group.blocksRaycasts = on;
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
