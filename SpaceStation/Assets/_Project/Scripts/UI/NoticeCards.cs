using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceStation.UI
{
    /// <summary>
    /// 알림 카드 (2026-11-30 사용자: "알림 위치를 우측 자원 · 만족도 패널 하단으로 · 카드로 뜨게 하면 안정적으로 확인"):
    /// 상태 표시줄 알림 (<see cref="StatusBar.MessageShown"/>)을 오른쪽 자원 창 바로 아래에 카드로 쌓음 — 새 것이 위, 경고 (빨강 · 주황 글)는 더 오래.
    /// 같은 글이 다시 오면 새 카드 대신 그 카드를 앞으로 + "×N". 자리가 모자라면 (아래 이웃 노드 위 끝까지) 보이는 카드 수를 줄임 (가장 새 것 하나는 늘).
    /// 지금은 연구 화면이 열린 동안 씀 (아래 가운데 알림 줄은 줄기 · 아래 이웃 이름을 덮었음). 순수 계산 (<see cref="Stack"/>)은 시험 NoticeCardsTests.
    /// </summary>
    public sealed class NoticeCards
    {
        public const float Gap = 6f, PadX = 14f, PadY = 10f, MinHeight = 40f, FontSize = 15f;
        /// <summary>보이는 시간 (실시간 초) — 보통 · 경고.</summary>
        public const float Life = 5f, WarningLife = 8f;
        public const float FadeIn = 0.18f, FadeOut = 0.45f, SlideIn = 28f;
        public const int MaxCards = 3;

        private sealed class Card
        {
            public RectTransform Rect;
            public CanvasGroup Group;
            public TMP_Text Label;
            public Image Border;
            public string Message;
            public int Count = 1;
            public bool Warning;
            public float Born, Until;
            public float Height;
        }

        private readonly HoloUi _ui;
        private readonly RectTransform _root;
        private readonly List<Card> _cards = new List<Card>(MaxCards + 1);
        private readonly Stack<Card> _pool = new Stack<Card>();
        private Rect _anchor;
        private float _bottom;
        private bool _placed;

        public RectTransform Root => _root;
        public int Count => _cards.Count;

        private NoticeCards(HoloUi ui, RectTransform root)
        {
            _ui = ui;
            _root = root;
        }

        /// <param name="parent">카드를 놓을 판 (가운데 기준 좌표 — 자원 창 자리 <see cref="Place"/>도 이 판 좌표)</param>
        public static NoticeCards Create(HoloUi ui, RectTransform parent)
        {
            var root = HoloUi.Rect("NoticeCards", parent);
            HoloUi.Stretch(root);
            var group = root.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false; // 카드 뒤 노드 클릭을 막지 않음
            group.interactable = false;
            return new NoticeCards(ui, root);
        }

        /// <summary>경고 글인지 (상태 표시줄과 같은 판정 — 빨강 · 주황 글).</summary>
        public static bool IsWarning(string message) => message != null && (message.Contains(HudText.Red) || message.Contains(HudText.Orange));

        /// <summary>알림 하나 (상태 표시줄이 아이콘까지 붙인 글).</summary>
        public void Push(string message)
        {
            if (string.IsNullOrEmpty(message))
                return;
            float now = Time.unscaledTime;
            bool warning = IsWarning(message);
            for (int i = 0; i < _cards.Count; i++)
            {
                var same = _cards[i];
                if (same.Message != message)
                    continue;
                same.Count++;
                same.Until = now + (warning ? WarningLife : Life);
                SetText(same);
                _cards.RemoveAt(i);
                _cards.Insert(0, same);
                return;
            }
            var card = _pool.Count > 0 ? _pool.Pop() : Make();
            card.Message = message;
            card.Count = 1;
            card.Warning = warning;
            card.Born = now;
            card.Until = now + (warning ? WarningLife : Life);
            card.Rect.gameObject.SetActive(true);
            card.Rect.SetAsLastSibling();
            SetText(card);
            card.Group.alpha = 0f;
            _cards.Insert(0, card);
            while (_cards.Count > MaxCards)
            {
                Recycle(_cards[_cards.Count - 1]);
                _cards.RemoveAt(_cards.Count - 1);
            }
        }

        public void Clear()
        {
            foreach (var c in _cards)
                Recycle(c);
            _cards.Clear();
        }

        /// <summary>자리: 자원 창 (판 좌표) 아래 끝에서 아래로 쌓음, 오른쪽 끝 = 자원 창 오른쪽 끝, 폭 = 자원 창 폭. bottom = 카드가 내려갈 수 있는 가장 낮은 y.</summary>
        public void Place(Rect resource, float bottom)
        {
            _anchor = resource;
            _bottom = bottom;
            _placed = true;
        }

        /// <summary>매 프레임 (실시간): 나타남 · 사라짐 · 쌓기.</summary>
        public void Tick()
        {
            float now = Time.unscaledTime;
            for (int i = _cards.Count - 1; i >= 0; i--)
            {
                if (now < _cards[i].Until + FadeOut)
                    continue;
                Recycle(_cards[i]);
                _cards.RemoveAt(i);
            }
            if (_cards.Count == 0 || !_placed)
                return;
            float width = Mathf.Max(260f, _anchor.width);
            var heights = new float[_cards.Count];
            for (int i = 0; i < _cards.Count; i++)
                heights[i] = _cards[i].Height;
            int shown = Stack(_anchor.yMin, _bottom, heights);
            float y = _anchor.yMin - Gap;
            for (int i = 0; i < _cards.Count; i++)
            {
                var c = _cards[i];
                bool on = i < shown;
                if (c.Rect.gameObject.activeSelf != on)
                    c.Rect.gameObject.SetActive(on);
                if (!on)
                    continue;
                float a = Mathf.Clamp01((now - c.Born) / FadeIn) * Mathf.Clamp01(1f - (now - c.Until) / FadeOut);
                c.Group.alpha = a;
                float slide = (1f - Mathf.Clamp01((now - c.Born) / FadeIn)) * SlideIn;
                c.Rect.sizeDelta = new Vector2(width, c.Height);
                c.Rect.anchoredPosition = new Vector2(Mathf.Round(_anchor.xMax - width * 0.5f + slide), Mathf.Round(y - c.Height * 0.5f));
                if (c.Warning) // 경고 = 테두리 숨쉬기 (색만이 아니라 밝기 — 사용자 색약)
                {
                    float pulse = 0.6f + 0.4f * (0.5f + 0.5f * Mathf.Sin((now - c.Born) * 5f));
                    var line = HudTheme.HoloBright;
                    c.Border.color = new Color(line.r, line.g, line.b, pulse);
                }
                y -= c.Height + Gap;
            }
        }

        /// <summary>
        /// 위에서부터 몇 장이 들어가는지: 첫 카드 위 끝 = top − Gap, 카드 사이 Gap, 카드 아래 끝이 bottom보다 낮아지면 거기서 멈춤 (가장 새 것 하나는 늘 보임).
        /// </summary>
        public static int Stack(float top, float bottom, IReadOnlyList<float> heights)
        {
            float y = top - Gap;
            int n = 0;
            for (int i = 0; i < heights.Count; i++)
            {
                float end = y - heights[i];
                if (n > 0 && end < bottom)
                    break;
                n++;
                y = end - Gap;
            }
            return n;
        }

        private Card Make()
        {
            var rect = HoloUi.Rect("Notice", _root);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            var accent = HudTheme.Accent;
            _ui.TechPanel(rect.gameObject, new Color(0.03f, 0.08f, 0.12f, 0.93f), new Color(accent.r, accent.g, accent.b, 0.7f), null, 0.2f);
            var group = rect.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            // 왼쪽 세로 띠 (경고 = 숨쉼, 보통 = 흐린 강조색)
            var barRect = HoloUi.Rect("Bar", rect);
            barRect.anchorMin = new Vector2(0f, 0f);
            barRect.anchorMax = new Vector2(0f, 1f);
            barRect.pivot = new Vector2(0f, 0.5f);
            barRect.anchoredPosition = new Vector2(3f, 0f);
            barRect.sizeDelta = new Vector2(4f, -10f);
            var bar = barRect.gameObject.AddComponent<Image>();
            bar.raycastTarget = false;
            var label = _ui.Label(rect, "", FontSize, TextAlignmentOptions.MidlineLeft, wrap: true);
            HoloUi.Stretch(label.rectTransform, new Vector2(PadX + 4f, PadY - 2f), new Vector2(-PadX, -PadY + 2f));
            label.raycastTarget = false;
            label.color = new Color(0.9f, 0.95f, 1f, 1f);
            return new Card { Rect = rect, Group = group, Label = label, Border = bar };
        }

        private void SetText(Card c)
        {
            string text = c.Count > 1 ? $"{c.Message}  <b>×{c.Count}</b>" : c.Message;
            c.Label.SetText(text);
            float width = Mathf.Max(260f, _placed ? _anchor.width : 420f);
            float inner = width - 2f * PadX - 4f;
            float h = c.Label.GetPreferredValues(text, inner, 0f).y;
            c.Height = Mathf.Max(MinHeight, Mathf.Ceil(h) + 2f * PadY);
            var line = HudTheme.HoloBright;
            c.Border.color = new Color(line.r, line.g, line.b, c.Warning ? 1f : 0.45f);
        }

        private void Recycle(Card c)
        {
            if (c.Rect != null)
                c.Rect.gameObject.SetActive(false);
            _pool.Push(c);
        }
    }
}
