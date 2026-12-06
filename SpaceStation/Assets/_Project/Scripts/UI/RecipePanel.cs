using System.Collections.Generic;
using System.Text;
using SpaceStation.Audio;
using SpaceStation.Building;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SpaceStation.UI
{
    /// <summary>
    /// 12-3 합성 레시피(도감) 창 (PHASESET A7 · A9). K 키 또는 왼쪽 위 [합성] 버튼으로 연다. 게임 시간은 멈추지 않는다.
    /// 왼쪽 = 레시피 목록, 오른쪽 = 고른 레시피의 재료 · 규격 모양(입체 그림, 합성 틀이면 재료 놓는 모양 → 완성 모양) · 결과 효과 · 비용 · 시간 · 당위성 + [위치 지정].
    /// [위치 지정]을 누르면 창이 닫히고 <see cref="SynthesisController"/>가 규격 고스트를 띄운다.
    /// 왼쪽 위 추적기: 진행 중인 합성 (연구 추적기 아래).
    /// 연구 화면 ④ (docs/DESIGN_research_screen.md 사용자 결정 Q2 "T 하나에 탭 둘"): <see cref="Dock"/>로 창 내용 (목록 + 상세)을 연구 화면 [합성] 탭 안에 그대로 옮겨 붙이고
    /// <see cref="Undock"/>으로 제자리에 되돌림. 붙은 동안 바뀌는 것 = 창 자리 · 크기 (연구 화면이 정함) · [닫기] 대신 [← 연구] · 등장 효과 (연구 화면 것) ·
    /// 상세 재료 줄 아래 "재료를 옮겨 오면" 비용 (설계 1-7 · R10) · K · Esc는 연구 화면이 받음. 붙지 않으면 (숨은 스위치 꺼짐) 지금과 똑같음.
    /// </summary>
    [DefaultExecutionOrder(-250)]
    public sealed class RecipePanel : MonoBehaviour
    {
        private const float ListWidth = 250f;
        private const float DetailWidth = 640f;
        private const float RowHeight = 46f;
        private const float ShapeWidth = 220f, ShapeHeight = 280f;
        private const float BodyHeight = 560f;
        private const float WindowHead = 96f, WindowFoot = 92f, WindowSide = 33f;

        /// <summary>창 크기 (배율 1) — 연구 화면 [합성] 탭이 자리 · 배율을 정할 때 읽음.</summary>
        public static Vector2 WindowSize => new Vector2(WindowSide * 2f + ListWidth + 24f + DetailWidth, WindowHead + BodyHeight + WindowFoot);

        [SerializeField] private StationController _station;
        [SerializeField] private SynthesisController _synthesis;
        [Tooltip("연구 추적기 높이만큼 합성 추적기를 아래로")]
        [SerializeField] private ResearchPanel _research;
        [SerializeField] private TMP_FontAsset _font;
        [SerializeField] private Sprite _fillSprite;
        [SerializeField] private Sprite _frameSprite;
        [SerializeField] private Sprite _buttonSprite;
        [SerializeField] private HoloArt _holoArt;
        [SerializeField] private float _refreshSeconds = 0.25f;
        [Tooltip("M-52 창 위치 (화면 가운데 기준). 서사판 = 왼쪽 위 안내 카드 · 오른쪽 장 카드 사이로 (-50, 40)")]
        [SerializeField] private Vector2 _windowOffset = new Vector2(-150f, 40f);

        /// <summary>합본: 모드마다 창 위치 (<see cref="CombinedModeScene"/>가 Start 전에 정함).</summary>
        public Vector2 WindowOffset { get => _windowOffset; set => _windowOffset = value; }

        private HoloUi _ui;
        private StationSimulation _sim;
        private SynthesisSystem _syn;
        private CanvasGroup _group;
        private RectTransform _window;
        private UiTween _tween;
        private HoloFx _fx;
        private bool _open;
        private float _nextRefresh;
        private RecipeData _selected;
        private readonly List<(RecipeData recipe, Button button, TMP_Text label)> _rows = new List<(RecipeData, Button, TMP_Text)>();
        private TMP_Text _title, _body, _effects, _tracker;
        private RectTransform _shape;
        private RecipeData _drawnRecipe;
        private bool _drawnSilhouette;
        private readonly List<ShapeTiling.Piece> _tiling = new List<ShapeTiling.Piece>();
        private readonly Dictionary<(RecipeData, int), Texture2D> _shapeTextures = new Dictionary<(RecipeData, int), Texture2D>();
        private Button _place;
        // 12-4 그림자 · 해금 연구
        private Button _researchButton;
        private TMP_Text _researchStatus, _slots;
        private float _listTop, _listX;
        private RectTransform _listContent;   // 진화 모듈 48종: 목록이 본문 높이를 넘으면 휠 · 끌기로 스크롤
        private SpaceStation.Interior.InteriorMode _interior;   // 합성 완료 소리 겹침 막기 (HandleCompleted)
        // 연구 화면 ④ [합성] 탭에 붙기
        private Button _close, _back;
        /// <summary>창 아래 안내 글 — [합성] 탭에 붙은 동안은 [← 연구] 단추 (더 넓음) 앞까지로 줄여 두 줄로 (④ 확인 2026-11-30: 글 끝이 단추 밑으로 들어감).</summary>
        private TMP_Text _warn;
        private const float WarnWidth = 860f, BackWidth = 250f;
        private bool _docked;
        private Transform _homeParent;
        private int _homeSibling;
        private System.Action _dockLeave, _dockBack;
        private bool _scrollToSelected, _pendingHome;

        public bool IsOpen => _open;

        /// <summary>연구 화면 [합성] 탭에 붙어 있음 (④).</summary>
        public bool Docked => _docked;

        /// <summary>목록에서 고른 레시피 (연구 화면이 [연구] 탭으로 돌아갈 때 그 레시피 노드를 고름).</summary>
        public RecipeData Selected => _selected;

        /// <summary>왼쪽 위 합성 진행 추적기 (연구 화면 ②가 열린 동안 숨김, 아직 없으면 null).</summary>
        public GameObject TrackerObject => _tracker != null ? _tracker.gameObject : null;

        private void Start()
        {
            _sim = _station != null ? _station.Simulation : null;
            _syn = _sim?.Synthesis;
            if (_syn == null || _syn.Recipes.Count == 0)
            {
                gameObject.SetActive(false); // 레시피가 없는 씬
                return;
            }
            _ui = HoloUi.For(_holoArt, _font, _fillSprite, _frameSprite, _buttonSprite);
            BuildLauncher();
            BuildWindow();
            HudWindows.Opened += HandleWindowOpened;
            _syn.Completed += HandleCompleted;
            _interior = FindFirstObjectByType<SpaceStation.Interior.InteriorMode>();
            Select(_syn.Recipes[0]);
            Refresh();
        }

        private void OnDestroy()
        {
            HudWindows.Opened -= HandleWindowOpened;
            if (_syn != null)
                _syn.Completed -= HandleCompleted;
            foreach (var tex in _shapeTextures.Values)
                if (tex != null)
                    Destroy(tex);
        }

        /// <summary>이 창이 꺼지면 (내부 모드 등) 붙어 있던 연구 화면 [합성] 탭에서도 떼어 제자리로.</summary>
        private void OnDisable()
        {
            if (_docked)
                Undock();
        }

        private void Update()
        {
            if (_ui == null)
                return;
            if (_pendingHome && !_docked)
                MoveHome(); // ④ 꺼지는 도중에 떼어져 못 돌아간 창
            if (!_docked) // ④ 붙은 동안은 연구 화면이 등장 효과 · K · Esc를 맡음
                _tween.Update();
            var keyboard = Keyboard.current;
            if (keyboard != null && !InputGate.WindowKeysBlocked && !_docked) // 패드 바로가기: 1인칭 내부에서 띄운 동안도
            {
                if (KeyBindings.WasPressed(GameAction.Recipes) && !ResearchPanel.RoutesRecipeKey) // 연구 화면 ② 숨은 스위치가 켜지면 K = 새 화면 [합성] 탭 (ResearchPanel이 받음)
                    Toggle();
                else if (_open && keyboard.escapeKey.wasPressedThisFrame && !InputGate.EscapeConsumedThisFrame)
                {
                    InputGate.ConsumeEscape();
                    Close();
                }
            }
            if (Time.unscaledTime >= _nextRefresh)
            {
                _nextRefresh = Time.unscaledTime + _refreshSeconds;
                Refresh();
            }
        }

        public void Toggle()
        {
            if (_open)
                Close();
            else
                Open();
        }

        /// <summary>[관리] 메뉴 합성 칸: 연구 화면 숨은 스위치가 켜지면 새 화면 [합성] 탭 (K와 같음, ④), 아니면 지금처럼 이 창.</summary>
        private void ClickLauncher()
        {
            if (ResearchPanel.RoutesRecipeKey)
                ResearchPanel.ToggleSynthesisScreen();
            else
                Toggle();
        }

        public void Open()
        {
            HudWindows.NotifyOpened(this); // 다른 창(연구 · 주민)은 닫힘
            _synthesis?.Begin(null);
            _open = true;
            _group.blocksRaycasts = true;
            _group.interactable = true;
            _tween.Play();
            _fx?.Replay();
            Refresh();
            AudioService.TryPlay(l => l.UiOpen);
            _sim.Tutorial?.ReportSynthesis(TutorialGoal.OpenRecipes); // M-51 합성 안내
        }

        private void HandleWindowOpened(object window)
        {
            if (_docked)
                return; // ④ 붙은 동안은 연구 화면이 닫히면서 떼어 줌
            if (!ReferenceEquals(window, this))
                Close(sound: false);
        }

        public void Close() => Close(sound: true);

        private void Close(bool sound)
        {
            if (!_open)
                return;
            _open = false;
            _group.blocksRaycasts = false;
            _group.interactable = false;
            _tween.Hide();
            if (sound)
                AudioService.TryPlay(l => l.UiClose);
        }

        private void HandleCompleted(SynthesisJob job, ModuleInstance result)
        {
            // 합성 완료 (2026-11-26 바깥 알림에서 찾음): 바깥에선 GameAudio가 합성 완료 소리 (synth_done_1 ~ 3)를 내므로 좋은 소식 소리를 겹치지 않음 —
            // 1인칭 내부에서만 (그땐 합성 완료 소리가 안 울림) 예전처럼 좋은 소식 0.8. 레시피 (그림자) 연구 완료는 NoticeWatch → research_done
            if (_interior != null && _interior.IsInside)
                AudioService.TryPlay(l => l.EventPositive, 0.8f);
            Refresh();
        }

        private void Select(RecipeData recipe)
        {
            _selected = recipe;
            RefreshDetail();
            RefreshList();
        }

        private void PlaceSelected()
        {
            if (_selected == null || !_syn.IsUnlocked(_selected) || _synthesis == null)
                return;
            if (_docked)
            {
                var leave = _dockLeave;
                leave?.Invoke(); // 연구 화면을 닫음 (닫히면서 떼어 줌)
                if (_docked)
                    Undock();
            }
            else
                Close(sound: false);
            _synthesis.Begin(_selected);
        }

        /// <summary>12-4 그림자 레시피 해금 연구 시작 / 진행 중이면 취소 (연구 화면 ④ 레시피 노드와 같은 <see cref="ResearchActions"/>).</summary>
        private void ResearchSelected()
        {
            var ex = _sim.ResearchExpansion;
            if (_selected == null || ex == null)
                return;
            if (ex.ProjectOf(_selected) != null)
                ResearchActions.CancelRecipe(_sim, _selected);
            else
                ResearchActions.StartRecipe(_sim, _selected);
            Refresh();
        }

        // ---------------- 연구 화면 ④ [합성] 탭에 붙기 ----------------

        /// <summary>
        /// 창 내용 (목록 + 상세)을 연구 화면 [합성] 탭 (host) 안으로 옮겨 붙임: 열린 상태로 보이고, [닫기] 대신 [← 연구] (back), [위치 지정]은 연구 화면을 닫고 (leave) 위치 지정.
        /// 다른 창 알림 · K · Esc · 등장 효과는 연구 화면 몫. 반환 = 붙였는지 (아직 만들기 전 · 레시피 없는 장면 = false).
        /// </summary>
        public bool Dock(RectTransform host, System.Action leave, System.Action back)
        {
            if (_ui == null || _window == null || host == null || !isActiveAndEnabled)
                return false;
            _dockLeave = leave;
            _dockBack = back;
            if (_docked)
                return true;
            if (_open)
                Close(sound: false);
            _tween.HideNow(); // 등장 · 퇴장 중이던 것을 멈추고 제자리 · 배율 1
            if (!_pendingHome) // 지난번 떼기가 아직 제자리로 못 돌아갔으면 (꺼지는 도중이었음) 그대로 다시 붙임
            {
                _homeParent = _window.parent;
                _homeSibling = _window.GetSiblingIndex();
            }
            _pendingHome = false;
            _window.SetParent(host, false);
            _docked = true;
            if (_close != null)
                _close.gameObject.SetActive(false);
            if (_back != null)
                _back.gameObject.SetActive(true);
            if (_warn != null) // [← 연구] 단추 앞까지 (왼쪽 42 · 단추 오른쪽 40 · 틈 16), 두 줄로 접힘
            {
                _warn.textWrappingMode = TextWrappingModes.Normal;
                _warn.rectTransform.sizeDelta = new Vector2(Mathf.Min(WarnWidth, _window.sizeDelta.x - 40f - BackWidth - 42f - 16f), 40f);
            }
            _synthesis?.Begin(null);
            _open = true;
            _group.alpha = 1f;
            _group.blocksRaycasts = true;
            _group.interactable = true;
            _fx?.Replay();
            Refresh();
            return true;
        }

        /// <summary>붙은 창 자리 (host 가운데 기준) · 배율 (작은 화면에서 줄임).</summary>
        public void PlaceDocked(Vector2 center, float scale)
        {
            if (!_docked)
                return;
            _window.anchoredPosition = center;
            _window.localScale = new Vector3(scale, scale, 1f);
        }

        /// <summary>제자리로 (닫힌 상태, 등장 효과 없이).</summary>
        public void Undock()
        {
            if (!_docked)
                return;
            _docked = false;
            _dockLeave = null;
            _dockBack = null;
            if (_close != null)
                _close.gameObject.SetActive(true);
            if (_back != null)
                _back.gameObject.SetActive(false);
            if (_warn != null) // 옛 창 그대로 (한 줄 · 860)
            {
                _warn.textWrappingMode = TextWrappingModes.NoWrap;
                _warn.rectTransform.sizeDelta = new Vector2(WarnWidth, 40f);
            }
            _open = false;
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;
            // 켜고 끄는 도중 (이 창 · 연구 화면이 꺼지는 OnDisable 안)에는 부모를 바꿀 수 없음 → 다음 Update에서
            if (_homeParent != null && _homeParent.gameObject.activeInHierarchy && _window.gameObject.activeInHierarchy)
                MoveHome();
            else
                _pendingHome = true;
        }

        private void MoveHome()
        {
            _pendingHome = false;
            if (_homeParent != null && _window.parent != _homeParent)
            {
                _window.SetParent(_homeParent, false);
                _window.SetSiblingIndex(Mathf.Min(_homeSibling, _homeParent.childCount - 1));
            }
            _window.localScale = Vector3.one;
            _tween.HideNow(); // 제자리 · 투명
        }

        /// <summary>그 레시피를 골라 보여 줌 (목록이 길면 그 줄이 보이게 굴림) — 연구 화면 레시피 노드 더블클릭 · K.</summary>
        public void ShowRecipe(RecipeData recipe)
        {
            if (recipe == null || _syn == null || _title == null)
                return;
            _scrollToSelected = true;
            Select(recipe);
        }

        private bool AnyRecipeShown()
        {
            foreach (var r in _syn.Recipes)
                if (_syn.IsUnlocked(r) || (_sim.ResearchExpansion != null && StateOf(r) == RecipeState.Shadow)) // 자동 해금 레시피도 등급 · 규칙 전에는 안 보임
                    return true;
            return false;
        }

        private RecipeState StateOf(RecipeData r)
        {
            var ex = _sim.ResearchExpansion;
            return ex != null ? ex.StateOf(r) : _syn.IsOpenedDirectly(r) ? RecipeState.Unlocked : RecipeState.Hidden;
        }

        /// <summary>해금 연구를 시작할 수 없는 사유 (연구 화면 ④ 레시피 노드와 같은 글).</summary>
        private static string Reason(ExpansionStartResult result, RecipeResearchCost cost, int points) => ResearchActions.RecipeReason(result, cost, points);

        // ---------------- 구성 ----------------

        /// <summary>13-6a: 왼쪽 위 [관리] 메뉴에 등록 — 레시피가 하나라도 보이거나(그림자 포함) 합성이 열리면.</summary>
        private void BuildLauncher()
        {
            var root = (RectTransform)transform;
            HudLauncher.For(_ui, root).Add(new HudLauncher.Entry
            {
                Key = "recipes", Order = HudLauncher.Order.Recipes, Name = "합성",
                KeyLabel = () => KeyBindings.Label(GameAction.Recipes), IsOpen = () => _open, Click = ClickLauncher, Visible = AnyRecipeShown,
                Owner = this, Shortcut = GameAction.Recipes, // 패드 바로가기 (2026-12-01)
            });
            _tracker = _ui.Label(root, "", 15f, TextAlignmentOptions.TopLeft);
            HoloUi.Place(_tracker.rectTransform, new Vector2(28f, -76f), new Vector2(420f, 120f));
        }

        private void BuildWindow()
        {
            var root = (RectTransform)transform;
            _window = HoloUi.Rect("RecipeWindow", root);
            _window.anchorMin = _window.anchorMax = _window.pivot = new Vector2(0.5f, 0.5f);
            _window.anchoredPosition = _windowOffset;
            const float head = WindowHead, side = WindowSide, bodyH = BodyHeight;
            _window.sizeDelta = WindowSize;
            _group = _window.gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;
            _fx = _ui.Window(_window.gameObject, new Color(0.03f, 0.07f, 0.11f, 0.96f), "SYNTHESIS");

            var title = _ui.Label(_window, "합성 레시피", 32f, TextAlignmentOptions.TopLeft);
            title.fontStyle = FontStyles.Bold;
            HoloUi.Place(title.rectTransform, new Vector2(40f, -30f), new Vector2(500f, 46f));
            HoloUi.Glow(title, 0.5f);

            // 왼쪽 목록 (12-4: 미공개 레시피는 빼고 위로 채움 — RefreshList). 진화 모듈 48종: 보이는 줄이 본문 높이를 넘으면 스크롤 (가린 부분은 잘림)
            var viewport = HoloUi.Rect("ListViewport", _window);
            HoloUi.Place(viewport, new Vector2(side, -head), new Vector2(ListWidth, bodyH));
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0f); // 빈 곳에서도 휠을 받게
            _listContent = HoloUi.Rect("ListContent", viewport);
            HoloUi.Place(_listContent, Vector2.zero, new Vector2(ListWidth, bodyH));
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = _listContent;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = false;
            scroll.scrollSensitivity = RowHeight * 0.6f;
            _listTop = 0f;
            _listX = 0f;
            float y = 0f;
            foreach (var recipe in _syn.Recipes)
            {
                var r = recipe;
                var b = _ui.TechButton(_listContent, "", 15f, () => Select(r));
                HoloUi.Place((RectTransform)b.transform, new Vector2(0f, y), new Vector2(ListWidth, RowHeight - 6f));
                var label = b.GetComponentInChildren<TMP_Text>();
                label.alignment = TextAlignmentOptions.MidlineLeft;
                label.margin = new Vector4(14f, 0f, 8f, 0f);
                _rows.Add((recipe, b, label));
                y -= RowHeight;
            }

            // 오른쪽 상세
            float x = side + ListWidth + 24f;
            var panel = HoloUi.Rect("Detail", _window);
            HoloUi.Place(panel, new Vector2(x, -head), new Vector2(DetailWidth, bodyH));
            _ui.Panel(panel.gameObject, new Color(0.05f, 0.1f, 0.15f, 0.85f), new Color(0.3f, 0.75f, 0.95f, 0.5f));

            _title = _ui.Label(panel, "", 24f, TextAlignmentOptions.TopLeft);
            _title.fontStyle = FontStyles.Bold;
            HoloUi.Place(_title.rectTransform, new Vector2(20f, -14f), new Vector2(DetailWidth - 40f, 34f));
            _body = _ui.Label(panel, "", 16f, TextAlignmentOptions.TopLeft, wrap: true);
            HoloUi.Place(_body.rectTransform, new Vector2(20f, -54f), new Vector2(DetailWidth - ShapeWidth - 50f, 250f));
            _shape = HoloUi.Rect("Shape", panel);
            HoloUi.Place(_shape, new Vector2(DetailWidth - ShapeWidth - 20f, -54f), new Vector2(ShapeWidth, ShapeHeight));
            _effects = _ui.Label(panel, "", 15f, TextAlignmentOptions.TopLeft, wrap: true);
            HoloUi.Place(_effects.rectTransform, new Vector2(20f, -64f - ShapeHeight), new Vector2(DetailWidth - 40f, 150f));

            _place = _ui.TechButton(panel, "위치 지정", 18f, PlaceSelected);
            HoloUi.Place((RectTransform)_place.transform, new Vector2(DetailWidth - 200f, -bodyH + 66f), new Vector2(180f, 48f));
            _researchButton = _ui.TechButton(panel, "해금 연구 시작", 18f, ResearchSelected);
            HoloUi.Place((RectTransform)_researchButton.transform, new Vector2(DetailWidth - 220f, -bodyH + 66f), new Vector2(200f, 48f));
            _researchStatus = _ui.Label(panel, "", 15f, TextAlignmentOptions.MidlineLeft, wrap: true);
            HoloUi.Place(_researchStatus.rectTransform, new Vector2(20f, -bodyH + 70f), new Vector2(DetailWidth - 260f, 56f));
            _slots = _ui.Label(_window, "", 16f, TextAlignmentOptions.MidlineRight);
            HoloUi.Place(_slots.rectTransform, new Vector2(side + ListWidth + 24f, -40f), new Vector2(DetailWidth, 30f));

            var warn = _ui.Label(_window, $"<color={HudText.Muted}>재료를 규격 모양 안에 맞닿게 지어 두고 [위치 지정] · 합성 중에는 재료 가동이 멈추고 철거할 수 없습니다 · 분해할 수 없습니다</color>", 15f, TextAlignmentOptions.MidlineLeft);
            warn.rectTransform.anchorMin = warn.rectTransform.anchorMax = warn.rectTransform.pivot = new Vector2(0f, 0f);
            warn.rectTransform.anchoredPosition = new Vector2(42f, 30f);
            warn.rectTransform.sizeDelta = new Vector2(WarnWidth, 40f);
            _warn = warn;
            var close = _ui.Button(_window, "닫기 (Esc)", 19f, Close);
            var crt = (RectTransform)close.transform;
            crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(1f, 0f);
            crt.anchoredPosition = new Vector2(-40f, 26f);
            crt.sizeDelta = new Vector2(190f, 48f);
            _close = close;
            // 연구 화면 ④ [합성] 탭에 붙은 동안만: [닫기] 자리에 [← 연구] (Backspace · T · [연구] 탭과 같음)
            _back = _ui.Button(_window, "← 연구 (Backspace)", 19f, () => _dockBack?.Invoke());
            var brt = (RectTransform)_back.transform;
            brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(1f, 0f);
            brt.anchoredPosition = new Vector2(-40f, 26f);
            brt.sizeDelta = new Vector2(BackWidth, 48f);
            _back.gameObject.SetActive(false);

            HoloGlitch.Add(_window, _holoArt);
            _tween = new UiTween(_window, _group, new Vector2(0f, -24f), 0.2f, 0.15f, glitch: true);
        }

        // ---------------- 표시 ----------------

        private void Refresh()
        {
            if (_open)
            {
                RefreshList();
                RefreshDetail();
            }
            RefreshTracker();
        }

        private void RefreshList()
        {
            var ex = _sim.ResearchExpansion;
            float y = _listTop;
            RecipeData firstVisible = null;
            bool selectedVisible = false;
            foreach (var (recipe, button, label) in _rows)
            {
                var state = StateOf(recipe);
                bool visible = state != RecipeState.Hidden;
                if (button.gameObject.activeSelf != visible)
                    button.gameObject.SetActive(visible);
                if (!visible)
                    continue;
                firstVisible ??= recipe;
                selectedVisible |= recipe == _selected;
                ((RectTransform)button.transform).anchoredPosition = new Vector2(_listX, y);
                y -= RowHeight;
                bool usable = _syn.IsUnlocked(recipe);
                string color = recipe == _selected ? "#7FD8FF" : usable ? "#FFFFFF" : HudText.Muted;
                string name = recipe == _selected ? $"<b>{recipe.DisplayName}</b>" : recipe.DisplayName;
                string tag;
                var project = ex != null ? ex.ProjectOf(recipe) : null;
                if (project != null)
                    tag = $" <size=80%><color={HudTheme.AccentHex}>연구 {project.Progress * 100f:0}%</color></size>";
                else if (state == RecipeState.Shadow)
                    tag = $" <size=80%><color={HudText.Yellow}>그림자</color></size>";
                else
                    tag = usable ? "" : $" <size=80%><color={HudText.Muted}>등급 잠김</color></size>";
                label.SetText($"<color={color}>{name}</color>{tag}");
            }
            if (_listContent != null)
                _listContent.sizeDelta = new Vector2(ListWidth, Mathf.Max(BodyHeight, _listTop - y));
            if (!selectedVisible && firstVisible != null && firstVisible != _selected)
            {
                _selected = firstVisible;
                RefreshDetail();
            }
            if (_scrollToSelected && _listContent != null)
            {
                _scrollToSelected = false;
                ScrollTo(_selected);
            }
        }

        /// <summary>④ 연구 화면에서 고른 레시피가 목록 밖 (스크롤 아래)이면 그 줄이 가운데쯤 오게 굴림.</summary>
        private void ScrollTo(RecipeData recipe)
        {
            foreach (var (r, button, _) in _rows)
            {
                if (r != recipe || !button.gameObject.activeSelf)
                    continue;
                float top = -((RectTransform)button.transform).anchoredPosition.y; // 목록 위 끝에서 (아래 = +)
                float offset = _listContent.anchoredPosition.y;
                if (top >= offset && top + RowHeight <= offset + BodyHeight)
                    return; // 이미 보임
                float max = Mathf.Max(0f, _listContent.sizeDelta.y - BodyHeight);
                _listContent.anchoredPosition = new Vector2(_listContent.anchoredPosition.x, Mathf.Clamp(top - (BodyHeight - RowHeight) * 0.5f, 0f, max));
                return;
            }
        }

        private void RefreshDetail()
        {
            if (_selected == null || _title == null)
                return;
            var r = _selected;
            var ex = _sim.ResearchExpansion;
            var state = StateOf(r);
            if (_slots != null)
                _slots.SetText(ex != null
                    ? $"<color={HudText.Muted}>레시피 연구 슬롯</color> {ex.RecipeProjects.Count} / {ex.RecipeSlots}   <color={HudText.Muted}>연구 포인트</color> {_sim.Supply.ResearchPoints}"
                    : "");
            if (state == RecipeState.Shadow)
            {
                RefreshShadow(r, ex);
                return;
            }
            _researchButton.gameObject.SetActive(false);
            _researchStatus.gameObject.SetActive(false);
            _place.gameObject.SetActive(true);
            _effects.gameObject.SetActive(true);
            bool unlocked = _syn.IsUnlocked(r);
            _title.SetText($"{r.DisplayName}  <size=70%><color={HudText.Muted}>{r.Stage}단계 진화 · {r.Result.CellOffsets.Count}칸</color></size>");

            var sb = new StringBuilder();
            if (!unlocked)
            {
                sb.Append($"<color={HudText.Orange}>잠김: {LockText(r)}</color>\n");
            }
            sb.Append($"<color={HudText.Muted}>재료</color>  ");
            bool first = true;
            foreach (var ing in r.Ingredients)
            {
                if (ing.Module == null)
                    continue;
                if (!first)
                    sb.Append(" + ");
                first = false;
                sb.Append(ing.Module.DisplayName).Append(" ×").Append(ing.Count);
            }
            sb.Append('\n');
            if (_docked) // 연구 화면 ④ (설계 1-7 · R10): 재료가 될 하위 모듈을 옮겨 오는 비용 합 = 묶음 옮기기와 같은 계산 (건설비 × 이동 비율)
                sb.Append($"<size=90%><color={HudText.Muted}>재료를 옮겨 오면</color>  ").Append(HudText.Cost(_sim.GetIngredientMoveCost(r)))
                  .Append($"  <color={HudText.Muted}>(건설비 × {_sim.Balance.MoveCostRate * 100f:0}%)</color></size>\n");
            sb.Append($"<color={HudText.Muted}>합성 비용</color>  ").Append(HudText.Cost(_syn.GetCost(r)))
              .Append($"   <color={HudText.Muted}>시간</color>  ").Append((r.Duration / _sim.Effects.SynthesisSpeedMultiplier).ToString("0")).Append("초\n"); // M-50 손재주 반영
            sb.Append($"<color={HudText.Muted}>모듈 수</color>  재료 {r.Result.GradeModuleCount}개로 셈 (등급 조건)\n");
            if (!string.IsNullOrEmpty(r.Rationale))
                sb.Append($"\n<i>{r.Rationale}</i>\n");
            sb.Append(r.HasTemplate
                ? $"\n<size=90%><color={HudText.Muted}>오른쪽 그림처럼 재료를 붙여 지으면 합성 · 완성되면 아래 모양으로 바뀜 (완성 모양에서 새로 생기는 칸은 비워 둬야 함, 위치 지정 때 작은 상자로 보임) · 회전 가능</color></size>"
                : $"\n<size=90%><color={HudText.Muted}>규격 모양 안을 재료로 빈틈없이 채우면 합성 (어느 칸에 무엇이 있든 상관없음, 회전 가능)</color></size>");
            _body.SetText(sb.ToString());

            _effects.SetText($"<color=#7FD8FF><b>결과: {r.Result.DisplayName}</b></color>  <size=85%><color={HudText.Muted}>내구도 100%로 새로 시작</color></size>\n"
                             + HudText.ModuleEffects(r.Result, _sim.Effects));
            DrawShape(r, silhouette: false);
            _place.interactable = unlocked;
        }

        /// <summary>잠긴 레시피 안내: "도시급 등급부터" 또는 13-1 해금 선택이면 "'합성 2단계' 시스템이 열리면".</summary>
        private string LockText(RecipeData r) => ResearchActions.RecipeLockText(_sim, r);

        /// <summary>
        /// 12-4 그림자 레시피: 이름 + 검은 실루엣(규격 모양)만 보이고, 재료 · 효과는 해금 연구 뒤 공개.
        /// 해금 연구 비용(자원 + 연구 포인트 + 전력 · 시간) · 슬롯 · 진행 · 시작/취소.
        /// </summary>
        private void RefreshShadow(RecipeData r, ResearchExpansionSystem ex)
        {
            _place.gameObject.SetActive(false);
            _effects.gameObject.SetActive(false);
            _researchButton.gameObject.SetActive(true);
            _researchStatus.gameObject.SetActive(true);
            _title.SetText($"{r.DisplayName}  <size=70%><color={HudText.Yellow}>그림자 · {r.Stage}단계 진화</color></size>");
            var cost = ex.CostOf(r);
            var sb = new StringBuilder();
            sb.Append($"<color={HudText.Muted}>재료 · 결과 효과 · 합성 비용은 해금 연구를 마치면 공개됩니다</color>\n\n");
            sb.Append($"<b>해금 연구</b>  {HudText.Cost(cost.StartCost)}  <color={HudText.Yellow}>연구 포인트 {cost.ResearchPoints}</color>\n");
            sb.Append($"<color={HudText.Muted}>전력 +{cost.PowerDemand:0} · {cost.Duration:0}초 · 레시피 연구 슬롯 1개 (일반 연구와 따로) · 시작 비용은 돌려받지 않음</color>");
            var rule = StationRules.ForSynthesisStage(r.Stage);
            if (_sim.Rules != null ? !_sim.Rules.Allows(rule) : r.UnlockGrade > _sim.Progression.GradeIndex && r.UnlockGrade < _sim.Progression.GradeCount)
                sb.Append($"\n<color={HudText.Orange}>합성은 {LockText(r)}</color>");
            _body.SetText(sb.ToString());
            DrawShape(r, silhouette: true);

            var project = ex.ProjectOf(r);
            var label = _researchButton.GetComponentInChildren<TMP_Text>();
            if (project != null)
            {
                label.SetText("연구 취소");
                _researchButton.interactable = true;
                _researchStatus.SetText(project.Paused
                    ? $"<color={HudText.Orange}>해금 연구 {project.Progress * 100f:0}% · 멈춤 (레시피 연구 슬롯 부족)</color>"
                    : $"해금 연구 {project.Progress * 100f:0}% · 남은 {ResearchView.FormatTime(project.RemainingSeconds)}{(project.Rate < 0.999f ? $" <color={HudText.Yellow}>(전력 {project.Rate * 100f:0}%)</color>" : "")}");
                return;
            }
            label.SetText("해금 연구 시작");
            var check = ex.CanStart(r);
            _researchButton.interactable = check == ExpansionStartResult.Ok;
            string reason = Reason(check, cost, _sim.Supply.ResearchPoints);
            _researchStatus.SetText(reason != null ? $"<color={HudText.Orange}>{reason}</color>" : $"<color={HudTheme.GreenHex}>해금 연구를 시작할 수 있습니다</color>");
        }

        // 입체 그림 밝기 (색약 사용자: 재료마다 색이 아니라 밝기 + 번호로 나눔)
        private static readonly Color[] PiecePalette =
        {
            new Color(0.55f, 0.85f, 1f), new Color(0.93f, 0.93f, 0.93f), new Color(0.3f, 0.55f, 0.8f), new Color(0.62f, 0.62f, 0.66f),
        };
        private static readonly Color[] ResultPalette = { new Color(0.55f, 0.85f, 1f) };
        private static readonly Color[] SilhouettePalette = { new Color(0.07f, 0.07f, 0.09f) };
        private static readonly Color ShapeEdge = new Color(0.02f, 0.05f, 0.08f);
        private static readonly Color SilhouetteEdge = new Color(0.55f, 0.6f, 0.7f);

        /// <summary>
        /// 규격 모양: 비스듬히 위에서 본 입체 상자 그림 (<see cref="IsoShapeRenderer"/>, 사용자 2026-11-06 "레시피 표시 알아보기 너무 불편" — 층별 칸 그림을 바꿈).
        /// 그림자 레시피는 결과 모양의 검은 실루엣. 합성 틀이 있는 레시피는 "재료 놓는 모양"(재료마다 번호 · 밝기) → "완성 모양" 두 그림.
        /// 같은 레시피 · 상태면 다시 그리지 않음 (창은 0.25초마다 새로 고침).
        /// </summary>
        private void DrawShape(RecipeData recipe, bool silhouette)
        {
            if (recipe == _drawnRecipe && silhouette == _drawnSilhouette)
                return;
            _drawnRecipe = recipe;
            _drawnSilhouette = silhouette;
            for (int i = _shape.childCount - 1; i >= 0; i--)
                Destroy(_shape.GetChild(i).gameObject);
            var result = recipe.Result.CellOffsets;
            const float captionHeight = 20f;

            _tiling.Clear();
            if (recipe.HasTemplate && !silhouette)
            {
                var pieces = new List<ModuleData>();
                foreach (var ing in recipe.Ingredients)
                    for (int i = 0; i < ing.Count; i++)
                        pieces.Add(ing.Module);
                ShapeTiling.TryTile(recipe.MaterialCells, pieces, _tiling);
            }
            if (_tiling.Count == 0)
            {
                Caption(silhouette ? "규격" : $"규격 ({result.Count}칸, 회전 가능)", 0f);
                var tex = ShapeTexture(recipe, silhouette ? 2 : 1, result, null, silhouette ? SilhouettePalette : ResultPalette,
                    silhouette ? SilhouetteEdge : ShapeEdge, ShapeHeight - captionHeight, null);
                Picture(tex, -captionHeight, ShapeHeight - captionHeight, null);
                return;
            }

            // 합성 틀: 재료 놓는 모양 (재료마다 번호) → 완성 모양
            var cells = new List<Vector3Int>();
            var groups = new List<int>();
            var names = new StringBuilder();
            for (int p = 0; p < _tiling.Count; p++)
            {
                var piece = _tiling[p];
                foreach (var c in StationGrid.ResolveCells(piece.Data.CellOffsets, piece.Origin, piece.Rotation))
                {
                    cells.Add(c);
                    groups.Add(p % PiecePalette.Length);
                }
                names.Append(p == 0 ? "" : "  ").Append("<b>").Append(p + 1).Append("</b> ").Append(piece.Data.DisplayName);
            }
            const float materialHeight = 112f, legendHeight = 34f;
            Caption("재료 놓는 모양", 0f);
            var labels = new List<Vector2>();
            var materialTex = ShapeTexture(recipe, 0, cells, groups, PiecePalette, ShapeEdge, materialHeight, labels);
            Picture(materialTex, -captionHeight, materialHeight, labels);
            var legend = _ui.Label(_shape, names.ToString(), 12f, TextAlignmentOptions.TopLeft, wrap: true);
            HoloUi.Place(legend.rectTransform, new Vector2(0f, -captionHeight - materialHeight - 2f), new Vector2(ShapeWidth, legendHeight));
            float y = captionHeight + materialHeight + legendHeight + 4f;
            Caption("완성되면 이 모양", -y);
            var resultTex = ShapeTexture(recipe, 1, result, null, ResultPalette, ShapeEdge, ShapeHeight - y - captionHeight, null);
            Picture(resultTex, -y - captionHeight, ShapeHeight - y - captionHeight, null);
        }

        private void Caption(string text, float y)
        {
            var label = _ui.Label(_shape, text, 13f, TextAlignmentOptions.TopLeft);
            HoloUi.Place(label.rectTransform, new Vector2(0f, y), new Vector2(ShapeWidth, 20f));
        }

        /// <summary>레시피마다 그림 텍스처 (kind 0 = 재료 놓는 모양, 1 = 완성 · 규격, 2 = 실루엣). 2배 해상도로 그려 둠.</summary>
        private Texture2D ShapeTexture(RecipeData recipe, int kind, IReadOnlyList<Vector3Int> cells, IReadOnlyList<int> groups, Color[] palette, Color edge,
            float boxHeight, List<Vector2> labels)
        {
            var key = (recipe, kind);
            var zeros = groups ?? new int[cells.Count];
            if (_shapeTextures.TryGetValue(key, out var cached) && labels == null)
                return cached;
            if (cached != null)
                Destroy(cached);
            var tex = IsoShapeRenderer.Render(cells, zeros, palette, edge, Mathf.RoundToInt(ShapeWidth * 2f), Mathf.RoundToInt(boxHeight * 2f), labels);
            _shapeTextures[key] = tex;
            return tex;
        }

        /// <summary>그림을 상자(너비 ShapeWidth × boxHeight) 가운데 위에 비율대로 · 재료 번호 표시. 2배 해상도 텍스처라 그보다 키우지 않음.</summary>
        private void Picture(Texture2D tex, float y, float boxHeight, List<Vector2> labels)
        {
            float scale = Mathf.Min(0.5f, Mathf.Min(ShapeWidth / tex.width, boxHeight / tex.height));
            var size = new Vector2(tex.width * scale, tex.height * scale);
            var rt = HoloUi.Rect("ShapePicture", _shape);
            float x = (ShapeWidth - size.x) * 0.5f;
            HoloUi.Place(rt, new Vector2(x, y), size);
            var image = rt.gameObject.AddComponent<RawImage>();
            image.texture = tex;
            image.raycastTarget = false;
            if (labels == null)
                return;
            for (int i = 0; i < labels.Count; i++)
            {
                if (labels[i].x < 0f)
                    continue;
                // 번호 딱지: 어두운 바탕 + 흰 숫자 (그 재료 윗면 가운데)
                const float badge = 16f;
                var at = new Vector2(x + labels[i].x * scale - badge * 0.5f, y - labels[i].y * scale + badge * 0.5f);
                var back = HoloUi.Rect("Badge", _shape);
                HoloUi.Place(back, at, new Vector2(badge, badge));
                var backImage = back.gameObject.AddComponent<Image>();
                backImage.sprite = _fillSprite;
                backImage.raycastTarget = false;
                backImage.color = new Color(0.03f, 0.06f, 0.1f, 0.92f);
                var number = _ui.Label(back, (i + 1).ToString(), 12f, TextAlignmentOptions.Center);
                number.fontStyle = FontStyles.Bold;
                HoloUi.Place(number.rectTransform, Vector2.zero, new Vector2(badge, badge));
            }
        }

        private void RefreshTracker()
        {
            float top = -76f - (_research != null ? _research.TrackerHeight + (_research.TrackerHeight > 0f ? 6f : 0f) : 0f);
            _tracker.rectTransform.anchoredPosition = new Vector2(28f, top);
            var ex = _sim.ResearchExpansion;
            if (_syn.Jobs.Count == 0 && (ex == null || ex.RecipeProjects.Count == 0))
            {
                _tracker.SetText("");
                return;
            }
            var sb = new StringBuilder();
            if (ex != null)
            {
                foreach (var p in ex.RecipeProjects)
                {
                    if (sb.Length > 0)
                        sb.Append('\n');
                    sb.Append($"<color={HudText.Yellow}>레시피 연구</color> ").Append(p.DisplayName).Append("  ").Append((p.Progress * 100f).ToString("0")).Append('%');
                    sb.Append(p.Paused ? $" <color={HudText.Orange}>멈춤</color>" : $" <color={HudText.Muted}>{ResearchView.FormatTime(p.RemainingSeconds)}</color>");
                }
            }
            foreach (var job in _syn.Jobs)
            {
                if (sb.Length > 0)
                    sb.Append('\n');
                sb.Append("<color=#B79CFF>합성</color> ").Append(job.Recipe.DisplayName).Append("  ").Append((job.Progress01 * 100f).ToString("0")).Append('%');
                sb.Append(job.Paused ? $" <color={HudText.Orange}>멈춤 (파손 재료)</color>" : $" <color={HudText.Muted}>{ResearchView.FormatTime(_syn.SecondsLeft(job))}</color>");
            }
            _tracker.SetText(sb.ToString());
        }
    }
}
