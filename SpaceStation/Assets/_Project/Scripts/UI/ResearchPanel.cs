using SpaceStation.Building;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpaceStation.UI
{
    /// <summary>
    /// Phase 6 연구 (RESEARCH.md 5번)의 여는 곳 · 진행 추적기. T 키 또는 왼쪽 위 [관리] 메뉴 연구 칸으로 연다. 게임 시간은 멈추지 않는다.
    /// - 연구 화면 (docs/DESIGN_research_screen.md): T · [관리] 메뉴의 연구 칸 = 화면 전체 <see cref="ResearchScreen"/> (처음 열 때 HUD 캔버스 아래에 만듦),
    ///   K (합성) · [관리] 메뉴의 합성 칸 (④)도 같은 화면의 [합성] 탭으로 엶. 일시정지 설정 · Esc · 다른 창 닫기 · 튜토리얼 · 판 고리 검사는 화면 몫.
    /// - 왼쪽 위 추적기: 진행 중인 연구의 진행률 (화면을 닫아도 보임, 화면이 열린 동안은 숨김)
    /// 내용은 코드로 만든다 (씬에는 글꼴·스프라이트·테마 아트만 연결된 빈 오브젝트).
    /// ⑪-4 (2026-12-01): 옛 연구 창 (11-15 ② 바깥 창 = 그때 패드 연구 탭 몸체를 크게 넣은 창)과 그 스위치
    /// (설정 게임 탭 "연구 화면" · 개발 메뉴 New Research Screen · PlayerPrefs research.screen2)를 지움 — 새 화면만 남음.
    /// 사용자 결정 2026-12-01: 1인칭 패드도 연구 = 이 화면을 화면 가득 (패드 전용 연구 목록 · <c>ResearchView</c> 몸체는 지움 — 이름은 정적 글 도우미로만 남음).
    /// 패드 바로가기 = [관리] 메뉴 칸 그대로 (<see cref="HudLauncher.Open(HudLauncher.Entry)"/>), 1인칭 내부에서 띄운 동안 키 = <see cref="InputGate.WindowKeysBlocked"/>.
    /// 연구 화면 ⑩-1 (2026-11-30, 설계 2-6 "연구 대기열"):
    /// - 무료 몫 = 판 데이터 등급부터 (<see cref="ResearchStartable.IdleNoticeUnlocked"/> — 타이쿤 = 소형) 연구소 슬롯이 비고 시작할 수 있는 연구가 있으면 추적기 바로 아래 알림 칩
    ///   "연구소가 쉬고 있어요 · 시작 가능 N · [T]" (눌러도 연구 화면이 열림, 테두리가 천천히 숨쉼 — 색만으로 알리지 않음). 그 등급 전 · 데이터가 없는 판은 지금처럼 추적기 "시작 가능 N" 줄.
    ///   칩은 추적기 글 아래에 붙어 추적기 높이 (<see cref="TrackerHeight"/>)에 들어감 → 합성 추적기 · 튜토리얼 카드가 그만큼 비켜 섬 (겹치지 않음).
    /// - 연구 몫 = 학습 경로를 익히면 추적기에 대기열 한 줄 ("대기열 2/3 다음 생산 Lv.4 · 금속 모으는 중", <see cref="ResearchQueueUi.TrackerLine"/>).
    /// 연구 화면 ⑩-3 (2026-11-30, 설계 2-6 "수리 자동 우선순위"): 무료 몫 = 판 데이터 등급부터 (타이쿤 = 중형) 파손이 있으면 알림 칩 아래 파손 목록 칩
    /// (<see cref="DamageListView"/> — 펼치면 모듈 · 파괴까지 · 수리 중 / 대기 순번 · [우선] [수리], 수리 순서 연구 뒤 = 순서 규칙 [바꾸기]). 높이는 추적기 높이에 들어감.
    /// </summary>
    [DefaultExecutionOrder(-250)]
    public sealed class ResearchPanel : MonoBehaviour
    {
        [SerializeField] private StationController _station;
        [SerializeField] private TMP_FontAsset _font;
        [SerializeField] private Sprite _fillSprite;
        [SerializeField] private Sprite _frameSprite;
        [SerializeField] private Sprite _buttonSprite;
        [Tooltip("11-15 테크 홀로그램 (여는 버튼 · 창)")]
        [SerializeField] private HoloArt _holoArt;
        [Tooltip("연구 화면 ② 우주 배경 전용 하늘 재질 (비우면 처음 열 때 지금 게임 하늘을 복사)")]
        [SerializeField] private Material _skyMaterial;
        [SerializeField] private float _refreshSeconds = 0.25f;

        private static ResearchPanel _active;

        /// <summary>K (합성)를 새 화면 [합성] 탭이 받는지 (이 장면에 연구 여는 곳이 살아 있음) — 아니면 지금처럼 합성 창 (<see cref="RecipePanel"/>, 연구가 없는 장면).</summary>
        public static bool RoutesRecipeKey => _active != null && _active.isActiveAndEnabled;

        /// <summary>④ [관리] 메뉴 합성 칸: K와 같이 새 화면 [합성] 탭을 열고 닫음.</summary>
        public static void ToggleSynthesisScreen()
        {
            if (RoutesRecipeKey)
                _active.ToggleScreen(ResearchScreenTab.Synthesis);
        }

        private ResearchScreen _screen;
        private HudLauncher _launcher;
        private SimulationClock _clock;

        private HoloUi _ui;
        private StationSimulation _sim;
        private TMP_Text _tracker;
        private float _nextRefresh;
        // ⑩-1 무료 몫: 연구소가 쉬면 알림 칩 (추적기 글 아래 — 추적기의 자식이라 연구 화면이 추적기를 숨기면 함께 숨음)
        private const float IdleChipHeight = 30f, IdleChipGap = 6f, IdleChipPad = 12f;
        private RectTransform _idleChip;
        private TMP_Text _idleLabel;
        private UnityEngine.UI.Outline _idleOutline;
        private string _idleShown;
        // ⑩-3 무료 몫: 파손 목록 칩 (알림 칩 아래 — 추적기의 자식)
        private DamageListView _damageList;

        /// <summary>연구 화면이 열려 있음.</summary>
        public bool IsOpen => ScreenOpen;

        private bool ScreenOpen => _screen != null && _screen.IsOpen;

        /// <summary>메뉴 · 창 이름 (M-19 판 고리가 정함, 없으면 "연구").</summary>
        private string Title => _sim?.Research.Gate?.Title ?? "연구";

        private void Start()
        {
            _sim = _station != null ? _station.Simulation : null;
            if (_sim == null || _sim.Research.Categories.Count == 0)
            {
                gameObject.SetActive(false); // 연구 데이터가 없는 씬
                return;
            }
            _ui = HoloUi.For(_holoArt, _font, _fillSprite, _frameSprite, _buttonSprite);
            HudNotices.Create(_ui, transform.parent); // 알림 = 오른쪽 자원 창 아래 카드 (2026-11-30 사용자 "평소도 카드로")
            _clock = FindFirstObjectByType<SimulationClock>();
            BuildLauncher();
            _sim.Research.Completed += HandleCompleted;
            _active = this;
            Refresh();
        }

        private void OnDisable()
        {
            if (ScreenOpen) // 이 창이 꺼지면 (내부 모드 등) 새 화면도 소리 없이 닫음 — 화면 전체 깃발이 남지 않게
                _screen.Close(sound: false);
        }

        private void OnDestroy()
        {
            if (_sim != null)
                _sim.Research.Completed -= HandleCompleted;
            if (_active == this)
                _active = null;
        }

        private void Update()
        {
            if (_ui == null)
                return;
            if (Keyboard.current != null && !InputGate.WindowKeysBlocked) // 패드 바로가기: 1인칭 내부에서 띄운 동안도 T · K
            {
                if (KeyBindings.WasPressed(GameAction.Research))
                    Toggle();
                else if (KeyBindings.WasPressed(GameAction.Recipes)) // ④ K = 새 화면 [합성] 탭 (RecipePanel은 이때 K를 건너뜀 — RoutesRecipeKey), Esc는 화면이 받음
                    ToggleScreen(ResearchScreenTab.Synthesis);
            }
            if (Time.unscaledTime >= _nextRefresh)
            {
                _nextRefresh = Time.unscaledTime + _refreshSeconds;
                Refresh();
            }
            if (_idleShown != null && _idleOutline != null) // ⑩-1 알림 칩 테두리 숨쉬기 (2초, 밝기 55 ↔ 95 % — 시작 가능 노드와 같은 느낌)
            {
                var a = HudTheme.Accent;
                _idleOutline.effectColor = new Color(a.r, a.g, a.b, 0.55f + 0.4f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI)));
            }
            _damageList?.Blink(Time.unscaledTime); // ⑩-3 급한 파손 줄 · 칩 테두리 밝기 깜빡임 (보일 때만)
        }

        /// <summary>연구 화면 [연구] 탭을 열고 닫음 (T · [관리] 메뉴 연구 칸 · 알림 칩).</summary>
        public void Toggle() => ToggleScreen(ResearchScreenTab.Research);

        /// <summary>연구 화면 [연구] 탭을 엶 (튜토리얼 · 판 고리가 막으면 열지 않음 — 화면 몫, 다른 창은 닫힘 · 일시정지 설정 = 화면 몫).</summary>
        public void Open() => EnsureScreen()?.Open(ResearchScreenTab.Research);

        public void Close()
        {
            if (ScreenOpen)
                _screen.Close();
        }

        // ---------------- 연구 화면 ② ----------------

        private void ToggleScreen(ResearchScreenTab tab) => EnsureScreen()?.Toggle(tab);

        /// <summary>새 연구 화면 (처음 열 때 HUD 캔버스 아래에 만듦 — 씬에 놓지 않음).</summary>
        private ResearchScreen EnsureScreen()
        {
            if (_screen != null)
                return _screen;
            var canvas = GetComponentInParent<Canvas>();
            var hud = canvas != null ? canvas.rootCanvas.transform as RectTransform : transform.parent as RectTransform;
            var context = new ResearchScreen.Context
            {
                Sim = _sim,
                Ui = _ui,
                Art = _holoArt,
                Clock = _clock,
                Sky = _skyMaterial,
                Title = () => Title,
            };
            if (_tracker != null)
                context.Hide.Add(_tracker.gameObject); // 진행 추적기 (화면이 열린 동안)
            if (_launcher != null)
                context.Hide.Add(_launcher.gameObject); // 왼쪽 위 [관리] 메뉴 (자리 = 해금 줄, ⑤)
            context.Recipes = FindFirstObjectByType<RecipePanel>(FindObjectsInactive.Include); // ④ [합성] 탭 = 합성 창 내용을 붙임 (레시피 없는 장면 = 없음 → 안내 한 장)
            _screen = ResearchScreen.Create(hud, context);
            return _screen;
        }

        private void HandleCompleted(ResearchCategoryData category, int level)
        {
            // 연구 완료 소리는 GameAudio (NoticeWatch → research_done, 2026-11-26 바깥 알림) — 예전엔 여기서 좋은 소식 소리를 빌려 씀
            Refresh();
        }

        // ---------------- 구성 ----------------

        /// <summary>13-6a: 왼쪽 위 [관리] 메뉴에 등록 (늘 열림) + 진행 추적기.</summary>
        private void BuildLauncher()
        {
            var root = (RectTransform)transform;
            _launcher = HudLauncher.For(_ui, root);
            _launcher.Add(new HudLauncher.Entry
            {
                Key = "research", Order = HudLauncher.Order.Research, Name = Title, // M-19 판 고리: 이름 · 열림 (없으면 "연구" · 늘 열림)
                Owner = this, Shortcut = GameAction.Research, // 패드 바로가기 (2026-12-01)
                KeyLabel = () => KeyBindings.Label(GameAction.Research), IsOpen = () => IsOpen, Click = Toggle, // Toggle = 연구 화면
                Visible = () => _sim.Research.IsOpen,
                // ② 후속 (2026-11-29): 지금 시작할 수 있는 연구 수 (연구소 슬롯이 비었을 때만 · 0.5초마다, ⑥ 다리 포함 — 추적기 줄과 같은 수)
                Count = StartableCount,
            });
            _tracker = _ui.Label(root, "", 15f, TextAlignmentOptions.TopLeft);
            HoloUi.Place(_tracker.rectTransform, new Vector2(28f, -76f), new Vector2(420f, 120f));
            BuildIdleChip();
            _damageList = DamageListView.Create(_ui, _tracker.transform, _sim); // ⑩-3 (판 데이터 등급 전 · 파손이 없으면 숨음 = 높이 0)
        }

        /// <summary>⑩-1 연구소가 쉬면 알림 칩 (어두운 칩 + 강조색 테두리 + 아이콘 · 글 · 키, 누르면 연구 화면). 추적기의 자식 — 자리는 <see cref="PlaceIdleChip"/>.</summary>
        private void BuildIdleChip()
        {
            var rt = HoloUi.Rect("IdleLabChip", _tracker.transform);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f); // 추적기 왼쪽 위 기준
            rt.sizeDelta = new Vector2(240f, IdleChipHeight);
            var back = rt.gameObject.AddComponent<UnityEngine.UI.Image>();
            back.sprite = _ui.ButtonSprite;
            back.type = UnityEngine.UI.Image.Type.Sliced;
            back.color = new Color(0.02f, 0.06f, 0.1f, 0.9f);
            back.raycastTarget = true;
            _idleOutline = rt.gameObject.AddComponent<UnityEngine.UI.Outline>();
            _idleOutline.effectDistance = new Vector2(1.5f, -1.5f);
            _idleOutline.effectColor = HudTheme.Accent;
            var button = rt.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = back;
            button.onClick.AddListener(() => Toggle());
            _idleLabel = _ui.Label(rt, "", 15f, TextAlignmentOptions.MidlineLeft);
            HoloUi.Stretch(_idleLabel.rectTransform, new Vector2(IdleChipPad, 0f), new Vector2(-IdleChipPad, 0f));
            _idleLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _idleLabel.raycastTarget = false;
            _idleChip = rt;
            rt.gameObject.SetActive(false);
        }

        /// <summary>⑩-1 알림 칩 글 (null = 숨김) — 바뀔 때만 다시 재고, 자리는 늘 추적기 글 바로 아래.</summary>
        private void SetIdleChip(string text)
        {
            if (_idleChip == null)
                return;
            if (text != _idleShown)
            {
                _idleShown = text;
                bool on = text != null;
                if (_idleChip.gameObject.activeSelf != on)
                    _idleChip.gameObject.SetActive(on);
                if (on)
                {
                    _idleLabel.SetText(text);
                    float w = _idleLabel.GetPreferredValues(text, 800f, 0f).x;
                    _idleChip.sizeDelta = new Vector2(Mathf.Ceil(w) + 2f * IdleChipPad, IdleChipHeight);
                }
            }
            PlaceIdleChip();
        }

        /// <summary>추적기 글 높이 (빈 글 = 0).</summary>
        private float TrackerTextHeight => _tracker != null && !string.IsNullOrEmpty(_tracker.text) ? _tracker.preferredHeight : 0f;

        private void PlaceIdleChip()
        {
            float text = TrackerTextHeight;
            float top = text > 0f ? text + IdleChipGap : 0f;
            if (_idleChip != null && _idleShown != null)
            {
                _idleChip.anchoredPosition = new Vector2(0f, -top);
                top += IdleChipHeight + IdleChipGap;
            }
            _damageList?.SetTop(top); // ⑩-3 파손 목록 칩 = 추적기 글 · 알림 칩 다음
        }

        // ---------------- 표시 ----------------

        private void Refresh() => RefreshTracker();

        /// <summary>
        /// 11-18: 왼쪽 위 진행 표시가 차지하는 높이 (안 보이면 0) — 튜토리얼 카드 · 합성 추적기가 이만큼 비켜 섬.
        /// ⑩-1: 알림 칩이 보이면 칩까지 (<see cref="IdleChipHeight"/> + 틈). ⑩-3: 파손 목록 (칩 · 펼친 목록)이 보이면 그것까지.
        /// </summary>
        public float TrackerHeight
        {
            get
            {
                if (_tracker == null || !_tracker.isActiveAndEnabled)
                    return 0f;
                float text = TrackerTextHeight;
                float height = _idleShown == null ? text : (text > 0f ? text + IdleChipGap : 0f) + IdleChipHeight;
                float list = _damageList != null ? _damageList.Height : 0f; // 안 보이면 0 = 전과 같음
                return list > 0f ? (height > 0f ? height + IdleChipGap : 0f) + list : height;
            }
        }

        /// <summary>
        /// [관리] 연구 칸 숫자 배지 · 추적기 "시작 가능 N" (같은 수): 다음 레벨 + 연계 + ⑥ 다리 (⑪-4: 옛 창이 없어져 늘 다리까지 셈 — 다리를 시작하는 곳 = 새 화면, 1인칭 패드도 이 화면을 엶).
        /// </summary>
        private int StartableCount()
            => ResearchStartable.Count(_sim, TutorialGate.IsAllowed(TutorialAction.Research));

        private string _trackerText;

        /// <summary>추적기 글 (바뀔 때만 다시 씀).</summary>
        private void SetTracker(string text)
        {
            if (text == _trackerText)
                return;
            _trackerText = text;
            _tracker.SetText(text);
        }

        private void RefreshTracker()
        {
            _damageList?.Refresh(); // ⑩-3 파손 목록 (자리는 아래 PlaceIdleChip)
            var research = _sim.Research;
            var ex = _sim.ResearchExpansion;
            int linked = ex != null ? ex.LinkedProjects.Count : 0;
            int bridges = ex != null ? ex.BridgeProjects.Count : 0;
            // ② 후속 (2026-11-29): 메뉴가 접혀 있어도 보이게 — 연구소 슬롯이 비고 시작할 수 있는 연구가 있으면 "시작 가능 N" (메뉴 연구 칸 숫자 배지와 같은 수)
            int startable = StartableCount();
            // ⑩-1 무료 몫 (2026-11-30): 판 데이터 등급부터 그 줄 대신 알림 칩 (같은 수 · 같은 판정 — 같은 말을 두 번 하지 않게)
            bool chip = startable > 0 && ResearchStartable.IdleNoticeUnlocked(_sim);
            string startLine = startable > 0 && !chip ? $"{HudTheme.Icon("research")} 시작 가능 {(startable > 9 ? "9+" : startable.ToString())} <color={HudText.Muted}>({KeyBindings.Label(GameAction.Research)})</color>" : null;
            string queueLine = ResearchQueueUi.TrackerLine(_sim); // ⑩-1 연구 몫 (담긴 칸이 있을 때만)
            SetIdleChip(chip ? ResearchQueueUi.IdleChipText(startable, KeyBindings.Label(GameAction.Research)) : null);
            if (research.Projects.Count == 0 && linked == 0 && bridges == 0)
            {
                string idle = research.LabSlots > 0 && research.IsOpen && !chip ? $"<color={HudText.Muted}>진행 중인 {Title} 없음</color>" : ""; // 칩이 있으면 칩이 말함
                var lines = new System.Text.StringBuilder(idle);
                void Line(string line)
                {
                    if (string.IsNullOrEmpty(line))
                        return;
                    if (lines.Length > 0)
                        lines.Append('\n');
                    lines.Append(line);
                }
                Line(queueLine);
                Line(startLine);
                SetTracker(lines.ToString());
                PlaceIdleChip();
                return;
            }
            var sb = new System.Text.StringBuilder();
            foreach (var p in research.Projects)
            {
                if (sb.Length > 0)
                    sb.Append('\n');
                sb.Append(HudTheme.Icon(p.Category.Icon)).Append(' ').Append(p.Category.DisplayName).Append(" Lv.").Append(p.TargetLevel)
                  .Append("  ").Append((p.Progress * 100f).ToString("0")).Append('%');
                sb.Append(p.Paused ? $" <color={HudText.Orange}>멈춤</color>" : $" <color={HudText.Muted}>{ResearchView.FormatTime(p.RemainingSeconds)}</color>");
            }
            if (ex != null)
            {
                foreach (var p in ex.LinkedProjects) // 12-4 연계 연구
                {
                    if (sb.Length > 0)
                        sb.Append('\n');
                    sb.Append($"<color={HudTheme.AccentHex}>연계</color> ").Append(p.DisplayName).Append("  ").Append((p.Progress * 100f).ToString("0")).Append('%');
                    sb.Append(p.Paused ? $" <color={HudText.Orange}>멈춤</color>" : $" <color={HudText.Muted}>{ResearchView.FormatTime(p.RemainingSeconds)}</color>");
                }
                foreach (var p in ex.BridgeProjects) // ⑥ 통합 연구 (다리) 한 단계
                {
                    if (sb.Length > 0)
                        sb.Append('\n');
                    sb.Append($"<color={HudTheme.AccentHex}>통합</color> ").Append(p.DisplayName).Append(' ').Append(p.Tier).Append("차  ")
                      .Append((p.Progress * 100f).ToString("0")).Append('%');
                    sb.Append(p.Paused ? $" <color={HudText.Orange}>멈춤</color>" : $" <color={HudText.Muted}>{ResearchView.FormatTime(p.RemainingSeconds)}</color>");
                }
            }
            if (queueLine != null)
                sb.Append('\n').Append(queueLine);
            if (startLine != null)
                sb.Append('\n').Append(startLine);
            SetTracker(sb.ToString());
            PlaceIdleChip(); // 글 높이가 바뀌면 칩도 따라 내려감
        }
    }
}
