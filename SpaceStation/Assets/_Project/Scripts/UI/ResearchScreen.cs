using System;
using System.Collections.Generic;
using SpaceStation.Audio;
using SpaceStation.Core;
using SpaceStation.Data;
using SpaceStation.Settings;
using SpaceStation.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SpaceStation.UI
{
    /// <summary>연구 화면 위 탭 (사용자 결정 2026-11-29 Q2: T 하나에 탭 둘).</summary>
    public enum ResearchScreenTab
    {
        Research,
        Synthesis,
    }

    /// <summary>
    /// 연구 화면 ② 빈 틀 (docs/DESIGN_research_screen.md 1-1 · 1-2 · 1-3 · 1-8 · 1-9): 창 틀 없이 화면 전체를 덮는 우주 + 모서리 꺾쇠.
    /// - 맨 뒤 = 우주 배경 (<see cref="ResearchSkyBackdrop"/>, 지금 게임 하늘) · 가운데 뒤만 둥글게 옅은 어둠 (알파 0.35, 글 읽힘용 — 격자 · 줄무늬 없음)
    /// - 위 가운데 (경고 카드 줄 아래) = 탭 머리 [연구 | 합성], 오른쪽 아래 = [Esc 닫기] 키 모양
    /// - [연구] 탭 (자리 표시): 가운데 = 지금 분야 아이콘 · 이름 크게, 상하좌우 끝 = 이웃 네 분야 (아이콘 · 이름 · 지금 Lv, 누르면 그쪽으로 회전).
    ///   기둥 · 노드 · 다리 · 정팔면체 모형은 ③ 이후. [합성] 탭 = 자리 표시 한 장 (합성 창 내용은 ④)
    /// - 회전: 배치 하나 = 회전값 Q (<see cref="ResearchScreenRotation"/>), 옮기기 0.55초 (<see cref="ResearchScreenTurn"/>), ←↑→↓ · 카메라 이동 키 = 그쪽 이웃
    /// - 배경 움직임 (② 후속 2026-11-29): 하늘은 가만히 있어도 아주 느리게 떠돎 (<see cref="ResearchSkyBackdrop.Drift"/>, 하늘 카메라에만 — Q에는 섞지 않음),
    ///   돌 때만 하늘 바로 앞에 가까운 별 한 겹이 누른 쪽 반대로 빠르게 스쳐 감 (<see cref="ResearchTurnStars"/>)
    /// - 열린 동안 <see cref="HudWindows.FullScreen"/> = true (정거장 카메라 · 건설 · 선택 · 옮기기 멈춤, 일시정지 · 배속 키만 통과),
    ///   건설 바 · 조작 안내 줄 · 진행 추적기 · 고른 모듈 창 · 관리 메뉴는 숨기고, 경고 카드 줄 · 알림 줄 · 자원 창 · 배속 단추 · 사건 배너 · 조기 경보 배너는 이 화면 위에 보임
    ///   (HUD 캔버스 안에서 이 화면을 그것들 바로 앞 순서에 끼움 — 따로 캔버스 · sortingOrder를 쓰지 않아 일시정지 메뉴 · 결과 화면 · 경고 상자도 그대로 위).
    ///   조기 경보 배너는 열린 동안 탭 머리 왼쪽 빈 칸 (<see cref="NoticeColumn"/>)으로 비키고 정거장 위 "운석 예상" 표시는 숨음 (<see cref="EarlyWarningView"/>)
    /// - 열린 동안 시간: 설정 "연구 화면이 열린 동안" (<see cref="GameSettings.ResearchPause"/>, 기본 = 그대로 흐름), 우리가 멈춘 경우에만 닫을 때 되돌림
    /// 씬에 놓지 않음: <see cref="ResearchPanel"/>이 처음 열 때 만든다 (② 동안은 숨은 스위치 research.newScreen = 1일 때만).
    /// 공통 코드 (main): 판 전용 시스템을 부르지 않음.
    /// </summary>
    [DefaultExecutionOrder(-250)]
    public sealed class ResearchScreen : MonoBehaviour
    {
        public sealed class Context
        {
            public StationSimulation Sim;
            public HoloUi Ui;
            public HoloArt Art;
            public SimulationClock Clock;
            /// <summary>연구 화면 전용 하늘 재질 (null = 처음 열 때 지금 게임 하늘을 복사).</summary>
            public Material Sky;
            /// <summary>[연구] 탭 이름 (판 고리 이름, 없으면 "연구").</summary>
            public Func<string> Title;
            /// <summary>열린 동안 숨길 것 (부르는 쪽 몫: 연구 진행 추적기 · 관리 메뉴).</summary>
            public readonly List<GameObject> Hide = new List<GameObject>();
            /// <summary>[합성] 탭 자리 표시의 [합성 창 열기] (null = 버튼 없음).</summary>
            public Action OpenRecipes;
        }

        private const float RefreshSeconds = 0.25f;
        private const float TabsTop = -176f;          // 경고 카드 줄 (WarningCards.BarY -124, 높이 40) 아래
        private const float TabWidth = 190f, TabHeight = 44f;
        private const float UpTop = -234f;            // 위 이웃 탭 = 탭 머리 아래
        private const float BottomGap = 44f;
        private const float SideGap = 56f;            // 좌우 탭 = 화면 끝에서 (4:3 1440 × 1080에서도 앵커로 안쪽)
        private static readonly Vector2 NeighborSize = new Vector2(236f, 78f);
        private const float DimAlpha = 0.35f;
        private static readonly Vector2 DimSize = new Vector2(1040f, 900f);
        private const float BracketInset = 14f;
        private const float NoticeMargin = 44f;      // 알림 칸 왼쪽 = 화면 왼쪽 끝에서 (모서리 꺾쇠 안)
        private const float NoticeGap = 24f;         // 알림 칸 오른쪽 = 탭 머리 왼쪽 끝에서

        private static Texture2D _softCircle;

        private Context _c;
        private RectTransform _root, _hud;
        private CanvasGroup _group;
        private UiTween _tween;
        private ResearchSkyBackdrop _sky;
        private ResearchTurnStars _stars;
        private ResearchScreenTurn _turn;
        private readonly PauseWhileOpen _pause = new PauseWhileOpen();
        private bool _open;
        private ResearchScreenTab _tab;
        private float _nextRefresh;

        // 탭 머리
        private Button _researchTabButton, _synthesisTabButton;
        private TMP_Text _researchTabLabel, _synthesisTabLabel;
        private RectTransform _tabMark;

        // [연구] 탭
        private RectTransform _researchPage;
        private CanvasGroup _researchGroup;
        private TMP_Text _center, _hint;
        private readonly Dictionary<ResearchScreenSide, (Button Button, TMP_Text Label, RectTransform Rect)> _neighbors =
            new Dictionary<ResearchScreenSide, (Button, TMP_Text, RectTransform)>();
        private ResearchScreenLayout _shown;
        private bool _hasShown;

        // [합성] 탭
        private RectTransform _synthesisPage;

        // HUD 숨김 (우리가 숨긴 것만 되돌림)
        private readonly List<GameObject> _hidden = new List<GameObject>();
        private RectTransform _resourcePanel;
        private readonly Vector3[] _corners = new Vector3[4];

        /// <summary>지금 열린 연구 화면 (없으면 null).</summary>
        public static ResearchScreen Instance { get; private set; }

        /// <summary>연구 화면이 만들어져 있고 열려 있음 (다른 HUD가 비킬 때 읽음).</summary>
        public static bool IsOpenNow => Instance != null && Instance._open;

        public bool IsOpen => _open;
        public ResearchScreenTab Tab => _tab;

        /// <summary>탭 머리 [연구 | 합성]의 왼쪽 끝 (캔버스 위 가운데 기준 x).</summary>
        public static float TabHeadLeft => -(TabWidth + 8f) * 0.5f - TabWidth * 0.5f;

        /// <summary>
        /// 열린 동안 이 화면 위에 보이는 알림 (조기 경보 배너, <see cref="EarlyWarningView"/>)이 설 칸 = 탭 머리 왼쪽 빈자리 (캔버스 위 가운데 기준, 캔버스 단위).
        /// 왼쪽 끝 = 화면 왼쪽 끝 + 44 (모서리 꺾쇠 안), 오른쪽 끝 = 탭 머리 왼쪽 끝 - 24, 위 = 탭 머리 위 끝 (경고 카드 줄 아래).
        /// 위 이웃 탭 (가운데) · 왼쪽 이웃 탭 (세로 가운데) · 자원 창 (오른쪽 위)과 겹치지 않음.
        /// </summary>
        public static void NoticeColumn(float canvasWidth, out float left, out float right, out float top)
        {
            left = -canvasWidth * 0.5f + NoticeMargin;
            right = TabHeadLeft - NoticeGap;
            top = TabsTop;
        }

        /// <summary>왼쪽 이웃 탭의 위 끝 (캔버스 위 끝 기준 y, 음수) — 알림 칸은 이보다 위에서 끝나야 함.</summary>
        public static float LeftNeighborTop(float canvasHeight) => -canvasHeight * 0.5f + NeighborSize.y * 0.5f;

        /// <summary>회전값 Q (배경 카메라 그대로 · ③ 정팔면체 모형은 ResearchScreenRotation.ModelView(Q) · 2D 층 미끄러짐은 <see cref="Turn"/>.LastSide).</summary>
        /// <summary>회전 한 프레임 최대 시간 (초) — 한 프레임이 길게 끊겨도 0.55초 회전이 한 번에 건너뛰지 않게.</summary>
        private const float MaxTurnStep = 0.05f;

        public Quaternion Rotation => _turn.Rotation;

        /// <summary>이웃 옮기기 상태 (지금 배치 · 진행 · 누른 쪽).</summary>
        public ResearchScreenTurn Turn => _turn;

        /// <summary>HUD 캔버스 (뿌리) 아래에 화면을 만든다.</summary>
        public static ResearchScreen Create(RectTransform hudRoot, Context context)
        {
            if (hudRoot == null || context?.Sim == null || context.Ui == null)
                return null;
            var root = HoloUi.Rect("ResearchScreen", hudRoot);
            HoloUi.Stretch(root);
            var screen = root.gameObject.AddComponent<ResearchScreen>();
            screen._c = context;
            screen._root = root;
            screen._hud = hudRoot;
            screen.Build();
            return screen;
        }

        // ---------------- 열기 · 닫기 ----------------

        /// <summary>그 탭이 열린 화면이면 닫고, 다른 탭이 열려 있으면 그 탭으로, 닫혀 있으면 그 탭으로 엶.</summary>
        public void Toggle(ResearchScreenTab tab)
        {
            if (_open && _tab == tab)
                Close();
            else
                Open(tab);
        }

        public void Open(ResearchScreenTab tab)
        {
            if (_open)
            {
                SetTab(tab, sound: true);
                return;
            }
            if (tab == ResearchScreenTab.Research && !CanResearch(notice: true))
                return;
            HudWindows.NotifyOpened(this); // 다른 창 (옛 연구 창 · 합성 · 주민 …)은 닫힘
            _open = true;
            HudWindows.FullScreen = true;
            _group.blocksRaycasts = true;
            _group.interactable = true;
            HideHud();
            _turn.Reset(ResearchScreenRotation.ParseView(PlayerPrefs.GetString(ResearchScreenRotation.ViewKey, ""), _turn.Octahedron));
            _hasShown = false;
            _sky.Rotation = _turn.Rotation;
            _sky.Show();
            SetTab(tab, sound: false);
            _researchGroup.alpha = 1f;
            Refresh();
            _tween.Play();
            _pause.Open(_c.Clock != null ? _c.Clock.Clock : null, GameSettings.ResearchPause);
            AudioService.TryPlay(l => l.UiOpen);
        }

        public void Close() => Close(sound: true);

        /// <param name="sound">false = 소리 없이 (다른 창이 열림 · 연구 창이 꺼짐)</param>
        public void Close(bool sound)
        {
            if (!_open)
                return;
            _open = false;
            HudWindows.FullScreen = false;
            _group.blocksRaycasts = false;
            _group.interactable = false;
            _turn.Finish();
            _sky.Rotation = _turn.Rotation;
            PlayerPrefs.SetString(ResearchScreenRotation.ViewKey, ResearchScreenRotation.ViewText(_turn.Layout));
            _sky.Hide();
            _stars.Hide();
            RestoreHud();
            _tween.Hide();
            _pause.Close(resume: _c.Clock == null || !_c.Clock.InputLocked);
            if (sound)
                AudioService.TryPlay(l => l.UiClose);
        }

        /// <summary>다른 창이 열리면 소리 없이 닫힘 (여는 소리만 나게).</summary>
        private void HandleWindowOpened(object window)
        {
            if (!ReferenceEquals(window, this))
                Close(sound: false);
        }

        private bool CanResearch(bool notice)
        {
            if (!_c.Sim.Research.IsOpen) // 판 고리가 닫음 (서사판 등) — 단축키로도 열지 않음
                return false;
            return notice ? TutorialGate.Check(TutorialAction.Research) : TutorialGate.IsAllowed(TutorialAction.Research); // 튜토리얼 중엔 막음
        }

        private void SetTab(ResearchScreenTab tab, bool sound)
        {
            if (tab == ResearchScreenTab.Research && _open && _tab != tab && !CanResearch(notice: true))
                return;
            bool changed = _tab != tab;
            _tab = tab;
            _researchPage.gameObject.SetActive(tab == ResearchScreenTab.Research);
            _synthesisPage.gameObject.SetActive(tab == ResearchScreenTab.Synthesis);
            RefreshTabs();
            if (sound && changed)
                AudioService.TryPlay(l => l.UiTab);
        }

        // ---------------- 구성 ----------------

        private void Build()
        {
            _group = _root.gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;
            PlaceInHud();

            // 맨 뒤: 어두운 바탕 (하늘이 없는 장면 · 첫 그림 전) + 클릭이 뒤로 새지 않게
            var back = HoloUi.Rect("Back", _root);
            HoloUi.Stretch(back);
            var backImage = back.gameObject.AddComponent<Image>();
            backImage.color = HudTheme.HoloDeep;
            backImage.raycastTarget = true;

            _sky = ResearchSkyBackdrop.Create(_root, _c.Sky);
            _stars = ResearchTurnStars.Create(_root); // 하늘 바로 앞 · 글 · 탭 뒤 (돌 때만 보임)

            // 가운데 기둥 뒤만 둥글게 옅은 어둠 (부드러운 원)
            var dim = HoloUi.Rect("CenterDim", _root);
            dim.anchorMin = dim.anchorMax = dim.pivot = new Vector2(0.5f, 0.5f);
            dim.anchoredPosition = Vector2.zero;
            dim.sizeDelta = DimSize;
            var dimImage = dim.gameObject.AddComponent<RawImage>();
            dimImage.texture = SoftCircle();
            dimImage.color = new Color(0f, 0f, 0f, DimAlpha);
            dimImage.raycastTarget = false;

            // 모서리 꺾쇠 (X-레이 지도와 같은 홀로 선)
            var frame = HoloUi.Rect("Brackets", _root);
            HoloUi.Stretch(frame, new Vector2(BracketInset, BracketInset), new Vector2(-BracketInset, -BracketInset));
            HoloUi.CornerBrackets(frame);

            BuildTabs();
            BuildResearchPage();
            BuildSynthesisPage();

            // 오른쪽 아래 [Esc 닫기] 키 모양
            var close = _c.Ui.TechButton(_root, $"{ControlHints.Cap("Esc")} 닫기", 19f, Close);
            var crt = (RectTransform)close.transform;
            crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(1f, 0f);
            crt.anchoredPosition = new Vector2(-48f, 40f);
            crt.sizeDelta = new Vector2(170f, 48f);

            HoloGlitch.Add(_root, _c.Art); // 켜질 때 흩어진 빛줄기가 모임 (지금 창들과 같은 지지직)
            _tween = new UiTween(_root, _group, Vector2.zero, 0.2f, 0.15f, glitch: true);
            _tween.HideNow();

            var start = ResearchScreenRotation.ParseView(PlayerPrefs.GetString(ResearchScreenRotation.ViewKey, ""), ResearchOctahedron.Default);
            _turn = new ResearchScreenTurn(ResearchOctahedron.Default, start);
            _turn.Started += (from, to, side) => _stars.Begin(side);
            var rp = FindFirstObjectByType<ResourcePanel>(FindObjectsInactive.Include);
            _resourcePanel = rp != null ? (RectTransform)rp.transform : null;
            _researchPage.gameObject.SetActive(true);
            _synthesisPage.gameObject.SetActive(false);
            _tab = ResearchScreenTab.Research;

            Instance = this;
            HudWindows.Opened += HandleWindowOpened;
        }

        /// <summary>
        /// HUD 캔버스 안 순서: 위에 보여야 할 것 (조기 경보 배너 · 배속 단추 · 자원 창 · 상태 표시줄의 알림 줄 · 사건 배너) 가운데 가장 앞의 것 바로 앞에 끼움.
        /// 경고 카드 줄 · 관리 메뉴는 실행 중에 맨 뒤에 붙으므로 늘 위, 일시정지 메뉴 · 결과 화면 · 다른 창은 씬에서 더 뒤라 그대로 위.
        /// 덮이는 것 = 파손 · 인접 표시 (그 앞 순서). 조기 경보 쪽의 정거장 위 "운석 예상" 표시는 열린 동안 그쪽이 스스로 숨김 (② 후속 2026-11-29).
        /// </summary>
        private void PlaceInHud()
        {
            int index = -1;
            void Consider(Component c)
            {
                if (c == null)
                    return;
                var t = c.transform;
                while (t != null && t.parent != _hud)
                    t = t.parent;
                if (t == null || t == _root)
                    return;
                int i = t.GetSiblingIndex();
                if (index < 0 || i < index)
                    index = i;
            }
            Consider(FindFirstObjectByType<EarlyWarningView>(FindObjectsInactive.Include)); // 운석 · 태양 폭풍 · 유성우 예보 (열린 동안 탭 머리 왼쪽으로 비킴)
            Consider(FindFirstObjectByType<TimeControlPanel>(FindObjectsInactive.Include));
            Consider(FindFirstObjectByType<ResourcePanel>(FindObjectsInactive.Include));
            Consider(FindFirstObjectByType<StatusBar>(FindObjectsInactive.Include));
            Consider(FindFirstObjectByType<EventBanner>(FindObjectsInactive.Include));
            if (index >= 0)
                _root.SetSiblingIndex(index);
        }

        private void BuildTabs()
        {
            float x = -(TabWidth + 8f) * 0.5f;
            _researchTabButton = TabButton(x, () => SetTab(ResearchScreenTab.Research, sound: true), out _researchTabLabel);
            _synthesisTabButton = TabButton(-x, () => SetTab(ResearchScreenTab.Synthesis, sound: true), out _synthesisTabLabel);
            // 고른 탭 = 아래 밝은 굵은 막대 + 굵은 글 (색이 아니라 모양 · 굵기 · 밝기로 — 색약)
            _tabMark = HoloUi.Rect("TabMark", _root);
            _tabMark.anchorMin = _tabMark.anchorMax = _tabMark.pivot = new Vector2(0.5f, 1f);
            _tabMark.sizeDelta = new Vector2(TabWidth - 28f, 4f);
            var mark = _tabMark.gameObject.AddComponent<Image>();
            mark.color = HudTheme.HoloBright;
            mark.raycastTarget = false;
        }

        private Button TabButton(float x, Action click, out TMP_Text label)
        {
            var b = _c.Ui.TechButton(_root, "", 19f, click, clickSound: false); // 탭 소리 (UiTab)는 SetTab이
            var rt = (RectTransform)b.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(x, TabsTop);
            rt.sizeDelta = new Vector2(TabWidth, TabHeight);
            label = b.GetComponentInChildren<TMP_Text>();
            return b;
        }

        private void BuildResearchPage()
        {
            _researchPage = HoloUi.Rect("ResearchPage", _root);
            HoloUi.Stretch(_researchPage);
            _researchGroup = _researchPage.gameObject.AddComponent<CanvasGroup>();

            _center = _c.Ui.Label(_researchPage, "", 40f, TextAlignmentOptions.Center);
            var crt = _center.rectTransform;
            crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(0.5f, 0.5f);
            crt.anchoredPosition = new Vector2(0f, 20f);
            crt.sizeDelta = new Vector2(640f, 260f);
            HoloUi.Glow(_center, 0.45f);

            _hint = _c.Ui.Label(_researchPage, "", 16f, TextAlignmentOptions.Center);
            var hrt = _hint.rectTransform;
            hrt.anchorMin = hrt.anchorMax = hrt.pivot = new Vector2(0.5f, 0.5f);
            hrt.anchoredPosition = new Vector2(0f, -150f);
            hrt.sizeDelta = new Vector2(720f, 34f);

            Neighbor(ResearchScreenSide.Up, new Vector2(0.5f, 1f), new Vector2(0f, UpTop));
            Neighbor(ResearchScreenSide.Down, new Vector2(0.5f, 0f), new Vector2(0f, BottomGap));
            Neighbor(ResearchScreenSide.Left, new Vector2(0f, 0.5f), new Vector2(SideGap, 0f));
            Neighbor(ResearchScreenSide.Right, new Vector2(1f, 0.5f), new Vector2(-SideGap, 0f));
        }

        private void Neighbor(ResearchScreenSide side, Vector2 anchor, Vector2 position)
        {
            // 소리 자리: research_turn (예정, docs/sound 규칙대로 지금은 만들지 않음) — 키로 돌릴 때와 같게 지금은 소리 없음
            var b = _c.Ui.TechButton(_researchPage, "", 18f, () => Press(side), clickSound: false);
            var rt = (RectTransform)b.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = position;
            rt.sizeDelta = NeighborSize;
            var label = b.GetComponentInChildren<TMP_Text>();
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.lineSpacing = -6f;
            _neighbors[side] = (b, label, rt);
        }

        private void BuildSynthesisPage()
        {
            _synthesisPage = HoloUi.Rect("SynthesisPage", _root);
            HoloUi.Stretch(_synthesisPage);
            var card = HoloUi.Rect("Card", _synthesisPage);
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
            card.anchoredPosition = new Vector2(0f, 10f);
            card.sizeDelta = new Vector2(620f, 250f);
            _c.Ui.Panel(card.gameObject, new Color(0.03f, 0.07f, 0.11f, 0.85f), HudTheme.AccentDim);

            var title = _c.Ui.Label(card, $"{HudTheme.Icon("module")} <b>합성</b>", 30f, TextAlignmentOptions.Center);
            HoloUi.Place(title.rectTransform, new Vector2(0f, -28f), new Vector2(620f, 44f));
            HoloUi.Glow(title, 0.45f);
            var body = _c.Ui.Label(card, $"<color={HudText.Muted}>준비 중 · 합성 레시피는 이 탭으로 옮겨 올 예정입니다</color>", 17f, TextAlignmentOptions.Center, wrap: true);
            HoloUi.Place(body.rectTransform, new Vector2(40f, -84f), new Vector2(540f, 60f));
            if (_c.OpenRecipes != null)
            {
                var open = _c.Ui.TechButton(card, "합성 창 열기", 18f, () => _c.OpenRecipes());
                var ort = (RectTransform)open.transform;
                ort.anchorMin = ort.anchorMax = ort.pivot = new Vector2(0.5f, 0f);
                ort.anchoredPosition = new Vector2(0f, 28f);
                ort.sizeDelta = new Vector2(220f, 48f);
            }
        }

        // ---------------- 돌기 ----------------

        private void Press(ResearchScreenSide side)
        {
            if (!_open || _tab != ResearchScreenTab.Research)
                return;
            _turn.Press(side);
        }

        private void Update()
        {
            if (_tween == null)
                return;
            _tween.Update();
            if (!_open)
                return;
            if (_c.Sim.Session.IsGameOver) // 결과 화면이 뜨면 비켜 줌
            {
                Close(sound: false);
                return;
            }
            var keyboard = Keyboard.current;
            if (keyboard != null && !InputGate.Blocked)
            {
                if (keyboard.escapeKey.wasPressedThisFrame && !InputGate.EscapeConsumedThisFrame)
                {
                    InputGate.ConsumeEscape(); // 일시정지 메뉴 · 선택 해제보다 먼저
                    Close();
                    return;
                }
                if (_tab == ResearchScreenTab.Research)
                {
                    if (KeyBindings.WasPressed(GameAction.CameraForward) || keyboard.upArrowKey.wasPressedThisFrame)
                        Press(ResearchScreenSide.Up);
                    else if (KeyBindings.WasPressed(GameAction.CameraBack) || keyboard.downArrowKey.wasPressedThisFrame)
                        Press(ResearchScreenSide.Down);
                    else if (KeyBindings.WasPressed(GameAction.CameraLeft) || keyboard.leftArrowKey.wasPressedThisFrame)
                        Press(ResearchScreenSide.Left);
                    else if (KeyBindings.WasPressed(GameAction.CameraRight) || keyboard.rightArrowKey.wasPressedThisFrame)
                        Press(ResearchScreenSide.Right);
                }
            }
            _turn.Tick(Mathf.Min(Time.unscaledDeltaTime, MaxTurnStep)); // 일시정지 중에도 돎, 끊긴 프레임은 0.05초까지만 (회전이 건너뛰지 않게)
            _sky.Rotation = _turn.Rotation;
            _stars.Apply(_turn, _root.rect.size); // 돌 때만 가까운 별 한 겹
            UpdateTurnFade();
            if (Time.unscaledTime >= _nextRefresh)
            {
                _nextRefresh = Time.unscaledTime + RefreshSeconds;
                Refresh();
            }
        }

        private void LateUpdate()
        {
            if (_open)
                AvoidResourcePanel();
        }

        /// <summary>돌 때 가운데 · 이웃 글은 반쯤에서 바뀜 (흐려졌다 밝아짐) — 층 미끄러짐은 ③.</summary>
        private void UpdateTurnFade()
        {
            float e = _turn.Turning ? _turn.Eased : 1f;
            _researchGroup.alpha = _turn.Turning ? Mathf.Lerp(0.15f, 1f, Mathf.Abs(1f - 2f * e)) : 1f;
            if ((!_turn.Turning || e >= 0.5f) && (!_hasShown || !_shown.Equals(_turn.Layout)))
                RefreshResearch();
        }

        /// <summary>오른쪽 이웃 탭이 자원 창 (줄 수에 따라 길어짐)과 겹치면 그 아래로 비킴.</summary>
        private void AvoidResourcePanel()
        {
            if (!_neighbors.TryGetValue(ResearchScreenSide.Right, out var right))
                return;
            float y = 0f;
            if (_resourcePanel != null && _resourcePanel.gameObject.activeInHierarchy)
            {
                _resourcePanel.GetWorldCorners(_corners); // 0 = 왼아래
                float bottom = _root.InverseTransformPoint(_corners[0]).y;
                float half = right.Rect.sizeDelta.y * 0.5f;
                y = Mathf.Min(0f, bottom - 14f - half);
                y = Mathf.Max(y, _root.rect.yMin + 200f + half); // 아래 이웃 탭 · Esc 단추보다 위
            }
            if (Mathf.Abs(right.Rect.anchoredPosition.y - y) > 0.5f)
                right.Rect.anchoredPosition = new Vector2(-SideGap, y);
        }

        // ---------------- 표시 ----------------

        private void Refresh()
        {
            RefreshTabs();
            if (!_turn.Turning)
                RefreshResearch();
        }

        private string Title => _c.Title?.Invoke() ?? "연구";

        private void RefreshTabs()
        {
            bool research = _tab == ResearchScreenTab.Research;
            Show(_researchTabLabel, TabText($"{HudTheme.Icon("research")} {Title}", GameAction.Research, research));
            Show(_synthesisTabLabel, TabText($"{HudTheme.Icon("module")} 합성", GameAction.Recipes, !research));
            _researchTabButton.interactable = _c.Sim.Research.IsOpen;
            var on = research ? _researchTabButton : _synthesisTabButton;
            var ort = (RectTransform)on.transform;
            _tabMark.anchoredPosition = new Vector2(ort.anchoredPosition.x, TabsTop - TabHeight - 4f);
        }

        /// <summary>탭 글: 고른 탭 = 굵게 · 밝게, 다른 탭 = 보통 · 흐리게. " (키)"는 테크 버튼이 배지로 옮김.</summary>
        private static string TabText(string text, GameAction key, bool selected)
        {
            string k = KeyBindings.Label(key);
            return selected
                ? $"<b>{text}</b> ({k})"
                : $"<color={HudTheme.MutedHex}>{text}</color> ({k})";
        }

        private void RefreshResearch()
        {
            var layout = _turn.Turning && _turn.Eased < 0.5f ? _turn.Previous : _turn.Layout;
            _shown = layout;
            _hasShown = true;
            var research = _c.Sim.Research;
            var center = research.Find(layout.Center);
            int level = research.GetLevel(center);
            int max = center != null ? center.MaxLevel : 0;
            Show(_center, $"<size=190%>{HudTheme.Icon(IconOf(center, layout.Center))}</size>\n<b>{NameOf(center, layout.Center)}</b>\n" +
                          $"<size=55%><color={HudText.Muted}>Lv.{level} / {max}</color></size>");
            Show(_hint, $"<color={HudText.Muted}>{ControlHints.Cap("↑")} {ControlHints.Cap("↓")} {ControlHints.Cap("←")} {ControlHints.Cap("→")}  " +
                        $"{ControlHints.Cap(KeyBindings.Label(GameAction.CameraForward))} {ControlHints.Cap(KeyBindings.Label(GameAction.CameraLeft))} " +
                        $"{ControlHints.Cap(KeyBindings.Label(GameAction.CameraBack))} {ControlHints.Cap(KeyBindings.Label(GameAction.CameraRight))}  이웃 분야</color>");
            foreach (var side in ResearchScreenLayout.Sides)
            {
                if (!_neighbors.TryGetValue(side, out var n))
                    continue;
                var category = layout.At(side);
                var data = research.Find(category);
                Show(n.Label, $"{HudTheme.Icon(IconOf(data, category))} <b>{NameOf(data, category)}</b>\n<size=82%><color={HudText.Muted}>Lv.{research.GetLevel(data)}</color></size>");
            }
        }

        private readonly Dictionary<TMP_Text, string> _texts = new Dictionary<TMP_Text, string>();

        /// <summary>글이 바뀔 때만 다시 씀 (테크 버튼이 " (키)"를 배지로 옮긴 뒤 같은 글을 또 쓰지 않게).</summary>
        private void Show(TMP_Text label, string text)
        {
            if (_texts.TryGetValue(label, out var shown) && shown == text)
                return;
            _texts[label] = text;
            label.SetText(text);
        }

        private static string IconOf(ResearchCategoryData data, ResearchCategory category)
        {
            if (data != null && !string.IsNullOrEmpty(data.Icon))
                return data.Icon;
            switch (category)
            {
                case ResearchCategory.Construction: return "construct";
                case ResearchCategory.Maintenance: return "repair";
                case ResearchCategory.Production: return "production";
                case ResearchCategory.Habitation: return "population";
                case ResearchCategory.Defense: return "shield";
                case ResearchCategory.Energy: return "power";
                default: return "research";
            }
        }

        private static string NameOf(ResearchCategoryData data, ResearchCategory category)
        {
            if (data != null && !string.IsNullOrEmpty(data.DisplayName))
                return data.DisplayName;
            switch (category)
            {
                case ResearchCategory.Construction: return "건설 · 경제";
                case ResearchCategory.Maintenance: return "유지보수";
                case ResearchCategory.Production: return "생산";
                case ResearchCategory.Habitation: return "거주환경";
                case ResearchCategory.Defense: return "방어";
                case ResearchCategory.Energy: return "에너지";
                default: return "연구";
            }
        }

        // ---------------- HUD 숨김 ----------------

        /// <summary>열린 동안 숨길 바깥 HUD: 건설 바 · 건설 탭 · 고른 모듈 창 · 조작 안내 줄 · 합성 진행 추적기 + 부르는 쪽 몫 (연구 진행 추적기 · 관리 메뉴).</summary>
        private void HideHud()
        {
            var targets = new List<GameObject>(_c.Hide);
            var build = FindFirstObjectByType<BuildMenu>(FindObjectsInactive.Include);
            if (build != null)
                targets.Add(build.gameObject);
            var tabs = _hud.Find("BuildTabs");
            if (tabs != null)
                targets.Add(tabs.gameObject);
            var selection = FindFirstObjectByType<SelectionActionsPanel>(FindObjectsInactive.Include);
            if (selection != null)
                targets.Add(selection.gameObject);
            var status = FindFirstObjectByType<StatusBar>(FindObjectsInactive.Include);
            var hint = status != null ? status.transform.Find("Hint") : null; // 알림 줄 (Message)은 남김
            if (hint != null)
                targets.Add(hint.gameObject);
            var recipes = FindFirstObjectByType<RecipePanel>(FindObjectsInactive.Include);
            if (recipes != null && recipes.TrackerObject != null)
                targets.Add(recipes.TrackerObject);
            foreach (var go in targets)
            {
                if (go == null || !go.activeSelf || _hidden.Contains(go))
                    continue;
                go.SetActive(false);
                _hidden.Add(go); // 우리가 숨긴 것만 되돌림
            }
        }

        private void RestoreHud()
        {
            foreach (var go in _hidden)
                if (go != null)
                    go.SetActive(true);
            _hidden.Clear();
        }

        // ---------------- 정리 ----------------

        private void OnDisable()
        {
            if (_open)
                Close(sound: false);
        }

        private void OnDestroy()
        {
            HudWindows.Opened -= HandleWindowOpened;
            if (_open)
            {
                _open = false;
                HudWindows.FullScreen = false;
                RestoreHud();
                _pause.Close(resume: false);
            }
            if (Instance == this)
                Instance = null;
        }

        /// <summary>가운데가 진하고 끝으로 갈수록 사라지는 원 (흰색 · 알파만, 색은 RawImage.color).</summary>
        private static Texture2D SoftCircle()
        {
            if (_softCircle != null)
                return _softCircle;
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "ResearchSoftCircle", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float r = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c; // 0 = 가운데, 1 = 가장자리
                    float s = Mathf.Clamp01((r - 0.4f) / 0.6f); // 반지름 40 %까지 진하고 끝으로 부드럽게 사라짐
                    float a = 1f - s * s * (3f - 2f * s);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            _softCircle = tex;
            return tex;
        }
    }
}
