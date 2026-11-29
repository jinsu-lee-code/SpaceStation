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
    /// 연구 화면 (docs/DESIGN_research_screen.md 1-1 · 1-2 · 1-3 · 1-6 · 1-8 · 1-9 · ③ 모양 결정): 창 틀 없이 화면 전체를 덮는 우주 + 모서리 꺾쇠.
    /// - 맨 뒤 = 우주 배경 (<see cref="ResearchSkyBackdrop"/>, 지금 게임 하늘) · 줄기 뒤만 둥글게 옅은 어둠 (알파 0.35, 글 읽힘용 — 격자 · 줄무늬 없음)
    /// - 위 가운데 (경고 카드 줄 아래) = 탭 머리 [연구 | 합성], 오른쪽 아래 = [Esc 닫기] 키 모양, 왼쪽 아래 = 키 안내 한 줄
    /// - [연구] 탭 ③-가 (인크리멘탈 스킬트리 "A 줄기와 가지"): 가운데 = 고른 분야 줄기 Lv.1 ~ 8 (<see cref="ResearchTreeLayer"/>, 자리 = <see cref="ResearchTreeLayout"/>),
    ///   상하좌우 끝 = 이웃 네 분야 둥근 노드 (누르면 그쪽으로 회전, 그 분야에 시작 가능한 것이 있으면 숨쉼), 노드에 마우스 = 안내 카드, 클릭 · 1 ~ 8 = 고정 카드
    ///   ([시작] · [취소] · 연구 포인트, <see cref="ResearchNodeCard"/> · 시작 · 취소는 옛 창과 같은 <see cref="ResearchActions"/>), Enter = 고른 노드 시작 (진행 중이면 취소 확인).
    ///   ③-나: 오른쪽 아래 = 정팔면체 모형 (<see cref="ResearchOctaModel"/> — 꼭짓점 분야 아이콘을 누르면 그 분야로, 정반대 = 90° 두 번 <see cref="ResearchScreenTurn.PressToward"/>),
    ///   분야 이름 아래 = 연구 칩 줄 (<see cref="ResearchChipRow"/>: 연구소 · 레시피 슬롯 · 연구 포인트).
    ///   레시피 가지 ④ · 다리 ⑥ · 연계 가지 ⑧ · 자동화 줄 ⑨ · 해금 줄 ⑤. [합성] 탭 = 자리 표시 한 장 (합성 창 내용은 ④)
    /// - 회전: 배치 하나 = 회전값 Q (<see cref="ResearchScreenRotation"/>), 옮기기 0.55초 (<see cref="ResearchScreenTurn"/>), ←↑→↓ · 카메라 이동 키 = 그쪽 이웃.
    ///   층 미끄러짐 (1-3): 지금 층 = 누른 쪽 반대로 그 방향 화면 크기의 40 % 미끄러지며 흐려짐, 새 층 = 누른 쪽에서 들어오며 밝아짐 (같은 진행값 · smoothstep)
    /// - 배경 움직임 (② 후속 2026-11-29): 하늘은 가만히 있어도 아주 느리게 떠돎 (<see cref="ResearchSkyBackdrop.Drift"/>, 하늘 카메라에만 — Q에는 섞지 않음),
    ///   돌 때만 하늘 바로 앞에 가까운 별 한 겹이 누른 쪽 반대로 빠르게 스쳐 감 (<see cref="ResearchTurnStars"/>)
    /// - 열린 동안 <see cref="HudWindows.FullScreen"/> = true (정거장 카메라 · 건설 · 선택 · 옮기기 멈춤, 일시정지 · 배속 키만 통과),
    ///   건설 바 · 조작 안내 줄 · 진행 추적기 · 고른 모듈 창 · 관리 메뉴는 숨기고, 경고 카드 줄 · 알림 줄 · 자원 창 · 배속 단추 · 사건 배너 · 조기 경보 배너는 이 화면 위에 보임
    ///   (HUD 캔버스 안에서 이 화면을 그것들 바로 앞 순서에 끼움 — 따로 캔버스 · sortingOrder를 쓰지 않아 일시정지 메뉴 · 결과 화면 · 경고 상자도 그대로 위).
    ///   조기 경보 배너는 열린 동안 탭 머리 왼쪽 빈 칸 (<see cref="NoticeColumn"/>)으로 비키고 정거장 위 "운석 예상" 표시는 숨음 (<see cref="EarlyWarningView"/>)
    /// - 열린 동안 시간: 설정 "연구 화면이 열린 동안" (<see cref="GameSettings.ResearchPause"/>, 기본 = 그대로 흐름), 우리가 멈춘 경우에만 닫을 때 되돌림
    /// 씬에 놓지 않음: <see cref="ResearchPanel"/>이 처음 열 때 만든다 (③-가 동안도 옛 창이 기본 — 설정 "연구 화면" · 숨은 스위치 research.newScreen = 1일 때만).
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
        private const float TabsTop = -ResearchTreeLayout.TabsTop;  // 경고 카드 줄 (WarningCards.BarY -124, 높이 40) 아래
        private const float TabWidth = 190f, TabHeight = ResearchTreeLayout.TabHeight;
        private const float DimAlpha = 0.35f;
        private static readonly Vector2 DimSize = new Vector2(1040f, 900f);
        private const float BracketInset = 14f;
        private const float NoticeMargin = 44f;      // 알림 칸 왼쪽 = 화면 왼쪽 끝에서 (모서리 꺾쇠 안)
        private const float NoticeGap = 24f;         // 알림 칸 오른쪽 = 탭 머리 왼쪽 끝에서
        /// <summary>층 미끄러짐 = 그 방향 화면 크기의 40 % (설계 1-3).</summary>
        public const float SlideShare = 0.4f;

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

        // [연구] 탭 (③-가)
        private RectTransform _researchPage, _dim;
        private CanvasGroup _researchGroup;
        private TMP_Text _hint;
        private ResearchTreeLayer _front, _back;
        private ResearchOctaModel _octa;   // ③-나 정팔면체 모형 (오른쪽 아래)
        private ResearchChipRow _chips;    // ③-나 연구 칩 줄 (분야 이름 아래)
        private ResearchNodeCard _hoverCard, _pinnedCard;
        private int _pinned, _hovered;
        private bool _usePoint;      // 고정 카드의 연구 포인트 할인 (옛 창처럼 화면을 닫아도 남음)
        private bool _cancelArmed;   // Enter 한 번 = 취소 확인, 한 번 더 = 취소
        private ResearchTreeLayout _layout;
        private bool _hasLayout;
        private Vector2 _layoutSize;
        private readonly List<Rect> _avoid = new List<Rect>(16);
        private readonly List<Rect> _extra = new List<Rect>(2);

        // [합성] 탭
        private RectTransform _synthesisPage;

        // HUD 숨김 (우리가 숨긴 것만 되돌림)
        private readonly List<GameObject> _hidden = new List<GameObject>();
        /// <summary>
        /// 열린 동안 아래 가운데 알림 줄 (상태 표시줄 Message)을 화면 맨 아래 빈 띠 (키 안내 · Esc 사이)로 내림 — 제자리 (건설 바 위)면 줄기 Lv.1을 가로지름 (③-가 확인 2026-11-29).
        /// 상태 표시줄 위치를 바꾸는 코드가 따로 없으므로 열 때 적어 두고 닫을 때 되돌림.
        /// </summary>
        public const float NoticeBottomY = 24f;
        private RectTransform _statusRect;
        private Vector2 _statusPos;
        private bool _statusMoved;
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
        /// 위 이웃 노드 (가운데) · 왼쪽 이웃 노드 (줄기 가운데 높이) · 자원 창 (오른쪽 위)과 겹치지 않음.
        /// </summary>
        public static void NoticeColumn(float canvasWidth, out float left, out float right, out float top)
        {
            left = -canvasWidth * 0.5f + NoticeMargin;
            right = TabHeadLeft - NoticeGap;
            top = TabsTop;
        }

        /// <summary>왼쪽 이웃 노드의 위 끝 (캔버스 위 끝 기준 y, 음수) — 알림 칸은 이보다 위에서 끝나야 함.</summary>
        public static float LeftNeighborTop(float canvasHeight)
        {
            var layout = ResearchTreeLayout.Compute(new Vector2(1920f, canvasHeight)); // 왼 이웃 높이는 화면 너비와 상관없음
            return layout.MidY + ResearchTreeLayout.NeighborRadius - canvasHeight * 0.5f;
        }

        /// <summary>회전 한 프레임 최대 시간 (초) — 한 프레임이 길게 끊겨도 0.55초 회전이 한 번에 건너뛰지 않게.</summary>
        private const float MaxTurnStep = 0.05f;

        /// <summary>회전값 Q (배경 카메라 그대로 · ③-나 정팔면체 모형은 ResearchScreenRotation.ModelView(Q) · 2D 층 미끄러짐은 <see cref="Turn"/>.LastSide).</summary>
        public Quaternion Rotation => _turn.Rotation;

        /// <summary>이웃 옮기기 상태 (지금 배치 · 진행 · 누른 쪽).</summary>
        public ResearchScreenTurn Turn => _turn;

        /// <summary>지금 화면 자리 (④ 레시피 · ⑥ 다리 · ⑧ 연계 가지가 줄기 노드 자리를 읽음).</summary>
        public ResearchTreeLayout Layout => _layout;

        /// <summary>지금 보이는 층 (돌 때는 들어오는 층).</summary>
        public ResearchTreeLayer Front => _front;

        /// <summary>정팔면체 모형 (③-나).</summary>
        public ResearchOctaModel Octa => _octa;

        /// <summary>연구 칩 줄 (③-나).</summary>
        public ResearchChipRow Chips => _chips;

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
            ResetCards();
            _back.SetVisible(false);
            _front.SetVisible(true);
            _front.SetSlide(Vector2.zero, 1f, true);
            _sky.Rotation = _turn.Rotation;
            _sky.Show();
            SetTab(tab, sound: false);
            _researchGroup.alpha = 1f;
            EnsureLayout();
            Refresh();
            _octa.SetShown(_tab == ResearchScreenTab.Research); // 모형 카메라는 연구 탭이 열린 동안만
            _octa.Apply(_turn);                                  // 첫 그림부터 지금 회전 (지난번 그림이 한 번 비치지 않게)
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
            if (_octa != null) // 장면을 내릴 때는 먼저 없어졌을 수 있음
                _octa.SetShown(false);
            ResetCards();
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
            if (tab != ResearchScreenTab.Research)
                ResetCards();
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

            // 줄기 뒤만 둥글게 옅은 어둠 (부드러운 원, 자리 = 줄기 가운데)
            _dim = HoloUi.Rect("CenterDim", _root);
            _dim.anchorMin = _dim.anchorMax = _dim.pivot = new Vector2(0.5f, 0.5f);
            _dim.anchoredPosition = Vector2.zero;
            _dim.sizeDelta = DimSize;
            var dimImage = _dim.gameObject.AddComponent<RawImage>();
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
            crt.anchoredPosition = new Vector2(-ResearchTreeLayout.EscInset.x, ResearchTreeLayout.EscInset.y);
            crt.sizeDelta = ResearchTreeLayout.EscSize;

            HoloGlitch.Add(_root, _c.Art); // 켜질 때 흩어진 빛줄기가 모임 (지금 창들과 같은 지지직)
            _tween = new UiTween(_root, _group, Vector2.zero, 0.2f, 0.15f, glitch: true);
            _tween.HideNow();

            var start = ResearchScreenRotation.ParseView(PlayerPrefs.GetString(ResearchScreenRotation.ViewKey, ""), ResearchOctahedron.Default);
            _turn = new ResearchScreenTurn(ResearchOctahedron.Default, start);
            _turn.Started += (from, to, side) =>
            {
                _stars.Begin(side);
                BeginSlide(to);
            };
            var rp = FindFirstObjectByType<ResourcePanel>(FindObjectsInactive.Include);
            _resourcePanel = rp != null ? (RectTransform)rp.transform : null;
            _researchPage.gameObject.SetActive(true);
            _synthesisPage.gameObject.SetActive(false);
            _tab = ResearchScreenTab.Research;

            Instance = this;
            HudWindows.Opened += HandleWindowOpened;
            _c.Sim.Research.Completed += HandleCompleted;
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

            // 빈 곳 클릭 = 고정 카드 닫기 (노드 · 카드 뒤)
            var catcher = HoloUi.Rect("ClickCatcher", _researchPage);
            HoloUi.Stretch(catcher);
            var catchImage = catcher.gameObject.AddComponent<Image>();
            catchImage.color = Color.clear;
            catchImage.raycastTarget = true;
            catcher.gameObject.AddComponent<ResearchNodeHit>().Click = () =>
            {
                if (_pinned > 0)
                    Unpin(sound: true);
            };

            ResearchNodeSprites.Warm(); // 노드 그림은 화면을 만들 때 한 번 (첫 갱신 도중 끊기지 않게)
            var hooks = new ResearchTreeLayer.Hooks
            {
                Enter = HoverNode,
                Exit = UnhoverNode,
                Click = ClickNode,
                NeighborClick = Press,
                NeighborEnter = side =>
                {
                    if (_open && !_turn.Turning)
                    {
                        _front.SetHoverNeighbor(side);
                        AudioService.TryPlay(l => l.UiHover);
                    }
                },
                NeighborExit = side => _front.SetHoverNeighbor(null),
            };
            _back = ResearchTreeLayer.Create(_c.Ui, _researchPage, "LayerB", hooks);
            _front = ResearchTreeLayer.Create(_c.Ui, _researchPage, "LayerA", hooks);
            _back.SetVisible(false);

            // ③-나: 층 앞 (미끄러지는 층이 모형 · 칩 밑으로 지나감) · 카드 뒤
            _octa = ResearchOctaModel.Create(_c.Ui, _researchPage, PressCategory, ResearchOctahedron.Default);
            _chips = ResearchChipRow.Create(_c.Ui, _researchPage);

            // 왼쪽 아래 키 안내 한 줄 (키 모양 칸 + 한 단어, H8)
            _hint = _c.Ui.Label(_researchPage, "", 16f, TextAlignmentOptions.MidlineLeft);
            var hrt = _hint.rectTransform;
            hrt.anchorMin = hrt.anchorMax = hrt.pivot = Vector2.zero;
            hrt.anchoredPosition = ResearchTreeLayout.HintInset;
            hrt.sizeDelta = ResearchTreeLayout.HintSize;
            _hint.enableAutoSizing = true; // 좁은 화면 (4:3)에서도 한 줄
            _hint.fontSizeMin = 11f;
            _hint.fontSizeMax = 16f;

            _pinnedCard = ResearchNodeCard.Create(_c.Ui, _researchPage, pinned: true, StartPinned, CancelPinned, TogglePoint);
            _hoverCard = ResearchNodeCard.Create(_c.Ui, _researchPage, pinned: false);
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

        // ---------------- 돌기 · 층 미끄러짐 ----------------

        private void Press(ResearchScreenSide side)
        {
            if (!_open || _tab != ResearchScreenTab.Research)
                return;
            _turn.Press(side);
        }

        /// <summary>
        /// 정팔면체 모형 꼭짓점 (③-나): 이웃 = 그쪽으로 한 칸, 정반대 = 90° 두 번 (0.45초 × 2, <see cref="ResearchScreenTurn.OppositeRoute"/>), 지금 분야 = 그대로.
        /// 돌고 있어 받지 못하면 (정반대는 돌고 있을 때 쌓지 않음) 오류 소리.
        /// </summary>
        private void PressCategory(ResearchCategory category)
        {
            if (!_open || _tab != ResearchScreenTab.Research || category == _turn.Layout.Center)
                return;
            if (!_turn.PressToward(category))
                AudioService.TryPlay(l => l.UiError);
        }

        /// <summary>한 칸 돌기 시작: 지금 층은 그대로 (나가는 층), 다른 층에 새 배치를 그려 들어오게.</summary>
        private void BeginSlide(ResearchScreenLayout to)
        {
            ResetCards();
            var old = _front;
            _front = _back;
            _back = old;
            _back.SetHover(0);
            _back.SetHoverNeighbor(null);
            _back.SetSelected(0);
            _front.SetVisible(true);
            EnsureLayout();
            _front.Show(_c.Sim, to, _usePoint, TutorialGate.IsAllowed(TutorialAction.Research));
            UpdateSlide();
        }

        /// <summary>돌 때: 나가는 층 = 누른 쪽 반대로 40 % 미끄러지며 흐려짐, 들어오는 층 = 누른 쪽에서 들어오며 밝아짐 (같은 smoothstep 진행).</summary>
        private void UpdateSlide()
        {
            if (!_turn.Turning)
            {
                _front.SetSlide(Vector2.zero, 1f, true);
                if (_back.Visible)
                    _back.SetVisible(false);
                return;
            }
            float e = _turn.Eased;
            SlideOffsets(_turn.LastSide, e, _root.rect.size, out var incoming, out var outgoing);
            _front.SetSlide(incoming, e, false);
            _back.SetSlide(outgoing, 1f - e, false);
        }

        /// <summary>층 미끄러짐 자리 (순수 계산): 들어오는 층 = 누른 쪽 × 40 % × (1 - e) → 0, 나가는 층 = 0 → 누른 쪽 반대 × 40 % × e.</summary>
        public static void SlideOffsets(ResearchScreenSide side, float eased, Vector2 canvas, out Vector2 incoming, out Vector2 outgoing)
        {
            var v = ResearchScreenRotation.SideVector(side);
            var dir = new Vector2(v.x, v.y);
            float distance = SlideShare * (Mathf.Abs(dir.x) > 0.5f ? canvas.x : canvas.y);
            incoming = dir * distance * (1f - eased);
            outgoing = -dir * distance * eased;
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
                    if (_pinned > 0)
                        Unpin(sound: true); // 고정 카드가 있으면 카드만
                    else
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
                    else if (!_turn.Turning)
                        NodeKeys(keyboard);
                }
            }
            float dt = Mathf.Min(Time.unscaledDeltaTime, MaxTurnStep);
            _turn.Tick(dt); // 일시정지 중에도 돎, 끊긴 프레임은 0.05초까지만 (회전이 건너뛰지 않게)
            _sky.Rotation = _turn.Rotation;
            _stars.Apply(_turn, _root.rect.size); // 돌 때만 가까운 별 한 겹
            _octa.SetShown(_tab == ResearchScreenTab.Research);
            _octa.Apply(_turn); // 같은 Q로 모형 카메라 (ModelView) · 꼭짓점 아이콘
            UpdateSlide();
            float now = Time.unscaledTime;
            _front.Tick(now, dt);
            if (_back.Visible)
                _back.Tick(now, dt);
            if (Time.unscaledTime >= _nextRefresh)
            {
                _nextRefresh = Time.unscaledTime + RefreshSeconds;
                Refresh();
            }
        }

        /// <summary>1 ~ 8 = 그 레벨 노드 고르기 (고정 카드), Enter = 고른 노드 시작 (진행 중이면 취소 확인 → 한 번 더 = 취소).</summary>
        private void NodeKeys(Keyboard keyboard)
        {
            for (int i = 0; i < ResearchTreeModel.Levels; i++)
            {
                if (keyboard[Key.Digit1 + i].wasPressedThisFrame || keyboard[Key.Numpad1 + i].wasPressedThisFrame)
                {
                    Pin(i + 1, sound: true);
                    return;
                }
            }
            if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
                PressEnter();
        }

        private void LateUpdate()
        {
            if (!_open)
                return;
            EnsureLayout();
            AvoidResourcePanel();
            PlaceCards();
        }

        /// <summary>화면 크기 (해상도 · UI 크기)가 바뀌면 자리를 다시 계산해 두 층에 줌.</summary>
        private void EnsureLayout()
        {
            var size = _root.rect.size;
            if (size.x < 1f || size.y < 1f || (_hasLayout && (size - _layoutSize).sqrMagnitude < 0.25f))
                return;
            _layoutSize = size;
            _layout = ResearchTreeLayout.Compute(size);
            _hasLayout = true;
            _front.ApplyLayout(_layout);
            _back.ApplyLayout(_layout);
            _dim.anchoredPosition = new Vector2(0f, _layout.MidY);
            _octa.Place(_layout);
            _chips.Place(_layout);
        }

        /// <summary>오른쪽 이웃 노드가 자원 창 (줄 수에 따라 길어짐)과 겹치면 그 아래로 비킴 (연결선도 따라감).</summary>
        private void AvoidResourcePanel()
        {
            if (!_hasLayout)
                return;
            float y = _layout.MidY;
            if (TryResourceRect(out var rect))
                y = _layout.RightNeighborY(rect.yMin);
            _front.SetRightY(y);
            _back.SetRightY(y);
        }

        /// <summary>자원 창 자리 (연구 화면 가운데 기준).</summary>
        private bool TryResourceRect(out Rect rect)
        {
            rect = default;
            if (_resourcePanel == null || !_resourcePanel.gameObject.activeInHierarchy)
                return false;
            _resourcePanel.GetWorldCorners(_corners); // 0 = 왼아래, 2 = 오른위
            Vector2 a = _root.InverseTransformPoint(_corners[0]), b = _root.InverseTransformPoint(_corners[2]);
            rect = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            return true;
        }

        // ---------------- 노드 고르기 · 카드 ----------------

        private void HoverNode(int level)
        {
            if (!_open || _turn.Turning)
                return;
            _hovered = level;
            _front.SetHover(level);
            AudioService.TryPlay(l => l.UiHover);
            RefreshCards();
        }

        private void UnhoverNode(int level)
        {
            if (_hovered != level)
                return;
            _hovered = 0;
            _front.SetHover(0);
            RefreshCards();
        }

        private void ClickNode(int level)
        {
            if (!_open || _turn.Turning)
                return;
            if (level == _pinned)
                Unpin(sound: true); // 고른 노드를 다시 누르면 놓음
            else
                Pin(level, sound: true);
        }

        private void Pin(int level, bool sound)
        {
            if (level < 1 || level > ResearchTreeModel.Levels)
                return;
            if (sound)
                AudioService.TryPlay(l => l.UiClick);
            _pinned = level;
            _cancelArmed = false;
            _front.SetSelected(level);
            RefreshCards();
        }

        private void Unpin(bool sound)
        {
            if (_pinned == 0)
                return;
            _pinned = 0;
            _cancelArmed = false;
            _front.SetSelected(0);
            if (sound)
                AudioService.TryPlay(l => l.UiClose);
            RefreshCards();
        }

        private void ResetCards()
        {
            _pinned = 0;
            _hovered = 0;
            _cancelArmed = false;
            if (_front != null)
            {
                _front.SetSelected(0);
                _front.SetHover(0);
                _front.SetHoverNeighbor(null);
            }
            _pinnedCard?.Show(false);
            _hoverCard?.Show(false);
        }

        private void PressEnter()
        {
            var model = _front.Model;
            if (_pinned == 0)
            {
                if (model.NextLevel > 0)
                    Pin(model.NextLevel, sound: true); // 고른 것이 없으면 다음 레벨을 고름 (시작은 한 번 더)
                return;
            }
            var node = model.Node(_pinned);
            if (node == null || _pinned != model.NextLevel)
            {
                AudioService.TryPlay(l => l.UiError);
                return;
            }
            if (node.State == ResearchNodeState.Researching || node.State == ResearchNodeState.Paused)
            {
                if (_cancelArmed)
                    CancelPinned();
                else
                {
                    _cancelArmed = true; // 고정 카드의 [취소]가 "취소 확인 (Enter)"로
                    AudioService.TryPlay(l => l.UiTab);
                    RefreshCards();
                }
                return;
            }
            StartPinned();
        }

        private void StartPinned()
        {
            var model = _front.Model;
            if (model.Data == null || _pinned == 0 || _pinned != model.NextLevel)
                return;
            ResearchActions.Start(_c.Sim, model.Data, _usePoint); // 옛 창 "연구 시작"과 같음 (소리 포함)
            _cancelArmed = false;
            RefreshResearch();
        }

        private void CancelPinned()
        {
            var model = _front.Model;
            if (model.Data != null)
                ResearchActions.Cancel(_c.Sim, model.Data); // 옛 창 "취소"와 같음 (진행률 · 비용 잃음)
            _cancelArmed = false;
            RefreshResearch();
        }

        private void TogglePoint()
        {
            _usePoint = !_usePoint;
            RefreshResearch();
        }

        /// <summary>카드 내용 (글은 바뀔 때만 다시 씀).</summary>
        private void RefreshCards()
        {
            if (_pinnedCard == null)
                return;
            var model = _front.Model;
            bool idle = _open && _tab == ResearchScreenTab.Research && !_turn.Turning && _front.HasShown;
            if (_cancelArmed && _pinned > 0)
            {
                var node = model.Node(_pinned);
                if (node == null || (node.State != ResearchNodeState.Researching && node.State != ResearchNodeState.Paused))
                    _cancelArmed = false; // 연구가 끝났거나 취소됨
            }
            if (idle && _pinned > 0)
            {
                _pinnedCard.Level = _pinned;
                _pinnedCard.SetContent(ResearchNodeCard.Content(_c.Sim, model, _pinned, true, _usePoint, _cancelArmed),
                    ResearchNodeCard.Note(model, _pinned, _cancelArmed), ResearchNodeCard.Buttons(_c.Sim, model, _pinned, _usePoint, _cancelArmed));
                _pinnedCard.Show(true);
            }
            else
                _pinnedCard.Show(false);
            if (idle && _hovered > 0 && _hovered != _pinned)
            {
                _hoverCard.Level = _hovered;
                _hoverCard.SetContent(ResearchNodeCard.Content(_c.Sim, model, _hovered, false, _usePoint, false), null, default);
                _hoverCard.Show(true);
            }
            else
                _hoverCard.Show(false);
        }

        /// <summary>카드 자리: 노드 옆, 화면 끝 · 탭 머리 · 경보 배너 칸 · 이웃 노드 · 자원 창 · Esc · 안내 줄을 피함 (안내 카드는 고정 카드도 피함).</summary>
        private void PlaceCards()
        {
            if (!_hasLayout || (!_pinnedCard.Visible && !_hoverCard.Visible))
                return;
            var canvas = _root.rect.size;
            float half = _layout.NodeHalfWidth;
            _extra.Clear();
            if (TryResourceRect(out var resource))
                _extra.Add(resource);
            if (_pinnedCard.Visible)
            {
                _layout.AvoidRects(_avoid, _front.RightY, _extra);
                var p = ResearchTreeLayout.PlaceCard(_front.NodePosition(_pinnedCard.Level), half, _pinnedCard.Size, canvas, _avoid);
                _pinnedCard.SetPosition(p);
                _extra.Add(ResearchTreeLayout.CardRect(p, _pinnedCard.Size));
            }
            if (_hoverCard.Visible)
            {
                _layout.AvoidRects(_avoid, _front.RightY, _extra);
                _hoverCard.SetPosition(ResearchTreeLayout.PlaceCard(_front.NodePosition(_hoverCard.Level), half, _hoverCard.Size, canvas, _avoid));
            }
        }

        // ---------------- 완료 연출 ----------------

        /// <summary>레벨 완료 (<see cref="ResearchSystem.Completed"/>): 지금 분야면 선을 따라 빛이 달려가 불이 들어옴, 이웃 분야면 그 노드가 번쩍.</summary>
        private void HandleCompleted(ResearchCategoryData category, int level)
        {
            if (!_open || category == null || _turn.Turning || !_front.HasShown)
                return;
            var shown = _front.Shown;
            if (category.Category == shown.Center)
            {
                RefreshResearch();
                _front.PlayCompletion(level);
            }
            else if (shown.TryFind(category.Category, out var side))
            {
                RefreshResearch();
                _front.FlashNeighbor(side);
            }
        }

        // ---------------- 표시 ----------------

        private void Refresh()
        {
            RefreshTabs();
            _octa.Refresh(_c.Sim);  // 다리 모서리 밝기 · 꼭짓점 이름 (돌 때도)
            _chips.Refresh(_c.Sim); // 연구소 · 레시피 슬롯 · 포인트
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
            if (_tab != ResearchScreenTab.Research || _turn.Turning)
                return;
            EnsureLayout();
            _front.Show(_c.Sim, _turn.Layout, _usePoint, TutorialGate.IsAllowed(TutorialAction.Research));
            Show(_hint, $"<color={HudText.Muted}>{ControlHints.Cap("1~8")} 레벨   {ControlHints.Cap("Enter")} 시작   " +
                        $"{ControlHints.Cap("↑")} {ControlHints.Cap("↓")} {ControlHints.Cap("←")} {ControlHints.Cap("→")} " +
                        $"{ControlHints.Cap(KeyBindings.Label(GameAction.CameraForward))} {ControlHints.Cap(KeyBindings.Label(GameAction.CameraLeft))} " +
                        $"{ControlHints.Cap(KeyBindings.Label(GameAction.CameraBack))} {ControlHints.Cap(KeyBindings.Label(GameAction.CameraRight))}  이웃 분야</color>");
            RefreshCards();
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
            if (status != null && !_statusMoved)
            {
                _statusRect = (RectTransform)status.transform;
                _statusPos = _statusRect.anchoredPosition;
                _statusRect.anchoredPosition = new Vector2(_statusPos.x, NoticeBottomY); // 화면 맨 아래 띠로
                _statusMoved = true;
            }
            if (hint != null)
                targets.Add(hint.gameObject);
            var recipes = FindFirstObjectByType<RecipePanel>(FindObjectsInactive.Include);
            if (recipes != null && recipes.TrackerObject != null)
                targets.Add(recipes.TrackerObject);
            // 건설 칸 등에 마우스가 올라간 채로 열면 그 칸이 숨겨져 "마우스 나감"이 오지 않아 툴팁이 화면 위에 남음 (③-나 확인 2026-11-30) → 열 때 닫음 (열린 뒤 자원 창 툴팁은 그대로 뜸)
            foreach (var tip in FindObjectsByType<TooltipView>(FindObjectsSortMode.None))
                tip.Hide();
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
            if (_statusMoved && _statusRect != null)
                _statusRect.anchoredPosition = _statusPos;
            _statusMoved = false;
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
            if (_c?.Sim != null)
                _c.Sim.Research.Completed -= HandleCompleted;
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
