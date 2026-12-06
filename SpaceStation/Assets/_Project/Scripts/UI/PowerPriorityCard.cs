using SpaceStation.Data;
using SpaceStation.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceStation.UI
{
    /// <summary>
    /// 연구 화면 ⑩-4 전력 배분 무료 몫 카드 (docs/DESIGN_research_screen.md 2-6 "중형: 부족할 때 끄는 순서를 손으로 정함", 2026-11-30):
    /// 오른쪽 자원 창 전력 줄을 누르면 자원 창 왼쪽에 뜨는 작은 카드 (자원 창 아래 = 알림 카드 자리 <see cref="HudNotices"/>는 쓰지 않음, 새 큰 창 X).
    /// - 방식 단추 둘: [■ 고르게 낮춤] (지금 그대로 · 기본) / [□ 차례대로 끄기] — 고른 것 = ■ + 굵게 (색만으로 X).
    /// - 분류 넷의 끄는 차례 줄 (위 = 먼저 끔) + [▲] [▼] (차례 옮기기 — 맨 위 ▲ · 맨 아래 ▼는 흐림). 고르게 낮춤이면 줄을 흐리게 (밝기).
    /// - 끄지 않는 것 · 부하 분산 (익히면 미리 끔) · 지금 형편 (꺼 둔 분류 · 아낀 전력).
    /// 열 수 있는 때 = 무료 몫 등급 (판 데이터) · 부하 분산 다리 (<see cref="PowerPriorityUi.CanOpen"/>). 글자 최소 13 px · 저절로 작아지는 글 없음. 공통 코드 (main).
    /// </summary>
    public sealed class PowerPriorityCard
    {
        public const float Width = 388f, Pad = 12f, Gap = 6f; // 388 = 1920에서 위 가운데 "새 시스템" 배너 오른쪽 끝에 닿지 않음 (2026-11-30 화면 확인)
        /// <summary>카드 글자 최소 크기 (px).</summary>
        public const float MinFont = 13f;
        private const float TitleFont = 17f, RowFont = 15f, SmallFont = 13f, ButtonFont = 14f;
        private const float TitleH = 30f, ModeH = 30f, RowH = 30f, ArrowW = 34f, CloseW = 60f;
        private const float RefreshSeconds = 0.25f;

        private sealed class Row
        {
            public TMP_Text Label;
            public Button Up, Down;
            public RectTransform Rect;
            public string Shown;
        }

        private readonly StationSimulation _sim;
        private readonly RectTransform _root;
        private readonly TMP_Text _hint, _head, _protected, _auto, _status;
        private readonly TMP_Text _evenLabel, _orderedLabel;
        private readonly Row[] _rows;
        private float _next;

        public bool IsOpen => _root != null && _root.gameObject.activeSelf;

        private PowerPriorityCard(StationSimulation sim, RectTransform root, TMP_Text hint, TMP_Text head, TMP_Text protectedLine, TMP_Text auto, TMP_Text status,
            TMP_Text evenLabel, TMP_Text orderedLabel, Row[] rows)
        {
            _sim = sim;
            _root = root;
            _hint = hint;
            _head = head;
            _protected = protectedLine;
            _auto = auto;
            _status = status;
            _evenLabel = evenLabel;
            _orderedLabel = orderedLabel;
            _rows = rows;
        }

        /// <summary>anchor (자원 창) 왼쪽 위에 위를 맞춰 만듦 (닫힌 채). 자원 창의 자식 — 자원 창이 숨으면 함께 숨음.</summary>
        public static PowerPriorityCard Create(HoloUi ui, RectTransform anchor, StationSimulation sim)
        {
            var root = HoloUi.Rect("PowerPriorityCard", anchor);
            root.anchorMin = root.anchorMax = new Vector2(0f, 1f);
            root.pivot = new Vector2(1f, 1f);
            root.anchoredPosition = new Vector2(-10f, 0f);
            root.sizeDelta = new Vector2(Width, 200f);
            root.gameObject.AddComponent<LayoutElement>().ignoreLayout = true; // 자원 창에 레이아웃 묶음이 있어도 자리를 차지하지 않게
            var back = root.gameObject.AddComponent<Image>();
            back.sprite = null; // 꽉 찬 단색 (단추 틀은 가운데가 반투명이라 밝은 하늘이 비쳐 흰 글이 안 읽혔음 — 2026-11-30 화면 확인)
            back.type = Image.Type.Simple;
            back.color = new Color(0.02f, 0.06f, 0.1f, 0.95f);
            back.raycastTarget = true; // 클릭이 뒤 (정거장)로 새지 않게
            var outline = root.gameObject.AddComponent<Outline>();
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            outline.effectColor = new Color(HudTheme.Accent.r, HudTheme.Accent.g, HudTheme.Accent.b, 0.8f);
            PowerPriorityCard card = null;

            var title = ui.Label(root, PowerPriorityUi.Title, TitleFont, TextAlignmentOptions.MidlineLeft);
            HoloUi.Place(title.rectTransform, new Vector2(Pad, -Pad), new Vector2(Width - 2f * Pad - CloseW - Gap, TitleH));
            var close = ui.Button(root, PowerPriorityUi.CloseText, ButtonFont, () => card?.Close());
            HoloUi.Place((RectTransform)close.transform, new Vector2(Width - Pad - CloseW, -Pad - 2f), new Vector2(CloseW, TitleH - 4f));

            float half = (Width - 2f * Pad - Gap) * 0.5f;
            var even = ui.Button(root, "", ButtonFont, () => card?.SetMode(PowerShedMode.Even));
            var ordered = ui.Button(root, "", ButtonFont, () => card?.SetMode(PowerShedMode.Ordered));
            HoloUi.Place((RectTransform)even.transform, new Vector2(Pad, -Pad - TitleH - Gap), new Vector2(half, ModeH));
            HoloUi.Place((RectTransform)ordered.transform, new Vector2(Pad + half + Gap, -Pad - TitleH - Gap), new Vector2(half, ModeH));

            var hint = Wrapped(ui, root, SmallFont);
            var head = Wrapped(ui, root, SmallFont);
            var rows = new Row[PowerPriority.Categories.Count];
            for (int i = 0; i < rows.Length; i++)
            {
                int rank = i;
                var row = new Row { Rect = HoloUi.Rect($"Row{i}", root) };
                HoloUi.Place(row.Rect, Vector2.zero, new Vector2(Width, RowH));
                row.Label = ui.Label(row.Rect, "", RowFont, TextAlignmentOptions.MidlineLeft);
                HoloUi.Place(row.Label.rectTransform, new Vector2(Pad, 0f), new Vector2(Width - 2f * Pad - 2f * ArrowW - Gap, RowH));
                row.Label.overflowMode = TextOverflowModes.Ellipsis;
                row.Up = ui.Button(row.Rect, "▲", ButtonFont, () => card?.Move(rank, -1));
                row.Down = ui.Button(row.Rect, "▼", ButtonFont, () => card?.Move(rank, 1));
                HoloUi.Place((RectTransform)row.Up.transform, new Vector2(Width - Pad - 2f * ArrowW - 4f, -2f), new Vector2(ArrowW, RowH - 4f));
                HoloUi.Place((RectTransform)row.Down.transform, new Vector2(Width - Pad - ArrowW, -2f), new Vector2(ArrowW, RowH - 4f));
                rows[i] = row;
            }
            var protectedLine = Wrapped(ui, root, SmallFont);
            var auto = Wrapped(ui, root, SmallFont);
            var status = Wrapped(ui, root, ButtonFont);

            card = new PowerPriorityCard(sim, root, hint, head, protectedLine, auto, status,
                even.GetComponentInChildren<TMP_Text>(), ordered.GetComponentInChildren<TMP_Text>(), rows);
            root.gameObject.SetActive(false);
            return card;
        }

        private static TMP_Text Wrapped(HoloUi ui, RectTransform parent, float size)
        {
            var label = ui.Label(parent, "", size, TextAlignmentOptions.TopLeft, wrap: true);
            HoloUi.Place(label.rectTransform, Vector2.zero, new Vector2(Width - 2f * Pad, 20f));
            return label;
        }

        /// <summary>열려 있으면 닫고, 닫혀 있으면 (열 수 있을 때) 엶.</summary>
        public void Toggle()
        {
            if (IsOpen)
                Close();
            else
                Open();
        }

        public void Open()
        {
            if (!PowerPriorityUi.CanOpen(_sim))
                return;
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling(); // 자원 창 글 위
            Refresh();
        }

        public void Close() => _root.gameObject.SetActive(false);

        /// <summary>매 프레임 (가벼움): 열려 있으면 0.25초마다 다시 씀, 열 수 없게 되면 닫음.</summary>
        public void Tick(float now)
        {
            if (!IsOpen || now < _next)
                return;
            _next = now + RefreshSeconds;
            if (!PowerPriorityUi.CanOpen(_sim))
            {
                Close();
                return;
            }
            Refresh();
        }

        private void SetMode(PowerShedMode mode)
        {
            if (_sim.PowerPriority != null)
                _sim.PowerPriority.Mode = mode;
            Refresh();
        }

        private void Move(int rank, int delta)
        {
            var p = _sim.PowerPriority;
            if (p != null && rank >= 0 && rank < p.Order.Count)
                p.Move(p.Order[rank], delta);
            Refresh();
        }

        /// <summary>글 · 자리 (위에서 아래로 쌓음 — 감싸는 글은 바라는 높이만큼).</summary>
        private void Refresh()
        {
            var p = _sim.PowerPriority;
            if (p == null)
                return;
            var mode = p.Mode;
            _evenLabel.SetText(PowerPriorityUi.ModeButton(PowerShedMode.Even, mode == PowerShedMode.Even));
            _orderedLabel.SetText(PowerPriorityUi.ModeButton(PowerShedMode.Ordered, mode == PowerShedMode.Ordered));

            float y = -Pad - TitleH - Gap - ModeH - Gap;
            y = Stack(_hint, PowerPriorityUi.ModeHint(mode), y);
            y = Stack(_head, PowerPriorityUi.OrderHead(mode), y - 2f);
            float alpha = mode == PowerShedMode.Ordered ? 1f : 0.6f; // 고르게 낮춤 = 차례를 쓰지 않음 (밝기로)
            for (int i = 0; i < _rows.Length; i++)
            {
                var row = _rows[i];
                row.Rect.anchoredPosition = new Vector2(0f, y);
                string text = PowerPriorityUi.RowText(p, i);
                if (text != row.Shown)
                {
                    row.Shown = text;
                    row.Label.SetText(text);
                }
                row.Label.alpha = alpha;
                row.Up.interactable = i > 0;
                row.Down.interactable = i < _rows.Length - 1;
                y -= RowH;
            }
            y = Stack(_protected, PowerPriorityUi.ProtectedLine, y - 2f);
            y = Stack(_auto, PowerPriorityUi.AutoLine(p), y);
            y = Stack(_status, PowerPriorityUi.StatusLine(_sim), y - 2f);
            _root.sizeDelta = new Vector2(Width, -y + Pad);
        }

        /// <summary>감싸는 글 하나를 y에 두고 다음 y를 돌려줌.</summary>
        private static float Stack(TMP_Text label, string text, float y)
        {
            label.SetText(text);
            float h = Mathf.Ceil(label.GetPreferredValues(text, Width - 2f * Pad, 0f).y) + 2f;
            label.rectTransform.anchoredPosition = new Vector2(Pad, y);
            label.rectTransform.sizeDelta = new Vector2(Width - 2f * Pad, h);
            return y - h - Gap * 0.5f;
        }
    }
}
