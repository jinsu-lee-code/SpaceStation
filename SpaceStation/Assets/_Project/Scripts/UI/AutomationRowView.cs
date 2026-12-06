using System;
using SpaceStation.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceStation.UI
{
    /// <summary>
    /// 연구 화면 ⑨ 자동화 줄 (docs/DESIGN_research_screen.md 1-4 · 2-5 · 사용자 결정 9 "왼쪽 아래 자동화 줄, 늘 보임 — 왼쪽 위 해금 줄과 짝"):
    /// 오른쪽을 가리키는 화살표 칸 넷 (① 정비 자동화 → ② 정비 규칙 확장 → ③ 자동 수리 → ④ 학습 경로, 앞 칸 끝이 다음 칸 홈에 들어가 이어짐) +
    /// 칸 아래 작은 모듈 그림 (그 연구 · 효과에 필요한 모듈 — 가동 중 = 밝게, 아니면 흐리게 · 칸은 "아직") + 위 제목 줄 ("자동화 · 정비 규칙 N칸").
    /// - 칸 상태 = ③-가 NodeLook 규칙 그대로 (① = 줄기 레벨 노드 <see cref="NodeLooks.For(ResearchLevelNode)"/>, ② ~ ④ = 연계 방패 <see cref="NodeLooks.For(LinkedNodeState)"/>) —
    ///   색이 아니라 밝기 · 윤곽 (점선 · 실선 · 굵은 실선) · 숨쉬기 · 깜빡임 · 배지 (자물쇠 · 멈춤 · 경고)로 (사용자 색약).
    /// - 화면에 고정 (분야를 돌려도 그대로 — 층과 함께 미끄러지지 않음), 자리 = <see cref="ResearchTreeLayout.AutomationRow"/>.
    /// - 마우스 올림 = 안내 카드 · 클릭 = 고정 카드 (① 완료 = 자동화 설정 카드 <see cref="AutomationSettingsCard"/>), 노드 번호 = <see cref="Key"/> + 칸 번호.
    /// - ⑩-1 (2026-11-30): ④ 학습 경로 칸 왼쪽 위 배지 = 연구 대기열 담은 수 / 칸 수 (익힌 뒤), ① ~ ③ 칸 = 대기열에 담겼으면 차례 (① ② ③). ④ 카드 = 대기열 목록 + [대기열 비우기] (<see cref="ResearchQueueUi.ListText"/>).
    /// 공통 코드 (main).
    /// </summary>
    public sealed class AutomationRowView
    {
        /// <summary>연구 화면 노드 번호 (레벨 1 ~ 8 · 레시피 100 · 다리 200 · 연계 300과 따로).</summary>
        public const int Key = 400;
        public static bool IsKey(int key) => key >= Key && key < Key + ResearchAutomationRow.Cells;
        public static int IndexOf(int key) => key - Key;

        private const float IconSize = 22f;
        private const float FlashSeconds = 0.7f;
        /// <summary>모듈 그림 밝기: 가동 중 · 아님 (흑백에서도 갈리게 — 차이 60 %p).</summary>
        public const float PictureOn = 0.95f, PictureOff = 0.32f;

        private readonly RectTransform _root;
        private readonly ResearchNodeGraphic[] _cells = new ResearchNodeGraphic[ResearchAutomationRow.Cells];
        private readonly RectTransform[] _pictureRects = new RectTransform[ResearchAutomationRow.Cells];
        private readonly Image[] _pictures = new Image[ResearchAutomationRow.Cells];
        private readonly Image[] _pictureBacks = new Image[ResearchAutomationRow.Cells];
        private readonly float[] _flash = new float[ResearchAutomationRow.Cells];
        private readonly TMP_Text _caption;
        private string _captionShown;
        private int _hover = -1, _selected = -1;
        private float _lastTime;
        private bool _hasLayout;
        private ResearchTreeLayout _layout;

        /// <summary>칸 넷의 상태 (0.25초마다 다시 채움).</summary>
        public ResearchAutomationRow Model { get; } = new ResearchAutomationRow();

        private AutomationRowView(RectTransform root, TMP_Text caption)
        {
            _root = root;
            _caption = caption;
        }

        public static AutomationRowView Create(HoloUi ui, RectTransform parent, Action<int> enter, Action<int> exit, Action<int> click)
        {
            var root = HoloUi.Rect("AutomationRow", parent);
            HoloUi.Stretch(root);
            var glows = HoloUi.Rect("Glows", root);
            HoloUi.Stretch(glows);
            var pictures = HoloUi.Rect("Pictures", root);
            HoloUi.Stretch(pictures);
            var nodes = HoloUi.Rect("Cells", root);
            HoloUi.Stretch(nodes);

            var caption = ui.Label(root, "", 15f, TextAlignmentOptions.MidlineLeft);
            caption.rectTransform.anchorMin = caption.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            caption.rectTransform.pivot = new Vector2(0f, 0.5f);
            caption.enableAutoSizing = true;
            caption.fontSizeMin = 10f;
            caption.fontSizeMax = 15f;
            caption.raycastTarget = false;
            var view = new AutomationRowView(root, caption);

            for (int i = 0; i < ResearchAutomationRow.Cells; i++)
            {
                int index = i;
                var cell = ResearchNodeGraphic.Create(ui, nodes, glows, ResearchNodeGraphic.Shape.Arrow, ResearchTreeLayout.AutoCellSize, IconSize, $"Auto{index}");
                cell.Listen(() => enter?.Invoke(index), () => exit?.Invoke(index), () => click?.Invoke(index));
                view._cells[i] = cell;

                // 칸 아래 모듈 그림 (어두운 동그라미 바탕 + 모듈 그림)
                var pr = HoloUi.Rect($"Picture{index}", pictures);
                pr.anchorMin = pr.anchorMax = pr.pivot = new Vector2(0.5f, 0.5f);
                pr.sizeDelta = Vector2.one * ResearchTreeLayout.AutoPicture;
                var back = pr.gameObject.AddComponent<Image>();
                back.sprite = ResearchNodeSprites.CircleFill;
                back.color = new Color(HudTheme.HoloDeep.r, HudTheme.HoloDeep.g, HudTheme.HoloDeep.b, 0.9f);
                back.raycastTarget = false;
                var ir = HoloUi.Rect("Icon", pr);
                ir.anchorMin = ir.anchorMax = ir.pivot = new Vector2(0.5f, 0.5f);
                ir.anchoredPosition = Vector2.zero;
                ir.sizeDelta = Vector2.one * (ResearchTreeLayout.AutoPicture - 4f);
                var icon = ir.gameObject.AddComponent<Image>();
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                view._pictureRects[i] = pr;
                view._pictures[i] = icon;
                view._pictureBacks[i] = back;
                pr.gameObject.SetActive(false);
            }
            root.gameObject.SetActive(false);
            return view;
        }

        /// <summary>이 판에 자동화 줄이 있어 보이는지.</summary>
        public bool Visible => _root.gameObject.activeSelf;

        /// <summary>지금 줄 칸 (가운데 기준 — 카드 · 다른 칸이 피함). 안 보이면 너비 0.</summary>
        public Rect Rect => _hasLayout && Visible ? _layout.AutomationRow : default;

        /// <summary>그 칸 화살표 가운데 (가운데 기준).</summary>
        public Vector2 CellCenter(int index) => _hasLayout ? _layout.AutomationCell(index) : Vector2.zero;

        /// <summary>화면 크기가 바뀜.</summary>
        public void Place(ResearchTreeLayout layout)
        {
            _layout = layout;
            _hasLayout = true;
            float s = layout.AutomationScale;
            for (int i = 0; i < _cells.Length; i++)
            {
                _cells[i].Place(layout.AutomationCell(i), s);
                _pictureRects[i].anchoredPosition = layout.AutomationPicture(i);
                _pictureRects[i].localScale = new Vector3(s, s, 1f);
            }
            var c = layout.AutomationCaption;
            var crt = _caption.rectTransform;
            crt.anchoredPosition = new Vector2(c.xMin, c.center.y);
            crt.sizeDelta = new Vector2(c.width + ResearchTreeLayout.AutoRowGap, c.height);
        }

        /// <summary>상태로 다시 채움 (0.25초마다 · 연구가 끝날 때).</summary>
        public void Refresh(StationSimulation sim, bool usePoint)
        {
            Model.Refresh(sim, usePoint);
            bool visible = Model.Visible;
            if (_root.gameObject.activeSelf != visible)
                _root.gameObject.SetActive(visible);
            if (!visible)
                return;
            for (int i = 0; i < _cells.Length; i++)
            {
                var cell = Model.Cell(i);
                var g = _cells[i];
                switch (cell.Kind)
                {
                    case AutomationCellKind.Research:
                        g.SetLook(NodeLooks.For(cell.Level), cell.Level.Progress);
                        g.SetIcon(ResearchStatIcons.FirstEffect(cell.Level.Data, "module"));
                        break;
                    case AutomationCellKind.Linked:
                        var node = cell.Linked;
                        g.SetLook(NodeLooks.For(node.State), node.Progress);
                        g.SetIcon(node.State == LinkedNodeState.ComingSoon ? null : ResearchStatIcons.FirstEffect(node.Linked.Level, "module"));
                        break;
                    default:
                        g.SetLook(NodeLooks.Empty, 0f);
                        g.SetIcon(null);
                        break;
                }
                // ⑩-1 배지: ④ 학습 경로 칸 = 대기열 담은 수 / 칸 수 (익힌 뒤), 그 밖 칸 = 대기열 차례
                g.SetTag(cell.QueueGiver ? ResearchQueueUi.CountTag(sim) : ResearchQueueUi.Tag(cell.Queued)); // 익히기 전 = 없음, AI 중추가 멈춰도 칸은 남아 그대로 보임
                bool picture = cell.Module != null;
                var pr = _pictureRects[i];
                if (pr.gameObject.activeSelf != picture)
                    pr.gameObject.SetActive(picture);
                if (picture)
                {
                    _pictures[i].sprite = cell.Module.Icon;
                    _pictures[i].enabled = cell.Module.Icon != null;
                    float b = cell.ModuleRunning ? PictureOn : PictureOff;
                    _pictures[i].color = new Color(1f, 1f, 1f, b);
                    _pictureBacks[i].color = new Color(HudTheme.HoloDeep.r, HudTheme.HoloDeep.g, HudTheme.HoloDeep.b, cell.ModuleRunning ? 0.9f : 0.6f);
                }
            }
            SetCaption(CaptionText(sim, Model));
        }

        /// <summary>제목 줄 글 (순수): "자동화" + ① 완료 뒤 "정비 규칙 N칸" (+ 자동 수리가 돌면 " · 자동 수리").</summary>
        public static string CaptionText(StationSimulation sim, ResearchAutomationRow model)
        {
            if (sim == null || model == null || !model.AutomationDone)
                return $"<b>자동화</b>";
            var rules = sim.AutomationRules;
            string repair = rules != null && rules.AutoRepair.Running ? " · 자동 수리" : "";
            int slots = rules != null ? rules.RuleSlots : 1;
            return $"<b>자동화</b>  <size=85%><color={HudText.Muted}>정비 규칙 {slots}칸{repair}</color></size>";
        }

        /// <summary>① 칸 카드 끝 한 줄 (순수): 마친 뒤 = "누르면 자동화 설정", 전 = "마치면 이 칸에서 설정".</summary>
        public static string ResearchNote(ResearchAutomationCell cell)
        {
            if (cell == null || cell.Kind != AutomationCellKind.Research)
                return "";
            return cell.Lit
                ? $"\n<size=82%><color={HudText.Yellow}>누르면 자동화 설정 (자동 정비 · 재건축 · 기준 · 보호선 · 일괄 정비)</color></size>"
                : $"\n<size=82%><color={HudText.Muted}>마치면 이 칸을 눌러 자동 정비 · 재건축 · 기준 · 보호선을 정함</color></size>";
        }

        /// <summary>빈자리 카드 글 (순수): 그 칸의 자동화 연구가 이 판에 없음.</summary>
        public static string EmptyContent(int index)
            => $"{HudTheme.Icon("module")} <b>자동화 줄 {index + 1}번 칸</b>  <size=82%><color={HudText.Muted}>준비 중</color></size>"
               + $"\n<size=84%><color={HudText.Muted}>이 판에는 아직 없는 자동화 연구입니다</color></size>";

        private void SetCaption(string text)
        {
            if (text == _captionShown)
                return;
            _captionShown = text;
            _caption.SetText(text);
        }

        public void SetHover(int index) => _hover = index;
        public void SetSelected(int index) => _selected = index;

        /// <summary>그 칸이 켜짐 (연구 완료 · 해 봄): 한 번 번쩍.</summary>
        public void Flash(int index)
        {
            if (index >= 0 && index < _flash.Length)
                _flash[index] = 1f;
        }

        /// <summary>프레임마다 (unscaled 시간 — 숨쉬기 · 깜빡임 · 번쩍, 할당 없음).</summary>
        public void Tick(float time)
        {
            if (!Visible)
                return;
            float dt = _lastTime > 0f ? Mathf.Clamp(time - _lastTime, 0f, 0.1f) : 0f;
            _lastTime = time;
            for (int i = 0; i < _cells.Length; i++)
            {
                if (_flash[i] > 0f)
                    _flash[i] = Mathf.Max(0f, _flash[i] - dt / FlashSeconds);
                float f = _flash[i];
                bool lift = _hover == i || _selected == i;
                _cells[i].Animate(time, _selected == i ? 0.18f : 0f, f * f, lift ? 1f : 0f);
            }
        }
    }
}
