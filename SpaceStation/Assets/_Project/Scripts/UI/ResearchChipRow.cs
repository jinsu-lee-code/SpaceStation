using SpaceStation.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceStation.UI
{
    /// <summary>연구 칩 하나 (아이콘 + 이름 + 값, 꽉 차면 경고).</summary>
    public readonly struct ResearchChip
    {
        public readonly string Icon;
        public readonly string Label;
        public readonly string Value;
        /// <summary>슬롯이 꽉 참 (또는 연구소가 없음) → 경고 아이콘 (색만 X — 사용자 색약).</summary>
        public readonly bool Warn;

        public ResearchChip(string icon, string label, string value, bool warn)
        {
            Icon = icon;
            Label = label;
            Value = value;
            Warn = warn;
        }
    }

    /// <summary>
    /// 연구 화면 ③-나 연구 칩 줄 (docs/DESIGN_research_screen.md 1-1 "연구소 1/2 · 레시피 0/1 · 포인트 3"): 분야 이름 바로 아래 (<see cref="ResearchTreeLayout.ChipRow"/>, 오른쪽 맞춤).
    /// - 연구소 = 일반 연구 슬롯 사용 수 (레벨 연구 + 연계 · 통합 연구가 잡은 슬롯) / 연구소 슬롯, 연구소가 없으면 "연구소 없음"
    /// - 레시피 = 레시피 연구 진행 수 / 레시피 연구 슬롯 (슬롯이 있을 때만 — 연구소 계통 진화 모듈)
    /// - 포인트 = 연구 포인트 보유 수
    /// - 판 고리 상태 (<see cref="IResearchGate.Status"/>, 서사판 "기록 조각 N" — 옛 창 맨 위 줄과 같은 글)가 있으면 포인트 앞에 칩 하나 (2026-11-30, M-408 뒤 서사판)
    /// - 슬롯이 꽉 차면 그 칩 앞에 경고 아이콘 + 값 주황 (아이콘이 먼저 — 색만으로 X)
    /// 화면에 고정 (층과 함께 미끄러지지 않음 — 분야와 상관없는 값). 갱신 = 0.25초마다, 글은 바뀔 때만. 공통 코드 (main).
    /// </summary>
    public sealed class ResearchChipRow
    {
        public const int MaxChips = 4;
        private const float FontSize = 15f, Pad = 9f;

        private readonly RectTransform _root;
        private readonly RectTransform[] _rects = new RectTransform[MaxChips];
        private readonly TMP_Text[] _labels = new TMP_Text[MaxChips];
        private readonly string[] _shown = new string[MaxChips];
        private readonly float[] _widths = new float[MaxChips];
        private readonly ResearchChip[] _chips = new ResearchChip[MaxChips];
        private ResearchTreeLayout _layout;
        private bool _hasLayout;
        private int _count = -1;

        private ResearchChipRow(RectTransform root)
        {
            _root = root;
        }

        /// <summary>그 판의 칩 내용 (순수 — 시험: ResearchTreeTests). 반환 = 칩 수 (2 또는 3, 레시피 슬롯이 없으면 2 · 판 고리 상태가 있으면 하나 더).</summary>
        public static int Fill(StationSimulation sim, ResearchChip[] chips)
        {
            if (sim == null || chips == null || chips.Length < MaxChips)
                return 0;
            int n = 0;
            var research = sim.Research;
            int labs = research.LabSlots;
            int used = research.Projects.Count + research.ReservedSlots; // 레벨 연구 + 연계 · 통합 (같은 일반 슬롯)
            chips[n++] = labs <= 0
                ? new ResearchChip("research", "연구소", "없음", true)
                : new ResearchChip("research", "연구소", $"{Mathf.Min(used, labs)}/{labs}", used >= labs);
            var ex = sim.ResearchExpansion;
            if (ex != null && ex.RecipeSlots > 0)
            {
                int running = ex.RecipeProjects.Count;
                chips[n++] = new ResearchChip("module", "레시피", $"{Mathf.Min(running, ex.RecipeSlots)}/{ex.RecipeSlots}", running >= ex.RecipeSlots);
            }
            string status = research.Gate?.Status; // 판 고리 상태 (M-19, 서사판 "기록 조각 N") — 이름 없이 글 그대로
            if (!string.IsNullOrEmpty(status))
                chips[n++] = new ResearchChip("research", null, status, false);
            chips[n++] = new ResearchChip("event", "포인트", sim.Supply.ResearchPoints.ToString(), false);
            return n;
        }

        /// <summary>칩 글 (경고 아이콘 + 아이콘 + 이름 + 값, 이름이 없으면 값만).</summary>
        public static string Text(ResearchChip chip)
        {
            string warn = chip.Warn ? HudTheme.Icon("warning") : "";
            string value = chip.Warn ? $"<color={HudText.Orange}><b>{chip.Value}</b></color>" : $"<b>{chip.Value}</b>";
            if (string.IsNullOrEmpty(chip.Label))
                return $"{warn}{HudTheme.Icon(chip.Icon)} {value}";
            return $"{warn}{HudTheme.Icon(chip.Icon)} <color={HudText.Muted}>{chip.Label}</color> {value}";
        }

        public static ResearchChipRow Create(HoloUi ui, RectTransform parent)
        {
            var root = HoloUi.Rect("ResearchChips", parent);
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 0.5f);
            root.anchoredPosition = Vector2.zero;
            root.sizeDelta = Vector2.zero;
            var row = new ResearchChipRow(root);
            for (int i = 0; i < MaxChips; i++)
            {
                var rt = HoloUi.Rect($"Chip{i}", root);
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(1f, 0.5f);
                rt.sizeDelta = new Vector2(100f, ResearchTreeLayout.ChipHeight);
                var back = rt.gameObject.AddComponent<Image>();
                back.sprite = ui.ButtonSprite;
                back.type = Image.Type.Sliced;
                back.color = new Color(0.02f, 0.06f, 0.1f, 0.85f); // 비용 칩과 같은 어두운 바탕
                back.raycastTarget = false;
                var label = ui.Label(rt, "", FontSize, TextAlignmentOptions.Center);
                HoloUi.Stretch(label.rectTransform);
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.raycastTarget = false;
                row._rects[i] = rt;
                row._labels[i] = label;
                rt.gameObject.SetActive(false);
            }
            return row;
        }

        public void Place(ResearchTreeLayout layout)
        {
            _layout = layout;
            _hasLayout = true;
            Arrange();
        }

        /// <summary>0.25초마다: 칩 내용 (글이 바뀐 칩만 다시 재고 · 놓음).</summary>
        public void Refresh(StationSimulation sim)
        {
            int n = Fill(sim, _chips);
            bool changed = n != _count;
            _count = n;
            for (int i = 0; i < MaxChips; i++)
            {
                bool on = i < n;
                if (_rects[i].gameObject.activeSelf != on)
                    _rects[i].gameObject.SetActive(on);
                if (!on)
                    continue;
                string text = Text(_chips[i]);
                if (text == _shown[i])
                    continue;
                _shown[i] = text;
                _labels[i].SetText(text);
                _widths[i] = Mathf.Ceil(_labels[i].GetPreferredValues(text, 600f, 0f).x) + 2f * Pad;
                changed = true;
            }
            if (changed)
                Arrange();
        }

        /// <summary>칩 줄 전체 너비 (칩 + 사이).</summary>
        public float Width
        {
            get
            {
                float w = 0f;
                for (int i = 0; i < _count; i++)
                    w += _widths[i] + (i > 0 ? ResearchTreeLayout.ChipGap : 0f);
                return w;
            }
        }

        /// <summary>오른쪽 끝 = 분야 이름 오른쪽 끝, 오른쪽부터 거꾸로 (마지막 칩 = 포인트가 오른쪽 끝).</summary>
        private void Arrange()
        {
            if (!_hasLayout || _count <= 0)
                return;
            var row = _layout.ChipRow(Width);
            float x = row.xMax;
            for (int i = _count - 1; i >= 0; i--)
            {
                _rects[i].sizeDelta = new Vector2(_widths[i], ResearchTreeLayout.ChipHeight);
                _rects[i].anchoredPosition = new Vector2(x, row.center.y);
                x -= _widths[i] + ResearchTreeLayout.ChipGap;
            }
        }

        /// <summary>지금 칩 수 (확인용).</summary>
        public int Count => Mathf.Max(0, _count);

        /// <summary>그 칩 글 (확인용).</summary>
        public string ShownText(int index) => index >= 0 && index < MaxChips ? _shown[index] : null;
    }
}
