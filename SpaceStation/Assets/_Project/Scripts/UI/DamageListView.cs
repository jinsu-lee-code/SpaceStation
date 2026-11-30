using System.Collections.Generic;
using SpaceStation.Building;
using SpaceStation.Core;
using SpaceStation.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceStation.UI
{
    /// <summary>
    /// 연구 화면 ⑩-3 수리 자동 우선순위 무료 몫 (docs/DESIGN_research_screen.md 2-6 "중형: 파손 목록 한눈에 + 우선 수리", 2026-11-30):
    /// HUD 왼쪽 위 연구 추적기 아래 칩 (⑩-1 연구소 알림 칩 다음) "{수리} 파손 3곳 · 수리 중 1 · 대기 1 (· 급함 1)  펼치기" → 누르면 그 아래 목록.
    /// - 줄 = 실제로 고쳐지는 순서 (<see cref="RepairPriority.BuildList"/>: 수리 중 → 대기열 순번 → 손 안 댄 파손 = 자동 수리가 넣을 순서): 모듈 이름 · 파괴까지 남은 시간 ·
    ///   수리 중 / 대기 n번째 (· 우선) / 수리 안 함 · 단추 [우선] (대기 2번째부터 — 선택 창 R과 같은 명령) · [수리] (손 안 댄 것 — 손 수리와 같은 비용 · 대기열).
    ///   줄 이름 쪽을 누르면 그 모듈을 고름 (선택 창 · 테두리 — 어디인지).
    /// - 급함 (파괴까지 ≤ 판 데이터 초, 기본 30) = 경고 아이콘 + 굵게 + 밝기 깜빡임, 칩 테두리도 깜빡임 (색약 규칙 — 빨강 · 주황 색만으로 X).
    /// - 수리 순서 연구 (⑩-3 연구 몫)를 마치면 목록 머리 "수리 순서 <b>확산 임박</b> · 설명 [바꾸기]".
    /// - 보이는 때: 무료 몫 등급 (판 데이터 — 타이쿤 = 중형) 또는 수리 순서 연구 뒤 (<see cref="RepairPriority.ListShown"/>) + 파손이 있을 때. 아니면 높이 0 (지금 화면 그대로).
    /// 추적기의 자식 — 연구 화면이 추적기를 숨기면 함께 숨음, 높이는 추적기 높이 (<see cref="ResearchPanel.TrackerHeight"/>)에 들어가 합성 추적기 · 튜토리얼 카드가 비켜 섬.
    /// 오른쪽 자원 창 아래 (알림 카드 <see cref="HudNotices"/>) 자리는 쓰지 않음. 공통 코드 (main).
    /// </summary>
    public sealed class DamageListView
    {
        /// <summary>폭 (추적기 글 칸과 같은 420).</summary>
        public const float Width = 420f;
        public const float ChipHeight = 30f, Gap = 6f, RowHeight = 28f, HeadHeight = 30f, FootHeight = 22f, Pad = 8f;
        private const float ChipPad = 12f;
        private const float NameX = 10f, NameW = 128f, TimeX = 142f, TimeW = 104f, StateX = 250f, StateW = 100f, ButtonW = 56f;
        private const float RowFont = 15f, SmallFont = 13f;

        private sealed class Row
        {
            public RectTransform Rect;
            public TMP_Text Name, Time, State, ActionLabel;
            public Button Action;
            public DamageInfo Info;
            public bool Urgent;
            public string NameShown, TimeShown, StateShown, ActionShown;
        }

        private readonly StationSimulation _sim;
        private readonly ModuleSelectionController _selection;
        private readonly RectTransform _root, _chip, _panel, _head;
        private readonly TMP_Text _chipLabel, _headLabel, _foot;
        private readonly Outline _chipOutline;
        private readonly Row[] _rows;
        private readonly List<DamageInfo> _list = new List<DamageInfo>();
        private bool _expanded, _shown, _headOn;
        private int _rowsOn, _urgent;
        private string _chipShown, _headShown, _footShown;
        private float _panelHeight;

        /// <summary>보이는 높이 (안 보이면 0, 접힘 = 칩, 펼침 = 칩 + 틈 + 목록).</summary>
        public float Height => !_shown ? 0f : ChipHeight + (_expanded ? Gap + _panelHeight : 0f);

        public bool Shown => _shown;
        public bool Expanded => _expanded;

        private DamageListView(StationSimulation sim, ModuleSelectionController selection, RectTransform root, RectTransform chip, TMP_Text chipLabel, Outline chipOutline,
            RectTransform panel, RectTransform head, TMP_Text headLabel, TMP_Text foot, Row[] rows)
        {
            _sim = sim;
            _selection = selection;
            _root = root;
            _chip = chip;
            _chipLabel = chipLabel;
            _chipOutline = chipOutline;
            _panel = panel;
            _head = head;
            _headLabel = headLabel;
            _foot = foot;
            _rows = rows;
        }

        /// <summary>추적기 (parent) 아래에 만듦 — 자리는 <see cref="SetTop"/>. 줄 칸 수 = 판 데이터 (<see cref="SpaceStation.Data.ResearchExpansionConfig.RepairListRows"/>, 기본 6).</summary>
        public static DamageListView Create(HoloUi ui, Transform parent, StationSimulation sim)
        {
            var root = HoloUi.Rect("DamageList", parent);
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0f, 1f);
            root.sizeDelta = new Vector2(Width, 0f);
            DamageListView view = null;

            // 칩 (어두운 칩 + 강조색 테두리, 누르면 펼침 · 접힘)
            var chip = HoloUi.Rect("DamageChip", root);
            HoloUi.Place(chip, Vector2.zero, new Vector2(240f, ChipHeight));
            var chipBack = chip.gameObject.AddComponent<Image>();
            chipBack.sprite = ui.ButtonSprite;
            chipBack.type = Image.Type.Sliced;
            chipBack.color = new Color(0.02f, 0.06f, 0.1f, 0.9f);
            chipBack.raycastTarget = true;
            var outline = chip.gameObject.AddComponent<Outline>();
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            outline.effectColor = HudTheme.Accent;
            var chipButton = chip.gameObject.AddComponent<Button>();
            chipButton.targetGraphic = chipBack;
            chipButton.onClick.AddListener(() => view?.Toggle());
            var chipLabel = ui.Label(chip, "", RowFont, TextAlignmentOptions.MidlineLeft);
            HoloUi.Stretch(chipLabel.rectTransform, new Vector2(ChipPad, 0f), new Vector2(-ChipPad, 0f));
            chipLabel.raycastTarget = false;

            // 목록 판 (어두운 판 — 클릭이 뒤 (정거장)로 새지 않게)
            var panel = HoloUi.Rect("DamagePanel", root);
            HoloUi.Place(panel, new Vector2(0f, -(ChipHeight + Gap)), new Vector2(Width, 100f));
            var panelBack = panel.gameObject.AddComponent<Image>();
            panelBack.sprite = ui.ButtonSprite;
            panelBack.type = Image.Type.Sliced;
            panelBack.color = new Color(0.02f, 0.06f, 0.1f, 0.88f);
            panelBack.raycastTarget = true;

            // 머리 (수리 순서 연구 뒤): 글 + [바꾸기]
            var head = HoloUi.Rect("Head", panel);
            HoloUi.Place(head, new Vector2(0f, -Pad), new Vector2(Width, HeadHeight));
            var headLabel = ui.Label(head, "", SmallFont + 1f, TextAlignmentOptions.MidlineLeft);
            HoloUi.Place(headLabel.rectTransform, new Vector2(NameX, 0f), new Vector2(Width - NameX - ButtonW - 2f * Pad, HeadHeight));
            headLabel.overflowMode = TextOverflowModes.Ellipsis;
            var cycle = ui.TechButton(head, RepairPriorityUi.HeaderButtonText, 14f, () => { RepairPriorityUi.Cycle(sim); view?.Refresh(); });
            HoloUi.Place((RectTransform)cycle.transform, new Vector2(Width - Pad - ButtonW, -2f), new Vector2(ButtonW, HeadHeight - 4f));
            head.gameObject.SetActive(false);

            int count = sim.ResearchExpansion?.Config != null ? sim.ResearchExpansion.Config.RepairListRows : 6;
            var rows = new Row[count];
            for (int i = 0; i < count; i++)
            {
                int index = i;
                var row = new Row { Rect = HoloUi.Rect($"Row{i}", panel) };
                HoloUi.Place(row.Rect, Vector2.zero, new Vector2(Width, RowHeight));
                // 이름 · 시간 · 상태 칸 = 누르면 그 모듈을 고름 (투명 단추 — 마우스를 올리면 살짝 밝아짐)
                var pick = HoloUi.Rect("Pick", row.Rect);
                HoloUi.Place(pick, new Vector2(Pad * 0.5f, 0f), new Vector2(StateX + StateW - Pad * 0.5f, RowHeight));
                var pickBack = pick.gameObject.AddComponent<Image>();
                pickBack.color = Color.white;
                pickBack.raycastTarget = true;
                var pickButton = pick.gameObject.AddComponent<Button>();
                pickButton.targetGraphic = pickBack;
                var colors = pickButton.colors;
                colors.normalColor = new Color(1f, 1f, 1f, 0f);
                colors.highlightedColor = new Color(1f, 1f, 1f, 0.1f);
                colors.pressedColor = new Color(1f, 1f, 1f, 0.18f);
                colors.selectedColor = new Color(1f, 1f, 1f, 0f);
                colors.fadeDuration = 0.08f;
                pickButton.colors = colors;
                pickButton.onClick.AddListener(() => view?.Pick(index));
                row.Name = Cell(ui, row.Rect, NameX, NameW);
                row.Time = Cell(ui, row.Rect, TimeX, TimeW);
                row.State = Cell(ui, row.Rect, StateX, StateW);
                row.Action = ui.TechButton(row.Rect, "", 14f, () => view?.Act(index));
                HoloUi.Place((RectTransform)row.Action.transform, new Vector2(Width - Pad - ButtonW, -2f), new Vector2(ButtonW, RowHeight - 4f));
                row.ActionLabel = row.Action.GetComponentInChildren<TMP_Text>();
                row.Rect.gameObject.SetActive(false);
                rows[i] = row;
            }

            var foot = ui.Label(panel, "", SmallFont, TextAlignmentOptions.MidlineLeft);
            HoloUi.Place(foot.rectTransform, new Vector2(NameX, 0f), new Vector2(Width - 2f * NameX, FootHeight));
            foot.gameObject.SetActive(false);

            var selection = Object.FindFirstObjectByType<ModuleSelectionController>(); // 만들 때 한 번 (매 프레임 X)
            view = new DamageListView(sim, selection, root, chip, chipLabel, outline, panel, head, headLabel, foot, rows);
            chip.gameObject.SetActive(false);
            panel.gameObject.SetActive(false);
            return view;
        }

        private static TMP_Text Cell(HoloUi ui, RectTransform parent, float x, float width)
        {
            var label = ui.Label(parent, "", RowFont, TextAlignmentOptions.MidlineLeft);
            HoloUi.Place(label.rectTransform, new Vector2(x, 0f), new Vector2(width, RowHeight));
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
            return label;
        }

        /// <summary>추적기 왼쪽 위에서 아래로 top만큼 (추적기 글 · 연구소 알림 칩 아래).</summary>
        public void SetTop(float top) => _root.anchoredPosition = new Vector2(0f, -top);

        private void Toggle()
        {
            _expanded = !_expanded;
            Refresh();
        }

        /// <summary>줄 이름 쪽 = 그 모듈을 고름 (선택 창이 열림 — 어디인지).</summary>
        private void Pick(int index)
        {
            var info = index < _rowsOn ? _rows[index].Info : null;
            if (info != null && _selection != null && _sim.Damage.IsDamaged(info.Module)) // Unity 객체 = ?. 대신 != null (지워진 것도 거름)
                _selection.Select(info.Module);
        }

        /// <summary>줄 단추 ([우선] · [수리]).</summary>
        private void Act(int index)
        {
            var info = index < _rowsOn ? _rows[index].Info : null;
            if (info != null)
                RepairPriorityUi.Run(_sim, info);
            Refresh();
        }

        /// <summary>글 · 줄 (0.25초마다 · 누를 때 — 글은 바뀔 때만 다시 씀).</summary>
        public void Refresh()
        {
            bool shown = _sim.Damage.DamagedCount > 0 && RepairPriority.ListShown(_sim);
            if (shown != _shown)
            {
                _shown = shown;
                _chip.gameObject.SetActive(shown);
            }
            bool panel = shown && _expanded;
            if (_panel.gameObject.activeSelf != panel)
                _panel.gameObject.SetActive(panel);
            if (!shown)
            {
                _urgent = 0;
                return;
            }
            _urgent = RepairPriorityUi.UrgentCount(_sim);
            string chip = RepairPriorityUi.ChipText(_sim, _expanded);
            if (chip != _chipShown)
            {
                _chipShown = chip;
                _chipLabel.SetText(chip);
                float w = _chipLabel.GetPreferredValues(chip, 800f, 0f).x;
                _chip.sizeDelta = new Vector2(Mathf.Min(Width, Mathf.Ceil(w) + 2f * ChipPad), ChipHeight);
            }
            if (panel)
                RefreshPanel();
        }

        private void RefreshPanel()
        {
            RepairPriority.BuildList(_sim, _list);
            float blink = RepairPriority.BlinkSeconds(_sim);
            float y = -Pad;
            bool head = _sim.AutomationRules.RepairRulesOn;
            if (head != _headOn)
            {
                _headOn = head;
                _head.gameObject.SetActive(head);
            }
            if (head)
            {
                string text = RepairPriorityUi.HeaderText(_sim);
                if (text != _headShown)
                {
                    _headShown = text;
                    _headLabel.SetText(text);
                }
                y -= HeadHeight;
            }
            _rowsOn = Mathf.Min(_list.Count, _rows.Length);
            for (int i = 0; i < _rows.Length; i++)
            {
                var row = _rows[i];
                bool on = i < _rowsOn;
                if (row.Rect.gameObject.activeSelf != on)
                    row.Rect.gameObject.SetActive(on);
                if (!on)
                {
                    row.Info = null;
                    continue;
                }
                var info = _list[i];
                row.Info = info;
                row.Rect.anchoredPosition = new Vector2(0f, y);
                y -= RowHeight;
                Set(row.Name, ref row.NameShown, RepairPriorityUi.RowName(info));
                Set(row.Time, ref row.TimeShown, RepairPriorityUi.RowTime(info, blink));
                Set(row.State, ref row.StateShown, RepairPriorityUi.RowState(_sim, info));
                row.Urgent = RepairPriority.IsUrgent(info, blink);
                if (!row.Urgent)
                    row.Time.alpha = 1f;
                var action = RepairPriorityUi.ActionOf(_sim, info);
                bool button = action != DamageRowAction.None;
                if (row.Action.gameObject.activeSelf != button)
                    row.Action.gameObject.SetActive(button);
                if (button)
                {
                    Set(row.ActionLabel, ref row.ActionShown, RepairPriorityUi.ActionText(action));
                    row.Action.interactable = action != DamageRowAction.Repair || RepairPriorityUi.CanPay(_sim, info);
                }
            }
            int more = _list.Count - _rowsOn;
            bool foot = more > 0;
            if (_foot.gameObject.activeSelf != foot)
                _foot.gameObject.SetActive(foot);
            if (foot)
            {
                string text = $"<color={HudText.Muted}>외 {more}곳</color>";
                if (text != _footShown)
                {
                    _footShown = text;
                    _foot.SetText(text);
                }
                _foot.rectTransform.anchoredPosition = new Vector2(NameX, y);
                y -= FootHeight;
            }
            _panelHeight = -y + Pad;
            _panel.sizeDelta = new Vector2(Width, _panelHeight);
            _list.Clear();
        }

        private static void Set(TMP_Text label, ref string shown, string text)
        {
            if (text == shown)
                return;
            shown = text;
            label.SetText(text);
        }

        /// <summary>
        /// 매 프레임 (가벼움): 급한 줄의 시간 칸 밝기 깜빡임 (100 ↔ 45 %) · 칩 테두리 (급함이 있으면 깜빡임, 없으면 고정) — 색이 아니라 밝기.
        /// </summary>
        public void Blink(float time)
        {
            if (!_shown)
                return;
            bool on = EfficiencyBands.BlinkOn(time);
            var a = HudTheme.Accent;
            _chipOutline.effectColor = new Color(a.r, a.g, a.b, _urgent > 0 ? (on ? 1f : 0.3f) : 0.7f);
            if (!_expanded)
                return;
            for (int i = 0; i < _rowsOn; i++)
                if (_rows[i].Urgent)
                    _rows[i].Time.alpha = on ? 1f : 0.45f;
        }
    }
}
