using System.Collections.Generic;
using SpaceStation.Building;
using SpaceStation.Data;
using SpaceStation.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceStation.UI
{
    /// <summary>
    /// 4a R3 연구 화면 입구 (타이쿤판, 2026-12-07 사용자 고른 "R3 둘 다"): 4번 검증 세 판 모두 연구 화면에서 "연구소 없음"을 보고 닫았고 등급 보상 포인트를 쓰지 않음.
    /// - 연구소가 없으면 연구 화면 가운데에 "연구소를 지으면 연구가 시작됩니다" 카드 + [연구소 짓기] (화면을 닫고 건설 바 연구소 칸을 골라 놓기 · 깜빡임)
    /// - 연구소가 없을 때 처음 연구 포인트를 받으면 건설 바 연구소 칸이 깜빡임 (<see cref="BuildAttention"/>, 알림 글은 등급 보상 쪽)
    /// 왼쪽 위 해금 줄 (<see cref="UnlockRowView"/>)을 감싸 같은 끼움 자리로 붙음 (공용 연구 화면 파일은 그대로).
    /// </summary>
    public sealed class ResearchLabEntry : ResearchScreen.ITopLeftRow
    {
        private readonly ResearchScreen.ITopLeftRow _inner;
        private readonly ResearchScreen _screen;
        private readonly StationSimulation _sim;
        private readonly RectTransform _card;
        private readonly TMP_Text _body;

        /// <summary>안내 카드 바탕 — 진한 판 (반투명이면 뒤 노드가 비침, 2026-12-01 사용자 "연구 카드 = 진한 판").</summary>
        private static readonly Color CardFill = new Color(0.02f, 0.05f, 0.09f, 0.97f);

        private static readonly Vector2 CardSize = new Vector2(560f, 190f);
        private static readonly Vector2 CardPos = new Vector2(0f, -40f); // 가운데 조금 아래 (가운데 노드 이름은 위로 보임)

        public ResearchLabEntry(ResearchScreen.ITopLeftRow inner, ResearchScreen screen, HoloUi ui, RectTransform page, StationSimulation sim)
        {
            _inner = inner;
            _screen = screen;
            _sim = sim;
            _card = HoloUi.Rect("LabEntryCard", page);
            _card.anchorMin = _card.anchorMax = _card.pivot = new Vector2(0.5f, 0.5f);
            _card.anchoredPosition = CardPos;
            _card.sizeDelta = CardSize;
            // 진한 바탕 한 장 (판 그림이 반투명이라 뒤 노드가 비쳤음) — 판 뒤 첫 자식 · 레이아웃에서 뺌
            var backing = HoloUi.Rect("Backing", _card);
            HoloUi.Stretch(backing);
            backing.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var fill = backing.gameObject.AddComponent<Image>();
            fill.color = CardFill;
            fill.raycastTarget = true; // 카드 뒤 노드가 눌리지 않게
            backing.SetAsFirstSibling();
            ui.Panel(_card.gameObject, CardFill, HudTheme.Accent);
            var layout = _card.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(24, 24, 18, 18);
            layout.spacing = 10f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var title = ui.Label(_card, $"{HudTheme.Icon("research")} 연구소를 지으면 연구가 시작됩니다", HudTheme.TitleSize, TextAlignmentOptions.Center, wrap: true);
            title.fontStyle = FontStyles.Bold;
            _body = ui.Label(_card, "", 17f, TextAlignmentOptions.Center, wrap: true);
            var row = HoloUi.Rect("Buttons", _card);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 40f;
            var button = ui.Button(row, "연구소 짓기", HudTheme.BodySize, BuildLab);
            var brt = (RectTransform)button.transform;
            brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(0.5f, 0.5f);
            brt.anchoredPosition = Vector2.zero;
            brt.sizeDelta = new Vector2(200f, 38f);
            _card.gameObject.SetActive(false);
        }

        private bool NoLab => _sim != null && _sim.Research != null && _sim.Research.LabSlots <= 0 && _sim.Research.IsOpen;

        /// <summary>[연구소 짓기]: 화면을 닫고 건설 바를 연구소 분류로 → 연구소를 골라 놓기 (금속이 모자라도 고르기는 됨 — 놓을 때 이유) + 칸 깜빡임.</summary>
        private void BuildLab()
        {
            var build = Object.FindFirstObjectByType<BuildController>();
            var lab = BuildAttention.FindLab(build);
            _screen.Close();
            if (lab == null)
                return;
            build.SetCategory(lab.Category);
            build.Select(lab);
            BuildAttention.Point(lab, 60f);
        }

        private void RefreshCard()
        {
            bool show = NoLab;
            if (_card.gameObject.activeSelf != show)
                _card.gameObject.SetActive(show);
            if (!show)
                return;
            var lab = BuildAttention.FindLab(Object.FindFirstObjectByType<BuildController>());
            string cost = lab != null ? HudText.Cost(_sim.GetBuildCost(lab)) : "";
            string where = lab != null ? $"{lab.DisplayName}: 건설 바 {lab.Category.DisplayName()} 탭 · {cost}" : "";
            _body.SetText($"연구 포인트 {_sim.Supply.ResearchPoints} · 레시피 해금 · 연구 할인에 씀\n<color={HudText.Muted}>{where}</color>"); // 긴 줄표는 글꼴에 없음 (□)
        }

        // ---------------- 끼움 자리 (안쪽 해금 줄에 넘김) ----------------

        public void Place(ResearchTreeLayout layout) => _inner?.Place(layout);

        public void Refresh()
        {
            _inner?.Refresh();
            RefreshCard();
        }

        public void Tick(float time) => _inner?.Tick(time);

        public void AddRects(List<Rect> list)
        {
            _inner?.AddRects(list);
            if (_card.gameObject.activeSelf)
                list.Add(new Rect(CardPos - CardSize * 0.5f, CardSize)); // 안내 카드가 피함
        }

        public Rect Popup => _inner != null ? _inner.Popup : default;
        public float Bottom => _inner != null ? _inner.Bottom : 0f;
        public StationRule Marked => _inner != null ? _inner.Marked : default;
        public bool Collapse() => _inner != null && _inner.Collapse();
        public void Reset() => _inner?.Reset();
        public bool Covering => _inner != null && _inner.Covering;
        public bool KeepsOpen(object window) => _inner != null && _inner.KeepsOpen(window);
    }
}
