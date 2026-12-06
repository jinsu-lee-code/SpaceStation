using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceStation.UI
{
    /// <summary>
    /// 8번 HUD H2 · H12 (사용자 2026-11-29): 경고 창 (파업 · 함선 방문 · 침입 드론 · 역병 · 비리 · 비장의 카드 · 새 시스템 선택)이
    /// 여럿이면 화면 가운데를 덮었음 → 화면 위 가운데 <b>접힌 카드 줄</b> (경고마다 칩 하나 = 아이콘 · 짧은 이름 · 남은 시간).
    /// 칩을 누르면 그 경고 하나만 펼침 (원래 상자를 카드 줄 아래 한 자리에), 다시 누르면 접힘. 새 경고는 펼친 게 없을 때만 저절로 펼침.
    /// 내부 1인칭에서는 접힌 칩만 (시야 가운데를 막지 않음). 칩에 동작이 있으면 (새 시스템 선택) 펼치지 않고 그 동작 (창 열기).
    /// </summary>
    public static class WarningCards
    {
        public sealed class Card
        {
            public string Id;
            public string Icon;
            public string Label;
            public int Order;
            public Action Click;
        }

        private static readonly List<Card> Cards = new List<Card>();
        private static string _expanded;
        private static WarningCardBar _bar;

        /// <summary>카드 줄 자리 (화면 위 가운데 — 내부 방 이름 표지 아래).</summary>
        public const float BarY = -124f;

        /// <summary>펼친 경고 상자 자리 (카드 줄 아래).</summary>
        public const float ExpandedY = -172f;

        /// <summary>내부 1인칭 중 (접힌 칩만).</summary>
        public static bool Interior { get; set; }

        public static IReadOnlyList<Card> All => Cards;
        public static string Expanded => _expanded;

        /// <summary>
        /// 경고 패널이 갱신마다 부름. active = 그 경고가 떠 있는지. 반환 = 원래 상자를 보여도 되는지 (= 펼친 카드).
        /// </summary>
        public static bool Report(Transform anyUnderCanvas, HoloUi ui, string id, bool active, string icon, string label, int order, Action click = null)
        {
            int i = Cards.FindIndex(c => c.Id == id);
            if (!active)
            {
                if (i >= 0)
                {
                    Cards.RemoveAt(i);
                    if (_expanded == id)
                        _expanded = null;
                }
                return false;
            }
            if (i < 0)
            {
                Cards.Add(new Card { Id = id, Order = order });
                Cards.Sort((a, b) => a.Order.CompareTo(b.Order));
                i = Cards.FindIndex(c => c.Id == id);
                if (_expanded == null && click == null && !Interior)
                    _expanded = id; // 새 경고 = 펼친 게 없으면 저절로 펼침 (놓치지 않게)
            }
            var card = Cards[i];
            card.Icon = icon;
            card.Label = label;
            card.Click = click;
            EnsureBar(anyUnderCanvas, ui);
            return click == null && _expanded == id && !Interior;
        }

        public static void Toggle(string id) => _expanded = _expanded == id ? null : id;

        private static ResourcePanel _resourcePanel;
        private static readonly Vector3[] Corners = new Vector3[4];

        /// <summary>펼친 상자의 x — 4:3처럼 좁은 화면에서 오른쪽 자원 창과 겹치면 왼쪽으로 비킴 (왼쪽 관리 메뉴 몫 190은 남김). 16:9는 0.</summary>
        public static float ExpandedX(RectTransform box)
        {
            var parent = box != null ? box.parent as RectTransform : null;
            if (parent == null)
                return 0f;
            if (_resourcePanel == null)
                _resourcePanel = UnityEngine.Object.FindFirstObjectByType<ResourcePanel>();
            var rect = parent.rect;
            float half = rect.width * 0.5f, w = box.sizeDelta.x;
            float right = half - 12f;
            if (_resourcePanel != null && _resourcePanel.gameObject.activeInHierarchy)
            {
                ((RectTransform)_resourcePanel.transform).GetWorldCorners(Corners);
                right = Mathf.Min(right, parent.InverseTransformPoint(Corners[0]).x - rect.center.x - 12f);
            }
            float x = Mathf.Min(0f, right - w * 0.5f);
            return Mathf.Max(x, -half + 190f + w * 0.5f);
        }

        private static void EnsureBar(Transform anyUnderCanvas, HoloUi ui)
        {
            if (_bar != null || anyUnderCanvas == null || ui == null)
                return;
            var canvas = anyUnderCanvas.GetComponentInParent<Canvas>();
            if (canvas == null)
                return;
            _bar = WarningCardBar.Create((RectTransform)canvas.rootCanvas.transform, ui);
        }

        internal static void Forget(WarningCardBar bar)
        {
            if (_bar != bar)
                return;
            _bar = null;
            Cards.Clear(); // 씬이 바뀌면 (불러오기 · 메뉴) 남은 카드도 버림
            _expanded = null;
        }
    }

    /// <summary>경고 카드 줄 (칩 버튼 줄, 가운데 정렬). <see cref="WarningCards"/>가 처음 경고가 뜰 때 만듦.</summary>
    public sealed class WarningCardBar : MonoBehaviour
    {
        private HoloUi _ui;
        private RectTransform _row;
        private readonly List<(Button Button, TMP_Text Label, RectTransform Rect)> _chips = new List<(Button, TMP_Text, RectTransform)>();
        private readonly List<string> _ids = new List<string>();

        public static WarningCardBar Create(RectTransform canvasRoot, HoloUi ui)
        {
            var row = HoloUi.Rect("WarningCards", canvasRoot);
            row.anchorMin = row.anchorMax = row.pivot = new Vector2(0.5f, 1f);
            row.anchoredPosition = new Vector2(0f, WarningCards.BarY);
            row.sizeDelta = new Vector2(10f, 40f);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 10f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = layout.childControlHeight = false;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            var fit = row.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var bar = row.gameObject.AddComponent<WarningCardBar>();
            bar._ui = ui;
            bar._row = row;
            return bar;
        }

        private void OnDestroy() => WarningCards.Forget(this);

        private void LateUpdate()
        {
            var cards = WarningCards.All;
            while (_chips.Count < cards.Count)
            {
                int index = _chips.Count;
                var button = _ui.TechButton(_row, "", 18f, () => Press(index));
                var rt = (RectTransform)button.transform;
                rt.sizeDelta = new Vector2(190f, 40f);
                var label = button.GetComponentInChildren<TMP_Text>();
                label.enableWordWrapping = false;
                _chips.Add((button, label, rt));
                _ids.Add(null);
            }
            for (int i = 0; i < _chips.Count; i++)
            {
                bool on = i < cards.Count;
                if (_chips[i].Rect.gameObject.activeSelf != on)
                    _chips[i].Rect.gameObject.SetActive(on);
                if (!on)
                    continue;
                var c = cards[i];
                _ids[i] = c.Id;
                bool open = WarningCards.Expanded == c.Id;
                // 펼친 칩 = 굵게 + ▼ (색이 아니라 모양 · 굵기로 구분 — 색약)
                _chips[i].Label.SetText(open ? $"<b>{HudTheme.Icon(c.Icon)} {c.Label} ▼</b>" : $"{HudTheme.Icon(c.Icon)} {c.Label}");
                _chips[i].Button.interactable = !WarningCards.Interior;
            }
        }

        private void Press(int index)
        {
            if (index >= _ids.Count || _ids[index] == null)
                return;
            var cards = WarningCards.All;
            foreach (var c in cards)
            {
                if (c.Id != _ids[index])
                    continue;
                if (c.Click != null)
                    c.Click();
                else
                    WarningCards.Toggle(c.Id);
                return;
            }
        }
    }
}
