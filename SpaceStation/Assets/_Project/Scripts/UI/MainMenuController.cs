using System.Collections.Generic;
using SpaceStation.Audio;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Save;
using SpaceStation.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SpaceStation.UI
{
    /// <summary>
    /// 5-9 메인 메뉴: [새 게임] → 난이도 선택(이지/노멀/하드) → 게임 씬, [설정](5-10 SettingsPanel), [종료].
    /// Phase 6: [이어하기](가장 최근 저장, 없으면 숨김) · [불러오기](저장 창). 패널 전환은 UiTween, Esc는 뒤로.
    /// 13-7d 게임 모드 고리 (사용자 결정 2026-10-25): <see cref="_modes"/>가 있으면 모드마다 버튼 ([새 게임] 자리부터 차례로) →
    /// 그 모드의 시작 창 (고정 난이도면 [시작] 하나 + 설명, 아니면 난이도 셋 · 튜토리얼 켜기/끄기 줄은 모드가 원할 때만). 비면 예전 그대로.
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
        [Header("13-7d 게임 모드 (비우면 [새 게임] → 난이도 선택, 예전 그대로)")]
        [Tooltip("메인 메뉴에 차례로 버튼을 만들 모드 — 서사판 = 캠페인, 타이쿤판 = 엔드리스, 두 판을 합치면 둘 다 (SPLIT.md '두 모드 합칠 때')")]
        [SerializeField] private GameModeData[] _modes = new GameModeData[0];
        [Tooltip("비우지 않으면 오른쪽 아래 버전 글자를 이것으로 (판마다 씬에서 정함)")]
        [SerializeField] private string _versionLabel = "";

        private UiTween _mainTween;
        private UiTween _difficultyTween;
        private bool _choosingDifficulty;
        private GameModeData _mode; // 지금 시작 창의 모드 (모드 목록이 없으면 null)
        private TMP_Text _header;
        private string _headerDefault;
        private TMP_Text _panelTitle; // 창 왼쪽 위 작은 영문 머리말 (DIFFICULTY → 모드 Id)
        private string _panelTitleDefault;
        private string[] _difficultyTexts = new string[0];
        private Button _tutorialButton;
        private TMP_Text _tutorialText;
        // 12-12 자유 건설 (사용자 결정 2026-11-29): 난이도 화면 4번째 칸 → 같은 칸 셋이 위기 세기 (끔 · 약하게 · 보통)로 바뀜
        private Button _sandboxButton;
        private bool _sandboxMode;
        private TMP_Text _difficultyHeader;
        private string _difficultyHeaderText;
        // 12-13 도전 과제 (사용자 결정 2026-11-29: 메인 메뉴 화면 · 판을 넘어 누적 · 보상 없음): [불러오기] 아래 칸 → 난이도 창을 복제한 목록 창
        private CanvasGroup _achievementPanel;
        private UiTween _achievementTween;
        private TMP_Text _achievementLeft, _achievementRight, _achievementLabel;
        private bool _viewingAchievements;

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
            if (_modes != null && _modes.Length > 0)
                SetupModeButtons();
            else
                _newGameButton.onClick.AddListener(() => ShowStart(null));
            _quitButton.onClick.AddListener(Quit);
            _backButton.onClick.AddListener(ShowMain);
            if (_settingsButton != null)
            {
                _settingsButton.interactable = _settingsPanel != null;
                if (_settingsPanel != null)
                    _settingsButton.onClick.AddListener(_settingsPanel.Open);
            }

            _difficultyTexts = new string[_difficultyButtons.Length];
            for (int i = 0; i < _difficultyButtons.Length && i < _difficulties.Length; i++)
            {
                int index = i;
                var d = _difficulties[i];
                _difficultyButtons[i].onClick.AddListener(() => StartChosen(index));
                string tag = i == _recommendedIndex ? $"  <size=70%><color={HudTheme.AccentHex}>기본</color></size>"
                    : i == _firstTimeIndex ? $"  <size=70%><color={HudTheme.GreenHex}>처음이면 추천</color></size>" : "";
                _difficultyTexts[i] = $"<b>{d.DisplayName}</b>{tag}\n<size=68%><color=#AFC4D8>{d.Description}</color></size>";
                if (i < _difficultyLabels.Length && _difficultyLabels[i] != null)
                    _difficultyLabels[i].SetText(_difficultyTexts[i]);
            }
            var header = _difficultyPanel.transform.Find("Header");
            if (header != null && header.TryGetComponent<TMP_Text>(out _header))
                _headerDefault = _header.text;
            var panelTitle = _difficultyPanel.transform.Find("PanelTitle");
            if (panelTitle != null && panelTitle.TryGetComponent<TMP_Text>(out _panelTitle))
                _panelTitleDefault = _panelTitle.text;
            if (_modes != null && System.Array.Exists(_modes, m => m != null && m.TutorialChoice))
                BuildTutorialRow();
            if (!string.IsNullOrEmpty(_versionLabel) && transform.Find("Version") is Transform version && version.TryGetComponent<TMP_Text>(out var versionText))
                versionText.SetText(_versionLabel);
            SetupSandboxButton();
            SetupTutorialToggle();
            SetupSaveButtons();
            SetupAchievements();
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
            _sandboxButton = CloneDecorated(last, last.transform.parent);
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

        // 2026-12-06 4번 검증 (사용자 고른 C1): 새 게임에서 엔드리스 · 튜토리얼을 고르는 곳이 없어 네 판 모두 헤맴 → 제목에 엔드리스 + 난이도 칸 아래 튜토리얼 켬 · 끔
        private Button _tutorialToggle;
        private TMP_Text _tutorialLabel;

        /// <summary>제목을 "엔드리스 새 게임 · 난이도"로, 마지막 난이도 칸을 복제해 튜토리얼 켬 · 끔 칸 (설정 "다음 새 게임에서 튜토리얼"과 같은 값).</summary>
        private void SetupTutorialToggle()
        {
            if (_difficultyHeader != null)
            {
                _difficultyHeaderText = "엔드리스 새 게임 · 난이도";
                _difficultyHeader.SetText(_difficultyHeaderText);
            }
            int last = Mathf.Min(_difficultyButtons.Length, _difficulties.Length) - 1;
            if (last < 0 || _difficultyButtons[last] == null)
                return;
            var src = _difficultyButtons[last];
            _tutorialToggle = CloneDecorated(src, src.transform.parent); // 합본: 그대로 복제하면 버튼 효과 참조가 비어 매 프레임 오류
            _tutorialToggle.name = "TutorialToggle";
            _tutorialToggle.transform.SetSiblingIndex(src.transform.GetSiblingIndex() + 1); // 난이도 칸 바로 아래 (자유 건설 칸 위)
            _tutorialToggle.onClick.RemoveAllListeners();
            _tutorialToggle.onClick.AddListener(() =>
            {
                GameSettings.TutorialPending = !GameSettings.TutorialPending;
                AudioService.TryPlay(l => l.UiOpen);
                RefreshTutorialToggle();
            });
            if (_tutorialToggle.TryGetComponent<LayoutElement>(out var le))
                le.preferredHeight = TutorialRowHeight;
            _tutorialLabel = _tutorialToggle.GetComponentInChildren<TMP_Text>(true);
            RefreshTutorialToggle();
        }

        private const float TutorialRowHeight = 52f;

        /// <summary>켬 = 밝은 글 + ■, 끔 = 흐린 글 + □ (색이 아니라 글 · 밝기).</summary>
        private void RefreshTutorialToggle()
        {
            if (_tutorialLabel == null)
                return;
            _tutorialLabel.SetText(GameSettings.TutorialPending
                ? $"<b>■ 튜토리얼 켬</b>  <size=68%><color=#AFC4D8>처음이면 권장 · 언제든 끌 수 있음</color></size>"
                : $"<color=#AFC4D8>□ 튜토리얼 끔</color>  <size=68%><color=#AFC4D8>눌러서 켜기 · 바로 시작</color></size>");
        }

        private float _rowHeight = -1f;
        private int _fitWidth, _fitHeight;

        /// <summary>
        /// 난이도 창이 화면 아래로 잘리지 않게 (사용자 2026-12-06 "자유 건설까지 나오면 메뉴 하단부가 잘림"): 창은 위에서 정한 자리부터 아래로 쌓이므로,
        /// 칸이 넘치면 난이도 · 자유 건설 칸 높이를 고르게 줄임 (글 두 줄이 들어가는 만큼까지). 화면 크기가 바뀌면 다시.
        /// </summary>
        private void FitDifficultyPanel()
        {
            var rt = (RectTransform)_difficultyPanel.transform;
            if (!(rt.parent is RectTransform parent))
                return;
            _fitWidth = Screen.width;
            _fitHeight = Screen.height;
            var rows = new List<LayoutElement>();
            foreach (var b in _difficultyButtons)
                if (b != null && b.TryGetComponent<LayoutElement>(out var le))
                    rows.Add(le);
            if (_sandboxButton != null && _sandboxButton.gameObject.activeSelf && _sandboxButton.TryGetComponent<LayoutElement>(out var sle))
                rows.Add(sle);
            if (rows.Count == 0)
                return;
            if (_rowHeight < 0f)
                _rowHeight = rows[0].preferredHeight;
            foreach (var le in rows)
                le.preferredHeight = _rowHeight;
            LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            float available = parent.rect.height + rt.anchoredPosition.y - 16f; // 창 위 끝 (위에서 내려온 거리) 아래로 남은 높이
            float need = LayoutUtility.GetPreferredHeight(rt);
            if (need <= available)
                return;
            float h = Mathf.Max(MinRowHeight, _rowHeight - (need - available) / rows.Count);
            foreach (var le in rows)
                le.preferredHeight = h;
            LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
        }

        private const float MinRowHeight = 72f;

        /// <summary>12-12: 난이도 칸 셋을 위기 세기 칸으로 (끔 · 약하게 · 보통).</summary>
        private void ShowSandbox()
        {
            _sandboxMode = true;
            AudioService.TryPlay(l => l.UiOpen);
            if (_sandboxButton != null)
                _sandboxButton.gameObject.SetActive(false);
            ShowTutorialRow(false); // 자유 건설은 튜토리얼 없음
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
            ShowTutorialRow(true);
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

        /// <summary>12-13: [불러오기]를 복제한 [도전 과제] 칸 + 난이도 창을 복제한 목록 창 (두 단 글).</summary>
        private void SetupAchievements()
        {
            var config = Resources.Load<AchievementConfig>(AchievementConfig.ResourcePath);
            if (config == null || _loadButton == null || _difficultyPanel == null)
                return;
            var book = new SpaceStation.Simulation.AchievementBook(config, SpaceStation.Simulation.AchievementBook.DefaultPath);
            var button = CloneDecorated(_loadButton, _loadButton.transform.parent);
            button.name = "Achievements";
            button.transform.SetSiblingIndex(_loadButton.transform.GetSiblingIndex() + 1);
            button.onClick.RemoveAllListeners();
            button.interactable = true;
            button.onClick.AddListener(ShowAchievements);
            _achievementLabel = button.GetComponentInChildren<TMP_Text>(true);
            if (_achievementLabel != null)
                _achievementLabel.SetText($"도전 과제  <size=62%><color=#AFC4D8>{book.UnlockedCount} / {config.Achievements.Count}</color></size>");

            var panel = CloneDecorated(_difficultyPanel, _difficultyPanel.transform.parent);
            panel.name = "AchievementPanel";
            _achievementPanel = panel;
            var prt = (RectTransform)panel.transform;
            prt.sizeDelta = new Vector2(1260f, prt.sizeDelta.y); // 두 단 글이 들어가게 (난이도 창은 좁음 — 플레이 확인 2026-11-29)
            foreach (var t in panel.GetComponentsInChildren<TMP_Text>(true))
                if (t.text == "DIFFICULTY")
                    t.SetText("ACHIEVEMENTS");
            TMP_Text header = null;
            Button back = null;
            foreach (Transform child in panel.transform)
            {
                var b = child.GetComponent<Button>();
                if (b != null && child.name.Contains("Back"))
                    back = b;
                else if (b != null)
                    Destroy(child.gameObject);
                else if (header == null && child.TryGetComponent<TMP_Text>(out var t) && t.text.Contains("난이도"))
                    header = t;
            }
            if (header != null)
                header.SetText($"도전 과제  <size=70%><color=#AFC4D8>{book.UnlockedCount} / {config.Achievements.Count} 달성 · 판을 넘어 쌓임 · 자유 건설 판은 기록 안 함</color></size>");
            if (back != null)
            {
                back.onClick.RemoveAllListeners();
                back.onClick.AddListener(HideAchievements);
            }
            // 두 단: 왼쪽 = 성장 · 건설 · 숨은 과제 앞 넷, 오른쪽 = 위기 · 삶 · 숨은 과제 뒤 넷
            var row = new GameObject("AchievementColumns", typeof(RectTransform));
            row.transform.SetParent(panel.transform, false);
            row.transform.SetSiblingIndex(header != null ? header.transform.GetSiblingIndex() + 1 : 0);
            var layout = row.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 36f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            var font = header != null ? header.font : null;
            _achievementLeft = Column(row.transform, font);
            _achievementRight = Column(row.transform, font);
            FillAchievements(config, book);
            _achievementTween = PanelTween(panel, 0.3f);
            SetInteractable(panel, false);
            _achievementTween.Hide();
        }

        private static TMP_Text Column(Transform parent, TMP_FontAsset font)
        {
            var go = new GameObject("Column", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<TextMeshProUGUI>();
            if (font != null)
                text.font = font;
            text.fontSize = 17f;
            text.enableWordWrapping = false;
            text.alignment = TextAlignmentOptions.TopLeft;
            var le = go.AddComponent<LayoutElement>();
            le.preferredWidth = 580f;
            le.preferredHeight = 620f;
            return text;
        }

        private void FillAchievements(AchievementConfig config, SpaceStation.Simulation.AchievementBook book)
        {
            var left = new System.Text.StringBuilder();
            var right = new System.Text.StringBuilder();
            int hidden = 0;
            foreach (AchievementGroup group in System.Enum.GetValues(typeof(AchievementGroup)))
            {
                foreach (var a in config.Achievements)
                {
                    if (a == null || a.Group != group)
                        continue;
                    var sb = group == AchievementGroup.Growth || group == AchievementGroup.Build ? left
                        : group == AchievementGroup.Crisis || group == AchievementGroup.Life ? right
                        : hidden++ < 4 ? left : right;
                    bool first = !sb.ToString().Contains($"[{group.DisplayName()}]");
                    if (first)
                        sb.Append($"\n<b><color={HudTheme.AccentHex}>[{group.DisplayName()}]</color></b>\n");
                    bool done = book.IsUnlocked(a.Id);
                    string name = a.Hidden && !done ? "???" : a.Name;
                    string cond = a.Hidden && !done ? "숨은 과제" : a.Condition;
                    string status = done
                        ? $"<color={HudTheme.GreenHex}>달성 {book.UnlockedAt(a.Id):MM-dd}</color>"
                        : a.Target > 0 ? $"<color=#AFC4D8>{Mathf.Min(book.Best(a.Id), a.Target)} / {a.Target}</color>"
                        : "<color=#7F8FA0>아직</color>";
                    sb.Append($"<b>{name}</b>  <size=72%><color=#AFC4D8>{cond}</color></size><pos=82%>{status}\n");
                }
            }
            _achievementLeft.SetText(left.ToString().TrimStart('\n'));
            _achievementRight.SetText(right.ToString().TrimStart('\n'));
        }

        private void ShowAchievements()
        {
            if (_achievementPanel == null)
                return;
            _viewingAchievements = true;
            _mainTween.Hide();
            SetInteractable(_mainPanel, false);
            _achievementTween.Play();
            SetInteractable(_achievementPanel, true);
            AudioService.TryPlay(l => l.UiOpen);
        }

        private void HideAchievements()
        {
            _viewingAchievements = false;
            _achievementTween.Hide();
            SetInteractable(_achievementPanel, false);
            _mainTween.Play();
            SetInteractable(_mainPanel, true);
            AudioService.TryPlay(l => l.UiClose);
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
                        _continueLabel.SetText($"이어하기  <size=62%><color=#AFC4D8>{meta.Headline} · 인구 {meta.Population} · {meta.SavedAt:MM-dd HH:mm}</color></size>");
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
            _achievementTween?.Update();
            if (_choosingDifficulty && (Screen.width != _fitWidth || Screen.height != _fitHeight))
                FitDifficultyPanel(); // 창 크기를 바꾸면 다시 맞춤
            if (_viewingAchievements && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame
                && !SettingsPanel.EscapeConsumedThisFrame && !InputGate.EscapeConsumedThisFrame)
            {
                HideAchievements();
                return;
            }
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
            RefreshTutorialToggle(); // 설정 창에서 바꿨을 수 있음
            FitDifficultyPanel();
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

        // ---------------- 13-7d 게임 모드 ----------------

        /// <summary>모드마다 버튼: 첫 모드는 [새 게임] 자리, 나머지는 그 버튼을 복제해 바로 아래에.</summary>
        private void SetupModeButtons()
        {
            var parent = _newGameButton.transform.parent;
            int sibling = _newGameButton.transform.GetSiblingIndex();
            bool first = true;
            foreach (var mode in _modes)
            {
                if (mode == null)
                    continue;
                var button = first ? _newGameButton : CloneModeButton(parent);
                if (!first)
                {
                    button.name = "Mode_" + mode.Id;
                    button.transform.SetSiblingIndex(++sibling);
                    button.onClick.RemoveAllListeners();
                }
                first = false;
                var label = button.GetComponentInChildren<TMP_Text>();
                if (label != null)
                    label.SetText(mode.DisplayName);
                button.onClick.AddListener(() => ShowStart(mode));
            }
        }

        /// <summary>
        /// [새 게임] 버튼 복제 (모드가 둘 이상일 때 — 합본 [캠페인, 엔드리스]): 꺼진 채로 복제해 실행 중 장식 · 효과(<see cref="HoloSkin"/>가 원본에 만든 것)를 뗀 뒤 켬
        /// → 복제본의 HoloSkin이 새로 꾸밈. 그대로 복제하면 효과의 내부 참조가 빈 채로 복사돼 매 프레임 오류가 났음 (합본 실행 확인 2026-10-30).
        /// </summary>
        private Button CloneModeButton(Transform parent) => CloneDecorated(_newGameButton, parent);

        /// <summary>
        /// 실행 중에 꾸민 버튼 · 창 복제 (모드 버튼 · 자유 건설 칸 · 도전 과제 칸과 창): 꺼진 채로 복제 → 안의 모든 <see cref="HoloSkin"/> 장식 · 효과를 뗌 → 켬.
        /// 그대로 복제하면 <see cref="HoloButtonFx"/>의 내부 참조가 빈 채로 복사돼 매 프레임 오류 (합본 2차 실행 확인 2026-12-06 — 자유 건설 · 도전 과제 칸).
        /// </summary>
        private static T CloneDecorated<T>(T source, Transform parent) where T : Component
        {
            var go = source.gameObject;
            bool active = go.activeSelf;
            go.SetActive(false);
            var clone = Instantiate(source, parent);
            go.SetActive(active);
            foreach (var skin in clone.GetComponentsInChildren<HoloSkin>(true))
                HoloSkin.StripRuntimeDecor(skin.gameObject);
            foreach (var fx in clone.GetComponentsInChildren<HoloButtonFx>(true))
                DestroyImmediate(fx); // HoloSkin 없이 효과만 붙은 버튼 (HoloUi로 만든 것)
            clone.gameObject.SetActive(active);
            return clone;
        }

        /// <summary>시작 창을 모드에 맞춰 (null = 예전 난이도 선택 그대로).</summary>
        private void ShowStart(GameModeData mode)
        {
            if (_sandboxMode)
                HideSandbox();
            _mode = mode;
            bool fixedDifficulty = mode != null && mode.FixedDifficulty != null;
            if (_sandboxButton != null)
                _sandboxButton.gameObject.SetActive(!fixedDifficulty); // 합본: 자유 건설 칸은 난이도를 고르는 모드 (엔드리스)만
            if (_header != null)
                _header.SetText(mode == null ? _headerDefault : !fixedDifficulty && _difficultyHeader == _header && _difficultyHeaderText != null ? _difficultyHeaderText : mode.DisplayName); // 합본: 엔드리스 = "엔드리스 새 게임 · 난이도"
            if (_panelTitle != null)
                _panelTitle.SetText(mode != null && !string.IsNullOrEmpty(mode.Id) ? mode.Id.ToUpperInvariant() : _panelTitleDefault);
            for (int i = 0; i < _difficultyButtons.Length; i++)
            {
                _difficultyButtons[i].gameObject.SetActive(!fixedDifficulty || i == 0);
                if (i < _difficultyLabels.Length && _difficultyLabels[i] != null && i < _difficultyTexts.Length)
                    _difficultyLabels[i].SetText(fixedDifficulty ? StartLabel(mode) : _difficultyTexts[i]);
            }
            ShowTutorialRow(true);
            RefreshTutorial();
            ShowDifficulty();
        }

        /// <summary>합본: 튜토리얼 줄은 하나만 — 난이도 고정 모드 (캠페인) = 서사판 줄 (시작 위), 난이도를 고르는 모드 (엔드리스) = 타이쿤판 칸 (난이도 칸 아래 ■ 켬).</summary>
        private void ShowTutorialRow(bool show)
        {
            bool choice = show && (_mode == null || _mode.TutorialChoice);
            bool fixedDifficulty = _mode != null && _mode.FixedDifficulty != null;
            if (_tutorialButton != null)
                _tutorialButton.gameObject.SetActive(choice && fixedDifficulty);
            if (_tutorialToggle != null)
                _tutorialToggle.gameObject.SetActive(choice && !fixedDifficulty);
        }

        private static string StartLabel(GameModeData mode) => string.IsNullOrEmpty(mode.Description)
            ? "<b>시작</b>"
            : $"<b>시작</b>\n<size=68%><color=#AFC4D8>{mode.Description}</color></size>";

        /// <summary>시작 창 튜토리얼 켜기/끄기 (설정 '다음 새 게임에서 튜토리얼'과 같은 값) — [뒤로] 버튼 모양을 복제해 난이도 버튼 위에.</summary>
        private void BuildTutorialRow()
        {
            if (_backButton == null || _difficultyButtons.Length == 0)
                return;
            _tutorialButton = CloneDecorated(_backButton, _backButton.transform.parent);
            _tutorialButton.name = "TutorialChoice";
            _tutorialButton.onClick.RemoveAllListeners();
            _tutorialButton.transform.SetSiblingIndex(_difficultyButtons[0].transform.GetSiblingIndex());
            var width = _difficultyButtons[0].GetComponent<LayoutElement>();
            if (_tutorialButton.TryGetComponent<LayoutElement>(out var le) && width != null)
                le.preferredWidth = width.preferredWidth;
            _tutorialText = _tutorialButton.GetComponentInChildren<TMP_Text>();
            _tutorialButton.onClick.AddListener(() =>
            {
                GameSettings.TutorialPending = !GameSettings.TutorialPending;
                RefreshTutorial();
            });
            _tutorialButton.gameObject.SetActive(false);
        }

        private void RefreshTutorial()
        {
            if (_tutorialText == null || _mode == null)
                return;
            string state = GameSettings.TutorialPending ? $"<color={HudTheme.GreenHex}>켬</color>" : "<color=#AFC4D8>끔</color>";
            _tutorialText.SetText($"{_mode.TutorialLabel}   <b>{state}</b>   <size=70%><color=#AFC4D8>누르면 바뀜</color></size>");
        }

        private void StartChosen(int index)
        {
            if (_sandboxMode)
            {
                StartSandbox(index); // 12-12 위기 세기 칸
                return;
            }
            var difficulty = _mode != null && _mode.FixedDifficulty != null ? _mode.FixedDifficulty : _difficulties[index];
            StartGame(difficulty);
        }

        /// <summary>12-12 자유 건설: 노멀 바탕 + 고른 위기 세기 (칸 순서 = 끔 · 약하게 · 보통). 합본: 엔드리스 모드의 시작 창에서만.</summary>
        private void StartSandbox(int index)
        {
            if (SceneFader.Busy)
                return;
            var crisis = (SandboxCrisis)Mathf.Clamp(index, 0, 2);
            GameStartOptions.Mode = _mode;
            GameStartOptions.Difficulty = _difficulties[Mathf.Clamp(_recommendedIndex, 0, _difficulties.Length - 1)];
            GameStartOptions.Sandbox = true;
            GameStartOptions.SandboxCrisis = crisis;
            SetInteractable(_difficultyPanel, false);
            SceneFader.Load(SceneNames.Game, new LoadingCard { Title = "자유 건설", Detail = $"위기 {crisis.DisplayName()}" });
        }

        private void StartGame(DifficultyPreset d)
        {
            if (SceneFader.Busy)
                return;
            GameStartOptions.Mode = _mode;
            GameStartOptions.Difficulty = d;
            GameStartOptions.Sandbox = false;
            SetInteractable(_difficultyPanel, false);
            string title = _mode != null && !string.IsNullOrEmpty(_mode.LoadingTitle) ? _mode.LoadingTitle : "새 정거장";
            string detail = _mode != null && !string.IsNullOrEmpty(_mode.LoadingDetail) ? _mode.LoadingDetail
                : d != null ? $"난이도 {d.DisplayName}" : null;
            SceneFader.Load(SceneNames.Game, new LoadingCard { Title = title, Detail = detail });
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
