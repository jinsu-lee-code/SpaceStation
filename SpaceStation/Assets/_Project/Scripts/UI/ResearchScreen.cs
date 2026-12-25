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
    /// 연구 화면 ④ 탭 오가기 규칙 (사용자 결정 Q2: T 하나에 탭 둘 + 레시피 더블클릭으로도 합성 탭 그 항목으로). 순수 (시험: ResearchRecipeTests).
    /// - T (연구) · K (합성) = 그 탭 (그 탭이 열려 있으면 닫기), Backspace = 합성 탭에서만 연구 탭으로
    /// - 합성 탭으로 갈 때 고를 레시피 = 더블클릭한 레시피, 아니면 (K) 고른 레시피 노드, 둘 다 없으면 합성 창이 고른 그대로 (null)
    /// - 연구 탭으로 돌아올 때 고를 레시피 노드 = 합성 탭에서 고른 레시피가 지금 분야 것이면 그것, 아니면 떠날 때 골라 둔 것 (분야는 그대로)
    /// </summary>
    public static class ResearchScreenNav
    {
        public enum Key
        {
            /// <summary>T · [연구] 탭 머리.</summary>
            Research,
            /// <summary>K · [합성] 탭 머리 · [관리] 메뉴 합성 칸.</summary>
            Recipes,
            /// <summary>Backspace · 합성 창의 [← 연구].</summary>
            Back,
        }

        /// <summary>누른 뒤 탭 (null = 닫힘). open = 지금 열려 있는지, tab = 지금 탭.</summary>
        public static ResearchScreenTab? Next(bool open, ResearchScreenTab tab, Key key)
        {
            if (!open)
                return key == Key.Research ? ResearchScreenTab.Research : key == Key.Recipes ? ResearchScreenTab.Synthesis : (ResearchScreenTab?)null;
            switch (key)
            {
                case Key.Research: return tab == ResearchScreenTab.Research ? (ResearchScreenTab?)null : ResearchScreenTab.Research;
                case Key.Recipes: return tab == ResearchScreenTab.Synthesis ? (ResearchScreenTab?)null : ResearchScreenTab.Synthesis;
                default: return ResearchScreenTab.Research; // Backspace: 합성 탭 → 연구 탭, 연구 탭 = 그대로
            }
        }

        /// <summary>합성 탭으로 갈 때 고를 레시피 (null = 합성 창이 고른 그대로).</summary>
        public static RecipeData SynthesisPick(RecipeData doubleClicked, RecipeData pinned) => doubleClicked != null ? doubleClicked : pinned;

        /// <summary>연구 탭으로 돌아올 때 고를 레시피 노드 (null = 없음).</summary>
        public static RecipeData ReturnPin(RecipeData synthesisSelected, RecipeData leftWith, ResearchCategory center)
            => synthesisSelected != null && synthesisSelected.ResearchCategory == center ? synthesisSelected : leftWith;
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
    ///   ④ 줄기 오른쪽 = 레시피 가지 (네모, <see cref="ResearchRecipeBranch"/>): 클릭 = 고정 카드 ([해금 연구 시작] · [취소] · [합성 탭]), 더블클릭 · 고른 레시피에서 K = [합성] 탭 그 항목.
    ///   [합성] 탭 = 합성 창 (<see cref="RecipePanel"/>) 내용을 그대로 붙임 (<see cref="RecipePanel.Dock"/>, 자리 = <see cref="ResearchTreeLayout.SynthesisDock"/>),
    ///   T · [연구] 탭 · Backspace · [← 연구] = 연구 탭 같은 분야 (합성 탭에서 고른 레시피가 이 분야 것이면 그 네모를 고른 채, <see cref="ResearchScreenNav"/>).
    ///   ⑤ 왼쪽 위 = 판 전용 줄 끼움 자리 (<see cref="ITopLeftRow"/>, partial <see cref="CreateTopLeftRow"/> — 타이쿤 = 해금 줄, main = 비어 있음 · 지금과 같은 화면):
    ///   자리 = <see cref="ResearchTreeLayout.StackTopRow"/>, 펼친 목록이 내려오면 조기 경보 배너 칸이 그 아래로 (<see cref="RowBottomNow"/>), 칩에 마우스 = 막는 노드 숨쉬기
    ///   (<see cref="ResearchTreeLayer.SetMarkedRule"/>), Esc = 고정 카드 → 펼친 줄 → 화면 닫기, 줄이 띄운 창 (해금 고르기)은 화면을 닫지 않고 위에 뜸.
    ///   ⑥ 줄기 ↔ 이웃 선 가운데 = 다리 마름모 (<see cref="ResearchBridgeView"/>): 클릭 = 고정 카드 ([N차 연구 시작] · [취소], 빈 다리 자리 = 안내만), Enter = 다음 단계 시작
    ///   (진행 중이면 두 번 = 취소), 완료 = 번쩍 + 정팔면체 모서리.
    ///   ⑧ 줄기 왼쪽 = 연계 가지 (방패, <see cref="ResearchLinkedBranch"/> · <see cref="ResearchLinkedView"/>): 클릭 = 고정 카드 ([연구 시작] · [취소]), Enter = 시작 (진행 중이면 두 번 = 취소),
    ///   완료 · 해 봄 (<see cref="ResearchExpansionSystem.LinkedCompleted"/> · <see cref="ResearchExpansionSystem.LinkedByExperience"/>) = 선을 따라 빛이 달려가 불이 들어옴 (이웃 분야면 그 노드가 번쩍).
    ///   ⑨ 왼쪽 아래 = 자동화 줄 (<see cref="AutomationRowView"/>, 화살표 칸 넷 — 늘 보임 · 분야를 돌려도 그대로, 자리 = <see cref="ResearchTreeLayout.AutomationRow"/>):
    ///   ① 정비 자동화 (마치기 전 = 레벨 노드 카드 [연구 시작], 마친 뒤 클릭 = 자동화 설정 카드 <see cref="AutomationSettingsCard"/> — 옛 창 설정 그대로 + 규칙 2 · 3 · 자동 수리)
    ///   → ② ~ ④ 자동화 줄 연계 연구 (연계 방패와 같은 카드 · [연구 시작] · [취소], Enter = 시작 · 진행 중이면 두 번 = 취소), 완료 = 그 칸이 번쩍.
    /// - 회전: 배치 하나 = 회전값 Q (<see cref="ResearchScreenRotation"/>), 옮기기 0.55초 (<see cref="ResearchScreenTurn"/>), ←↑→↓ · 카메라 이동 키 = 그쪽 이웃.
    ///   층 미끄러짐 (1-3): 지금 층 = 누른 쪽 반대로 그 방향 화면 크기의 40 % 미끄러지며 흐려짐, 새 층 = 누른 쪽에서 들어오며 밝아짐 (같은 진행값 · smoothstep)
    /// - 배경 움직임 (② 후속 2026-11-29): 하늘은 가만히 있어도 아주 느리게 떠돎 (<see cref="ResearchSkyBackdrop.Drift"/>, 하늘 카메라에만 — Q에는 섞지 않음),
    ///   돌 때만 하늘 바로 앞에 가까운 별 한 겹이 누른 쪽 반대로 빠르게 스쳐 감 (<see cref="ResearchTurnStars"/>)
    /// - 열린 동안 <see cref="HudWindows.FullScreen"/> = true (정거장 카메라 · 건설 · 선택 · 옮기기 멈춤, 일시정지 · 배속 키만 통과),
    ///   건설 바 · 조작 안내 줄 · 진행 추적기 · 고른 모듈 창 · 관리 메뉴는 숨기고, 경고 카드 줄 · 알림 줄 · 자원 창 · 배속 단추 · 사건 배너 · 조기 경보 배너는 이 화면 위에 보임
    ///   (HUD 캔버스 안에서 이 화면을 그것들 바로 앞 순서에 끼움 — 따로 캔버스 · sortingOrder를 쓰지 않아 일시정지 메뉴 · 결과 화면 · 경고 상자도 그대로 위).
    ///   조기 경보 배너는 열린 동안 탭 머리 왼쪽 빈 칸 (<see cref="NoticeColumn"/>)으로 비키고 정거장 위 "운석 예상" 표시는 숨음 (<see cref="EarlyWarningView"/>)
    /// - 열린 동안 시간: 설정 "연구 화면이 열린 동안" (<see cref="GameSettings.ResearchPause"/>, 기본 = 그대로 흐름), 우리가 멈춘 경우에만 닫을 때 되돌림
    /// - ⑩-1 연구 대기열 (2026-11-30, 학습 경로를 익힌 뒤): 고정 카드 셋째 단추 자리 = [대기열에 넣기] · [대기열에서 빼기] (지금 시작할 수 없을 때 Enter도), 노드 배지 = 차례,
    ///   ④ 학습 경로 칸 = 담은 수 / 칸 수 배지 · 카드 = 목록 + [대기열 비우기] (<see cref="ResearchQueueUi"/>). 새 칸 · 새 자리는 없음 (노드 · 카드 안).
    /// 씬에 놓지 않음: <see cref="ResearchPanel"/>이 처음 열 때 만든다 (⑪-4부터 연구를 여는 곳은 이 화면 하나 — 옛 연구 창 · 그 스위치는 지움).
    /// 공통 코드 (main): 판 전용 시스템을 부르지 않음.
    /// </summary>
    [DefaultExecutionOrder(-250)]
    public sealed partial class ResearchScreen : MonoBehaviour
    {
        /// <summary>
        /// ⑤ 왼쪽 위 줄 끼움 자리 (설계 1-1 "해금 줄 · tycoon만"): 판 전용 줄이 붙음 (partial <see cref="CreateTopLeftRow"/>). [연구] 탭에만 보임 · 화면에 고정 (층과 함께 미끄러지지 않음).
        /// 좌표 = 연구 화면 가운데 기준 (<see cref="ResearchTreeLayout"/>).
        /// </summary>
        public interface ITopLeftRow
        {
            /// <summary>화면 크기가 바뀜 (자리 = <see cref="ResearchTreeLayout.StackTopRow"/>).</summary>
            void Place(ResearchTreeLayout layout);
            /// <summary>0.25초마다 (글 · 모양은 바뀔 때만).</summary>
            void Refresh();
            /// <summary>프레임마다 (unscaled 시간 — 깜빡임 · 숨쉬기, 할당 없음).</summary>
            void Tick(float time);
            /// <summary>지금 보이는 줄 · 둘째 줄 (펼친 목록은 <see cref="Popup"/>) — 카드가 피함. 할당 없음.</summary>
            void AddRects(List<Rect> list);
            /// <summary>펼친 목록 칸 (접힘 = 너비 0) — 카드가 피함. 자리가 없는 낮은 화면 (UI 130 %)에서 카드가 뜨면 화면이 목록을 접음 (<see cref="Collapse"/>).</summary>
            Rect Popup { get; }
            /// <summary>지금 가장 아래 끝 (가운데 기준 y) — 조기 경보 배너 칸이 그 아래로.</summary>
            float Bottom { get; }
            /// <summary>마우스가 올라간 칩의 규칙 (없으면 None) — 지금 층에서 그 규칙이 막는 노드 윤곽이 숨쉼.</summary>
            StationRule Marked { get; }
            /// <summary>Esc: 펼친 목록을 접음 (접을 것이 없으면 false — 그때는 화면이 닫힘).</summary>
            bool Collapse();
            /// <summary>화면이 열림 · 닫힘 (접고 마우스 상태를 비움).</summary>
            void Reset();
            /// <summary>이 줄이 띄운 창이 화면 위에 떠 있음 (그동안 화면은 키를 받지 않음 — Esc는 그 창 몫).</summary>
            bool Covering { get; }
            /// <summary>이 창이 열려도 화면을 닫지 않음 (줄의 [고르기] 창 — 화면 위에 뜸).</summary>
            bool KeepsOpen(object window);
        }

        /// <summary>⑤ 판 전용 왼쪽 위 줄을 만듦 (타이쿤 = ResearchScreen.Tycoon.cs, 없으면 줄 없음).</summary>
        partial void CreateTopLeftRow(ref ITopLeftRow row);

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
            /// <summary>④ [합성] 탭에 붙일 합성 창 (null = 레시피 없는 장면 → 안내 한 장).</summary>
            public RecipePanel Recipes;
        }

        private const float RefreshSeconds = 0.25f;
        private const float TabsTop = -ResearchTreeLayout.TabsTop;  // 경고 카드 줄 (WarningCards.BarY -124, 높이 40) 아래
        private const float TabWidth = 190f, TabHeight = ResearchTreeLayout.TabHeight;
        private const float DimAlpha = 0.35f;
        private static readonly Vector2 DimSize = new Vector2(1040f, 900f);
        private const float BracketInset = 14f;
        private const float NoticeMargin = 44f;      // 알림 칸 왼쪽 = 화면 왼쪽 끝에서 (모서리 꺾쇠 안)
        /// <summary>알림 칸 오른쪽 = 탭 머리 왼쪽 끝에서 (⑤ 왼쪽 위 줄도 이 안에서 끝남).</summary>
        public const float NoticeGap = 24f;
        /// <summary>⑤ 왼쪽 위 줄 아래 끝 ↔ 알림 칸 위 끝 (줄이 탭 머리 높이보다 내려왔을 때).</summary>
        public const float RowNoticeGap = 8f;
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
        private ITopLeftRow _row;          // ⑤ 왼쪽 위 판 전용 줄 (타이쿤 = 해금 줄, main = null)
        private AutomationRowView _autoRow;        // ⑨ 왼쪽 아래 자동화 줄 (공통)
        private AutomationSettingsCard _autoCard;  // ⑨ ① 칸 고정 카드 = 정비 자동화 설정
        private ResearchNodeCard _hoverCard, _pinnedCard;
        private int _pinned, _hovered;
        private bool _usePoint;      // 고정 카드의 연구 포인트 할인 (옛 창처럼 화면을 닫아도 남음)
        private bool _cancelArmed;   // Enter 한 번 = 취소 확인, 한 번 더 = 취소
        private ResearchTreeLayout _layout;
        private bool _hasLayout;
        private Vector2 _layoutSize;
        private readonly List<Rect> _avoid = new List<Rect>(24);
        private readonly List<Rect> _extra = new List<Rect>(12);
        private readonly List<ModuleData> _slotModules = new List<ModuleData>(6);
        private RecipeData _returnPin; // ④ 합성 탭으로 떠날 때 고른 레시피 (돌아오면 다시 고름)

        // [합성] 탭
        private RectTransform _synthesisPage, _synthesisPlaceholder;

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
        // 알림 = HUD 알림 카드 (<see cref="HudNotices"/>, 평소 · 연구 화면 같은 카드 — 2026-11-30 사용자). 열린 동안 카드 바닥만 정함 (오른쪽 이웃 노드 위).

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

        /// <summary>
        /// ⑤ 위와 같고, 왼쪽 위 줄 (펼친 목록 포함) 아래 끝 rowBottom (캔버스 위 끝 기준 y, 음수 · 0 = 줄 없음)이 탭 머리 위 끝보다 내려오면 칸 위 끝 = 그 아래 - <see cref="RowNoticeGap"/>.
        /// 접힌 줄은 탭 머리보다 위 (경고 카드 줄 위)라 칸은 제자리.
        /// </summary>
        public static void NoticeColumn(float canvasWidth, float rowBottom, out float left, out float right, out float top)
        {
            NoticeColumn(canvasWidth, out left, out right, out top);
            if (rowBottom < 0f)
                top = Mathf.Min(top, rowBottom - RowNoticeGap);
        }

        /// <summary>⑤ 지금 열린 연구 화면 [연구] 탭의 왼쪽 위 줄 아래 끝 (캔버스 위 끝 기준 y) — 없음 · 닫힘 · [합성] 탭 = 0. 조기 경보 배너가 읽음.</summary>
        public static float RowBottomNow
        {
            get
            {
                var s = Instance;
                if (s == null || !s._open || s._tab != ResearchScreenTab.Research || s._row == null || s._root == null)
                    return 0f;
                return Mathf.Min(0f, s._row.Bottom - s._root.rect.height * 0.5f);
            }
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

        /// <summary>지금 화면 자리 (④ 레시피 · ⑥ 다리 · ⑧ 연계 가지가 줄기 노드 자리를 읽음, 연계 가지 = <see cref="ResearchTreeLayout.FitLinkedRow"/>).</summary>
        public ResearchTreeLayout Layout => _layout;

        /// <summary>지금 보이는 층 (돌 때는 들어오는 층).</summary>
        public ResearchTreeLayer Front => _front;

        /// <summary>정팔면체 모형 (③-나).</summary>
        public ResearchOctaModel Octa => _octa;

        /// <summary>연구 칩 줄 (③-나).</summary>
        public ResearchChipRow Chips => _chips;

        /// <summary>⑨ 자동화 줄.</summary>
        public AutomationRowView AutomationRow => _autoRow;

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

        /// <summary>그 탭이 열린 화면이면 닫고, 다른 탭이 열려 있으면 그 탭으로, 닫혀 있으면 그 탭으로 엶 (T · K, <see cref="ResearchScreenNav"/>).</summary>
        public void Toggle(ResearchScreenTab tab) => Navigate(tab == ResearchScreenTab.Research ? ResearchScreenNav.Key.Research : ResearchScreenNav.Key.Recipes);

        private RecipeData _synthesisPick; // ④ 합성 탭에 들어가며 고를 레시피 (한 번 쓰고 비움)

        /// <summary>④ 탭 오가기 (T · K · Backspace · 더블클릭): 다음 탭은 <see cref="ResearchScreenNav.Next"/>, 합성 탭으로 가면 고른 레시피 · 더블클릭한 레시피를 그 항목으로.</summary>
        private void Navigate(ResearchScreenNav.Key key, RecipeData doubleClicked = null)
        {
            var next = ResearchScreenNav.Next(_open, _tab, key);
            if (next == null)
            {
                if (_open)
                    Close();
                return;
            }
            if (next.Value == ResearchScreenTab.Synthesis)
                _synthesisPick = ResearchScreenNav.SynthesisPick(doubleClicked, _open && _tab == ResearchScreenTab.Research ? PinnedRecipe() : null);
            Open(next.Value);
        }

        /// <summary>고정 카드가 보고 있는 레시피 (공개 전 = 없음 — 합성 창 목록에 없는 레시피).</summary>
        private RecipeData PinnedRecipe()
        {
            if (!ResearchTreeLayer.IsRecipe(_pinned))
                return null;
            var node = _front.Model.Recipes.Node(ResearchTreeLayer.RecipeIndex(_pinned));
            return node != null && node.State != RecipeNodeState.Hidden ? node.Recipe : null;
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
            HudWindows.NotifyOpened(this); // 다른 창 (합성 · 주민 …)은 닫힘
            _open = true;
            HudWindows.FullScreen = true;
            _group.blocksRaycasts = true;
            _group.interactable = true;
            HideHud();
            _turn.Reset(ResearchScreenRotation.ParseView(PlayerPrefs.GetString(ResearchScreenRotation.ViewKey, ""), _turn.Octahedron));
            ResetCards();
            _row?.Reset(); // ⑤ 접힌 채로 열림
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
            _c.Recipes?.Undock(); // ④ 합성 창을 제자리로 (닫힌 채)
            _returnPin = null;
            _synthesisPick = null;
            _sky.Hide();
            _stars.Hide();
            if (_octa != null) // 장면을 내릴 때는 먼저 없어졌을 수 있음
                _octa.SetShown(false);
            ResetCards();
            _row?.Reset();
            HudNotices.BottomOverride = null; // 알림 카드 바닥 = 평소 자리
            RestoreHud();
            _tween.Hide();
            _pause.Close(resume: _c.Clock == null || !_c.Clock.InputLocked);
            if (sound)
                AudioService.TryPlay(l => l.UiClose);
        }

        /// <summary>다른 창이 열리면 소리 없이 닫힘 (여는 소리만 나게). ⑤ 왼쪽 위 줄이 띄우는 창 (해금 고르기)은 화면 위에 뜨므로 그대로.</summary>
        private void HandleWindowOpened(object window)
        {
            if (!ReferenceEquals(window, this) && (_row == null || !_row.KeepsOpen(window)))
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
            var from = _tab;
            RecipeData returnPin = null;
            if (tab == ResearchScreenTab.Synthesis && changed && _open)
                _returnPin = PinnedRecipe(); // 돌아오면 다시 고름
            if (tab == ResearchScreenTab.Research && from == ResearchScreenTab.Synthesis && _open)
                returnPin = ResearchScreenNav.ReturnPin(_c.Recipes != null && _c.Recipes.Docked ? _c.Recipes.Selected : null, _returnPin, _turn.Layout.Center);
            _tab = tab;
            if (tab == ResearchScreenTab.Synthesis && _open)
                DockRecipes();
            else
                _c.Recipes?.Undock(); // 페이지를 끄기 전에 (꺼진 페이지 아래에서는 제자리로 바로 못 감)
            _researchPage.gameObject.SetActive(tab == ResearchScreenTab.Research);
            _synthesisPage.gameObject.SetActive(tab == ResearchScreenTab.Synthesis);
            if (tab != ResearchScreenTab.Research)
            {
                ResetCards();
                _row?.Reset(); // ⑤ 페이지가 꺼지면 마우스 나감이 오지 않음 → 접고 비움
            }
            RefreshTabs();
            if (returnPin != null && changed)
            {
                _returnPin = null;
                RefreshResearch(); // 모델을 지금 분야로 채운 뒤 그 네모를 고름
                int index = _front.Model.Recipes.IndexOf(returnPin);
                if (index >= 0)
                    Pin(ResearchTreeLayer.RecipeKey + index, sound: false);
            }
            if (sound && changed)
                AudioService.TryPlay(l => l.UiTab);
        }

        /// <summary>④ [합성] 탭: 합성 창 내용을 붙임 (없으면 안내 한 장), 들어가며 고를 레시피가 있으면 그 항목을 고름.</summary>
        private void DockRecipes()
        {
            var recipes = _c.Recipes;
            bool wasDocked = recipes != null && recipes.Docked;
            bool docked = recipes != null && recipes.Dock(_synthesisPage,
                leave: () => Close(sound: false),                       // [위치 지정] = 화면을 닫고 위치 지정
                back: () => Navigate(ResearchScreenNav.Key.Back));      // [← 연구]
            _synthesisPlaceholder.gameObject.SetActive(!docked);
            if (docked)
            {
                if (!wasDocked)
                    _dockPlaced = false; // 새로 붙임 = 자리를 꼭 다시
                PlaceDock();
                if (_synthesisPick != null)
                    recipes.ShowRecipe(_synthesisPick);
            }
            _synthesisPick = null;
        }

        /// <summary>붙인 합성 창 자리 · 배율 (화면 크기 · 자원 창에 맞춤).</summary>
        private void PlaceDock()
        {
            if (!_hasLayout || _c.Recipes == null || !_c.Recipes.Docked)
                return;
            if (!TryResourceRect(out var resource))
                resource = default;
            _layout.SynthesisDock(RecipePanel.WindowSize, resource, out var center, out float scale);
            if (_dockPlaced && (center - _dockCenter).sqrMagnitude < 0.25f && Mathf.Abs(scale - _dockScale) < 1e-3f)
                return; // 같은 자리 (자원 창 높이가 바뀔 때만 다시)
            _dockPlaced = true;
            _dockCenter = center;
            _dockScale = scale;
            _c.Recipes.PlaceDocked(center, scale);
        }

        private bool _dockPlaced;
        private Vector2 _dockCenter;
        private float _dockScale;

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
            if (_c.Sim.ResearchExpansion != null)
            {
                _c.Sim.ResearchExpansion.RecipeUnlocked += HandleRecipeUnlocked;
                _c.Sim.ResearchExpansion.BridgeCompleted += HandleBridgeCompleted;
                _c.Sim.ResearchExpansion.LinkedCompleted += HandleLinkedCompleted;     // ⑧ 연계 연구 완료 · 해 봄 (해 봄은 이것 바로 뒤에 LinkedByExperience도 옴)
                _c.Sim.ResearchExpansion.LinkedByExperience += HandleLinkedByExperience;
            }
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
            _synthesisTabButton = TabButton(-x, () =>
            {
                if (_tab == ResearchScreenTab.Research)
                    _synthesisPick = PinnedRecipe(); // ④ 고른 레시피 노드가 있으면 K처럼 그 항목으로
                SetTab(ResearchScreenTab.Synthesis, sound: true);
            }, out _synthesisTabLabel);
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
                // ④ 레시피 네모: 올림 = 안내 카드, 클릭 = 고정 카드, 더블클릭 = [합성] 탭 그 항목
                RecipeEnter = index => HoverNode(ResearchTreeLayer.RecipeKey + index),
                RecipeExit = index => UnhoverNode(ResearchTreeLayer.RecipeKey + index),
                RecipeClick = index => ClickNode(ResearchTreeLayer.RecipeKey + index),
                RecipeDoubleClick = DoubleClickRecipe,
                // ⑥ 다리 마름모: 올림 = 안내 카드, 클릭 = 고정 카드 ([N차 연구 시작] · [취소], 빈자리 = 안내만)
                BridgeEnter = side => HoverNode(ResearchTreeLayer.BridgeKeyOf(side)),
                BridgeExit = side => UnhoverNode(ResearchTreeLayer.BridgeKeyOf(side)),
                BridgeClick = side => ClickNode(ResearchTreeLayer.BridgeKeyOf(side)),
                // ⑧ 연계 방패: 올림 = 안내 카드, 클릭 = 고정 카드 ([연구 시작] · [취소])
                LinkedEnter = index => HoverNode(ResearchTreeLayer.LinkedKey + index),
                LinkedExit = index => UnhoverNode(ResearchTreeLayer.LinkedKey + index),
                LinkedClick = index => ClickNode(ResearchTreeLayer.LinkedKey + index),
            };
            _back = ResearchTreeLayer.Create(_c.Ui, _researchPage, "LayerB", hooks);
            _front = ResearchTreeLayer.Create(_c.Ui, _researchPage, "LayerA", hooks);
            _back.SetVisible(false);

            // ③-나: 층 앞 (미끄러지는 층이 모형 · 칩 밑으로 지나감) · 카드 뒤
            _octa = ResearchOctaModel.Create(_c.Ui, _researchPage, PressCategory, ResearchOctahedron.Default);
            _chips = ResearchChipRow.Create(_c.Ui, _researchPage);
            ITopLeftRow row = null;
            CreateTopLeftRow(ref row); // ⑤ 판 전용 왼쪽 위 줄 (층 앞 · 카드 뒤, 없으면 null)
            _row = row;
            // ⑨ 왼쪽 아래 자동화 줄 (층 앞 · 카드 뒤 — 화면에 고정): 올림 = 안내 카드, 클릭 = 고정 카드 (① 완료 = 자동화 설정)
            _autoRow = AutomationRowView.Create(_c.Ui, _researchPage,
                index => HoverNode(AutomationRowView.Key + index),
                index => UnhoverNode(AutomationRowView.Key + index),
                index => ClickNode(AutomationRowView.Key + index));

            // 왼쪽 아래 키 안내 한 줄 (키 모양 칸 + 한 단어, H8)
            _hint = _c.Ui.Label(_researchPage, "", 17f, TextAlignmentOptions.MidlineLeft);
            var hrt = _hint.rectTransform;
            hrt.anchorMin = hrt.anchorMax = hrt.pivot = Vector2.zero;
            hrt.anchoredPosition = ResearchTreeLayout.HintInset;
            hrt.sizeDelta = ResearchTreeLayout.HintSize;
            _hint.enableAutoSizing = true; // 좁은 화면 (4:3)에서도 한 줄
            _hint.fontSizeMin = 13f;
            _hint.fontSizeMax = 17f;
            TextBacking.Attach(_hint, pad: new Vector2(12f, 6f), sprite: _c.Ui.ButtonSprite, keycaps: true); // 2026-11-30 C안: 진한 판 + 밝은 키 칸

            _pinnedCard = ResearchNodeCard.Create(_c.Ui, _researchPage, pinned: true, StartPinned, CancelPinned, TogglePoint, QueuePinned); // ⑩-1 대기열 단추
            _autoCard = AutomationSettingsCard.Create(_c.Ui, _researchPage, _c.Sim); // ⑨ 고정 카드와 같은 자리 (둘 중 하나만)
            _hoverCard = ResearchNodeCard.Create(_c.Ui, _researchPage, pinned: false);
        }

        /// <summary>[합성] 탭 (④): 합성 창 내용이 붙는 자리 + 붙일 것이 없을 때 (레시피 없는 장면) 안내 한 장.</summary>
        private void BuildSynthesisPage()
        {
            _synthesisPage = HoloUi.Rect("SynthesisPage", _root);
            HoloUi.Stretch(_synthesisPage);
            var card = HoloUi.Rect("Placeholder", _synthesisPage);
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
            card.anchoredPosition = new Vector2(0f, 10f);
            card.sizeDelta = new Vector2(620f, 200f);
            _c.Ui.Panel(card.gameObject, new Color(0.03f, 0.07f, 0.11f, 0.85f), HudTheme.AccentDim);
            _synthesisPlaceholder = card;

            var title = _c.Ui.Label(card, $"{HudTheme.Icon("module")} <b>합성</b>", 30f, TextAlignmentOptions.Center);
            HoloUi.Place(title.rectTransform, new Vector2(0f, -28f), new Vector2(620f, 44f));
            HoloUi.Glow(title, 0.45f);
            var body = _c.Ui.Label(card, $"<color={HudText.Muted}>이 판에는 합성 레시피가 없습니다</color>", 17f, TextAlignmentOptions.Center, wrap: true);
            HoloUi.Place(body.rectTransform, new Vector2(40f, -96f), new Vector2(540f, 60f));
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
            bool covered = _row != null && _row.Covering; // ⑤ 줄이 띄운 창 (해금 고르기)이 위에 떠 있음 — 키 (Esc 포함)는 그 창 몫
            if (keyboard != null && !InputGate.WindowKeysBlocked && !covered) // 패드 바로가기: 1인칭 내부에서 띄운 동안도 Esc · 돌리기 · 숫자
            {
                if (keyboard.escapeKey.wasPressedThisFrame && !InputGate.EscapeConsumedThisFrame)
                {
                    InputGate.ConsumeEscape(); // 일시정지 메뉴 · 선택 해제보다 먼저
                    if (_pinned > 0)
                        Unpin(sound: true); // 고정 카드가 있으면 카드만
                    else if (_row != null && _row.Collapse())
                        AudioService.TryPlay(l => l.UiClose); // ⑤ 그다음 펼친 왼쪽 위 줄
                    else
                        Close();
                    return;
                }
                if (_tab == ResearchScreenTab.Synthesis && keyboard.backspaceKey.wasPressedThisFrame)
                {
                    Navigate(ResearchScreenNav.Key.Back); // ④ 합성 탭 → 연구 탭 같은 분야 (고른 레시피 노드)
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
            if (_row != null && _tab == ResearchScreenTab.Research)
            {
                _row.Tick(now);
                _front.SetMarkedRule(_turn.Turning ? StationRule.None : _row.Marked); // ⑤ 칩이 막는 노드 숨쉬기 (지금 층만)
                _back.SetMarkedRule(StationRule.None);
            }
            _front.Tick(now, dt);
            if (_back.Visible)
                _back.Tick(now, dt);
            if (_tab == ResearchScreenTab.Research)
                _autoRow.Tick(now); // ⑨ 돌 때도 그대로 (화면에 고정)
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
            PlaceNotices();
        }

        /// <summary>HUD 알림 카드 바닥 (열린 동안): 오른쪽 이웃 노드 위 끝 + 12보다 내려가지 않음 (넘치면 보이는 카드 수를 줄임). 판 좌표 = 화면 가운데 기준 (HUD 알림 판과 같음).</summary>
        private void PlaceNotices()
        {
            if (TryResourceRect(out var resource) && _hasLayout)
                HudNotices.BottomOverride = _layout.RightNeighborY(resource.yMin) + ResearchTreeLayout.NeighborRadius + 12f;
            else
                HudNotices.BottomOverride = null;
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
            _row?.Place(_layout);
            _autoRow.Place(_layout); // ⑨
            _dockPlaced = false;
            PlaceDock(); // ④ [합성] 탭 합성 창
        }

        /// <summary>
        /// 오른쪽 이웃 노드가 자원 창 (줄 수에 따라 길어짐)과 겹치면 그 아래로 비킴 (연결선도 따라감).
        /// ④ 레시피 가지 줄 · [합성] 탭 합성 창도 실제 자원 창 자리를 피함 (바뀔 때만 다시 놓음).
        /// </summary>
        private void AvoidResourcePanel()
        {
            if (!_hasLayout)
                return;
            float y = _layout.MidY;
            bool has = TryResourceRect(out var rect);
            if (has)
                y = _layout.RightNeighborY(rect.yMin);
            _front.SetRightY(y);
            _back.SetRightY(y);
            _front.SetAvoid(has ? rect : default);
            _back.SetAvoid(has ? rect : default);
            if (_tab == ResearchScreenTab.Synthesis)
                PlaceDock();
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
            bool auto = AutomationRowView.IsKey(level); // ⑨ 자동화 칸은 층이 아니라 줄이 그림
            _front.SetHover(auto ? 0 : level);
            _autoRow.SetHover(auto ? AutomationRowView.IndexOf(level) : -1);
            AudioService.TryPlay(l => l.UiHover);
            RefreshCards();
        }

        private void UnhoverNode(int level)
        {
            if (_hovered != level)
                return;
            _hovered = 0;
            _front.SetHover(0);
            _autoRow.SetHover(-1);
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

        /// <param name="key">레벨 1 ~ 8 또는 ④ 레시피 <see cref="ResearchTreeLayer.RecipeKey"/> + 번호</param>
        private void Pin(int key, bool sound)
        {
            if (!ValidKey(key))
                return;
            if (sound)
                AudioService.TryPlay(l => l.UiClick);
            _pinned = key;
            _cancelArmed = false;
            bool auto = AutomationRowView.IsKey(key);
            _front.SetSelected(auto ? 0 : key);
            _autoRow.SetSelected(auto ? AutomationRowView.IndexOf(key) : -1);
            RefreshCards();
        }

        private bool ValidKey(int key)
            => AutomationRowView.IsKey(key) ? _autoRow != null && _autoRow.Visible && AutoCellAt(key) != null // ⑨ 자동화 칸
               : ResearchTreeLayer.IsBridge(key)
               || (ResearchTreeLayer.IsLinked(key) ? ResearchTreeLayer.LinkedIndex(key) < _front.LinkedCount
                   : ResearchTreeLayer.IsRecipe(key) ? ResearchTreeLayer.RecipeIndex(key) < _front.RecipeCount : key >= 1 && key <= ResearchTreeModel.Levels);

        /// <summary>⑨ 그 노드 번호의 자동화 칸 (그 밖 = null).</summary>
        private ResearchAutomationCell AutoCellAt(int key)
            => AutomationRowView.IsKey(key) && _autoRow != null ? _autoRow.Model.Cell(AutomationRowView.IndexOf(key)) : null;

        /// <summary>⑧ 그 노드 번호의 연계 방패 (그 밖 = null).</summary>
        private ResearchLinkedNode LinkedNodeAt(int key)
            => ResearchTreeLayer.IsLinked(key) ? _front.Model.Linked.Node(ResearchTreeLayer.LinkedIndex(key)) : null;

        /// <summary>④ 그 노드 번호의 레시피 네모 (레벨 노드 · 없음 = null).</summary>
        private ResearchRecipeNode RecipeNodeAt(int key)
            => ResearchTreeLayer.IsRecipe(key) ? _front.Model.Recipes.Node(ResearchTreeLayer.RecipeIndex(key)) : null;

        /// <summary>⑥ 그 노드 번호의 다리 자리 (그 밖 = null).</summary>
        private ResearchBridgeNode BridgeNodeAt(int key)
            => ResearchTreeLayer.IsBridge(key) ? _front.Model.Bridges.Node(ResearchTreeLayer.BridgeSide(key)) : null;

        /// <summary>④ 레시피 네모 더블클릭: 고른 채 [합성] 탭 그 항목으로 (공개 전 레시피는 합성 창 목록에 없어 고르기만).</summary>
        private void DoubleClickRecipe(int index)
        {
            if (!_open || _turn.Turning)
                return;
            var node = _front.Model.Recipes.Node(index);
            if (node == null)
                return;
            if (_pinned != ResearchTreeLayer.RecipeKey + index)
                Pin(ResearchTreeLayer.RecipeKey + index, sound: false); // 첫 클릭이 놓았으면 다시 고름
            if (node.State == RecipeNodeState.Hidden)
                return;
            Navigate(ResearchScreenNav.Key.Recipes, node.Recipe);
        }

        private void Unpin(bool sound)
        {
            if (_pinned == 0)
                return;
            _pinned = 0;
            _cancelArmed = false;
            _front.SetSelected(0);
            _autoRow.SetSelected(-1);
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
            _autoCard?.Show(false);
            _autoRow?.SetHover(-1);
            _autoRow?.SetSelected(-1);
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
            if (ResearchTreeLayer.IsRecipe(_pinned))
            {
                PressEnterRecipe(RecipeNodeAt(_pinned));
                return;
            }
            if (ResearchTreeLayer.IsBridge(_pinned))
            {
                PressEnterBridge(BridgeNodeAt(_pinned));
                return;
            }
            if (ResearchTreeLayer.IsLinked(_pinned))
            {
                PressEnterLinked(LinkedNodeAt(_pinned));
                return;
            }
            if (AutomationRowView.IsKey(_pinned))
            {
                PressEnterAutomation(AutoCellAt(_pinned));
                return;
            }
            var node = model.Node(_pinned);
            bool running = node != null && _pinned == model.NextLevel && (node.State == ResearchNodeState.Researching || node.State == ResearchNodeState.Paused);
            if (!running && TryEnterQueue())
                return; // ⑩-1 지금 시작할 수 없으면 Enter = 대기열 단추 (뒤 레벨도)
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

        /// <summary>④ 레시피 고정 카드에서 Enter: 해금 연구 시작 · 진행 중이면 취소 확인 → 한 번 더 = 취소 (레벨 노드와 같은 손버릇).</summary>
        private void PressEnterRecipe(ResearchRecipeNode node)
        {
            if (node == null || node.State == RecipeNodeState.Hidden || node.State == RecipeNodeState.Unlocked)
            {
                AudioService.TryPlay(l => l.UiError);
                return;
            }
            if (node.State == RecipeNodeState.Researching || node.State == RecipeNodeState.Paused)
            {
                if (_cancelArmed)
                    CancelPinned();
                else
                {
                    _cancelArmed = true;
                    AudioService.TryPlay(l => l.UiTab);
                    RefreshCards();
                }
                return;
            }
            StartPinned();
        }

        /// <summary>⑥ 다리 고정 카드에서 Enter: 다음 단계 시작 · 진행 중이면 취소 확인 → 한 번 더 = 취소 (레벨 노드와 같은 손버릇). 빈자리 · 다 마침 = 오류 소리.</summary>
        private void PressEnterBridge(ResearchBridgeNode node)
        {
            if (node == null || node.IsEmpty)
            {
                AudioService.TryPlay(l => l.UiError);
                return;
            }
            if (node.Running != null)
            {
                if (_cancelArmed)
                    CancelPinned();
                else
                {
                    _cancelArmed = true;
                    AudioService.TryPlay(l => l.UiTab);
                    RefreshCards();
                }
                return;
            }
            if (TryEnterQueue())
                return; // ⑩-1
            if (node.Next == null)
            {
                AudioService.TryPlay(l => l.UiError);
                return;
            }
            StartPinned();
        }

        /// <summary>
        /// ⑧ 연계 고정 카드에서 Enter: 연구 시작 (못 하면 오류 소리 — 레시피 그림자와 같이) · 진행 중이면 취소 확인 → 한 번 더 = 취소.
        /// 준비 중 · 끝남 · 해 봐서 무료로 켜지기를 기다림 = 오류 소리.
        /// </summary>
        private void PressEnterLinked(ResearchLinkedNode node)
        {
            if (node == null)
            {
                AudioService.TryPlay(l => l.UiError);
                return;
            }
            if (node.State == LinkedNodeState.Researching || node.State == LinkedNodeState.Paused)
            {
                if (_cancelArmed)
                    CancelPinned();
                else
                {
                    _cancelArmed = true;
                    AudioService.TryPlay(l => l.UiTab);
                    RefreshCards();
                }
                return;
            }
            if (TryEnterQueue())
                return; // ⑩-1
            if (!ResearchNodeCard.LinkedCanAsk(node.State))
            {
                AudioService.TryPlay(l => l.UiError);
                return;
            }
            StartPinned();
        }

        /// <summary>
        /// ⑨ 자동화 칸 고정 카드에서 Enter: ① = 정비 자동화 연구 시작 · 진행 중이면 취소 확인 → 한 번 더 = 취소 (마친 뒤 = 설정 카드라 Enter로 할 것 없음 → 오류 소리),
        /// ② ~ ④ = 연계 방패와 같음, 빈자리 = 오류 소리.
        /// </summary>
        private void PressEnterAutomation(ResearchAutomationCell cell)
        {
            if (cell == null || cell.Kind == AutomationCellKind.Empty)
            {
                AudioService.TryPlay(l => l.UiError);
                return;
            }
            if (cell.Kind == AutomationCellKind.Linked)
            {
                PressEnterLinked(cell.Linked);
                return;
            }
            var node = cell.Level;
            if (node.State == ResearchNodeState.Lit)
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
                    _cancelArmed = true;
                    AudioService.TryPlay(l => l.UiTab);
                    RefreshCards();
                }
                return;
            }
            if (TryEnterQueue())
                return; // ⑩-1
            StartPinned();
        }

        /// <summary>⑨ 자동화 줄을 지금 상태로 다시 채우고 카드도 (시작 · 취소 · 완료 직후 — 0.25초를 기다리지 않음).</summary>
        private void RefreshAutomation()
        {
            _autoRow.Refresh(_c.Sim, _usePoint);
            RefreshCards();
        }

        private void StartPinned()
        {
            var auto = AutoCellAt(_pinned);
            if (auto != null) // ⑨ 자동화 칸: ① = 옛 창 "연구 시작"과 같음, ② ~ ④ = 연계 방패와 같음
            {
                if (auto.Kind == AutomationCellKind.Linked)
                    ResearchActions.StartLinked(_c.Sim, auto.Linked.Linked);
                else if (auto.Kind == AutomationCellKind.Research && _autoRow.Model.Model.Data != null && !auto.Lit)
                    ResearchActions.Start(_c.Sim, _autoRow.Model.Model.Data, _usePoint);
                _cancelArmed = false;
                RefreshAutomation();
                return;
            }
            var recipe = RecipeNodeAt(_pinned);
            if (recipe != null)
            {
                ResearchActions.StartRecipe(_c.Sim, recipe.Recipe); // ④ 합성 창 "해금 연구 시작"과 같음 (비용 · 포인트 · 슬롯 · 소리)
                _cancelArmed = false;
                RefreshResearch();
                return;
            }
            var bridge = BridgeNodeAt(_pinned);
            if (bridge != null)
            {
                if (bridge.Bridge != null)
                    ResearchActions.StartBridge(_c.Sim, bridge.Bridge); // ⑥ 다음 단계 (시작 비용 1회 · 연구 포인트 없음 · 일반 연구소 슬롯)
                _cancelArmed = false;
                RefreshResearch();
                return;
            }
            var linked = LinkedNodeAt(_pinned);
            if (linked != null)
            {
                ResearchActions.StartLinked(_c.Sim, linked.Linked); // ⑧ 옛 창 연계 칸과 같음 (구간 비용 1회 · 일반 연구소 슬롯 · 소리)
                _cancelArmed = false;
                RefreshResearch();
                return;
            }
            var model = _front.Model;
            if (DefenseBranchUi.CanPick(_c.Sim, model, _pinned)) // 외부 위협 2차 ② 방어 갈래 (줄기 끝 카드 첫 단추 = 정하기)
            {
                DefenseBranchUi.Pick(_c.Sim);
                RefreshResearch();
                return;
            }
            if (model.Data == null || _pinned == 0 || _pinned != model.NextLevel)
                return;
            ResearchActions.Start(_c.Sim, model.Data, _usePoint); // 옛 창 "연구 시작"과 같음 (소리 포함)
            _cancelArmed = false;
            RefreshResearch();
        }

        private void CancelPinned()
        {
            var auto = AutoCellAt(_pinned);
            if (auto != null) // ⑨ 자동화 칸 (진행률 · 시작 비용 잃음 — 옛 창과 같음)
            {
                if (auto.Kind == AutomationCellKind.Linked)
                    ResearchActions.CancelLinked(_c.Sim, auto.Linked.Linked);
                else if (auto.Kind == AutomationCellKind.Research && _autoRow.Model.Model.Data != null)
                    ResearchActions.Cancel(_c.Sim, _autoRow.Model.Model.Data);
                _cancelArmed = false;
                RefreshAutomation();
                return;
            }
            var recipe = RecipeNodeAt(_pinned);
            var bridge = BridgeNodeAt(_pinned);
            var linked = LinkedNodeAt(_pinned);
            if (recipe != null)
                ResearchActions.CancelRecipe(_c.Sim, recipe.Recipe); // ④ 합성 창 "연구 취소"와 같음 (비용 · 포인트 환급 없음)
            else if (bridge != null)
            {
                if (bridge.Bridge != null)
                    ResearchActions.CancelBridge(_c.Sim, bridge.Bridge); // ⑥ 진행률 · 시작 비용 잃음, 마친 단계는 그대로
            }
            else if (linked != null)
                ResearchActions.CancelLinked(_c.Sim, linked.Linked); // ⑧ 진행률 · 시작 비용 잃음 (옛 창과 같음)
            else
            {
                var model = _front.Model;
                if (model.Data != null)
                    ResearchActions.Cancel(_c.Sim, model.Data); // 옛 창 "취소"와 같음 (진행률 · 비용 잃음)
            }
            _cancelArmed = false;
            RefreshResearch();
        }

        /// <summary>고정 카드 셋째 단추: 레벨 = 연구 포인트 할인 켜고 끄기, ④ 레시피 = [합성 탭] (그 항목).</summary>
        private void TogglePoint()
        {
            if (ResearchTreeLayer.IsRecipe(_pinned))
            {
                Navigate(ResearchScreenNav.Key.Recipes);
                return;
            }
            if (ResearchTreeLayer.IsBridge(_pinned) || ResearchTreeLayer.IsLinked(_pinned))
                return; // ⑥ 다리 · ⑧ 연계 카드에는 셋째 단추가 없음 (연구 포인트를 받지 않음)
            if (AutomationRowView.IsKey(_pinned))
            {
                if (AutomationRowView.IndexOf(_pinned) != 0)
                    return; // ⑨ 자동화 연계 칸 = 셋째 단추 없음
                _usePoint = !_usePoint; // ① 정비 자동화 = 레벨 노드와 같은 연구 포인트 할인
                RefreshAutomation();
                return;
            }
            _usePoint = !_usePoint;
            RefreshResearch();
        }

        // ---------------- ⑩-1 연구 대기열 ----------------

        /// <summary>
        /// 고정 카드 대기열 단추 (셋째 단추 자리): 고른 노드를 대기열에 넣기 · 빼기, ④ 학습 경로 칸 = 대기열 비우기.
        /// 넣을 수 있는지는 카드 단추와 같은 판정 (<see cref="ResearchQueueUi.Mode"/>) — 단추가 없는 노드에서는 아무것도 안 함.
        /// </summary>
        private void QueuePinned()
        {
            if (!_open || _pinned == 0)
                return;
            var repairOrder = LinkedNodeAt(_pinned); // ⑩-3 수리 순서 (끝남) = 셋째 단추 [순서 바꾸기]
            if (repairOrder != null && RepairPriorityUi.CanCycle(_c.Sim, repairOrder))
            {
                RepairPriorityUi.Cycle(_c.Sim);
                RefreshResearch();
                return;
            }
            if (repairOrder != null && DefensePriorityUi.CanCycle(_c.Sim, repairOrder)) // ⑩-7 요격 교범 (끝남) = 셋째 단추 [규칙 바꾸기]
            {
                DefensePriorityUi.Cycle(_c.Sim);
                RefreshResearch();
                return;
            }
            if (repairOrder == null && DefenseBranchUi.CanCycle(_c.Sim, _front.Model, _pinned)) // 외부 위협 2차 ② 방어 갈래 = 셋째 단추 [갈래 바꾸기]
            {
                DefenseBranchUi.Cycle();
                RefreshResearch();
                return;
            }
            if (AutoCellAt(_pinned) is ResearchAutomationCell cell && cell.QueueGiver)
            {
                if (QueueToClear())
                    ResearchQueueUi.Clear(_c.Sim);
                RefreshAutomation();
                return;
            }
            if (!QueueTarget(_pinned, out var entry, out bool now) || ResearchQueueUi.Mode(_c.Sim, entry, now) == QueueButtonMode.None)
                return;
            ResearchQueueUi.Toggle(_c.Sim, entry);
            _autoRow.Refresh(_c.Sim, _usePoint); // 배지 (④ 담은 수 · 칸 차례)를 바로
            RefreshResearch();
        }

        /// <summary>④ 카드 [대기열 비우기]를 보일지 (담긴 칸이 있음).</summary>
        private bool QueueToClear()
        {
            var q = ResearchQueueUi.Of(_c.Sim);
            return q != null && q.Count > 0;
        }

        /// <summary>그 노드 번호의 대기열 대상 · 지금 바로 시작할 수 있는지 (레시피 · 빈자리 · 이웃 = false).</summary>
        private bool QueueTarget(int key, out ResearchQueueEntry entry, out bool canStartNow)
        {
            entry = default;
            canStartNow = false;
            var auto = AutoCellAt(key);
            if (auto != null)
            {
                if (auto.Kind == AutomationCellKind.Research && auto.Level != null)
                {
                    entry = ResearchQueueUi.LevelEntry(_autoRow.Model.Model, 1);
                    canStartNow = auto.Level.CanStartNow;
                }
                else if (auto.Kind == AutomationCellKind.Linked && !auto.QueueGiver)
                {
                    entry = ResearchQueueUi.LinkedEntry(auto.Linked);
                    canStartNow = auto.Linked.CanStartNow;
                }
                return entry.IsValid;
            }
            if (ResearchTreeLayer.IsRecipe(key))
                return false;
            var bridge = BridgeNodeAt(key);
            if (bridge != null)
            {
                entry = ResearchQueueUi.BridgeEntry(_c.Sim, bridge);
                canStartNow = ResearchQueueUi.BridgeCanStartNow(bridge, entry);
                return entry.IsValid;
            }
            var linked = LinkedNodeAt(key);
            if (linked != null)
            {
                if (linked.State == LinkedNodeState.ExperienceWaiting)
                    return false; // 해 봐서 무료로 켜질 것은 넣지 않음 (카드 단추와 같음)
                entry = ResearchQueueUi.LinkedEntry(linked);
                canStartNow = linked.CanStartNow;
                return entry.IsValid;
            }
            var model = _front.Model;
            var node = model.Node(key);
            if (node == null || node.Data == null || node.State == ResearchNodeState.Lit)
                return false;
            entry = ResearchQueueUi.LevelEntry(model, key);
            canStartNow = key == model.NextLevel && node.CanStartNow;
            return entry.IsValid;
        }

        /// <summary>Enter: 지금 시작할 수 없고 대기열 단추가 있으면 그 단추 (넣기 · 빼기) — 카드 키 줄과 같은 판정 (<see cref="ResearchQueueUi.EnterQueues"/>). 눌렀으면 true.</summary>
        private bool TryEnterQueue()
        {
            if (!QueueTarget(_pinned, out var entry, out bool now))
                return false;
            if (!ResearchQueueUi.EnterQueues(ResearchQueueUi.Mode(_c.Sim, entry, now), now))
                return false;
            QueuePinned();
            return true;
        }

        /// <summary>카드 내용 (글은 바뀔 때만 다시 씀).</summary>
        private void RefreshCards()
        {
            if (_pinnedCard == null)
                return;
            var model = _front.Model;
            bool idle = _open && _tab == ResearchScreenTab.Research && !_turn.Turning && _front.HasShown;
            if (_pinned > 0 && !ValidKey(_pinned))
            {
                _pinned = 0; // 가지가 줄어 (다른 판 데이터 등) 고른 네모가 없어짐
                _front.SetSelected(0);
                _autoRow.SetSelected(-1);
            }
            if (_cancelArmed && _pinned > 0)
            {
                var recipe = RecipeNodeAt(_pinned);
                var bridgeNode = BridgeNodeAt(_pinned);
                var linkedNode = LinkedNodeAt(_pinned);
                var autoCell = AutoCellAt(_pinned);
                if (autoCell != null) // ⑨ 자동화 칸
                    linkedNode = autoCell.Linked;
                bool researching = autoCell != null && autoCell.Kind == AutomationCellKind.Research
                    ? autoCell.Level.State == ResearchNodeState.Researching || autoCell.Level.State == ResearchNodeState.Paused
                    : recipe != null
                    ? recipe.State == RecipeNodeState.Researching || recipe.State == RecipeNodeState.Paused
                    : bridgeNode != null ? bridgeNode.Running != null
                    : linkedNode != null ? linkedNode.State == LinkedNodeState.Researching || linkedNode.State == LinkedNodeState.Paused
                    : model.Node(_pinned) is ResearchLevelNode node && (node.State == ResearchNodeState.Researching || node.State == ResearchNodeState.Paused);
                if (!researching)
                    _cancelArmed = false; // 연구가 끝났거나 취소됨
            }
            bool settings = idle && _pinned > 0 && AutomationRowView.IndexOf(_pinned) == 0 && AutoCellAt(_pinned) != null && _autoRow.Model.AutomationDone;
            _autoCard.Show(settings); // ⑨ ① 칸 (정비 자동화를 마친 뒤) = 자동화 설정 카드 (보이는 동안 0.25초마다 다시 씀)
            if (settings)
                _pinnedCard.Show(false);
            else if (idle && _pinned > 0 && AutoCellAt(_pinned) is ResearchAutomationCell autoPinned) // ⑨ 자동화 칸 (① 마치기 전 · ② ~ ④)
            {
                _pinnedCard.Level = _pinned;
                SetAutomationContent(_pinnedCard, autoPinned, pinned: true);
                _pinnedCard.Show(true);
            }
            else if (idle && _pinned > 0)
            {
                _pinnedCard.Level = _pinned;
                var recipe = RecipeNodeAt(_pinned);
                var bridge = BridgeNodeAt(_pinned);
                var linked = LinkedNodeAt(_pinned);
                if (linked != null) // ⑧ 연계 방패
                {
                    _pinnedCard.SetContent(ResearchNodeCard.LinkedContent(_c.Sim, model, linked, true, _cancelArmed),
                        ResearchNodeCard.LinkedNote(linked, _cancelArmed), ResearchNodeCard.LinkedButtons(linked, _cancelArmed, _c.Sim));
                    _pinnedCard.SetPictures(null);
                }
                else if (recipe != null)
                {
                    _pinnedCard.SetContent(ResearchNodeCard.RecipeContent(_c.Sim, model, recipe, true, _cancelArmed),
                        ResearchNodeCard.RecipeNote(recipe, _cancelArmed), ResearchNodeCard.RecipeButtons(recipe, _cancelArmed));
                    _pinnedCard.SetPictures(SlotPictures(recipe));
                }
                else if (bridge != null) // ⑥ 다리 (빈자리 = 안내만, 단추 없음)
                {
                    _pinnedCard.SetContent(ResearchNodeCard.BridgeContent(_c.Sim, bridge, true, _cancelArmed),
                        ResearchNodeCard.BridgeNote(bridge, _cancelArmed), ResearchNodeCard.BridgeButtons(bridge, _cancelArmed, _c.Sim));
                    _pinnedCard.SetPictures(BridgePictures(bridge));
                }
                else
                {
                    _pinnedCard.SetContent(ResearchNodeCard.Content(_c.Sim, model, _pinned, true, _usePoint, _cancelArmed),
                        ResearchNodeCard.Note(model, _pinned, _cancelArmed), ResearchNodeCard.Buttons(_c.Sim, model, _pinned, _usePoint, _cancelArmed));
                    _pinnedCard.SetPictures(null);
                }
                _pinnedCard.Show(true);
            }
            else
                _pinnedCard.Show(false);
            if (idle && _hovered > 0 && _hovered != _pinned && ValidKey(_hovered) && AutoCellAt(_hovered) is ResearchAutomationCell autoHover) // ⑨ 자동화 칸
            {
                _hoverCard.Level = _hovered;
                SetAutomationContent(_hoverCard, autoHover, pinned: false);
                _hoverCard.Show(true);
            }
            else if (idle && _hovered > 0 && _hovered != _pinned && ValidKey(_hovered))
            {
                _hoverCard.Level = _hovered;
                var recipe = RecipeNodeAt(_hovered);
                var bridge = BridgeNodeAt(_hovered);
                var linked = LinkedNodeAt(_hovered);
                if (linked != null) // ⑧ 연계 방패
                {
                    _hoverCard.SetContent(ResearchNodeCard.LinkedContent(_c.Sim, model, linked, false, false), null, default);
                    _hoverCard.SetPictures(null);
                }
                else if (recipe != null)
                {
                    _hoverCard.SetContent(ResearchNodeCard.RecipeContent(_c.Sim, model, recipe, false, false), null, default);
                    _hoverCard.SetPictures(SlotPictures(recipe));
                }
                else if (bridge != null)
                {
                    _hoverCard.SetContent(ResearchNodeCard.BridgeContent(_c.Sim, bridge, false, false), null, default);
                    _hoverCard.SetPictures(BridgePictures(bridge));
                }
                else
                {
                    _hoverCard.SetContent(ResearchNodeCard.Content(_c.Sim, model, _hovered, false, _usePoint, false), null, default);
                    _hoverCard.SetPictures(null);
                }
                _hoverCard.Show(true);
            }
            else
                _hoverCard.Show(false);
        }

        private readonly List<ModuleData> _autoPictures = new List<ModuleData>(1);

        /// <summary>
        /// ⑨ 자동화 칸 카드 글: ① = 레벨 노드 카드 (분야 = 정비 자동화 Lv.1 — 옛 창 · 줄기와 같은 판정 · 비용 · 할인), ② ~ ④ = 연계 방패 카드 (+ 필요 모듈 그림 칩), 빈자리 = 준비 중 한 줄.
        /// </summary>
        private void SetAutomationContent(ResearchNodeCard card, ResearchAutomationCell cell, bool pinned)
        {
            var model = _autoRow.Model.Model;
            bool armed = pinned && _cancelArmed;
            _autoPictures.Clear();
            if (cell.Module != null)
                _autoPictures.Add(cell.Module);
            switch (cell.Kind)
            {
                case AutomationCellKind.Research:
                    card.SetContent(ResearchNodeCard.Content(_c.Sim, model, 1, pinned, _usePoint, armed) + AutomationRowView.ResearchNote(cell),
                        pinned ? ResearchNodeCard.Note(model, 1, armed) : null,
                        pinned ? ResearchNodeCard.Buttons(_c.Sim, model, 1, _usePoint, armed) : default);
                    card.SetPictures(null);
                    break;
                case AutomationCellKind.Linked:
                    // ⑩-1 ④ 학습 경로 칸 (익힌 뒤) = 연구 대기열 목록 + [대기열 비우기]
                    var buttons = pinned ? ResearchNodeCard.LinkedButtons(cell.Linked, armed, _c.Sim) : default;
                    if (pinned && cell.QueueGiver && QueueToClear())
                    {
                        buttons.Queue = true;
                        buttons.QueueText = ResearchQueueUi.ClearText;
                    }
                    var queue = ResearchQueueUi.Of(_c.Sim);
                    bool list = cell.QueueGiver && queue != null && queue.Learned; // 익히기 전 = 연계 방패 카드 그대로
                    card.SetContent(list ? ResearchNodeCard.QueueGiverContent(_c.Sim, cell.Linked, pinned) : ResearchNodeCard.LinkedContent(_c.Sim, model, cell.Linked, pinned, armed),
                        pinned && !list ? ResearchNodeCard.LinkedNote(cell.Linked, armed) : null, buttons);
                    card.SetPictures(_autoPictures);
                    break;
                default:
                    card.SetContent(AutomationRowView.EmptyContent(cell.Index), null, default);
                    card.SetPictures(null);
                    break;
            }
        }

        private readonly List<ModuleData> _bridgePictures = new List<ModuleData>(ResearchNodeCard.MaxPictures);

        /// <summary>⑥ 다리 · 빈 다리 자리 카드의 그림 칩 = 지나는 레시피 결과 모듈 (공개된 것만, 카드가 베껴 둠 — 목록 하나를 다시 씀).</summary>
        private List<ModuleData> BridgePictures(ResearchBridgeNode node)
        {
            ResearchNodeCard.BridgePictures(node, _bridgePictures);
            return _bridgePictures;
        }

        /// <summary>④ 레시피 연구 슬롯이 0이면 "슬롯을 주는 모듈" 그림 칩 (데이터에서 찾음), 아니면 없음.</summary>
        private List<ModuleData> SlotPictures(ResearchRecipeNode node)
        {
            if (node == null || !node.NoSlots)
                return null;
            ResearchRecipeBranch.SlotModules(_c.Sim, _slotModules);
            return _slotModules;
        }

        /// <summary>카드 자리: 노드 옆, 화면 끝 · 탭 머리 · 경보 배너 칸 · 이웃 노드 · 자원 창 · Esc · 안내 줄을 피함 (안내 카드는 고정 카드도 피함).</summary>
        private void PlaceCards()
        {
            if (!_hasLayout || (!_pinnedCard.Visible && !_hoverCard.Visible && !_autoCard.Visible))
                return;
            // ⑤ 펼친 왼쪽 위 목록 + 그 아래로 내려간 경보 배너 칸 때문에 카드 자리가 없으면 (UI 130 % 같은 낮은 화면) 목록을 접고 다시 놓음
            if (!TryPlaceCards() && _row != null && _row.Collapse())
                TryPlaceCards();
        }

        /// <summary>
        /// 카드 놓기. 반환 = 펼친 왼쪽 위 목록이 있는데 카드가 무언가와 겹침 (false → 목록을 접고 다시) — 목록이 없으면 늘 true (옛 규칙 그대로).
        /// 할당 없음.
        /// </summary>
        private bool TryPlaceCards()
        {
            var canvas = _root.rect.size;
            _extra.Clear();
            if (TryResourceRect(out var resource))
                _extra.Add(resource);
            _front.BranchRects(_extra); // ④ 레시피 가지 줄 (카드가 네모를 덮지 않게)
            _linkedRects.Clear();
            _front.LinkedRects(_linkedRects); // ⑧ 연계 가지 줄 (카드가 방패를 덮지 않게 — 자리가 없으면 마지막에만 덮음, SpotAvoidingBridges)
            _linkedLeft = float.NaN;
            for (int i = 0; i < _linkedRects.Count; i++)
                _linkedLeft = float.IsNaN(_linkedLeft) ? _linkedRects[i].xMin : Mathf.Min(_linkedLeft, _linkedRects[i].xMin);
            bool popup = false;
            if (_row != null)
            {
                _row.AddRects(_extra);                             // ⑤ 왼쪽 위 줄 · 둘째 줄
                _extra.Add(_layout.NoticeColumnAt(_row.Bottom)); // 펼친 목록 아래로 내려간 경보 배너 칸
                var list = _row.Popup;
                popup = list.width > 0f;
                if (popup)
                    _extra.Add(list);
            }
            // ⑨ 자동화 칸 카드: 꼭 피할 칸 (자원 창 · 왼쪽 위 줄 · 옮긴 배너 칸 · 펼친 목록 · 먼저 놓은 카드) / 덮어도 되는 칸 (레시피 가지 · 연계 방패 · 다리 마름모)
            _autoHard.Clear();
            if (TryResourceRect(out var autoResource))
                _autoHard.Add(autoResource);
            if (_row != null)
            {
                _row.AddRects(_autoHard);
                _autoHard.Add(_layout.NoticeColumnAt(_row.Bottom));
                if (popup)
                    _autoHard.Add(_row.Popup);
            }
            _autoSoft.Clear();
            _front.BranchRects(_autoSoft);
            _autoSoft.AddRange(_linkedRects);
            _front.BridgeRects(_autoSoft);
            bool clear = true;
            bool pinnedPlaced = false;
            if (_autoCard.Visible) // ⑨ 자동화 설정 카드 = 고정 카드 자리
            {
                var p = AutomationSpot(_autoCard.Size, 0);
                var rect = ResearchTreeLayout.CardRect(p, _autoCard.Size);
                clear &= ResearchTreeLayout.IsClear(rect, _avoid);
                _autoCard.SetPosition(p);
                _extra.Add(rect);
                _autoHard.Add(rect);
                pinnedPlaced = true;
            }
            if (_pinnedCard.Visible)
            {
                bool auto = AutomationRowView.IsKey(_pinnedCard.Level);
                var p = auto ? AutomationSpot(_pinnedCard.Size, AutomationRowView.IndexOf(_pinnedCard.Level)) : SpotAvoidingBridges(_pinnedCard, canvas);
                var rect = ResearchTreeLayout.CardRect(p, _pinnedCard.Size);
                clear &= ResearchTreeLayout.IsClear(rect, _avoid);
                _pinnedCard.SetPosition(p);
                _extra.Add(rect);
                _autoHard.Add(rect);
                pinnedPlaced = true;
            }
            if (_hoverCard.Visible)
            {
                bool auto = AutomationRowView.IsKey(_hoverCard.Level);
                int index = auto ? AutomationRowView.IndexOf(_hoverCard.Level) : 0;
                var p = auto ? AutomationSpot(_hoverCard.Size, index) : SpotAvoidingBridges(_hoverCard, canvas);
                if (pinnedPlaced && !ResearchTreeLayout.IsClear(ResearchTreeLayout.CardRect(p, _hoverCard.Size), _avoid))
                {
                    // ④ 가지 줄까지 피하면 고정 카드 옆에 자리가 없는 화면: 안내 카드는 고정 카드만 덮어도 됨 (마우스가 노드 위에 있는 동안만, HUD · 가지 · 줄기는 안 덮음)
                    _extra.RemoveAt(_extra.Count - 1);
                    _autoHard.RemoveAt(_autoHard.Count - 1);
                    p = auto ? AutomationSpot(_hoverCard.Size, index) : SpotAvoidingBridges(_hoverCard, canvas);
                }
                clear &= ResearchTreeLayout.IsClear(ResearchTreeLayout.CardRect(p, _hoverCard.Size), _avoid);
                _hoverCard.SetPosition(p);
            }
            return !popup || clear;
        }

        private readonly List<Rect> _autoHard = new List<Rect>(12);
        private readonly List<Rect> _autoSoft = new List<Rect>(32);

        /// <summary>⑨ 자동화 칸 카드 자리 (<see cref="ResearchTreeLayout.PlaceAutomationCard"/>) — 끝난 뒤 <see cref="_avoid"/> = 꼭 피할 칸. 할당 없음.</summary>
        private Vector2 AutomationSpot(Vector2 size, int index)
        {
            _layout.AutomationCardAvoid(_avoid, _front.RightY, _autoHard);
            return _layout.PlaceAutomationCard(_autoRow.CellCenter(index), size, _avoid, _autoSoft);
        }

        private readonly List<Rect> _extraBridges = new List<Rect>(24);
        private readonly List<Rect> _linkedRects = new List<Rect>(ResearchTreeModel.Levels);
        private float _linkedLeft = float.NaN; // ⑧ 지금 연계 가지 왼쪽 끝 (없으면 NaN) — 줄기 왼쪽 카드가 가지 바깥 자리도 봄

        /// <summary>
        /// ⑥ 카드 자리: 다리 마름모 넷 (+ 빈자리의 지나는 레시피 그림)도 피해 보고, 자리가 없으면 (다리 자리는 화면 위 · 아래 · 좌우 가운데라 큰 카드는 좁음)
        /// 마름모만 덮어도 되게 다시 놓음 — HUD · 줄기 · 가지 · <see cref="_extra"/>는 늘 피함, 다리 카드는 제 마름모 옆에 서므로 제 마름모는 덮지 않음.
        /// ⑧ 연계 가지 줄 (<see cref="_linkedRects"/>)은 두 번째까지 피하고, 그래도 자리가 없으면 (UI 130 % 같은 낮은 화면 · 왼쪽이 찬 화면) 셋째에 다른 줄은 덮어도 됨
        /// (연계 카드는 제 줄은 늘 피함 — 다리 마름모와 같은 규칙, 카드는 마우스를 올린 동안 · 고른 동안만).
        /// 끝난 뒤 <see cref="_avoid"/> = 마지막에 쓴 피할 칸. 할당 없음.
        /// </summary>
        private Vector2 SpotAvoidingBridges(ResearchNodeCard card, Vector2 canvas)
        {
            _extraBridges.Clear();
            _extraBridges.AddRange(_extra);
            _extraBridges.AddRange(_linkedRects);
            _front.BridgeRects(_extraBridges);
            _layout.AvoidRects(_avoid, _front.RightY, _extraBridges);
            var p = CardSpot(card, canvas);
            if (ResearchTreeLayout.IsClear(ResearchTreeLayout.CardRect(p, card.Size), _avoid))
                return p;
            _extraBridges.Clear();
            _extraBridges.AddRange(_extra);
            _extraBridges.AddRange(_linkedRects);
            if (ResearchTreeLayer.IsBridge(card.Level))
                _extraBridges.Add(_front.BridgeArea(ResearchTreeLayer.BridgeSide(card.Level))); // 다리 카드는 제 마름모 · 그림은 늘 피함 (좁은 화면에서 화면 끝에 밀려도)
            _layout.AvoidRects(_avoid, _front.RightY, _extraBridges);
            p = CardSpot(card, canvas);
            if (_linkedRects.Count == 0 || ResearchTreeLayout.IsClear(ResearchTreeLayout.CardRect(p, card.Size), _avoid))
                return p;
            _extraBridges.Clear();
            _extraBridges.AddRange(_extra);
            if (ResearchTreeLayer.IsBridge(card.Level))
                _extraBridges.Add(_front.BridgeArea(ResearchTreeLayer.BridgeSide(card.Level)));
            if (ResearchTreeLayer.IsLinked(card.Level))
                _extraBridges.Add(_front.LinkedRowRect(ResearchTreeLayer.LinkedIndex(card.Level))); // 연계 카드는 제 줄은 늘 피함
            _layout.AvoidRects(_avoid, _front.RightY, _extraBridges);
            return CardSpot(card, canvas);
        }

        /// <summary>카드 자리: 레벨 노드 = 노드 옆, ④ 레시피 = 그 줄 오른쪽 끝 다음 또는 줄기 왼쪽, ⑧ 연계 = 그 줄 왼쪽 끝 바깥 또는 줄기 오른쪽 (피할 칸 = <see cref="_avoid"/>).</summary>
        private Vector2 CardSpot(ResearchNodeCard card, Vector2 canvas)
        {
            int key = card.Level;
            if (AutomationRowView.IsKey(key)) // ⑨ 자동화 칸 (보통은 TryPlaceCards가 AutomationSpot으로 — 여기는 다른 길로 와도 같은 후보)
                return _layout.PlaceAutomationCard(_autoRow.CellCenter(AutomationRowView.IndexOf(key)), card.Size, _avoid);
            var node = _front.NodePosition(key);
            if (ResearchTreeLayer.IsLinked(key))
                return ResearchTreeLayout.PlaceLinkedCard(node, _front.LinkedRowRect(ResearchTreeLayer.LinkedIndex(key)), _layout.NodeHalfWidth, card.Size, canvas, _avoid);
            if (ResearchTreeLayer.IsRecipe(key))
                return ResearchTreeLayout.PlaceRecipeCard(node, _front.RecipeRowRect(ResearchTreeLayer.RecipeIndex(key)), _layout.NodeHalfWidth, card.Size, canvas, _avoid, _linkedLeft);
            if (ResearchTreeLayer.IsBridge(key))
            {
                var side = ResearchTreeLayer.BridgeSide(key);
                return _layout.PlaceBridgeCard(side, node, _front.BridgeArea(side), card.Size, _avoid, _linkedLeft);
            }
            return ResearchTreeLayout.PlaceCard(node, _layout.NodeHalfWidth, card.Size, canvas, _avoid, _linkedLeft); // ⑧ 줄기 왼쪽이 연계 방패에 막히면 가지 바깥도
        }

        // ---------------- 완료 연출 ----------------

        /// <summary>레벨 완료 (<see cref="ResearchSystem.Completed"/>): 지금 분야면 선을 따라 빛이 달려가 불이 들어옴, 이웃 분야면 그 노드가 번쩍.</summary>
        private void HandleCompleted(ResearchCategoryData category, int level)
        {
            if (_open && category != null && category.Category == ResearchCategory.Automation && _tab == ResearchScreenTab.Research)
            {
                RefreshAutomation(); // ⑨ ① 정비 자동화 완료 = 그 칸이 번쩍 (돌 때도 — 줄은 화면에 고정)
                _autoRow.Flash(0);
                return;
            }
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

        /// <summary>
        /// ⑥ 다리 한 단계 완료 (<see cref="ResearchExpansionSystem.BridgeCompleted"/>): 지금 층에 그 다리가 보이면 마름모가 한 번 번쩍 (안 · 바깥 겹이 켜짐),
        /// 정팔면체 모형 그 모서리는 바로 다시 읽어 밝아짐 (0.25초를 기다리지 않음).
        /// </summary>
        private void HandleBridgeCompleted(BridgeResearchData bridge, int tier)
        {
            if (!_open || bridge == null)
                return;
            _octa.Refresh(_c.Sim);
            if (_tab != ResearchScreenTab.Research || _turn.Turning || !_front.HasShown)
                return;
            RefreshResearch();
            foreach (ResearchScreenSide side in ResearchScreenLayout.Sides)
                if (_front.Model.Bridges.Node(side).Bridge == bridge)
                    _front.FlashBridge(side);
        }

        /// <summary>
        /// ⑧ 연계 연구 켜짐 (<see cref="ResearchExpansionSystem.LinkedCompleted"/> — 연구 완료 · 해 봄 둘 다): 지금 분야 방패면 선을 따라 빛이 달려가 불이 들어옴,
        /// 이웃 분야면 그 이웃 노드가 번쩍 (줄기 완료와 같은 규칙). 화면이 열려 있을 때만.
        /// </summary>
        private void HandleLinkedCompleted(LinkedResearchData linked)
        {
            if (_open && linked != null && linked.Category == ResearchCategory.Automation && _tab == ResearchScreenTab.Research)
            {
                RefreshAutomation(); // ⑨ 자동화 줄 연계 연구 = 그 칸이 번쩍
                for (int i = 1; i < ResearchAutomationRow.Cells; i++)
                    if (_autoRow.Model.Cell(i).Linked?.Linked == linked)
                        _autoRow.Flash(i);
                return;
            }
            if (!_open || linked == null || _tab != ResearchScreenTab.Research || _turn.Turning || !_front.HasShown)
                return;
            RefreshResearch();
            int index = _front.Model.Linked.IndexOf(linked);
            if (index >= 0)
                _front.PlayLinkedCompletion(index, byExperience: false);
            else if (_front.Shown.TryFind(linked.Category, out var side))
                _front.FlashNeighbor(side);
        }

        /// <summary>⑧ 해 봄으로 무료로 켜짐 (<see cref="HandleLinkedCompleted"/> 바로 뒤): 그 방패 알약 (손 + 체크)이 한 번 커졌다 돌아옴.</summary>
        private void HandleLinkedByExperience(LinkedResearchData linked)
        {
            if (!_open || linked == null || _tab != ResearchScreenTab.Research || _turn.Turning || !_front.HasShown)
                return;
            int index = _front.Model.Linked.IndexOf(linked);
            if (index >= 0)
                _front.MarkLinkedExperience(index);
        }

        /// <summary>④ 레시피 해금 (해금 연구 완료): 지금 분야의 네모면 한 번 번쩍.</summary>
        private void HandleRecipeUnlocked(RecipeData recipe)
        {
            if (!_open || recipe == null || _tab != ResearchScreenTab.Research || _turn.Turning || !_front.HasShown)
                return;
            RefreshResearch();
            int index = _front.Model.Recipes.IndexOf(recipe);
            if (index >= 0)
                _front.FlashRecipe(index);
        }

        // ---------------- 표시 ----------------

        private void Refresh()
        {
            RefreshTabs();
            _octa.Refresh(_c.Sim);  // 다리 모서리 밝기 · 꼭짓점 이름 (돌 때도)
            _chips.Refresh(_c.Sim); // 연구소 · 레시피 슬롯 · 포인트
            _row?.Refresh();        // ⑤ 왼쪽 위 줄 (해금 줄)
            _autoRow.Refresh(_c.Sim, _usePoint); // ⑨ 자동화 줄 (돌 때도 — 화면에 고정)
            if (!_turn.Turning)
                RefreshResearch();
            if (_tab == ResearchScreenTab.Synthesis) // ④ 합성 창이 떨어져 나갔으면 (그 창이 꺼짐) 안내 한 장
            {
                bool placeholder = _c.Recipes == null || !_c.Recipes.Docked;
                if (_synthesisPlaceholder.gameObject.activeSelf != placeholder)
                    _synthesisPlaceholder.gameObject.SetActive(placeholder);
            }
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
            Show(_hint, $"<color={ControlHints.WordHex}>{ControlHints.Key("1~8")} 레벨   {ControlHints.Key("Enter")} 시작   " +
                        $"{ControlHints.Key("↑↓←→")} " +
                        $"{ControlHints.Key(KeyBindings.Label(GameAction.CameraForward) + KeyBindings.Label(GameAction.CameraLeft) + KeyBindings.Label(GameAction.CameraBack) + KeyBindings.Label(GameAction.CameraRight))} 이웃 분야</color>");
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
            if (_open)
                HudNotices.BottomOverride = null;
            if (_c?.Sim != null)
            {
                _c.Sim.Research.Completed -= HandleCompleted;
                if (_c.Sim.ResearchExpansion != null)
                {
                    _c.Sim.ResearchExpansion.RecipeUnlocked -= HandleRecipeUnlocked;
                    _c.Sim.ResearchExpansion.BridgeCompleted -= HandleBridgeCompleted;
                    _c.Sim.ResearchExpansion.LinkedCompleted -= HandleLinkedCompleted;
                    _c.Sim.ResearchExpansion.LinkedByExperience -= HandleLinkedByExperience;
                }
            }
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
